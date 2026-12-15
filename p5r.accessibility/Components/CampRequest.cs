using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → REQUEST (command 6; Haru, 2026-10-23: "please do the request menu now"): "Which request do you want to view?" —
/// tabs Recent / Progress / Difficulty (Q / E: actions 16 / 17), rows "DONE!  The Bark and Bite of a Bully  D", the Phan-Site
/// poll below Joker ("Do you believe in the Phantom Thieves? YES 06.3%"), and the INFO page (Confirm): the request again, its
/// TARGET and a line on how it stands; Up / Down there step to the next request. Handler FUN_140CA72E0 (command table
/// 0x142401CD0 + 6 * 0x30); its work = CAMP_MAIN work + 0x51748 (0xA2E9 * 8, 0x710 bytes; RE_FINDINGS §101f,
/// `C:\p5r_re\scripts\camp_quest6-10.out`). Camp state (work + 0x04): 4 = the list taking input, 6 = the Info page.
///
///   block + 0x24 / 0x26 / 0x28  short  the TAB, the first row drawn, the cursor among the drawn rows (row = 0x26 + 0x28;
///                                      on the Info page Down moved 0x26, measured)
///   block + 0x1A8 + tab * 0x10         { u16* rows (4 bytes a row: the request id), short count } — one sorted list a tab
///   block + 0x1D8               short  the current tab's row count
///
/// A request's state: 8 bytes at 0x142865578 + id * 8 — + 2 bit 0 = the NEW badge (FUN_140C8E8D0), + 3 = the status
/// (FUN_140D6EB90: 0 none, 1 "?", 2–4 "ID'd!", 5 "DONE!"; after flag 0x40000102 any other than 0 and 5 reads 6, "Unknown").
/// Their art names say what they mean (P5CAMP_00SPD.SPD: 調査 investigation, 特定 identified, 成功 success, 不明 unknown).
/// cmpQuestData.ctd (static 0x1428C4140, 0x24 a request, BY ID): + 0 flags (bit 1: "Gather information" while unknown),
/// + 2 the difficulty (sprites MISSION:lv1–lv5 = D C B A S; lv? = "?" while the status is 1), + 8 + status * 4 the Info
/// line = a message of the camp's message bank (*(0x142952E78 + bank * 0x40) + 8, bank = int 0x14240ECA4 = 10: quest*.bmd,
/// "quest_clear_02" = "It seems we successfully changed the target's heart."). Names: cmpQuestName.ctd (0x1428C4188) and
/// cmpQuestTargetName.ctd (0x1428C4190), 0x40 a row at the id − 1. The poll: task cldGoodGauge, int + 0x1A34 = YES in tenths
/// of a percent (63 = 6.3 %, as drawn), + 0x1A4C bit 0 = no figure. Its "Anon:" comments rotate by themselves: Shift + comma
/// reads the one on screen (<see cref="PhanSitePoll"/>).
/// The HIDEOUT's View Requests opens the same list as a task of its own, <c>" CMP_QUEST_DISP_LIST"</c> — its name starts with a
/// SPACE (the first build looked it up without one and stayed silent) — (FUN_140C99770): its work
/// IS the block (the same tabs, rows, lists and count — read live, requests 3 and 8), its step short + 6: 4 = the list taking
/// input, 7 = the Info page (Haru, 2026-10-25: "the requests menu from the hideout doesn't read").
/// </summary>
internal unsafe class CampRequest
{
    private const string TaskName = "CAMP_MAIN", GaugeTask = "cldGoodGauge";
    private const int StateCommand = 6, CommandRequest = 6, ListInput = 4, InfoInput = 6;
    private const string HideoutTask = " CMP_QUEST_DISP_LIST";   // ⚠ the game names it with a LEADING SPACE
    private const int HideoutList = 4, HideoutInfo = 7;
    private const int Block = 0x51748;
    private const int TabAt = 0x24, Lists = 0x1A8;
    private const uint LateFlag = 0x40000102;
    private const int Unidentified = 1, Done = 5, Unknown = 6;
    private static readonly nint Names = unchecked((nint)0x1428C4188L), Targets = unchecked((nint)0x1428C4190L),
                                 Data = unchecked((nint)0x1428C4140L), Records = unchecked((nint)0x142865578L),
                                 Banks = unchecked((nint)0x142952E78L), BankIndex = unchecked((nint)0x14240ECA4L);
    private static readonly string[] TabNames = { "Recent", "Progress", "Difficulty" };
    private const string Letters = "DCBAS";

    private const string HideoutLook = "The view drops to the floor at your feet and a tilted black card slides in on the right: three tabs over "
                                     + "a list of requests, each with its progress stamp, its title and a big difficulty letter.";
    private const string Look =
        "Joker's silhouette grins at his phone on the left under a sign reading Menu: Request, the Phan-Site poll and its " +
        "comments below him; on the right, three tabs over a list of requests, each with its progress stamp, its title and a " +
        "big difficulty letter.";

    private readonly Thread _thread;

    internal CampRequest()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampRequest" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        short* v = stackalloc short[3];   // once, outside the loop (a stackalloc per poll grows the stack until the game dies)
        string? seen = null, spoken = null;
        int lastState = 0, lastTab = -1;
        bool entering = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                if (Screen(w) is not (var block, var state))
                {
                    seen = spoken = null;
                    entering = true;
                    lastState = 0;
                    lastTab = -1;
                    continue;
                }
                if (state != ListInput && state != InfoInput) { seen = null; continue; }

                if (!TryReadRaw(block + TabAt, v, 6)) continue;
                int tab = v[0], row = v[1] + v[2];
                string? line = state == InfoInput ? InfoLine(block, tab, row) : RowLine(block, tab, row);
                if (line is null) continue;

                // the rows are re-sorted a moment after a tab change: speak only once two polls agree. The key holds the
                // page and the tab too: the Difficulty tab can open on the row just heard (it went silent, 2026-10-23)
                string key = $"{state} {tab} {line}";
                bool settled = key == seen;
                seen = key;
                if (!settled || key == spoken) continue;
                spoken = key;

                if (entering)
                {
                    entering = false;
                    // the poll in the game's language: its site, today's question (the day table's - see PhanQuestion), YES (RE §153)
                    string poll = PhanSite(out string? figure, out int question)
                        ? $" {ScreenWords.Get("phan.site", "Phan-Site")}:{(question > 0 ? " " + ScreenWords.Get($"phan.q.{question}", PhanQuestions[question - 1]) : "")} "
                          + $"{ScreenWords.Get("phan.yes", "Yes")}, {ScreenWords.Get("mod.percent", "{0} percent").Replace("{0}", figure)}."
                        : "";
                    // from the HIDEOUT the same list is drawn over the field, not the camp's art (the looks recheck, night 2026-12-06: burst `requests`)
                    bool camp = TaskRegistry.FindNode("CAMP_MAIN") != 0;
                    line = KeyHelp.WithKeys(Looks.After($"{ScreenWords.Get("camp.name.6", "Request")}. {ScreenWords.Get("camp.q.request", "Which request do you want to view?")} {TabName(tab)}. {line}{poll}", camp ? "camp.request" : "hideout.request", camp ? Look : HideoutLook), "camp.request");
                }
                else if (state == InfoInput && lastState != InfoInput) line = ModWords.Fill("camp.rq.info", "Info. {s1}", ("s1", line));
                else if (state == ListInput && tab != lastTab) line = $"{TabName(tab)}. {line}";
                lastState = state;
                lastTab = tab;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Request] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The list's block and its page (<see cref="ListInput"/>, <see cref="InfoInput"/> or another step), from the camp's
    /// Request command or the hideout's View Requests — or null when neither is up.</summary>
    private static (nint Block, int State)? Screen(byte* w)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
        if (work != 0 && TryReadRaw(work, w, 0x10) && *(int*)w == StateCommand && *(short*)(w + 0x0A) == CommandRequest)
            return (work + Block, *(int*)(w + 0x04));
        nint own = TaskRegistry.WorkOf(TaskRegistry.FindNode(HideoutTask));
        short step = 0;
        if (own == 0 || !TryReadRaw(own + 6, &step, 2)) return null;
        return (own, step switch { HideoutList => ListInput, HideoutInfo => InfoInput, _ => -1 });
    }

    private static string TabName(int tab) => tab is >= 0 and < 3 ? ScreenWords.Get($"request.tab.{tab}", TabNames[tab]) : "";

    /// <summary>The request on row <paramref name="row"/> of tab <paramref name="tab"/>'s list, and the list's length.</summary>
    private static int RequestAt(nint block, int tab, int row, out int count)
    {
        count = 0;
        if (tab is < 0 or > 2) return -1;
        nint list = 0;
        short n = 0;
        if (!TryReadRaw(block + Lists + tab * 0x10, &list, 8) || !TryReadRaw(block + Lists + tab * 0x10 + 8, &n, 2)) return -1;
        count = n;
        if (n <= 0 || n > 100 || row < 0 || row >= n || list < 0x10000) return -1;
        ushort id = 0;
        return TryReadRaw(list + row * 4, &id, 2) && id is > 0 and < 100 ? id : -1;
    }

    /// <summary>"New. Done, The Bark and Bite of a Bully, difficulty D, 1 of 2." — or "No requests."</summary>
    private static string? RowLine(nint block, int tab, int row)
    {
        int id = RequestAt(block, tab, row, out int count);
        if (count == 0) return ModWords.Get("camp.rq.none", "No requests.");
        if (id < 0) return null;
        return Request(id) is { } r ? $"{r}, {ModWords.Of(row + 1, count)}." : null;
    }

    /// <summary>"Done, Beware the Clingy Ex-boyfriend!, difficulty D. Target: Natsuhiko Nakanohara. It seems we successfully
    /// changed the target's heart. 2 of 2."</summary>
    private static string? InfoLine(nint block, int tab, int row)
    {
        int id = RequestAt(block, tab, row, out int count);
        if (id < 0 || Request(id) is not { } r) return null;
        nint data = FtdTable.EntryAddress(Data, (uint)id, 0x24);
        if (data == 0) return null;
        int raw = RawStatus(id), status = Status(raw);
        byte flags = 0;
        TryReadRaw(data, &flags, 1);
        // the game's rule (FUN_140C9FC70): the target's name once identified, or one of its two placeholders
        string target = !(Late() && raw != 0 && raw != Done) && raw < 2
            ? (flags & 2) != 0 ? ModWords.Get("camp.rq.gather", "Gather information") : ModWords.Get("camp.rq.who", "Who could it be...?")
            : FtdTable.Text(Targets, (uint)(id - 1), 0x40) ?? "";
        var sb = new System.Text.StringBuilder($"{r}.");
        if (target != "") sb.Append(ModWords.Fill("camp.rq.target", " Target: {s1}.", ("s1", target)));
        int message = -1;
        if (status is >= 0 and <= 6) TryReadRaw(data + 8 + status * 4, &message, 4);
        if (message >= 0 && Message(message) is { Length: > 0 } text) sb.Append(' ').Append(text);
        sb.Append($" {ModWords.Of(row + 1, count)}.");
        return sb.ToString();
    }

    /// <summary>"New. Done, The Bark and Bite of a Bully, difficulty D" — the row as drawn.</summary>
    private static string? Request(int id)
    {
        string? title = FtdTable.Text(Names, (uint)(id - 1), 0x40);
        nint data = FtdTable.EntryAddress(Data, (uint)id, 0x24);
        if (title is null || data == 0) return null;
        int status = Status(RawStatus(id));
        // the stamps, the difficulty and NEW in the game's language, off the screen's own art (INIT_P5CAMP 503 504 802 509 512;
        // "Unidentified" is an icon: authored) - RE §153
        string stamp = status switch
        {
            Unidentified => ScreenWords.Get("request.stamp.unidentified", "Unidentified") + ", ",
            2 or 3 or 4 => ScreenWords.Get("request.stamp.identified", "Identified") + ", ",
            Done => ScreenWords.Get("request.stamp.done", "Done") + ", ",
            Unknown => ScreenWords.Get("request.stamp.unknown", "Unknown") + ", ",
            _ => "",
        };
        byte level = 0, badge = 0;
        TryReadRaw(data + 2, &level, 1);
        TryReadRaw(Records + id * 8 + 2, &badge, 1);
        string word = ScreenWords.Get("request.difficulty", "difficulty");
        string difficulty = status == Unidentified ? GameLanguage.IsEnglish ? ", difficulty unknown" : $", {word} ?"
                          : level is >= 1 and <= 5 ? $", {word} {Letters[level - 1]}" : "";
        return $"{((badge & 1) != 0 ? ScreenWords.Get("request.new", "New") + ". " : "")}{stamp}{title}{difficulty}";
    }

    private static int RawStatus(int id)
    {
        byte s = 0;
        return TryReadRaw(Records + id * 8 + 3, &s, 1) ? s : 0;
    }

    /// <summary>FUN_140D6EB90: past flag 0x40000102 every request neither unseen nor done reads "Unknown".</summary>
    private static int Status(int raw) => raw != 0 && raw != Done && Late() ? Unknown : raw;

    private static bool Late() => GameFlags.IsSet(LateFlag) == true;

    private static string? Message(int index)
    {
        int bank = 0;
        nint holder = 0, bmd = 0;
        if (!TryReadRaw(BankIndex, &bank, 4) || bank is < 0 or > 64) return null;
        if (!TryReadRaw(Banks + bank * 0x40, &holder, 8) || holder < 0x10000) return null;
        if (!TryReadRaw(holder + 8, &bmd, 8) || bmd < 0x10000) return null;
        return MessagePanel.ReadMessageAt(bmd, index)?.Trim();
    }

    /// <summary>Today's question number (1 - 7; the day table cldGoodGauge.ftd's q, 0 before May 5): work int + 0x1A3C - beside the YES
    /// figure (+ 0x1A34) and the event (+ 0x1A38); found live on September 23 (the only 2 in the work, the table's q there; review's live
    /// check, 2026-12-12). The mod said question 1 all year before.</summary>
    private static int PhanQuestion(nint gauge)
    {
        int q = 0;
        return TryReadRaw(gauge + 0x1A3C, &q, 4) && q is >= 1 and <= 7 ? q : 0;
    }

    /// <summary>The poll's seven questions, in the day table's numbering (cldGoodGauge.ftd: a row's q, 1 - 7; the pictures
    /// p5_good_ps4 30 31 32 33 45 46 47).</summary>
    private static readonly string[] PhanQuestions =
    {
        "Do you believe in the Phantom Thieves?", "Are the Phantom Thieves just?", "Will the Phantom Thieves save the world?",
        "Are the Phantom Thieves innocent?", "Do you support the Phantom Thieves?", "Do the Phantom Thieves really exist?",
        "Would you join the Phantom Thieves?",
    };

    /// <summary>The Phan-Site's YES figure as drawn ("6.3"), when the poll shows one, and today's question (0: not known).</summary>
    private static bool PhanSite(out string? figure, out int question)
    {
        figure = null;
        question = 0;
        nint gauge = TaskRegistry.WorkOf(TaskRegistry.FindNode(GaugeTask));
        int yes = 0;
        uint flags = 0;
        if (gauge == 0 || !TryReadRaw(gauge + 0x1A34, &yes, 4) || !TryReadRaw(gauge + 0x1A4C, &flags, 4)) return false;
        if ((flags & 1) != 0 || yes is < 0 or > 1000) return false;
        figure = ModWords.Decimal(yes / 10.0, "F1");
        question = PhanQuestion(gauge);
        return true;
    }
}
