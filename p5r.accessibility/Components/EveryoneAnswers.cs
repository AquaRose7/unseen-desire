using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// EVERYONE'S ANSWERS — what other players answered to a question in class (Haru, 2026-11-02: "when pressing alt > the text read abov, then the choices with their presentege + you can move with
/// IJKL row for the title and each anser"; Alt while a teacher's question is up; RE_FINDINGS §114). Task <c>AudienceUI</c> (FUN_141513350, its parts' values FUN_141513E80), its work:
///   + 0x18 the network's message file: 8 Morning Lecture, 9 Afternoon Lecture, 10 + a row's value on the dates of the table at + 0x10A0 (+ 0x10A8 rows of 8 bytes: int value, then month and day
///   from, month and day to): First Semester, End of First Semester, Second Semester, End of Second Semester
///   + 0xB88 the teacher · + 0xC88 how many answers · + 0xC8C + n × 0x100 the n-th answer · + 0x1090 + n × 4 its percentage
///   + 0x108C its state: 5 up, 6 closing, 2 down
/// The screen's "Everyone's Answers" is artwork. Its second line, as the game makes it: "Mr. Hiruta - Morning Lecture".
/// </summary>
internal sealed unsafe class EveryoneAnswers
{
    private const string Task = "AudienceUI";
    private const int State = 0x108C, Up = 5, Messages = 0x18, DateRows = 0x10A0, DateRowCount = 0x10A8, Teacher = 0xB88, AnswerCount = 0xC88, Answers = 0xC8C, AnswerSize = 0x100, Percents = 0x1090;
    private const int MorningLecture = 8, AfternoonLecture = 9, FirstDated = 10, MorningSlots = 2;
    private static readonly object PanelOwner = new();
    private static readonly int[] MonthDays = { 30, 31, 30, 31, 31, 30, 31, 30, 31, 31, 28, 31 };   // from April, as the calendar's day numbers

    internal EveryoneAnswers()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.EveryoneAnswers" }.Start();
    }

    private void Poll()
    {
        bool said = false;
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task));
                int state = 0;
                if (work == 0 || !TryReadRaw(work + State, &state, 4) || state != Up)
                {
                    if (said) { MenuPanel.Clear(PanelOwner); said = false; }   // closed: the rows go, focus or not
                    continue;
                }
                if (said || !GameHasFocus() || Rows(work) is not { } rows) continue;
                said = true;
                Speech.SayAsync(ScreenWords.Get("answers.title", "Everyone's Answers") + ". " + string.Join(" ", rows.Select(r => r.Text)));   // NETWORK\AUDIENCE.PAK 27 (RE §153)
                MenuPanel.Set(PanelOwner, "everyone's answers", rows);
            }
            catch (Exception ex)
            {
                LogError($"[EveryoneAnswers] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The title, then each answer with its percentage, in the screen's order; null while they do not read.</summary>
    private static List<Battle.PanelCursor.Row>? Rows(nint work)
    {
        int count = 0;
        if (!TryReadRaw(work + AnswerCount, &count, 4) || count is < 1 or > 4) return null;
        var rows = new List<Battle.PanelCursor.Row>();
        if (Title(work) is { } title) rows.Add(new(title, Array.Empty<string>()));
        for (int n = 0; n < count; n++)
        {
            int percent = -1;
            if (!TryReadRaw(work + Percents + n * 4, &percent, 4) || percent is < 0 or > 100 || Text(work + Answers + n * AnswerSize) is not { } answer) return null;
            rows.Add(new(ModWords.Fill("answers.percent", "{s1}: {s2} percent.", ("s1", answer.TrimEnd('.')), ("s2", percent)), Array.Empty<string>()));
        }
        return rows.Count > 0 ? rows : null;
    }

    /// <summary>"Mr. Hiruta, Morning Lecture." — the teacher and what the game calls this lesson (FUN_141513E80, its case 1).</summary>
    private static string? Title(nint work)
    {
        string? teacher = Text(work + Teacher);
        nint messages = 0;
        string? lesson = TryReadRaw(work + Messages, &messages, 8) && messages >= 0x10000 && LessonMessage(work) is { } index ? MessagePanel.ReadMessageAt(messages, index)?.Trim() : null;
        if (teacher == null) return lesson == null ? null : $"{lesson}.";
        return lesson == null ? $"{teacher}." : $"{teacher}, {lesson}.";
    }

    private static int? LessonMessage(nint work)
    {
        if (GameCalendar.Now() is not { } now) return null;
        nint table = 0;
        int count = 0;
        if (TryReadRaw(work + DateRows, &table, 8) && table >= 0x10000 && TryReadRaw(work + DateRowCount, &count, 4) && count is > 0 and < 64)
        {
            byte* row = stackalloc byte[8];
            for (int i = 0; i < count; i++)
            {
                if (!TryReadRaw(table + i * 8, row, 8)) break;
                if (DayNumber(row[4], row[5]) <= now.Day && now.Day <= DayNumber(row[6], row[7])) return *(int*)row + FirstDated;
            }
        }
        return now.Slot < MorningSlots ? MorningLecture : AfternoonLecture;
    }

    /// <summary>A date as the calendar's day number (days since April 1): January to March are the next year's.</summary>
    private static int DayNumber(int month, int day)
    {
        int at = 0;
        for (int m = 4; ; m = m % 12 + 1)
        {
            if (m == month) return at + day - 1;
            at += MonthDays[(m + 8) % 12];
            if (at > 400) return int.MaxValue;
        }
    }

    private static string? Text(nint at)
    {
        byte* b = stackalloc byte[AnswerSize];
        if (!TryReadRaw(at, b, AnswerSize)) return null;
        string text = GameText.Decode(new ReadOnlySpan<byte>(b, AnswerSize)).Replace('\n', ' ').Trim();
        return text.Length > 0 ? text : null;
    }
}
