using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The THIEVES DEN's AWARDS — "Check Awards" in the Den (START_AWARD_VIEWER2(category)) and the award pop-ups (RE_FINDINGS §100),
/// measured live on 2026-10-22:
///
///   task <c>myp_award_viewer</c> (update FUN_14148ED40): u32 work + 0x00 STEP (7 the four categories, 10 a category's list),
///   u32 + 0x0C the CATEGORY (0 School Life, 1 Confidants, 2 Battle, 3 Phantom: art, as are their lines "Scholastic feats" …);
///   a category's block at + 0x70 + category * 0x3C: int the row in view, int the first row drawn; its LIST: int count at + 0x140
///   + category * 0x10, the entries' pointer at + 0x148 + category * 0x10, 0x10 each, u32 the award id first (the game's order:
///   Battle has "Senpai in Life", id 52, after "The True Reaper")
///   the award table T = *(0x142902D00), its row at T + *(u32)(T + 0x10) + 0x10 + id * 0xC: byte category, byte the count's kind,
///   int the REWARD in P Medals at + 4, u32 the TARGET at + 8 (AWARD_REQUEST FUN_14148DBA0 adds to the count and pays the reward)
///   the PC-wide state by award id: u32 PROGRESS at 0x1428DCB54 + id * 4, EARNED bit 0x1428DF0D4, NEW bit 0x1428DF0EC (the viewer
///   clears it once seen)
///   the CONDITION = message id of mypAwardMsg.bmd (task myp_award_viewer_res_proc, work + 0x60): its number is message variable 1,
///   which the game fills with the target ("Raised one of the protagonist's Personas to Level 99.")
///   NAMES: MYPTABLE's mypAwardNameTable (the pop-up's own source, *0x142902D30)
/// ⚠ The game binds I J K L to rotating the plaque here: no I J K L panel, the line carries it all (Haru, 2026-10-22: "that order
/// is good" — name, n of m, earned or not; the condition; the progress; the reward).
/// The pop-ups: <c>myp_award_get</c> (FUN_14148C070, its draw FUN_14148C560) "Obtained Award" and the award's name — u16 count at
/// work + 0x10, the one showing at + 0x12, the ids from + 0x14; <c>myp_award_announce</c> (FUN_141489ED0, draw FUN_14148A310)
/// "Thieves Den Updated" on entering the Den.
/// </summary>
internal sealed unsafe class DenAwards
{
    private const string TaskName = "myp_award_viewer", ResTaskName = "myp_award_viewer_res_proc";
    private const string GetTask = "myp_award_get", AnnounceTask = "myp_award_announce";
    private const int StepCategories = 7, StepList = 10;
    private const int OffStep = 0x00, OffCategory = 0x0C, OffBlocks = 0x70, BlockStride = 0x3C, OffLists = 0x140, ListStride = 0x10;
    private const int AwardTable = 0x2902D00, Progress = 0x28DCB54, Earned = 0x28DF0D4, NewBits = 0x28DF0EC;
    private const int ResOffMessages = 0x60, AwardCount = 53, Unused = 0xFF;

    private static readonly (string Name, string Line)[] Categories =
    {
        ("School Life", "Scholastic feats."), ("Confidants", "Confidant feats."), ("Battle", "Combat feats."),
        ("Phantom", "Phantom thievery feats."),
    };
    /// <summary>A category as drawn (AWARD\MENU.SPD 78 - 81, the lines 8 9 7 6; RE §153).</summary>
    private static string CategoryName(int category) => ScreenWords.Get($"award.cat.{category}", Categories[category].Name);

    private const string Look =
        "After a moment of black, AWARD in huge red and black letters takes the top left; the four categories stand in " +
        "ransom-note letters on a red card, a big black star shows the completion, and black-and-white award plaques hang " +
        "along a red ribbon zigzagging over the curved wall.";

    internal DenAwards()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DenAwards" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0, getWork = 0, announceWork = 0, noticeWork = 0;
        int lastStep = -1, spokenCategory = -1, spokenRow = -1, listCategory = -1, spokenGet = -1, noticeState = -1;
        bool intro = false;
        int* head = stackalloc int[4];

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                PollPopups(ref getWork, ref spokenGet, ref announceWork);
                PollNotice(ref noticeWork, ref noticeState);

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, head, 16))
                {
                    openWork = 0;
                    lastStep = spokenCategory = spokenRow = listCategory = -1;
                    continue;
                }
                if (work != openWork)
                {
                    openWork = work;
                    lastStep = spokenCategory = spokenRow = listCategory = -1;
                    intro = true;
                }

                int step = head[OffStep / 4], category = head[OffCategory / 4];
                if (step != lastStep)
                {
                    lastStep = step;
                    if (step == StepCategories) spokenCategory = listCategory = -1;
                    if (step == StepList) spokenRow = -1;
                }
                if ((uint)category >= (uint)Categories.Length) continue;

                if (step == StepCategories)
                {
                    if (category == spokenCategory) continue;
                    spokenCategory = category;
                    string line = $"{CategoryName(category)}, {ModWords.Of(category + 1, Categories.Length)}. {ScreenWords.Get($"award.line.{category}", Categories[category].Line)}";
                    if (intro) { intro = false; line = KeyHelp.WithKeys(Looks.After(OpenLine() + " " + line, "den.award", Look), "den"); }
                    Speech.SayAsync(line);
                }
                else if (step == StepList)
                {
                    int inView = 0, top = 0, count = 0;
                    nint block = work + OffBlocks + category * BlockStride;
                    if (!TryReadRaw(block, &inView, 4) || !TryReadRaw(block + 4, &top, 4)) continue;
                    if (!TryReadRaw(work + OffLists + category * ListStride, &count, 4) || count is <= 0 or > AwardCount) continue;
                    int row = inView + top;
                    if ((uint)row >= (uint)count) continue;
                    int key = category * 1000 + row;
                    if (key == spokenRow) continue;
                    spokenRow = key;
                    if (AwardAt(work, category, row) is not int award) continue;
                    string line = AwardLine(award, row, count);
                    if (category != listCategory) line = $"{CategoryName(category)}. {line}";
                    listCategory = category;
                    Speech.SayAsync(line);
                }
            }
            catch (Exception ex)
            {
                LogError($"[DenAwards] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    // The Den's ENTRY NOTICES (the night of 2026-11-28, RE_FINDINGS §100): task my_palace_enter (FUN_14135FDE0) loads
    // field/my_palace/info/myp_enter_info.bmd into its work + 0x28 and opens a my_palace_enter_msw (FUN_141360E60) for each notice -
    // work + 0x00 its state (3 = waiting for the confirm press), + 0x0C its kind: 1 a new Transformation Tile (system flag 0x200),
    // 0 a new award (0x80). The common window (MYP_CMN_MSG_WIDOW_PROC, FUN_14149E0F0) draws message <kind> of that file under "INFO",
    // with an OK. Kind 2, the P Medal gift of a first visit, opens the window with no message: not read here (unchecked).
    private const string EnterTask = "my_palace_enter", NoticeTask = "my_palace_enter_msw";
    private const int EnterOffMessages = 0x28, NoticeOffKind = 0x0C, NoticeWaiting = 3;

    /// <summary>"Info: A new type of Transformation Tile was added." as the notice waits for its OK.</summary>
    private static void PollNotice(ref nint noticeWork, ref int noticeState)
    {
        nint notice = TaskRegistry.WorkOf(TaskRegistry.FindNode(NoticeTask));
        if (notice == 0) { noticeWork = 0; noticeState = -1; return; }
        if (notice != noticeWork) { noticeWork = notice; noticeState = -1; }
        int state = -1, kind = -1;
        if (!TryReadRaw(notice, &state, 4) || !TryReadRaw(notice + NoticeOffKind, &kind, 4)) return;
        // a new notice can land at the freed address: its state leaves 3 first (the window's opening runs over several frames)
        if (state == NoticeWaiting && noticeState != NoticeWaiting && kind is 0 or 1)
        {
            if (DenShared.Message(EnterTask, EnterOffMessages, kind) is not { } text) return;   // not readable yet: the next poll
            Speech.SayAsync(ModWords.Fill("den.info", "Info: {s1}", ("s1", text)));
        }
        noticeState = state;
    }

    /// <summary>"Obtained Award: Mission Complete. 70 P Medals." for each award the pop-up shows; "Thieves Den Updated." once
    /// when the Den's own announcement opens.</summary>
    private static void PollPopups(ref nint getWork, ref int spokenGet, ref nint announceWork)
    {
        nint get = TaskRegistry.WorkOf(TaskRegistry.FindNode(GetTask));
        if (get == 0) { getWork = 0; spokenGet = -1; }
        else
        {
            if (get != getWork) { getWork = get; spokenGet = -1; }
            ushort count = 0, showing = 0, award = 0;
            if (TryReadRaw(get + 0x10, &count, 2) && TryReadRaw(get + 0x12, &showing, 2) && showing < count && count <= 64
                && showing != spokenGet && TryReadRaw(get + 0x14 + showing * 2, &award, 2) && award < AwardCount)
            {
                spokenGet = showing;
                string line = ModWords.Fill("den.obtained_award", "Obtained Award: {s1}.", ("s1", Name(award) ?? ModWords.Get("den.an_award", "an award")));
                if (Row(award) is { } r && r.Reward > 0) line += ModWords.Fill("den.p_medals", " {s1} P Medals.", ("s1", r.Reward));
                Speech.SayAsync(line);
            }
        }

        nint announce = TaskRegistry.WorkOf(TaskRegistry.FindNode(AnnounceTask));
        if (announce == 0) announceWork = 0;
        else if (announce != announceWork)
        {
            announceWork = announce;
            Speech.SayAsync(ModWords.Get("den.thieves_den_updated", "Thieves Den Updated."));
        }
    }

    private static string OpenLine()
    {
        string line = ModWords.Get("den.award", "Award.");
        line += ModWords.Get("den.check_conditions", " Check conditions.");
        // the star's completion is the whole collection's, the same on every category: said once (2026-10-22)
        if (Completion() is int percent) line += ModWords.Fill("den.completion", " Completion {s1}%.", ("s1", percent));
        if (DenShared.MedalsLine() is { Length: > 0 } medals) line += " " + medals;
        return line;
    }

    private static int? AwardAt(nint work, int category, int row)
    {
        nint list = 0;
        uint id = 0;
        return TryReadRaw(work + OffLists + category * ListStride + 8, &list, 8) && list >= 0x10000
               && TryReadRaw(list + row * 0x10, &id, 4) && id < AwardCount ? (int)id : null;
    }

    private readonly record struct AwardRow(int Category, int Reward, uint Target);

    private static AwardRow? Row(int award)
    {
        nint table = 0;
        uint header = 0;
        byte category = 0;
        int reward = 0;
        uint target = 0;
        if (!TryReadRaw(BaseAddress + AwardTable, &table, 8) || table < 0x10000 || !TryReadRaw(table + 0x10, &header, 4) || header > 0x1000)
            return null;
        nint row = table + (nint)header + 0x10 + award * 0xC;
        if (!TryReadRaw(row, &category, 1) || !TryReadRaw(row + 4, &reward, 4) || !TryReadRaw(row + 8, &target, 4)) return null;
        return new AwardRow(category, reward, target);
    }

    private static uint? ProgressOf(int award)
    {
        uint value = 0;
        return TryReadRaw(BaseAddress + Progress + award * 4, &value, 4) ? value : null;
    }

    /// <summary>The share of the awards earned, as the star draws it (1 of 52 = 1%; the one unused row left out).</summary>
    private static int? Completion()
    {
        int earned = 0, total = 0;
        for (int award = 0; award < AwardCount; award++)
        {
            if (Row(award) is not { } r) return null;
            if (r.Category == Unused) continue;
            total++;
            if (DenShared.Bit(Earned, award)) earned++;
        }
        return total > 0 ? earned * 100 / total : null;
    }

    private static string? Name(int award)
    {
        var names = MypTables.Names("mypAwardNameTable.mtd");
        return award < names.Length && names[award].Length > 0 ? names[award] : null;
    }

    /// <summary>"Phantom Thief Grand Union, 1 of 12, not earned. Reached maximum rank with all Confidants. 0 of 23. Reward 50 P
    /// Medals." — the progress only while there is more than one to reach and the award is not earned (the game draws
    /// "Incomplete" for a single one).</summary>
    private static string AwardLine(int award, int row, int count)
    {
        bool earned = DenShared.Bit(Earned, award);
        var head = new List<string> { Name(award) ?? "???", $"{ModWords.Of(row + 1, count)}", earned ? ModWords.Get("den.award.earned", "earned") : ModWords.Get("den.award.not_earned", "not earned") };
        if (DenShared.Bit(NewBits, award)) head.Add(ModWords.Get("camp.eq.new", "new"));
        string line = string.Join(", ", head) + ".";
        var r = Row(award);
        string target = r is { } found ? ModWords.Number(found.Target) : "";
        if (DenShared.Message(ResTaskName, ResOffMessages, award, _ => target) is { } condition)
            line += " " + (condition.EndsWith('.') ? condition : condition + ".");
        if (!earned && r is { Target: > 1 } && ProgressOf(award) is uint done)
            line += $" {ModWords.Of(Math.Min(done, r.Value.Target), r.Value.Target)}.";
        if (r is { Reward: > 0 }) line += ModWords.Fill("den.reward_p_medals", " Reward {s1} P Medals.", ("s1", r.Value.Reward));
        return line;
    }
}
