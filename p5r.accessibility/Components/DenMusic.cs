using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The THIEVES DEN's MUSIC PLAYER — "Start Music Player" in the Den (START_SOUND_VIEWER): task <c>MYP_SOUND_VIEWER_PROC</c>
/// (update FUN_1414F7330; the track list's input FUN_1414F9340, its refresh FUN_1414FA660; C:\p5r_re\scripts\den_sound*.out),
/// measured live on 2026-10-22 from the title's Thieves Den (RE_FINDINGS §100):
///
///   work + 0x02  u16  STEP      8 the four categories · 0x0B the track list · 0x0D "Purchase this track?" · 0x0F "Change BGM?"
///                               · 0x10 back to the default BGM
///   work + 0x08  s16  the CATEGORY (0 Story, 1 Daily, 2 Battle, 3 Dungeon: artwork, copied off the screen)
///   work + 0x0A  s16  the row in view · + 0x0C s16 the first row drawn → row = both
///   work + 0x0E  s16  a question's answer, 0 YES / 1 NO (the step sets it to 0 on entry; Up / Down measured)
///   work + 0x188 + row * 0xC: u16 flags, u16 TRACK id · work + 0x638 s16 the row count
///   work + 0x640 → the track table, 0x10 per track: u16 BGM cue, …, u16 PRICE in P Medals at + 6
///   the PC-wide bits by track id: 0x1428DC7D0 OWNED, 0x1428DC7E4 UNLOCKED, 0x1428DC820 SEEN (the game sets it as the cursor
///   LEAVES a row: NEW = unlocked and not seen) · 0x142868DE8 the Den's BGM = a track's cue (0 = the default)
///   the details box = message 2 + track id of mypSoundMsg.bmd (task MYP_SOUND_VIEWER_RES_PROC, work + 0x48); messages 0 / 1
///   are the two questions. The track NAMES are sprites (music_title_001.spd, sprite = track id): den_music_titles.txt.
/// A locked track draws "???" with no price, as the mod says it. Moving onto a track plays its preview (the game's).
/// </summary>
internal sealed unsafe class DenMusic
{
    private const string TaskName = "MYP_SOUND_VIEWER_PROC", ResTaskName = "MYP_SOUND_VIEWER_RES_PROC";
    private const int StepCategories = 8, StepList = 0x0B, StepBuy = 0x0D, StepBgm = 0x0F, StepDefault = 0x10;
    private const int OffStep = 0x02, OffCategory = 0x08, OffRowInView = 0x0A, OffTop = 0x0C, OffAnswer = 0x0E;
    private const int OffRows = 0x188, RowStride = 0x0C, OffCount = 0x638, OffTable = 0x640, TrackStride = 0x10;
    private const int Owned = 0x28DC7D0, Unlocked = 0x28DC7E4, Seen = 0x28DC820, DenBgm = 0x2868DE8;
    private const int ResOffMessages = 0x48;
    private const int ChangeBgmAction = 3, DefaultBgmAction = 59;   // the help's N and H: pad masks 0x8000 and 8 (KeyBindings)

    private static readonly string[] Categories = { "Story", "Daily", "Battle", "Dungeon" };
    private const string Look =
        "After a moment of black, Joker stands at a glowing music terminal at the bottom left, an equalizer flickering green " +
        "and yellow at his feet; MUSIC in huge red letters tops a red ribbon down the middle, the four categories stacked on " +
        "it with NEW stickers on the new ones, and your P Medals at the top right.";

    private static Dictionary<int, string>? _names;

    internal DenMusic()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DenMusic" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0;
        int lastStep = -1, spokenCategory = -1, spokenRow = -1, listCategory = -1, spokenAnswer = -1, seenAnswer = -1;
        bool intro = false;
        short* head = stackalloc short[8];

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, head, 16))
                {
                    if (openWork != 0) MenuPanel.Clear(this);
                    openWork = 0; lastStep = spokenCategory = spokenRow = listCategory = spokenAnswer = seenAnswer = -1;
                    continue;
                }
                if (work != openWork)
                {
                    openWork = work;
                    lastStep = spokenCategory = spokenRow = listCategory = spokenAnswer = seenAnswer = -1;
                    intro = true;
                }

                int step = (ushort)head[OffStep / 2], category = head[OffCategory / 2];
                if (step != lastStep)
                {
                    bool fromList = lastStep == StepList;
                    lastStep = step;
                    spokenAnswer = seenAnswer = -1;
                    if (step == StepList && !fromList) spokenRow = -1;   // back from a question: the row again (now "owned")
                    if (step == StepCategories) { spokenRow = listCategory = spokenCategory = -1; MenuPanel.Clear(this); }
                    if (step == StepDefault) Speech.SayAsync(ModWords.Get("den.bgm_back_to_the", "BGM back to the default."));
                }

                if (step == StepCategories)
                {
                    if ((uint)category >= (uint)Categories.Length || category == spokenCategory) continue;
                    string line = $"{Category(category)}, {ModWords.Of(category + 1, Categories.Length)}.";
                    if (intro) { intro = false; line = KeyHelp.WithKeys(Looks.After(OpenLine() + " " + line, "den.music", Look), "den"); }
                    spokenCategory = category;
                    Speech.SayAsync(line);
                }
                else if (step == StepList)
                {
                    int row = head[OffRowInView / 2] + head[OffTop / 2];
                    short count = 0;
                    if (!TryReadRaw(work + OffCount, &count, 2) || count <= 0 || (uint)row >= (uint)count) continue;
                    int key = category * 1000 + row;
                    if (key == spokenRow) continue;
                    spokenRow = key;
                    if (!TryTrack(work, row, out int track)) continue;
                    string line = RowLine(work, track, row, count);
                    // the category's name when the list opens or Q / E switches it — not after a question
                    if (category != listCategory && (uint)category < (uint)Categories.Length) line = $"{Category(category)}. {line}";
                    listCategory = category;
                    Speech.SayAsync(line);
                    OfferPanel(track);
                }
                else if (step is StepBuy or StepBgm)
                {
                    short answer = 0;
                    if (!TryReadRaw(work + OffAnswer, &answer, 2)) continue;
                    if (DenShared.Answer(answer, ref seenAnswer, ref spokenAnswer, () => QuestionLine(work, step)) is { } line)
                        Speech.SayAsync(line);
                }
            }
            catch (Exception ex)
            {
                LogError($"[DenMusic] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>A category in the game's language, off its own art (MYPALACE\SOUND\MENU.SPD 8 5 6 7; ScreenWords, RE §153).</summary>
    private static string Category(int category) => ScreenWords.Get($"den.music.{category}", Categories[category]);

    /// <summary>"Music. (look) Buy, listen to music and change the BGM. 130 P Medals." — the screen's help line is artwork.</summary>
    private static string OpenLine()
    {
        string line = ModWords.Get("den.music", "Music.");
        line += " " + ScreenWords.Get("den.music.help", "Buy and listen to music, and change the BGM.");
        if (DenShared.MedalsLine() is { Length: > 0 } medals) line += " " + medals;
        return line;
    }

    private static bool TryTrack(nint work, int row, out int track)
    {
        ushort id = 0;
        track = -1;
        if (!TryReadRaw(work + OffRows + row * RowStride + 2, &id, 2) || id >= 256) return false;
        track = id;
        return true;
    }

    private static bool Bit(int array, int track) => DenShared.Bit(array, track);

    private static int? Price(nint work, int track)
    {
        nint table = 0;
        ushort price = 0;
        if (!TryReadRaw(work + OffTable, &table, 8) || table < 0x10000
            || !TryReadRaw(table + track * TrackStride + 6, &price, 2) || price > 9999) return null;
        return price;
    }

    private static ushort? Cue(nint work, int track)
    {
        nint table = 0;
        ushort cue = 0;
        return TryReadRaw(work + OffTable, &table, 8) && table >= 0x10000 && TryReadRaw(table + track * TrackStride, &cue, 2) ? cue : null;
    }

    /// <summary>"Regret, 12 of 41, 5 P Medals, new." · "…, owned, the Den's BGM." · a locked track: "???, 14 of 41."</summary>
    private static string RowLine(nint work, int track, int row, int count)
    {
        if (!Bit(Unlocked, track)) return $"???, {ModWords.Of(row + 1, count)}.";
        var parts = new List<string> { Name(track) ?? "???", $"{ModWords.Of(row + 1, count)}" };
        bool priced = false;
        if (Bit(Owned, track))
        {
            parts.Add(ModWords.Get("den.owned", "owned"));
            uint bgm = 0;
            if (TryReadRaw(BaseAddress + DenBgm, &bgm, 4) && bgm != 0 && Cue(work, track) == bgm) parts.Add("the Den's BGM");
        }
        else if (Price(work, track) is int price) { parts.Add(DenShared.MedalsWord(price)); priced = true; }
        if (!Bit(Seen, track)) parts.Add(ModWords.Get("camp.eq.new", "new"));
        // what there is to spend, after a row with a price (Haru, 2026-10-22: "like the velvet room compendium")
        return string.Join(", ", parts) + "." + (priced ? DenShared.YouHave() : "");
    }

    /// <summary>"Regret, 5 P Medals. Purchase this track?" / "Change BGM?" — the questions are the game's messages 0 and 1.</summary>
    private static string QuestionLine(nint work, int step)
    {
        int row = 0;
        short inView = 0, top = 0;
        TryReadRaw(work + OffRowInView, &inView, 2);
        TryReadRaw(work + OffTop, &top, 2);
        row = inView + top;
        string question = Message(step == StepBuy ? 0 : 1) ?? (step == StepBuy ? ModWords.Get("den.purchase_this_track", "Purchase this track?") : ModWords.Get("den.change_bgm", "Change BGM?"));
        if (step != StepBuy || !TryTrack(work, row, out int track)) return question;
        string name = Name(track) ?? "";
        return Price(work, track) is int price ? ModWords.Fill("den.buy_line", "{s1}, {s2} P Medals. {s3}", ("s1", name), ("s2", price), ("s3", question)) : $"{name}. {question}";
    }

    /// <summary>I J K L: the details box, the P Medals, the Den's BGM, the keys.</summary>
    private void OfferPanel(int track)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        string details = Bit(Unlocked, track) ? Message(2 + track) ?? "" : "";
        if (details.Length > 0) rows.Add(new(details, new[] { details }));
        if (DenShared.MedalsLine() is { Length: > 0 } medals) rows.Add(new(medals, new[] { medals }));
        string keys = ModWords.Fill("den.bgm_keys", "Change BGM: {s1}. Default BGM: {s2}.", ("s1", KeyBindings.Keys(ChangeBgmAction) ?? "N"), ("s2", KeyBindings.Keys(DefaultBgmAction) ?? "H"));
        rows.Add(new(keys, new[] { keys }));
        MenuPanel.Set(this, $"den.music.{track}", rows);
    }

    private static string? Message(int index) => DenShared.Message(ResTaskName, ResOffMessages, index);

    /// <summary>A track's name as the sprite draws it, its "-version-" read as ", version": "Alright, elp version".</summary>
    internal static string? Name(int track)
    {
        _names ??= Load();
        if (!_names.TryGetValue(track, out var name)) return null;
        int dash = name.IndexOf(" -", StringComparison.Ordinal);
        return dash > 0 && name.EndsWith('-') ? $"{name[..dash]}, {name[(dash + 2)..^1]}" : name;
    }

    private static Dictionary<int, string> Load()
    {
        // "id<TAB>title" is the English sprite's; "id<TAB>LANG<TAB>title" the title a language's own sprite draws where its words
        // differ (Haru's Japanese game drew 尋問室 where the mod said "Interrogation Room", 2026-12-14) - that row wins
        var names = new Dictionary<int, string>();
        var own = new Dictionary<int, string>();
        string lang = Native.GameLanguage.Code;
        string path = DataPath("den_music_titles.txt", "gamedata");
        try
        {
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    if (line.StartsWith('#')) continue;
                    string[] f = line.Split('\t');
                    if (!int.TryParse(f[0], out int id)) continue;
                    if (f.Length == 2) names[id] = f[1].Trim();
                    else if (f.Length >= 3 && f[1] == lang) own[id] = f[2].Trim();
                }
            else Log("[DenMusic] den_music_titles.txt missing — track names unknown");
        }
        catch (Exception ex) { LogError($"[DenMusic] titles: {ex.Message}"); }
        foreach (var (id, title) in own) names[id] = title;
        return names;
    }
}
