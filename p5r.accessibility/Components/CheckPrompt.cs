using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE CHECK PROMPT — the little panel that appears when Joker stands at something he can use
/// ("Coffee Siphon", an NPC's name, a door's destination, "Climb"). Spoken when it appears, like
/// P4G's "Check", but with what KIND of prompt it is.
///
/// Found by code, not by diffing (RE_FINDINGS.md §38): the loaded FLDCHECKNAME table hangs off
/// static 0x142900950; its one reader, FUN_141206780, is the prompt's name resolver, and its
/// argument is the work struct of the task the developers named **"check draw"**:
///   +0x0C  kind  (0 = no prompt)          +0x10  name id          +0x210  field work
/// The resolver picks a loaded name table by kind (FUN_1412068b0), exactly mirrored in
/// <see cref="TableFor"/>; the text is read from the GAME'S OWN loaded table, so it is the
/// string the game draws, in the game's language. Verified live in Leblanc: Coffee Siphon (11),
/// Booth Seat (13), Pay Phone (12), all kind 1, appearing and clearing with the panel.
///
/// Registry pattern, read-only poll; the task is looked up fresh every poll (CLAUDE.md).
/// ⚠ The VERB words are authored (the panel draws an icon, not text): kinds 1, 5 and 6 have been
/// seen live so far. Unknown kinds speak the name alone and are logged with their number.
/// </summary>
internal unsafe class CheckPrompt
{
    private const string TaskName = "check draw";
    private const int OffKind = 0x0C, OffNameId = 0x10;
    internal const int TalkKind = 5;

    // Loaded name tables (image-relative statics), from FUN_141206780.
    // ⚠ Which static is which was settled LIVE, not by guessing: kind 5 read 'Sojiro', 'Old Man' and
    // 'Healthy-Looking Man' through 0x142900948, kind 6 read 'Café Leblanc' through 0x1429008D0. The
    // first build had the two LABELS swapped — names were right, but NPCs said "Go to" and doors "Talk".
    private const int CheckNames = 0x2900950, DungeonCheckNames = 0x2900A08, PlaceNames = 0x29008D0,
                      NpcNames = 0x2900948, ActionNames = 0x2900938, Kind8Names = 0x29009F0;

    private const int AmbushKind = 12, AttackKind = 10;
    /// <summary>The AMBUSH prompt's chime (Haru, 2026-10-25: "when the ambush promt apear on shadows it doesn't make sound, we
    /// want to make a sound for it"): P4G's "swing now" double chime (ambush_strike.wav, its AmbushCue's gain 0.5).</summary>
    internal static readonly Audio.OneShot? AmbushSound = Audio.OneShot.Load("ambushPrompt.wav", 0.5f, ModSound.AmbushPrompt);

    /// <summary>What is on the panel right now ("" = no prompt). Read by the auto-walker.</summary>
    internal static string CurrentName { get; private set; } = "";

    /// <summary>The panel's kind and name id right now ((0, 0) = no prompt): which prompt it is, whatever the language
    /// (SayuriPaintings waits for kind 1 id 56, the "Sayuri" painting's own).</summary>
    internal static (int Kind, int Id) Current
    {
        get { long v = Volatile.Read(ref _current); return ((int)(v >> 32), (int)v); }
    }
    private static long _current;

    private readonly Thread _thread;
    private (int kind, int id) _last;

    internal CheckPrompt()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CheckPrompt" };
        _thread.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                if (!GameHasFocus() || BattleState.InBattle) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                int kind = 0, id = 0;
                if (work == 0 || !TryReadRaw(work + OffKind, &kind, 4) || !TryReadRaw(work + OffNameId, &id, 4)) { kind = id = 0; }
                if ((kind, id) == _last) continue;
                _last = (kind, id);
                Volatile.Write(ref _current, (long)kind << 32 | (uint)id);

                if (kind == 0) { CurrentName = ""; continue; }
                // Some prompts carry NO name: "Listen" (kind 7, eavesdrop on a crowd conversation)
                // is the verb alone. Seen live 2026-09-22 in Yongen-Jaya: kind 7, id 0, four times.
                string name = id > 0 ? NameOf(kind, id) : "";
                CurrentName = name;
                string verb = VerbFor(kind);
                // A nameless prompt of a kind not met yet still gets P4G's plain "Check" — never
                // silence (Haru: there is more than one nameless prompt). The log names the kind.
                if (name == "" && verb == "") { LogDebug($"[Check] kind {kind} id {id}: nameless, kind not seen before"); verb = ModWords.Get("check.check", "Check"); }
                bool coded = kind is (>= 1 and <= 7) or 9 or 0xA or 0xB or 0xC or 0xD or 0xE;   // kinds VerbFor has a rule for
                if (kind == AmbushKind) AmbushSound?.Play();
                LogDebug($"[Check] kind {kind} id {id} = '{name}'{(coded ? "" : " (kind not seen before: no verb)")}");
                string line = name == "" ? verb : verb == "" ? name : $"{verb}, {name}";
                // the thing's look after its words, in the same line (it stays with its own prompt): the first time, by the "Object
                // descriptions" setting (Haru, 2026-12-01)
                // a look that fails to load never costs the prompt its own words (the night's review, minor 6)
                try { if (id > 0 && Describe.ObjectDescriptions.AtPrompt(kind, id) is { } look) line = $"{line}. {look}"; }
                catch (Exception lookEx) { LogError($"[Check] object look: {lookEx.GetType().Name}: {lookEx.Message}"); }
                Speech.SayEventAsync(line);
            }
            catch (Exception ex) { LogError($"[Check] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    /// <summary>The game's own kind -> table choice (FUN_1412068b0 then FUN_141206780).</summary>
    private static int TableFor(int kind)
    {
        if (kind == 8) return Kind8Names;
        return kind switch
        {
            2 or 3 or 4 => ActionNames,
            5 or 0xD or 7 or 0xE => NpcNames,
            6 => PlaceNames,
            _ => Field.TryGetCurrent(out int major, out _, out _) && Field.IsMetaverse(major) ? DungeonCheckNames : CheckNames,
        };
    }

    /// <summary>AUTHORED — the panel shows an icon. Extend as each kind is seen and confirmed.</summary>
    private static string VerbFor(int kind) => kind switch
    {
        1 => ModWords.Get("check.examine", "Examine"),           // seen live: Coffee Siphon, Books, Booth Seat, Pay Phone
        5 => ModWords.Get("check.talk", "Talk"),              // seen live: Sojiro, Old Man, Healthy-Looking Man
        6 => ModWords.Get("check.go_to", "Go to"),             // seen live: Café Leblanc (the door in Yongen-Jaya)
        7 => ModWords.Get("check.listen", "Listen"),            // seen live: eavesdrop on a crowd conversation, no name (id 0)
        0xB => ModWords.Get("check.enter", "Enter"),           // seen live: Supermarket (a shop prompt)
        0xD or 0xE => ModWords.Get("check.talk", "Talk"),     // same name table as kind 5; not seen yet
        // The ACTION kinds: the name already IS the verb — "Hide", "Open Door", "Pull Lever", "Go to Bed" (kind 4 seen
        // live 71 + 17 + 14 times). The first build said "Action, Hide"; the name alone is what the panel means.
        2 or 3 or 4 => "",
        // Kind 12, no name: the AMBUSH prompt on a Shadow. In Haru's Palace logs (2026-09-27), once the battle-start line
        // existed, 11 of its 15 appearances were followed 1–12 s later by "Ambush!" (2 by "Danger!" — the Shadow turned
        // first — and 2 by nothing: walked away). It used to be spoken as a bare "Check".
        AmbushKind => ModWords.Get("check.ambush", "Ambush"),
        // Kind 10, no name: jumping on a Shadow from the FRONT, no ambush (Haru, 2026-10-25: "when you can jump to a shadow but
        // with no ambush so from infrunt and not only with reaper"); Haru's Palace log of 10-17 had it come and go every few seconds
        // beside a vase while a Shadow patrolled past; seen at the Reaper too. It was said as the fallback "Check".
        AttackKind => ModWords.Get("check.attack", "Attack"),
        // Kind 9: a Palace LOOT spot — the panel draws "STEAL!" over the name (screenshot, West Building 1F, 2026-09-28:
        // "Wooden Box", name id 43). Its name comes from the Metaverse check table like kind 1.
        9 => ModWords.Get("check.steal", "Steal"),
        _ => "",
    };

    /// <summary>The name the game's own table gives (kind, id) — "" when there is none. Also asked by the scanner for a person it
    /// lists by the id their prompt carries (Jose: kind 5, id 291).</summary>
    internal static string NameOf(int kind, int id)
    {
        nint table = 0;
        if (!TryReadRaw(BaseAddress + TableFor(kind), &table, 8) || table == 0) return "";
        uint offset = 0;
        if (!TryReadRaw(table + 0x10 + (id & 0xFFFF) * 4, &offset, 4) || offset == 0 || offset > 0x100000) return "";
        byte* text = stackalloc byte[64];
        if (!TryReadRaw(table + (nint)offset + 4, text, 64)) return "";
        return GameText.Decode(new ReadOnlySpan<byte>(text, 64)).Trim();
    }
}
