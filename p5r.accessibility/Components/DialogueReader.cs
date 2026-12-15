using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE DIALOGUE READER — speaks P5R dialogue lines through NVDA.
///
/// Anchor: <c>ShowMessage(slot, dialogIndex)</c> @ image+0x1670740 (10 call sites, labelled
/// <c>CalcMsgMng</c> in the binary). It receives the dialog index directly, which was the
/// last missing primitive; everything else is read with the game's OWN arithmetic, lifted
/// from the decompiled body of that function and its sibling at image+0x1671B90:
///
///   ctx       = *(u64*)(image+0x2952E78 + slot*0x40)   // message-context registry
///   bmd       = *(u64*)(ctx + 0x08)                    // byte-swapped BMD buffer
///   if (index &lt; *(u32*)(bmd + 0x18))                  // dialog count — the game's own bound
///   entry     = bmd + (index + 4)*8                    // dialog header array
///   record    = entry + *(u32*)(entry + 4) + 4         // the dialog record
///   speakerId = *(u16*)(record + 0x18)                 // per-line speaker (Ryuji=1, Morgana=2…)
///   pageCount = *(i16*)(record + 0x1a)
///   pages     = record + 0x20                          // u32 self-relative offsets
///   pageText  = (pages + i*4) + *(u32*)(pages + i*4)
///
/// ⚠ Every hop is guarded (TryReadRaw); a stale pointer must never reach the game.
/// Speaker IDs are NOT resolved to names yet — that must come from the game's own name
/// data (NAME.TBL / party tables), never a hand-built map (the P4G rule that shipped wrong
/// names once already). Until then the id is logged, not spoken.
/// </summary>
internal unsafe class DialogueReader
{
    private const int ShowMessageOffset = 0x1670740;
    private const int ContextRegistryOffset = 0x2952E78;   // slot*0x40 stride

    // The page/text emit shared by ALL message paths: EmitPages(bmd, record+0x20, pageCount).
    // ShowMessage only ever fired for selections (every captured line was type=1, e.g.
    // SEL_NIGHT_MASTER_0418), so ordinary dialogue — Sojiro's lines, message bubbles —
    // never reached it. This one sits below both paths, and because its second argument is
    // record+0x20 we can walk BACK to the record for the name and speaker id.
    private const int EmitPagesOffset = 0x16690B0;

    // ChatUpdate(context) @ image+0x1663F50 — the DIALOGUE path (labelled `bustupLipAnim`);
    // it is the only SetText caller that passes mode 1. Its argument is the message CONTEXT,
    // and its own code shows exactly where the current line lives:
    //
    //   page   = *(i16*)(ctx + 0x4a)                    // current page index
    //   record = *(u64*)(ctx + 0x30)                    // the dialog record
    //   bound  :  page < *(i16*)(record + 0x18)         // page COUNT is at +0x18
    //   slot   = record + 0x1c + page*4                 // page offsets start at +0x1c
    //   text   = slot + *(u32*)slot                     // self-relative
    //
    // ⚠ This corrects the offsets used earlier (speakerId at +0x18, pages at +0x20), which
    // came from the SELECTION path and are wrong here — that is why speakers were wrong.
    // speakerId is therefore the u16 at record + 0x1a.
    private const int ChatUpdateOffset = 0x1663F50;

    // SetText(target, textPtr, mode) — the shared text-layout leaf, 10 callers including the
    // big message manager (CalcMsgMng + itfChatDraw) and the portrait/lip-sync path
    // (bustupLipAnim). EmitPages turned out to be selection-only too (live log: 4 emits, all
    // SEL_*), so ordinary dialogue must reach the screen through THIS instead. Nothing that
    // draws message text can bypass it, so this is where the speaking belongs.
    private const int SetTextOffset = 0x162D9B0;

    [Function(CallingConventions.Microsoft)]
    private delegate void ChatUpdate(nint context);

    [Function(CallingConventions.Microsoft)]
    private delegate nint ShowMessage(uint slot, uint dialogIndex);

    [Function(CallingConventions.Microsoft)]
    private delegate void EmitPages(nint bmd, nint pages, uint pageCount);

    // ⚠ FOUR parameters and a VOID return — confirmed from the function's own decompilation,
    // NOT from a call site. Declaring only three made the trampoline pass garbage in R9 for
    // param_4, which the function forwards to a sub-call — and that is what SUPPRESSED THE
    // GAME'S VOICE ACTING. Always take the arity from the callee, never from a caller.
    [Function(CallingConventions.Microsoft)]
    private delegate void SetText(nint target, nint textPtr, int mode, nint param4);

    private readonly IHook<ShowMessage>? _hook;
    private readonly ShowMessage _detour;
    private readonly IHook<EmitPages>? _emitHook;
    private readonly EmitPages _emitDetour;
    private readonly IHook<SetText>? _setTextHook;
    private readonly SetText _setTextDetour;
    private readonly IHook<ChatUpdate>? _chatHook;
    private readonly ChatUpdate _chatDetour;

    /// <summary>
    /// The message context currently being drawn, published by the ChatUpdate detour for the
    /// SetText call it makes synchronously on the same thread. This replaces searching the
    /// whole file for a record that matches the text pointer — which is what produced wrong
    /// speakers (the protagonist's choices announced as Ryuji, Sojiro under three names).
    /// </summary>
    [ThreadStatic] private static nint _activeContext;

    /// <summary>Speak lines as they appear. Off = silent but still logged.</summary>
    internal static bool Enabled = true;

    /// <summary>The DIALOGUE READER (Haru, 2026-10-19: "shift / to turn off and on the dialog reading like p4"): off = VOICE
    /// MODE, P4G Access's Shift + M — the game's lines are not spoken, so its voice acting is heard; they still go to the
    /// speech history and to the cutscene descriptions that follow a line. Choices, tutorial pages and the mod's own lines
    /// are always spoken. Shift + / (anywhere) or the mod menu's "Read dialogue" row.</summary>
    internal const string ReaderKey = "dialogue_reader";
    internal static bool ReaderOn => ModSettings.GetBool(ReaderKey, Defaults.DialogueReader);

    internal static void ToggleReader()
    {
        bool on = !ReaderOn;
        ModSettings.SetBool(ReaderKey, on);
        Speech.SayAsync(on ? ModWords.Get("dlg.reader_on", "Dialogue reader on.") : ModWords.Get("dlg.reader_off", "Dialogue reader off, voice mode."));
    }

    /// <summary>Voice mode silences only a line the game VOICES (its message's voice-play token plays the line, MessageVoice):
    /// system popups, Joker's thoughts, passers-by and other unvoiced lines are still read (Haru, 2026-10-19: "the pop out like
    /// load and save etc are not reading when dialog is off"; 2026-10-20: "the protagonist and the silent text still don't
    /// read"). A message that cannot be read counts as voiced, as before.</summary>
    private static void SayOrRecord(string line, bool interrupt, nint context, nint textAt, List<string>? ahead = null)
    {
        // a cutscene description still being spoken is not cut off by the line after it (Speech.SayDescriptionAsync)
        if (Speech.TakeDescriptionHold()) interrupt = false;
        // the scene's descriptions due ahead of this line come first, then the line — in voice mode too (SceneCues)
        if (ahead != null)
            foreach (string d in ahead) { Speech.Say(d, interrupt); interrupt = false; }
        // The TUTORIAL talk is read in voice mode whatever its tokens say: its Pixie (BATTLE\TALK\TUTORIALTALK.BF, encounter 0x285) plays a bark of
        // about a second from the battle's bank under each whole sentence (a player, 2026-11-02: "it has voice klips but not full lines and the mod
        // doesn't read the text"). Every other talk follows its tokens: a negotiation's files carry none (read), a boss's Hold Up is voiced whole —
        // Madarame's "Dammit... I'm the great Madarame..." was read over his voice while ANY talk forced reading (Haru, 2026-11-06).
        if (ReaderOn || Native.BattleState.TutorialTalkUp || IsVoiced(context, textAt) == false) Speech.Say(line, interrupt);
        else Speech.RecordForBraille(line);
    }

    /// <summary>THE LINE'S MESSAGE KEY, "MSG_001_0_0#0": the record's name (record + 0, up to 24 ASCII bytes, as the file's dialog table
    /// writes it) and the page whose start is the text the SetText hook was given (as <see cref="IsVoiced"/> finds it), 0-based - the same
    /// in all nine languages (database\tools\lang\scene_keys.py measured it). Null when either cannot be read.</summary>
    private static string? MessageKey(nint context, nint pageAt)
    {
        nint record = 0;
        ushort pages = 0;
        if (context == 0 || pageAt == 0 || !TryReadRaw(context + 0x30, &record, 8) || record < 0x10000
            || !TryReadRaw(record + 0x18, &pages, 2) || pages is 0 or > 64) return null;
        var name = new byte[24];
        fixed (byte* n = name)
            if (!TryReadRaw(record, n, 24)) return null;
        int len = Array.IndexOf(name, (byte)0);
        if (len < 0) len = 24;
        if (len == 0) return null;
        for (int i = 0; i < len; i++)
            if (name[i] < 0x20 || name[i] > 0x7E) return null;   // not a name: a record read wrong
        var offs = new uint[pages];
        fixed (uint* o = offs)
            if (!TryReadRaw(record + 0x1C, o, pages * 4)) return null;
        for (int page = 0; page < pages; page++)
            if (record + 0x1C + page * 4 + (nint)offs[page] == pageAt)
                return System.Text.Encoding.ASCII.GetString(name, 0, len) + "#" + page;
        return null;
    }

    /// <summary>Whether the message on this context is voiced (null: unreadable). The record (context + 0x30, as the speaker):
    /// + 0x18 u16 page count, + 0x1C the page offsets (u32 each), then the text size (u32, big-endian) and the text.</summary>
    private static bool? IsVoiced(nint context, nint pageAt)
    {
        nint record = 0;
        ushort pages = 0;
        uint size = 0;
        // the text size stays BIG-endian in memory while the page count and speaker are swapped (measured 2026-10-20:
        // "Loading this file. Is this okay?" = 00 00 00 2C, 44 bytes; read little-endian the check gave up and kept it silent)
        if (context == 0 || !TryReadRaw(context + 0x30, &record, 8) || record < 0x10000
            || !TryReadRaw(record + 0x18, &pages, 2) || pages is 0 or > 64
            || !TryReadRaw(record + 0x1C + pages * 4, &size, 4)
            || (size = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(size)) is 0 or > 0x4000) return null;
        var text = new byte[size];
        nint textAt = record + 0x20 + pages * 4;
        fixed (byte* p = text)
            if (!TryReadRaw(textAt, p, (int)size)) return null;
        var missing = SceneCueMissing();
        var palaceShort = PalaceCueShort();
        // THE PAGE ON SCREEN by its own voice token (MessageVoice.PageVoice; Mishima's Shadow, 2026-11-15): the page whose start (its
        // self-relative offset at record + 0x1C + page * 4, as IsFirstPage reads it) is the text the SetText hook was given - not the
        // context's live page index, which a fast press moves on before this thread reads it (the review, 2026-11-15) - to the next
        // page's start or the text's end
        var offs = new uint[pages];
        fixed (uint* o = offs)
            if (pageAt != 0 && TryReadRaw(record + 0x1C, o, pages * 4))
                for (int page = 0; page < pages; page++)
                {
                    nint slot = record + 0x1C + page * 4;
                    if (slot + (nint)offs[page] != pageAt) continue;
                    long start = (long)pageAt - textAt;
                    long end = page + 1 < pages ? (long)(slot + 4) + offs[page + 1] - textAt : size;
                    if (start >= 0 && start < end && end <= size
                        && MessageVoice.PageVoice(text.AsSpan((int)start, (int)(end - start)), missing, palaceShort) is bool byPage)
                        return byPage;
                    break;
                }
        return MessageVoice.HasVoice(text, missing, palaceShort);
    }

    private static Dictionary<int, HashSet<int>>? _palaceUnvoiced;

    /// <summary>For the Palace field Joker is in, the bank-1 cues that do not voice their line (palace_unvoiced.txt, voice_cues.py's
    /// palace_lines: Madarame's painting monologues over a second of his boss barks). Null outside those fields.</summary>
    private static Func<int, bool>? PalaceCueShort()
    {
        _palaceUnvoiced ??= LoadPalaceUnvoiced();
        if (_palaceUnvoiced.Count == 0 || !Native.Field.TryGetCurrent(out int major, out _, out _)
            || !_palaceUnvoiced.TryGetValue(major, out var cues)) return null;
        return cues.Contains;
    }

    private static Dictionary<int, HashSet<int>> LoadPalaceUnvoiced()
    {
        try
        {
            string path = DataPath("palace_unvoiced.txt", "gamedata");
            if (File.Exists(path)) return MessageVoice.ParsePalaceUnvoiced(File.ReadAllText(path));
            LogError("[Dialogue] palace_unvoiced.txt not found: every Palace line with a cue counts as voiced");
        }
        catch (Exception ex) { LogError($"[Dialogue] palace_unvoiced.txt: {ex.Message}"); }
        return new();
    }

    private static Dictionary<(int Major, int Minor), HashSet<int>?>? _unvoiced;

    /// <summary>For the scene playing now, the cues its voice bank lacks (event_unvoiced.txt, database\tools\voice_cues.py):
    /// the game plays nothing for them. Null when no scene plays or the scene's every cue is there.</summary>
    private static Func<int, bool>? SceneCueMissing()
    {
        _unvoiced ??= LoadUnvoiced();
        if (_unvoiced.Count == 0 || CutsceneDescriptions.EventNow() is not { } ev || !_unvoiced.TryGetValue(ev, out var cues))
            return null;
        return cue => cues == null || cues.Contains(cue);
    }

    private static Dictionary<(int Major, int Minor), HashSet<int>?> LoadUnvoiced()
    {
        try
        {
            string path = DataPath("event_unvoiced.txt", "gamedata");
            if (File.Exists(path)) return MessageVoice.ParseUnvoiced(File.ReadAllText(path));
            LogError("[Dialogue] event_unvoiced.txt not found: every scene's cued line counts as voiced");
        }
        catch (Exception ex) { LogError($"[Dialogue] event_unvoiced.txt: {ex.Message}"); }
        return new();
    }

    private static int _logged;

    /// <summary>The last story / system line spoken (text only, no speaker) and when — read by the Palace door states
    /// (Navigation\DoorStates): "This door's locked from the other side" marks the door Joker stands at.</summary>
    internal static volatile string LastLine = "";
    internal static long LastLineAt;


    // Speaker resolution runs OFF the game thread: it copies the whole message file out of
    // the process and parses it in managed memory, which is far too much work for a hook.
    private readonly System.Collections.Concurrent.BlockingCollection<(nint bmd, nint context, int mode, string fallback, string? inline, bool firstPage, nint textAt, Describe.Portrait? portrait)> _resolve = new();
    private Thread? _resolver;

    // Speaker-continuation state. Only ever touched on the resolver thread, which speaks
    // strictly in order, so no locking is needed.
    private string? _lastSpeaker;
    private nint _lastBmd;
    private nint _lastContextSeen;
    private (int Category, int Entry) _lastTutorial = (-1, -1);   // the tutorial whose title was said
    private (nint Context, nint Record, string? Name) _inline;
    private (nint Context, nint Record) _message;                  // the message the resolver's line came from (its portrait's)     // the speaker a page named itself, for the record's later pages
    private static long _serial;

    /// <summary>A line of dialogue as the window shows it: who speaks (null: nobody named) and the text — spoken or, in voice
    /// mode, kept silent. Serial counts the lines (a line said twice is a new one).</summary>
    internal sealed record Line(string? Speaker, string Text, long Serial);

    /// <summary>The last line the window showed (null after a tutorial page) — the dialogue's I / K rows (DialoguePanel).</summary>
    internal static volatile Line? Current;


    private void StartResolver()
    {
        _resolver = new Thread(() =>
        {
            foreach (var item in _resolve.GetConsumingEnumerable())
            {
                string line = item.fallback;
                try
                {
                    // The tutorial / synopsis viewer: its message file keeps the entry TITLE in
                    // the speaker slot, cut to 24 letters. Say the full title once per entry
                    // and the page after each page instead of a "speaker".
                    if (TutorialText.TryCurrent(out var tut, out string? title, out int page, out int pages))
                    {
                        // our own pages in the controller's words while the game shows a pad
                        if (ModTutorial.PadPage(tut.Category, tut.Entry, page) is { } padText) line = padText;
                        // ... and in the keys the player's keyboard prints, where they are not a US keyboard's
                        else if (ModTutorial.KeyboardPage(tut.Category, tut.Entry, page) is { } keyText) line = keyText;
                        bool opening = tut != _lastTutorial;
                        if (opening && title != null)
                            line = title[^1] is '.' or '?' or '!' ? $"{title} {line}" : $"{title}. {line}";
                        if (pages > 1) line += ModWords.Fill("dlg.page", " Page {s1}.", ("s1", ModWords.Of(page, pages)));
                        _lastTutorial = tut;
                        Current = null;                         // a tutorial page is not a line of dialogue: no rows
                        Describe.SpeakerDescriptions.NoPortrait();
                        _lastSpeaker = null;
                        _lastBmd = item.bmd;
                        _lastContextSeen = item.context;
                        // the MOD's own tutorial opens itself as Joker is first free: its first page QUEUES behind what
                        // the mod says at that moment ("Main Floor. Room, 6 by 4 meters ...") instead of cutting it (Haru,
                        // 2026-10-19: "the tutorial won't cut the first line"); the pages after it are pressed for
                        try { if (opening && ModTutorial.IsOurs(tut.Category, tut.Entry)) Speech.SayEventAsync(line); else Speech.Say(line); } catch { }
                        continue;
                    }
                    _lastTutorial = (-1, -1);

                    // AMBIENT CHATTER — the lines passers-by say as Joker walks near (records
                    // MSG_GRT_…, played by the game's NPC greeting system, never by a script). The
                    // game draws them with no name, and their files stamp one default speaker on
                    // hundreds of unrelated lines: the Underground Mall's says "Shiho" for 512 of
                    // them (Haru heard "Shiho: Politicians are useless…"). So: no name, and — being
                    // caused by walking — they queue behind other speech instead of cutting in.
                    if (IsAmbient(item.context))
                    {
                        Current = new(null, item.fallback, ++_serial);
                        Describe.SpeakerDescriptions.NoPortrait();   // a passer-by's line shows no portrait
                        _lastSpeaker = null;
                        _lastBmd = item.bmd;
                        _lastContextSeen = item.context;
                        try { SayOrRecord(line, interrupt: false, item.context, item.textAt); } catch { }
                        continue;
                    }

                    // a page naming its own speaker (F1 25: ReadPage) — and the record's pages after it, until the next one
                    // names someone (E698_003's MSG_014: "Nah, it couldn't be…" then "Man, it's been nothing but bad news… I'm
                    // worried about the future" are both the Worried Volleyball Player's; the file names the Anxious one again)
                    // — never across a run: the record shown again from its first page (the same talk once more) starts with
                    // the file's speaker, and nothing is kept without a context (review, 2026-10-28)
                    nint record = 0;
                    if (item.context != 0) TryReadRaw(item.context + 0x30, &record, 8);
                    if (item.firstPage || item.context == 0)
                    {
                        if (_inline.Name != null) LogDebug($"[Dialogue] own speaker '{_inline.Name}' dropped: {(item.firstPage ? "a first page" : "no context")}");
                        _inline = default;
                    }
                    if (item.inline != null && item.context != 0) _inline = (item.context, record, item.inline);
                    else if (_inline.Name != null && (_inline.Context != item.context || _inline.Record != record)) _inline = default;
                    string? speaker = _inline.Name ?? ResolveSpeaker(item.bmd, item.context);

                    // Continuation rule (as P4G does it): while the SAME speaker keeps
                    // talking, announce the name once and then read only the text — they
                    // are plainly still speaking. The name comes back as soon as anything
                    // interrupts: a different speaker, a line with no speaker at all, a
                    // choice prompt, or a new message file (scene change).
                    // A run of continued speech is bounded by an EVENT, not a stopwatch: the
                    // same speaker, still inside the same message context. Re-triggering an
                    // interaction opens a new context, so the name comes back on its own —
                    // no timer needed.
                    bool sameSpeaker = speaker != null && speaker == _lastSpeaker
                                       && item.context == _lastContextSeen
                                       && item.bmd == _lastBmd && item.mode == 1;

                    if (speaker != null && !sameSpeaker) line = speaker + ": " + item.fallback;
                    Current = new(speaker, item.fallback, ++_serial);

                    // Anything that is not a continuing line of dialogue clears the run, so
                    // the next line re-announces who is talking.
                    _lastSpeaker = item.mode == 1 ? speaker : null;
                    _lastBmd = item.bmd;
                    _lastContextSeen = item.context;
                    _message = (item.context, record);
                }
                catch (Exception ex) { LogError($"[Dialogue] resolve failed: {ex.GetType().Name}: {ex.Message}"); }
                // In a BATTLE the teammates' barks queue: they cut the mod's own lines off otherwise (Haru,
                // 2026-09-27: "the dialog in battle is cutting the NVDA from the text, make it wait").
                // a scene's line-bound descriptions: the last line's "@" and this line's "^" go ahead of it (SceneCues)
                List<string>? ahead = null;
                // a FIELD script's moment (the Velvet Room's bunk) starts on its own line, then runs through SceneCues like a scene's
                // the line's message name and page: the cues match it in every language (SceneKeys; all the game's languages, 2026-12-10)
                string? messageKey = null;
                try { messageKey = MessageKey(item.context, item.textAt); } catch { }
                try { Describe.FieldMoments.BeforeLine(item.fallback, messageKey); } catch (Exception ex) { LogError($"[FieldMoment] {ex.GetType().Name}: {ex.Message}"); }
                try { ahead = SceneCues.OnLine(item.fallback, messageKey); } catch { }
                // the first time a portrait LOOK appears it is described ahead of the line, after the scene's own (the place before
                // the people: the audio description rules' order) - the "Character descriptions" setting
                try
                {
                    // a scene line that names this speaker, said ahead of the same line, covers the portrait's look: the look is marked
                    // heard (OnLine took it) and not said - one description, not two together (Haru, 2026-12-02)
                    if (Describe.SpeakerDescriptions.OnLine(item.portrait, Current?.Speaker, _message, item.firstPage) is { } look)
                    {
                        if (ahead is { Count: > 0 } && Describe.SpeakerLookRules.CoveredByScene(Current?.Speaker, ahead))
                            Log($"[SpeakerLooks] {Current?.Speaker}: covered by the scene's own description");
                        else (ahead ??= new()).Add(look);
                    }
                }
                catch (Exception ex) { LogError($"[SpeakerLooks] {ex.GetType().Name}: {ex.Message}"); }
                try { SayOrRecord(line, interrupt: !Native.BattleState.InBattle, item.context, item.textAt, ahead); } catch { }
                LastLine = item.fallback;
                Volatile.Write(ref LastLineAt, Environment.TickCount64);
            }
        })
        { IsBackground = true, Name = "P5RAccess.DialogueResolve" };
        _resolver.Start();
    }

    /// <summary>True when the context shows an ambient-chatter record (name starts MSG_GRT_).</summary>
    private static bool IsAmbient(nint context)
    {
        nint record = 0;
        if (context == 0 || !TryReadRaw(context + 0x30, &record, 8) || record < 0x10000) return false;
        byte* n = stackalloc byte[8];
        return TryReadRaw(record, n, 8) && n[0] == 'M' && n[1] == 'S' && n[2] == 'G' && n[3] == '_'
               && n[4] == 'G' && n[5] == 'R' && n[6] == 'T' && n[7] == '_';
    }

    /// <summary>
    /// Work out who is speaking a line, using ONLY the message file's own data.
    ///
    /// Every BMD carries a speaker-name table of its own, at qword index
    /// <c>dialogCount + 4</c> — immediately after the dialog header array (which occupies
    /// indices 4 .. count+3). ⚠ An earlier pass probed index <c>count + 5</c>, found 0, and
    /// wrongly concluded P5R stores no speaker names; that cost the whole "speaker is a dead
    /// end" detour. Verified on real files: DATCOOPERATE lists Protagonist, Ryuji, Morgana,
    /// Ann, Yusuke, Makoto, Haru, Futaba — and the per-line <c>speakerId</c> indexes it
    /// exactly (characoop_Reiji_00 → 1 → 'Ryuji').
    ///
    /// This is the P4G rule satisfied: the name comes from the game's own loaded data for
    /// the scene being played, so it can never invent a name or leak one from elsewhere.
    /// </summary>
    internal static string? ResolveSpeaker(nint bmd, nint context)
    {
        // The record comes straight from the context the game is drawing — no searching.
        // Searching for a record whose page matched the text pointer is what produced the
        // wrong speakers; it also used SELECTION-path offsets, which do not apply here.
        if (bmd == 0 || context == 0) return null;

        // A name the SCRIPT gave this window overrides the file's table: context + 0x2A set = the plate draws the string
        // at 0x142952D00 (FUN_141673050; the plate FUN_1416656F0). The negotiation sets it for every line —
        // AI_SET_TALK_SPEAKER = the Shadow ("Succubus"), BTL_TALK_ALLY_SPEAKER = the teammate — while its message files
        // carry junk speaker ids (Royal's added lines all say "Ann"; Haru heard "Ann:" on a Succubus line, 2026-09-27).
        byte scripted = 0;
        if (TryReadRaw(context + 0x2A, &scripted, 1) && scripted != 0)
        {
            var buf = new byte[0x81];                                // [0] stays 0: ReadNameAt wants an offset > 0
            fixed (byte* p = buf)
                if (!TryReadRaw(ScriptedName, p + 1, 0x80)) return null;
            return ReadNameAt(buf, 1) is { Length: >= 2 } name ? name : null;
        }

        nint record = 0;
        if (!TryReadRaw(context + 0x30, &record, 8)) return null;
        return SpeakerOf(bmd, record);
    }

    private static readonly nint ScriptedName = unchecked((nint)0x142952D00L);

    /// <summary>The speaker of a message RECORD of a loaded message file — the same table rule,
    /// for a record that is not on a context right now (the phone's chat history).</summary>
    internal static string? SpeakerOf(nint bmd, nint record)
    {
        if (bmd == 0 || record <= bmd) return null;

        ushort speakerId = 0;
        if (!TryReadRaw(record + 0x1a, &speakerId, 2)) return null;

        uint size = 0;
        if (!TryReadRaw(bmd + 0x04, &size, 4)) return null;
        if (size < 0x40 || size > 0x200000) return null;

        // Only the words the name needs (the file was copied WHOLE, up to 2 MB, for every spoken line and every text-log
        // step: full review, 2026-10-26) — the same offsets, read where they lie.
        uint count = 0, tblOff = 0, tblCount = 0;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || count == 0 || count > 5000) return null;

        long recordOff = record - bmd;
        if (recordOff < 0 || recordOff >= size) return null;

        int tableEntry = ((int)count + 4) * 8;
        if (tableEntry + 8 > size) return null;
        if (!TryReadRaw(bmd + tableEntry, &tblOff, 4) || !TryReadRaw(bmd + tableEntry + 4, &tblCount, 4)) return null;
        if (tblOff == 0 || tblCount == 0 || speakerId >= tblCount) return null;

        // The loader RELOCATES offsets, so disk arithmetic does not carry over (the same
        // trap as the dialog records and page offsets). Both single guesses came back
        // empty, so instead of guessing a third time, try every plausible base/target
        // combination and accept the first that yields a clean ASCII name — then log which
        // one won, so the winning formula can be hardcoded afterwards.
        // ONE formula, not a search. The multi-candidate probe answered the layout question:
        // the name-slot array is self-relative to the table entry, and each slot is
        // self-relative to itself — the same "everything is self-relative in memory" rule
        // the page offsets follow. Letting it fall back to other formulas per line is what
        // produced inconsistent (and therefore wrong) names, so the fallbacks are gone.
        long nameSlot = tableEntry + (long)tblOff + speakerId * 4L;
        uint rel = 0;
        if (nameSlot < 0 || nameSlot + 4 > size || !TryReadRaw(bmd + (nint)nameSlot, &rel, 4)) return null;
        if (rel == 0) return null;

        string? name = ReadNameAt(bmd, nameSlot + rel, size);
        if (name == null || name.Length < 2) return null;

        if (_logged < 300)
        {
            _logged++;
            Log($"[Dialogue] speaker id={speakerId}/{tblCount} name='{name}' " +
                $"(record '{ReadNameAt(bmd, recordOff, size)}')");
        }
        return name;
    }

    /// <summary>A speaker name in a buffer already read: text up to the NUL, in the game's encoding (a 2-byte glyph is an
    /// accented letter). Null if it doesn't look like one — silence beats a wrong name.</summary>
    private static string? ReadNameAt(byte[] buf, int off)
    {
        if (off <= 0 || off >= buf.Length) return null;
        var sb = new System.Text.StringBuilder(NameMax);
        for (int i = off; i < buf.Length && i < off + NameMax; i++)
        {
            byte b = buf[i];
            if (b == 0) break;
            if (b >= 0x80 && b < 0xF0 && i + 1 < buf.Length) { sb.Append(Native.GameText.Glyph(b, buf[++i])); continue; }
            if (b < 0x20 || b >= 0x7F) return null;   // not a clean name
            sb.Append((char)b);
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }

    /// <summary>A name's bytes read at most: the file's names end at a NUL — 24 cut "Assertive Volleyball Player" to "…Pla" (Haru's
    /// play, 2026-10-27).</summary>
    private const int NameMax = 64;

    /// <summary>The same, at <paramref name="off"/> in a message file in memory (only those bytes read).</summary>
    private static string? ReadNameAt(nint bmd, long off, uint size)
    {
        if (off <= 0 || off >= size) return null;
        int n = (int)Math.Min(NameMax, size - off);
        byte* buf = stackalloc byte[NameMax];
        if (!TryReadRaw(bmd + (nint)off, buf, n)) return null;
        var sb = new System.Text.StringBuilder(NameMax);
        for (int i = 0; i < n; i++)
        {
            byte b = buf[i];
            if (b == 0) break;
            if (b >= 0x80 && b < 0xF0 && i + 1 < n) { sb.Append(Native.GameText.Glyph(b, buf[++i])); continue; }
            if (b < 0x20 || b >= 0x7F) return null;   // not a clean name
            sb.Append((char)b);
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }

    internal DialogueReader(IReloadedHooks hooks)
    {
        // Shift + / anywhere: in the field, in a battle, with the map cursor open
        foreach (bool battle in new[] { false, true })
            Input.Hotkeys.Register("dialogue reader", Input.Hotkeys.VkSlash, ToggleReader, shift: true, battle: battle,
                                   mode: Input.Hotkeys.KeyMode.Both);

        _detour = Detour;
        nint target = BaseAddress + ShowMessageOffset;
        _hook = hooks.CreateHook(_detour, target);   // set before it goes live (full review)
        _hook.Activate();

        _emitDetour = EmitDetour;
        nint emitTarget = BaseAddress + EmitPagesOffset;
        _emitHook = hooks.CreateHook(_emitDetour, emitTarget);   // set before it goes live (full review)
        _emitHook.Activate();

        _setTextDetour = SetTextDetour;
        nint setTextTarget = BaseAddress + SetTextOffset;
        _setTextHook = hooks.CreateHook(_setTextDetour, setTextTarget);   // set before it goes live (full review)
        _setTextHook.Activate();

        _chatDetour = ChatDetour;
        nint chatTarget = BaseAddress + ChatUpdateOffset;
        _chatHook = hooks.CreateHook(_chatDetour, chatTarget);   // set before it goes live (full review)
        _chatHook.Activate();

        StartResolver();

        Log($"[Dialogue] Hooks installed: ShowMessage @ 0x{target:X}, EmitPages @ 0x{emitTarget:X}, " +
            $"SetText @ 0x{setTextTarget:X}.");
    }

    /// <summary>
    /// Publishes the message context around the dialogue draw, so the SetText call it makes
    /// can attribute the line to the right speaker without guessing.
    /// </summary>
    /// <summary>When the dialogue window last updated (ChatUpdate runs every frame one is up).</summary>
    private static long _lastChatTick;

    /// <summary>A DIALOGUE window is on screen now — the where / room / date keys answer then too (Haru, 2026-10-19: "keep the
    /// day reader and place reader even if there is dialog since the player can see"), but not in menus or the title.</summary>
    internal static bool DialogueOnScreen => Environment.TickCount64 - Volatile.Read(ref _lastChatTick) < 500;

    /// <summary>When a dialogue window last OPENED: its first draw after frames with none (<see cref="WindowWatch"/>; a message's pages
    /// draw it every frame). A field moment's held "@" goes ahead of a line whose window opened after it was kept: the window closed between
    /// (the Velvet Room bed: dark, then the voice's window in under half a second - SceneCues, 2026-11-28).</summary>
    internal static long WindowOpenedAt => Volatile.Read(ref _windowOpenedAt);
    private static long _windowOpenedAt;
    private static WindowWatch _windowWatch;   // frames with no window decide, not time alone: a stutter between two pages was "a new window" (the end review, 2026-11-29)

    /// <summary>A dialogue window that is NOT the crowd's chatter (MSG_GRT_, <see cref="IsAmbient"/>) is on screen now: a talk or a scene — the walk
    /// ends at once there, while the rain's umbrella is waited out (StickWalkerRules.HoldEnds; the second review, 2026-11-15).</summary>
    internal static bool TalkOnScreen => Environment.TickCount64 - Volatile.Read(ref _lastTalkTick) < 500;
    private static long _lastTalkTick;
    private static nint _talkRecord;          // the record last drawn, and whether it is chatter: read again only when it changes (the game's thread)
    private static bool _talkRecordAmbient;

    private unsafe void ChatDetour(nint context)
    {
        // the update runs every frame even with no window (at the title too): a window = a message record being drawn
        nint record = 0;
        if (context != 0 && TryReadRaw(context + 0x30, &record, 8) && record >= 0x10000)   // a pointer, as IsAmbient tests it
        {
            long tick = Environment.TickCount64;
            if (_windowWatch.Drawn(tick)) Volatile.Write(ref _windowOpenedAt, tick);   // drawn again after frames with none: a window opened
            Volatile.Write(ref _lastChatTick, tick);
            if (record != _talkRecord) (_talkRecord, _talkRecordAmbient) = (record, IsAmbient(context));
            if (!_talkRecordAmbient) Volatile.Write(ref _lastTalkTick, tick);
        }
        else _windowWatch.NotDrawn();
        nint previous = _activeContext;
        _activeContext = context;
        try { _chatHook!.OriginalFunction(context); }
        finally { _activeContext = previous; }
    }

    /// <summary>
    /// The shared text leaf — this is what speaks. Keep the work here small: it sits on a
    /// text-layout path the game calls often, and P4G's hard rule is that per-call hook work
    /// must stay cheap (no VirtualQuery, no allocation storms).
    /// </summary>
    private void SetTextDetour(nint target, nint textPtr, int mode, nint param4)
    {
        _setTextHook!.OriginalFunction(target, textPtr, mode, param4);
        try
        {
            if (textPtr != 0)
            {
                string text = ReadPage(textPtr, _activeContext, out string? inline, out Describe.Portrait? portrait);
                if (text.Length > 0)
                {
                    if (_logged < 300)
                    {
                        _logged++;
                        Log($"[Dialogue] text mode={mode} '{text}'{(inline != null ? $" (its own speaker '{inline}')" : "")}");
                    }

                    // Modes, established from a live session:
                    //   1 = a line of dialogue / a text bubble          → speak
                    //   3 = one option being laid out (fires per option) → SILENT, otherwise
                    //       every choice is read at once instead of like the real game
                    //   4 = fires when a choice is CONFIRMED (not while moving) → SILENT,
                    //       because SelectionCursor already read that option when the
                    //       cursor landed on it; speaking here just repeats it.
                    bool speakable = mode == 1;
                    if (mode == 4)
                    {
                        SelectionCursor.ConfirmedText = text;   // before the time: a reader that sees the new time reads these words
                        Volatile.Write(ref SelectionCursor.ConfirmedAt, Environment.TickCount64);   // the phone chat's reply
                    }


                    // No duplicate filter. If the game displays a line, it gets read — a
                    // repeated line means the player triggered it again and wants to hear
                    // it. (An earlier "don't repeat the same text" guard silently swallowed
                    // exactly that case, and a timed version of it was just complexity with
                    // no observed problem to solve.)
                    if (Enabled && speakable)
                    {
                        // Resolve the speaker from the ACTIVE CONTEXT (published by
                        // ChatDetour), not by searching the file. Work happens on the
                        // resolver thread so the game thread stays free.
                        _resolve.Add((target, _activeContext, mode, text, inline, IsFirstPage(_activeContext, textPtr), textPtr, portrait));
                    }
                }
            }
        }
        catch (Exception ex) { LogError($"[Dialogue] settext failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    /// <summary>
    /// Selection layout. Publishes the prompt's RAW option list for the cursor watcher —
    /// that is this hook's only job.
    /// </summary>
    private void EmitDetour(nint bmd, nint pages, uint pageCount)
    {
        _emitHook!.OriginalFunction(bmd, pages, pageCount);
        try { ReadPages(pages, pageCount); }
        catch (Exception ex) { LogError($"[Dialogue] emit read failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    private void ReadPages(nint pages, uint pageCount)
    {
        if (pages == 0 || pageCount == 0 || pageCount > 64) return;

        var options = new List<SelectionCursor.Choice>((int)pageCount);
        for (uint i = 0; i < pageCount; i++)
        {
            nint slot = pages + (nint)i * 4;
            uint rel = 0;
            if (!TryReadRaw(slot, &rel, 4) || rel == 0) continue;
            // kept when empty too: the mask indexes the raw pages, and a page that is only a message variable reads empty until
            // SelectionCursor decodes it with its context (review, 2026-10-28)
            options.Add(new(ReadText(slot + (nint)rel), slot + (nint)rel));
        }

        // The RAW list is what the cursor mask indexes — publish it unfiltered.
        // SelectionCursor drops the masked entries; filtering here would double-filter.
        if (options.Count > 0) SelectionCursor.Options = options.ToArray();
    }

    /// <summary>
    /// Fires only for selections, so this IS the prompt about to be navigated: hand its
    /// context to the cursor watcher. That is the whole reason this hook exists.
    /// </summary>
    private nint Detour(uint slot, uint dialogIndex)
    {
        nint result = _hook!.OriginalFunction(slot, dialogIndex);
        try
        {
            if (slot < 0x40)
            {
                nint ctx = 0;
                if (TryReadRaw(BaseAddress + ContextRegistryOffset + (nint)slot * 0x40, &ctx, 8) && ctx != 0)
                    SelectionCursor.ActiveContext = ctx;
            }
        }
        catch (Exception ex) { LogError($"[Dialogue] read failed: {ex.GetType().Name}: {ex.Message}"); }
        return result;
    }

    /// <summary>
    /// Decode one page of message text.
    ///
    /// Encoding, confirmed byte-for-byte against DATCOOPERATE.BMD, whose decompiled tokens
    /// are known (<c>func_0_5(65278), func_2_1(), "I got this, man!", newline, func_1_1()</c>):
    ///
    ///   <c>F2 05 FF FF | F1 41 | "I got this, man!" | 0A | F1 21 | 00</c>
    ///
    /// So a byte >= 0xF0 opens a control token whose TOTAL length is <c>2 * (b &amp; 0x0F)</c>
    /// bytes (F1 → 2, F2 → 4, …). That is where the stray 'A' in the first build came from:
    /// it is the second byte of <c>F1 41</c>, not text. 0x0A is a line break, 0x00 ends the
    /// page, and 0x80+ starts a two-byte extended glyph (accented letters).
    /// </summary>
    // internal: MessagePanel decodes system-dialog pages with the same rules.
    /// <param name="lineBreaksEndSentences">A line break ends a sentence ("Time: Afternoon. Wage: …") — for a box of
    /// fields, one per line (the job listings' description); dialogue keeps a plain space.</param>
    /// <param name="variables">Without a context: the text of message variable n, as the caller's screen fills it (the Den's
    /// award conditions, "…to Level 99.": the target).</param>
    internal static string ReadText(nint addr, nint context = 0, bool lineBreaksEndSentences = false, Func<int, string?>? variables = null)
        => Decode(addr, context, lineBreaksEndSentences, variables, takeSpeaker: false, out _, out _);

    /// <summary>A dialogue page, with the speaker it names itself (null: none) — F1 25 + the name + a line break: an event's
    /// message hands a page to another speaker mid-record (E698_003's morning chatter: "Worried Volleyball Player Nah, it
    /// couldn't be…" was the name read as text; Haru's play, 2026-10-27). Every F1 25 in the EN event messages is followed by
    /// a name and 0x0A (39 in 10 files). <see cref="ReadText"/> keeps it in the text as "Name: ".</summary>
    private static string ReadPage(nint addr, nint context, out string? speaker, out Describe.Portrait? portrait)
        => Decode(addr, context, false, null, takeSpeaker: true, out speaker, out portrait);

    /// <summary>The text is its record's FIRST page: the record (context + 0x30) keeps page 0's offset at + 0x1C, relative to
    /// that slot (PhoneChat reads a chat's pages the same way).</summary>
    private static bool IsFirstPage(nint context, nint text)
    {
        nint record = 0;
        uint rel = 0;
        return context != 0 && TryReadRaw(context + 0x30, &record, 8) && record >= 0x10000
               && TryReadRaw(record + 0x1C, &rel, 4) && rel != 0 && rel < 0x400000 && record + 0x1C + (nint)rel == text;
    }

    private static string Decode(nint addr, nint context, bool lineBreaksEndSentences, Func<int, string?>? variables,
                                 bool takeSpeaker, out string? speaker, out Describe.Portrait? portrait)
    {
        speaker = null;
        portrait = null;
        // Up to 2 KB, as much as READS: an all-or-nothing 512 bytes left a page within 512 bytes of the end of its memory silent
        // and cut a longer one (full review, 2026-10-26). One read normally; page by page only when that fails.
        const int Max = 2048;
        byte* buf = stackalloc byte[Max];
        int size = ReadPrefix(addr, buf, Max);
        if (size == 0) return "";
        // a dialogue page's portrait (func_4_6) for the describe keys (Components\Describe; plan 2026-11-27-describe-keys.md)
        if (takeSpeaker) portrait = Describe.Portrait.Find(new ReadOnlySpan<byte>(buf, size));

        var sb = new System.Text.StringBuilder(512);
        int nameAt = -1;                                        // where an F1 25 speaker name began in sb
        int i = 0;
        while (i < size)
        {
            byte b = buf[i];
            if (b == 0) break;                                  // end of page

            if (b >= 0xF0)                                      // control token
            {
                // F1 21 (func_1_1) ends a PAGE. The game calls SetText with a pointer that
                // walks forward through the buffer, so reading to the NUL swallowed every
                // page that had not been shown yet — Haru saw three of Sojiro's lines read
                // at once. Stop at the page break and each call yields exactly its own page.
                if (b == 0xF1 && i + 1 < size && buf[i + 1] == 0x21) break;

                // F1 25: this page's own speaker, its name up to the line break (Decode's summary at ReadPage)
                if (b == 0xF1 && i + 1 < size && buf[i + 1] == 0x25) nameAt = sb.Length;

                // [f 4 1] / [f 4 2] / [f 4 3]: the protagonist's family / given / full name,
                // which the game splices in at draw time (Native\PlayerName.cs).
                if (b == 0xF1 && i + 1 < size)
                {
                    string? name = buf[i + 1] switch
                    {
                        0x81 => Native.PlayerName.Family,
                        0x82 => Native.PlayerName.Given,
                        0x83 => Native.PlayerName.Full,
                        0x9C => Native.PlayerName.Team,     // [f 4 28]: the group's name ("The Phantoms. Let's go with this name.")
                        _ => null,
                    };
                    if (name != null) sb.Append(name);
                }

                // F2 44 lo hi (func_2_4): print the message VARIABLE (lo-1)|(hi-1)<<8 — a string the
                // script stored with SET_MSG_VAR at context + 0x1D8 + n*8 (setter FUN_1416731D0,
                // RE_FINDINGS §47d): Confidant names in "I dreamed that … and I", the books of the
                // library list, a stat in "has increased my …". Only when the caller knows the context.
                if (b == 0xF2 && (context != 0 || variables != null) && i + 3 < size && buf[i + 1] == 0x44)
                {
                    int n = (buf[i + 2] - 1) | ((buf[i + 3] - 1) << 8);
                    // the context's copy, else what the game DRAWS: a chat bubble's context (the chat draw's copy of the file) holds no
                    // variables — the chat script set them on its own copy — and the game's handler prints the global array
                    // (Becky's "The request fee is 5000 yen" said "is  yen"; Haru, 2026-11-09)
                    string? v = context != 0 ? MessageVariable(context, n) : variables!(n);
                    if (string.IsNullOrEmpty(v)) v = DrawnVariable(n);
                    if (v is { Length: > 0 }) sb.Append(v);
                }

                // F4 45 3 9999 n (func_2_5): an ITEM (icon + yellow name) whose ID the script stored in
                // variable n with SET_MSG_VAR(n, itemId, 1) — the variable holds the raw u16, e.g. 2C 30 =
                // 0x302C Stun Gun in "So, you want to make 2 of the [Stun Gun]?" (toolWin.bf). Always
                // (3, 9999, n), n 0..10, in every EN script (1,459 uses in event messages alone).
                if (b == 0xF4 && context != 0 && i + 7 < size && buf[i + 1] == 0x45)
                {
                    int n = (buf[i + 6] - 1) | ((buf[i + 7] - 1) << 8);
                    if (MessageVariableItem(context, n) is { Length: > 0 } item) sb.Append(item);
                }

                // F2 8C n (func_4_12): a SOCIAL STAT's name, drawn in yellow after its icon F2 8B n
                // ("…improving my [icon] Knowledge…", "has increased my Guts"). n = the stat in the
                // game's order, the one Native\SocialStats uses (0 Knowledge, 1 Charm, 2 Proficiency,
                // 3 Guts, 4 Kindness) — matched on MND_ParamInfo_Atama / _Kiyou / _Dokyou, §48a.
                if (b == 0xF2 && i + 3 < size && buf[i + 1] == 0x8C)
                {
                    int n = (buf[i + 2] - 1) | ((buf[i + 3] - 1) << 8);
                    if (Native.SocialStats.Name(n) is { Length: > 0 } stat) sb.Append(stat);
                }

                // F3 8D a0 a1 (func_4_13): a social stat a0's RANK a1 TITLE (FUN_141635F30, msgfunc_4_13.out: cmmPC_PARAM_Help + a0 × 100 +
                // (a1 − 1) × 0x14, a high byte 0xFF read as 0): "My [Guts] needs to be at least [Bold] to say that..." — the choice said
                // "at least  to say that" (Haru, 2026-11-04; E283_001: F3 8D 04 01 03 01 = Guts, rank 2).
                if (b == 0xF3 && i + 5 < size && buf[i + 1] == 0x8D)
                {
                    int stat = (buf[i + 2] - 1) | ((buf[i + 3] == 0xFF ? 0 : buf[i + 3] - 1) << 8);
                    int rank = (buf[i + 4] - 1) | ((buf[i + 5] == 0xFF ? 0 : buf[i + 5] - 1) << 8);
                    if (Native.SocialStats.Title(stat, rank) is { Length: > 0 } title) sb.Append(title);
                }

                // F3 9F a0 a1 (func_4_31): character a0's NAME, kind a1 (FUN_141634200, msgfunc_4_31.out): 0 NAME.TBL section 15 (given), 1
                // section 17 (given, again), 2 section 16 (family) — FUN_140D6E720 / 6E680 / 6E600; character 10 is entry 32 ("Sumire")
                // once flag 0x849 is set, else entry 10 ("Kasumi"). "I spent time studying with [Kasumi]." said "studying with ." (the
                // text audit, 2026-11-04: its only character in the EN text is 10). The protagonist (1) reads other buffers: left silent.
                if (b == 0xF3 && i + 5 < size && buf[i + 1] == 0x9F)
                {
                    int who = (buf[i + 2] - 1) | ((buf[i + 3] == 0xFF ? 0 : buf[i + 3] - 1) << 8);
                    int kind = (buf[i + 4] - 1) | ((buf[i + 5] == 0xFF ? 0 : buf[i + 5] - 1) << 8);
                    int section = kind switch { 0 => 15, 1 => 17, 2 => 16, _ => -1 };
                    int entry = who == 10 && Native.GameFlags.IsSet(0x849) == true ? 32 : who;
                    if (section >= 0 && who is > 1 and < 0x100 && Native.ItemText.Name(section, entry) is { Length: > 0 } person) sb.Append(person);
                }

                // F5 9E a0 a1 a2 a3 (func_4_30): a social stat a2 with its icon, in colour a1 — a0 = 0 its NAME (as F2 8C),
                // else its rank a3's TITLE (cmmPC_PARAM_Help): FUN_141634300, msgfunc_4_30.out. Its one EN use: Morgana's "You
                // should work on your [Kindness]." (scriptChat_126; Haru, 2026-10-28: "the kindness didn't read").
                if (b == 0xF5 && i + 9 < size && buf[i + 1] == 0x9E)
                {
                    int a0 = (buf[i + 2] - 1) | ((buf[i + 3] - 1) << 8), a2 = (buf[i + 6] - 1) | ((buf[i + 7] - 1) << 8);
                    int a3 = (buf[i + 8] - 1) | ((buf[i + 9] - 1) << 8);
                    if ((a0 == 0 ? Native.SocialStats.Name(a2) : Native.SocialStats.Title(a2, a3)) is { Length: > 0 } stat) sb.Append(stat);
                }

                // F2 2A n (func_1_10): a BUTTON GLYPH — the key the game draws for an action ("…by pressing [G]." in the
                // rail map's tutorial): n - 1 → the action (ButtonGlyphs, the game's own switch), said as the player's keys.
                if (b == 0xF2 && i + 3 < size && buf[i + 1] == 0x2A)
                {
                    int n = (buf[i + 2] - 1) | ((buf[i + 3] - 1) << 8);
                    if (Native.ButtonGlyphs.ActionOf(n) is >= 0 and var action && Native.KeyBindings.GlyphKeys(action) is { Length: > 0 } keys)
                        sb.Append(keys);
                }

                int len = 2 * (b & 0x0F);
                i += len < 2 ? 2 : len;
            }
            else if (b == 0x0A && nameAt >= 0)                  // the end of an F1 25 speaker name
            {
                string name = sb.ToString(nameAt, sb.Length - nameAt).Trim();
                sb.Length = nameAt;
                if (name.Length > 0)
                {
                    if (takeSpeaker) speaker = name;
                    else sb.Append(name).Append(": ");
                }
                nameAt = -1;
                i++;
            }
            else if (b == 0x0A)                                 // line break reads as a pause
            {
                if (lineBreaksEndSentences && sb.Length > 0 && sb.ToString().TrimEnd() is { Length: > 0 } before
                    && !".!?:".Contains(before[^1]))
                { sb.Length = before.Length; sb.Append('.'); }
                if (sb.Length > 0 && sb[^1] != ' ' && Native.GameText.SpaceAtLineBreak(sb[^1], Native.GameLanguage.Code)) sb.Append(' ');
                i++;
            }
            else if (b >= 0x20 && b < 0x7F)
            {
                sb.Append((char)b);
                i++;
            }
            else if (b >= 0x80)                                 // 2-byte extended glyph
            {
                // The game's font table (Native\GameText.cs): accented letters, full-width
                // digits, symbols. These were skipped until 2026-09-19 ("Caf Leblanc").
                if (i + 1 < size) sb.Append(Native.GameText.Glyph(b, buf[i + 1]));
                i += 2;
            }
            else
            {
                i++;
            }
        }
        return sb.ToString().Trim();
    }

    /// <summary>How many bytes from <paramref name="addr"/> read, up to <paramref name="max"/>: all of them in one read, else
    /// page by page up to the first page that does not (the read stops at a NUL page break anyway).</summary>
    private static int ReadPrefix(nint addr, byte* buf, int max)
    {
        if (addr < 0x10000) return 0;
        if (TryReadRaw(addr, buf, max)) return max;
        int got = 0;
        while (got < max)
        {
            int chunk = Math.Min(max - got, 0x1000 - (int)((ulong)(addr + got) & 0xFFF));
            if (!TryReadRaw(addr + got, buf + got, chunk)) break;
            got += chunk;
        }
        return got;
    }

    /// <summary>Where a message context keeps its variables: 32 pointers at context + 0x1D8 (SET_MSG_VAR, RE_FINDINGS §47d). A copy of
    /// that block kept elsewhere reads through a context-shaped view: <c>copy - MessageVarOffset</c> (the text log's entries, §104).
    /// Only the variable codes use the context in <see cref="ReadText"/>.</summary>
    internal const int MessageVarOffset = 0x1D8;

    /// <summary>The item named by variable <paramref name="n"/> when it holds a raw item ID (SET_MSG_VAR type 1).</summary>
    internal static string? MessageVariableItem(nint context, int n)
    {
        if (context < 0x10000 || (uint)n >= 32) return null;
        nint p = 0;
        ushort id = 0;
        if (!TryReadRaw(context + 0x1D8 + (nint)n * 8, &p, 8) || p < 0x10000 || !TryReadRaw(p, &id, 2)) return null;
        return Native.ItemText.ItemName(id);
    }

    /// <summary>
    /// Variable <paramref name="n"/> as the game's own draw prints it: the text code's handler FUN_1416376E0 (func_2_4,
    /// `C:\p5r_re\scripts\msg_func_2_4.out`) takes the string pointer at 0x142952BF0 + n × 8 while the int 0x142952528 is 0 or 5
    /// (otherwise it prints nothing). Read live with Becky's chat open: [1] = "5000", the chat script's SET_MSG_VAR(1, 5000, 0).
    /// </summary>
    internal static string? DrawnVariable(int n)
    {
        if ((uint)n >= 32) return null;
        int mode = -1;
        nint p = 0;
        if (!TryReadRaw(unchecked((nint)0x142952528L), &mode, 4) || mode is not (0 or 5)) return null;
        if (!TryReadRaw(unchecked((nint)0x142952BF0L) + (nint)n * 8, &p, 8) || p < 0x10000) return null;
        return Native.ItemText.Decode(p, 0x80);
    }

    /// <summary>Message variable <paramref name="n"/> of a message context (see <see cref="ReadText"/>).</summary>
    internal static string? MessageVariable(nint context, int n)
    {
        if (context < 0x10000 || (uint)n >= 32) return null;
        nint p = 0;
        if (!TryReadRaw(context + 0x1D8 + (nint)n * 8, &p, 8) || p < 0x10000) return null;
        return Native.ItemText.Decode(p, 0x80);
    }
}
