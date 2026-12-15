using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// EVERYONE'S ACTIVITY LOG — the Thieves Guild's look at what other players did on this date (Haru, 2026-10-25: "please make the
/// logs menu accessibil"; Alt in the hideout, G in the Assist menu elsewhere; online only — "unavailable now" offline). Task
/// <c>drawVoiceThiefProc</c> (update FUN_14151ABB0, the parts' values FUN_14151A5D0; RE_FINDINGS §103,
/// `C:\p5r_re\scripts\voicethief*_1025.out`):
///   work + 0x00 its step — 3 = fetched and shown (2 = the fetch failed) · + 0x1C everyone's AVERAGE LEVEL · + 0x18 the players
///   sampled (99) and + 0x20 their activity codes, rows of cmmNetReportTable.ctd · the screen's own results: + 0x17D4 + c × 4 the
///   PERCENTAGE of category c and + 0x3460 + (c × 10 + n) × 8 the n-th ACTIVITY it lists under it (a text pointer, 0 = none);
///   c = 0 Thievery, 1 Confidants, 2 Daily Life — the table's own category codes.
/// Live (May 9): Thievery 59 (Went to Mementos), Confidants 23 (Time w/ Takemi, Time w/ Ryuji), Daily Life 18 (Studied (diner),
/// Movie (Shibuya)), level 16; the 99 codes counted give the same (58 Mementos, 13 + 10 Confidants, 18 the rest).
/// Said in the screen's order, top to bottom: "Everyone's Activity Log, Monday, May 9. Daily Life, 18 percent: Studied (diner),
/// Movie (Shibuya). Thievery, 59 percent: … Everyone's average level: 16." I J K L: a row per category (J / L its activities),
/// the level last.
/// </summary>
internal sealed unsafe class ActivityLog
{
    private const string Task = "drawVoiceThiefProc";
    private const int Shown = 3, Level = 0x1C, Percents = 0x17D4, Activities = 0x3460, PerCategory = 10;
    private static readonly string[] Categories = { "Thievery", "Confidants", "Daily Life" };
    private static readonly int[] ScreenOrder = { 2, 0, 1 };   // Daily Life at the top, Thievery on the right, Confidants below
    private static readonly object PanelOwner = new();
    private const string Look = "Three black boxes burst across the screen: Daily Life in yellow at the top, Thievery in red on the "
                              + "right, Confidants in blue below, each with its big percentage and the activities under it; the date "
                              + "beside the title, and everyone's average level at the bottom right.";

    internal ActivityLog()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ActivityLog" }.Start();
    }

    private void Poll()
    {
        nint spoken = 0;
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task));
                if (work == 0)
                {
                    if (spoken != 0) { MenuPanel.Clear(PanelOwner); spoken = 0; }   // closed: the rows go, focus or not
                    continue;
                }
                if (!GameHasFocus()) continue;
                int step = 0;
                if (work == spoken || !TryReadRaw(work, &step, 4) || step != Shown || Rows(work) is not { } rows) continue;
                spoken = work;
                string date = GameCalendar.Now() is { } now && GameCalendar.DateText(now.Day) is { } d ? $", {d}" : "";
                string line = ModWords.Fill("activity.title", "Everyone's Activity Log{s1}.", ("s1", date)) + " " + string.Join(" ", rows.Select(r => r.Text));
                Speech.SayAsync(Looks.After(line, "activity_log", Look));
                MenuPanel.Set(PanelOwner, "activity log", rows);
            }
            catch (Exception ex)
            {
                LogError($"[ActivityLog] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The categories in the screen's order, then the level — or null while the results do not read.</summary>
    private static List<Battle.PanelCursor.Row>? Rows(nint work)
    {
        int* percent = stackalloc int[3];
        int level = 0;
        if (!TryReadRaw(work + Percents, percent, 12) || !TryReadRaw(work + Level, &level, 4)) return null;
        if (percent[0] is < 0 or > 100 || percent[1] is < 0 or > 100 || percent[2] is < 0 or > 100) return null;
        var rows = new List<Battle.PanelCursor.Row>();
        foreach (int c in ScreenOrder)
        {
            var names = new List<string>();
            for (int n = 0; n < PerCategory; n++)
            {
                nint text = 0;
                if (!TryReadRaw(work + Activities + (c * PerCategory + n) * 8, &text, 8) || text < 0x10000) continue;
                if (Name(text) is { Length: > 0 } name) names.Add(name);
            }
            string head = ModWords.Fill("activity.cat_percent", "{s1}, {s2} percent", ("s1", ScreenWords.Get($"log.category.{c}", Categories[c])), ("s2", percent[c]));   // the tab pictures (NETWORK\\NET.PAK net_PS4 1 2 3)
            rows.Add(new(names.Count > 0 ? $"{head}: {string.Join(", ", names)}." : $"{head}.", names));
        }
        if (level is > 0 and < 100) rows.Add(new(ModWords.Fill("activity.average_level", "Everyone's average level: {s1}.", ("s1", level)), Array.Empty<string>()));
        return rows;
    }

    /// <summary>An activity's name as drawn ("Time w/ Takemi"), "w/" said "with".</summary>
    private static string? Name(nint text)
    {
        byte* b = stackalloc byte[64];
        if (!TryReadRaw(text, b, 64)) return null;
        return GameText.Decode(new ReadOnlySpan<byte>(b, 64)).Replace("w/ ", "with ").Trim();   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
    }
}
