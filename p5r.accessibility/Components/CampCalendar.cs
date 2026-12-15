using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → CALENDAR (command 7): "Which plans do you want to view?" — a month grid; the chosen
/// day's events on the right, its Day Job / Night Job below, and for a PAST day the Daily Log.
/// Handler FUN_140BF9320; block = CAMP_MAIN work + 0x51E58 (RE_FINDINGS §43j). Camp list state
/// (work + 0x04) 4 = the grid taking input (FUN_140BF8DF0 → FUN_140BF8FD0: ±1 / ±7 days, LB / RB
/// months); 5 opening, 6 taking input, 7 closing = Job Detail (only from today on and only with jobs).
///
///   block + 0x0C / + 0x10   int  TODAY: month, day
///   block + 0x204 / + 0x208 int  SELECTED: month, day
///   block + 0xEE            the selected day's EVENTS, as FUN_140BF7340 computes them on every
///                           cursor move from cmpCalTable.ctd — already filtered through each
///                           entry's flag, so only what the game shows: {short kind, short name}
///                           × count (int block + 0x100, ≤ 4), kind 1 drawn red (deadlines) and
///                           first. Names: cmpCalName.ctd (static 0x1428C4180, 0x40 stride).
///
/// DAILY LOG (past days only — the game's rule: selected before today): FUN_140D5B290(month, day,
/// line) = byte 0x14286942D + n*2 (line 1, daytime) / 0x14286942C + n*2 (line 2, evening), n = the
/// game's day number = days since April 1 (4/13 = 12, measured; ≤ 364, the months from the table
/// at 0x141995058). A non-zero byte indexes cmmNetReportTable.ctd (static 0x1428C43F0, records of
/// 0x34 = u32 + text[0x30]). Weekday = (n + 5) % 7, Sunday = 0 (April 1 is a Friday, as drawn).
///
/// JOBS (FUN_140BF7040 fills them for the chosen day, the jobs the player has taken that work on its weekday; RE §43j):
///   block + 0x1B54 int[6] rows of the job table, the day jobs first · + 0x1B6C int how many · + 0x1B70 int how many are day
///   jobs · + 0x1B74 short Job Detail's cursor · + 0x104 int the message slot of the detail boxes. A row's name and box:
///   <see cref="JobListings"/>. The grid's dots and its bar are the days of the events above, already read by name.
/// </summary>
internal unsafe class CampCalendar
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandCalendar = 7, GridInput = 4, DetailInput = 6;
    private const int Block = 0x51E58;
    private const int JobRows = 0x1B54, JobCount = 0x1B6C, DayJobCount = 0x1B70, JobCursor = 0x1B74, HelpSlot = 0x104, MaxJobs = 6;
    private static readonly nint EventNames = unchecked((nint)0x1428C4180L);
    private static readonly nint LogTable = unchecked((nint)0x1428C43F0L);
    private const long LogBytes = 0x14286942CL;

    private static readonly int[] DaysIn = { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
    private static readonly string[] Months =
        { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
    private static readonly string[] Weekdays = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

    private const string Look =
        "A month of hand-cut numbers slides in on the left, Sundays and holidays in red, Saturdays in blue, a red TODAY tag " +
        "by today; the chosen day's plans, its day and night jobs, sit on a white page to the right under the month's name.";

    private readonly Thread _thread;

    internal CampCalendar()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampCalendar" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        string? seen = null, spoken = null;
        bool entering = true;
        int spokenJob = -1;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x10)
                    || *(int*)w != StateCommand || *(short*)(w + 0x0A) != CommandCalendar)
                {
                    seen = spoken = null;
                    entering = true;
                    spokenJob = -1;
                    continue;
                }
                int state = *(int*)(w + 0x04);
                if (state == DetailInput)
                {
                    short cursor = 0;
                    if (TryReadRaw(work + Block + JobCursor, &cursor, 2) && cursor != spokenJob && JobLine(work + Block, cursor) is { } job)
                    {
                        Speech.SayAsync(spokenJob < 0 ? ModWords.Fill("camp.cal.job_detail", "Job Detail. {s1}", ("s1", job)) : job);
                        spokenJob = cursor;
                    }
                }
                else spokenJob = -1;
                if (state != GridInput) { seen = spoken = null; continue; }

                string? line = DayLine(work + Block);
                if (line is null) continue;

                // The event list is recomputed a moment after the date moves: speak a line only
                // once two polls agree, and only when it differs from the last one spoken.
                bool settled = line == seen;
                seen = line;
                if (!settled || line == spoken) continue;
                spoken = line;

                if (entering)
                {
                    entering = false;
                    line = KeyHelp.WithKeys(Looks.After($"{ScreenWords.Get("camp.name.7", "Calendar")}. {ScreenWords.Get("camp.q.calendar", "Which plans do you want to view?")} {line}", "camp.calendar", Look), "camp.calendar");   // its keys last (KeyHelp: Q / E the month)
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Calendar] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string? DayLine(nint block)
    {
        int* d = stackalloc int[2];
        int* today = stackalloc int[2];
        int count = 0;
        if (!TryReadRaw(block + 0x204, d, 8) || !TryReadRaw(block + 0x0C, today, 8)
            || !TryReadRaw(block + 0x100, &count, 4)) return null;
        int month = d[0], day = d[1];
        int n = DayNumber(month, day), now = DayNumber(today[0], today[1]);
        if (n < 0 || now < 0 || count is < 0 or > 4) return null;

        var sb = new System.Text.StringBuilder();
        sb.Append(ScreenWords.Date((n + 5) % 7, day, month, Weekdays[(n + 5) % 7], Months[month - 1]));   // the game's language (RE §153)
        if (n == now) sb.Append(ModWords.Get("camp.cal.today", ", today"));
        sb.Append('.');

        short* ev = stackalloc short[8];
        if (count > 0 && TryReadRaw(block + 0xEE, ev, count * 4))
            for (int i = 0; i < count; i++)
                if (FtdTable.Text(EventNames, (ushort)ev[i * 2 + 1], 0x40) is { } name) sb.Append($" {name}.");

        if (n < now)
        {
            byte* log = stackalloc byte[2];
            if (TryReadRaw((nint)(LogBytes + n * 2), log, 2))
            {
                string? first = LogLine(log[1]), second = LogLine(log[0]);
                if (first is null && second is null) sb.Append(ModWords.Get("camp.cal.log_empty", " Daily log: empty."));
                else sb.Append(ModWords.Get("camp.cal.log", " Daily log:")).Append(first is null ? "" : $" {first}.").Append(second is null ? "" : $" {second}.");
            }
        }
        if (JobsLine(block) is { } jobs) sb.Append(' ').Append(jobs);
        return sb.ToString();
    }

    /// <summary>"Day Job: Rafflesia, Triple Seven. Night Job: Ore no Beko." The panels under the day's events; null on a day with no jobs.</summary>
    private static string? JobsLine(nint block)
    {
        if (!TryJobCounts(block, out int count, out int dayJobs)) return null;
        var day = new List<string>();
        var night = new List<string>();
        for (int row = 0; row < count; row++)
        {
            int job = 0;
            if (TryReadRaw(block + JobRows + row * 4, &job, 4) && JobListings.Name((short)job) is { } name) (row < dayJobs ? day : night).Add(name);
        }
        string dayLine = day.Count > 0 ? ModWords.Fill("camp.cal.day_job", "Day Job: {s1}.", ("s1", string.Join(", ", day))) : "", nightLine = night.Count > 0 ? ModWords.Fill("camp.cal.night_job", "Night Job: {s1}.", ("s1", string.Join(", ", night))) : "";
        string line = $"{dayLine} {nightLine}".Trim();
        return line.Length > 0 ? line : null;
    }

    /// <summary>Job Detail's row: "Rafflesia, Day Job, 1 of 3." and the job's box, as Job Listings reads it.</summary>
    private static string? JobLine(nint block, int row)
    {
        int job = 0, slot = -1;
        if (!TryJobCounts(block, out int count, out int dayJobs) || (uint)row >= (uint)count
            || !TryReadRaw(block + JobRows + row * 4, &job, 4) || !TryReadRaw(block + HelpSlot, &slot, 4)
            || JobListings.Describe((short)job, slot) is not { } about) return null;
        return $"{about.Name}, {(row < dayJobs ? ModWords.Get("cal.day_job", "Day Job") : ModWords.Get("cal.night_job", "Night Job"))}, {ModWords.Of(row + 1, count)}." + (about.Help is { } help ? " " + help : "");
    }

    private static bool TryJobCounts(nint block, out int count, out int dayJobs)
    {
        int c = 0, d = 0;
        bool read = TryReadRaw(block + JobCount, &c, 4) && TryReadRaw(block + DayJobCount, &d, 4) && c is >= 1 and <= MaxJobs && d >= 0 && d <= c;
        count = c;
        dayJobs = d;
        return read;
    }

    /// <summary>Days since April 1 — the game's calendar year runs April to March.</summary>
    /// <summary>"Tuesday, April 19" for a date in the game's year (null outside it).</summary>
    internal static string? DateText(int month, int day)
    {
        int n = DayNumber(month, day);
        return n < 0 ? null : ScreenWords.Date((n + 5) % 7, day, month, Weekdays[(n + 5) % 7], Months[month - 1]);
    }

    internal static int DayNumber(int month, int day)
    {
        if (month is < 1 or > 12 || day is < 1 or > 31) return -1;
        int n = 0;
        for (int m = 4; m != month; m = m % 12 + 1) n += DaysIn[m - 1];
        n += day - 1;
        return n <= 0x16C ? n : -1;
    }

    private static string? LogLine(byte index) =>
        index == 0 ? null : FtdTable.EntryAddress(LogTable, index, 0x34) is var e && e != 0 ? Text(e + 4) : null;

    private static string? Text(nint at)
    {
        byte* buf = stackalloc byte[0x30];
        if (!TryReadRaw(at, buf, 0x30)) return null;
        int len = 0;
        while (len < 0x30 && buf[len] != 0) len++;
        return len == 0 ? null : System.Text.Encoding.UTF8.GetString(buf, len).Trim();
    }
}
