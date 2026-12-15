using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The PHAN-SITE POLL ("Do you believe in the Phantom Thieves?", its bar and the "Anon:" comments below it; Haru, 2026-10-25:
/// "let's make it read when change except in the scene … and make a new key Shift + comma, it reads it and the comment on
/// screen"). Task <c>cldGoodGauge</c> (update FUN_140B9DA90, creator FUN_140B9D840; RE_FINDINGS §103,
/// `C:\p5r_re\scripts\goodgauge_1025.out`, `gauge_callers_1025b.out`):
///   work + 0x00 / + 0x04  the dates the bar goes FROM and TO · + 0x0C its step: 3 appearing, 4 the bar MOVING (only when the
///   two values differ), 5 shown, 6 leaving · + 0x1A30 / + 0x1A34 the YES figure at those dates, in tenths of a percent · + 0x1A4C
///   flags: bit 0 = no figure, 0x40 = an EVENT's gauge (its values from the event's own table at + 0x1A38) · two comment lines,
///   + 0x1FC / + 0x218 the row of the comment table (+ 0x1A88) and + 0x200 / + 0x21C its step (3 appearing, 5 shown, 9 leaving).
/// The day change opens it from yesterday to today (FUN_140B9CA00 / FUN_140B9CCF0), so a changed poll MOVES there: said once,
/// queued after the date, "Phan-Site poll up, from 5.1 to 6.3 percent." The camp's Request and the hideout open it at today
/// (no movement). An event's gauge (the bar that falls, fills and bursts) is never said by itself: the scene's description has it.
/// Shift + comma, while it is on screen: "Phan-Site poll: Yes, 6.3 percent. Anon: laaame roflmao."
/// </summary>
internal sealed unsafe class PhanSitePoll
{
    private const string Task = "cldGoodGauge";
    private const int From = 0x1A30, To = 0x1A34, Flags = 0x1A4C, Comments = 0x1A88, StepAt = 0x0C;
    private const int Appearing = 3, Moving = 4, Leaving = 6;
    private const uint NoFigure = 1, EventGauge = 0x40;
    private static readonly int[] CommentLines = { 0x1FC, 0x218 };   // { int row; int step } each
    private const int CommentShown = 5, CommentAppearing = 3, CommentLeaving = 9;

    /// <summary>True while the poll is drawn (its step 3 to 6) — comma's "where am I" stands down for Shift + comma then.</summary>
    internal static volatile bool OnScreen;

    private static int _settled;

    /// <summary>Counts the openings past their appearing: the bar's movement said (queued), or none to say. The day change's look
    /// waits for it, so the calendar's description comes after the poll (Haru, 2026-11-05).</summary>
    internal static int Settled => Volatile.Read(ref _settled);

    internal PhanSitePoll()
    {
        Hotkeys.Register("Phan-Site poll", Hotkeys.VkComma, Read, shift: true);
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PhanSitePoll" }.Start();
    }

    private void Poll()
    {
        nint said = 0;   // the gauge whose movement was said; a step back below 3 is a new opening
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task));
                int step = 0;
                if (work == 0 || !TryReadRaw(work + StepAt, &step, 4)) { OnScreen = false; said = 0; continue; }
                OnScreen = step is >= Appearing and <= Leaving;
                if (step < Appearing) said = 0;
                // past appearing: moving (4) is said once; shown (5) or leaving (6) without moving has nothing to say
                if (step <= Appearing || work == said || step == Moving && !GameHasFocus()) continue;
                said = work;
                if (step == Moving && Values(work) is { } v && !v.Event && v.From != v.To)
                {
                    string line = Fill(ScreenWords.Get("mod.poll.moved", "{site} poll {dir}, from {from} to {to} percent."), v);
                    Speech.SayEventAsync(line);
                    LogDebug($"[Poll] moved {v.From} -> {v.To}");
                }
                Interlocked.Increment(ref _settled);
            }
            catch (Exception ex)
            {
                LogError($"[Poll] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>Shift + comma: the figure (and where the bar came from) and the comment on screen.</summary>
    internal static void Read()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task));
        if (!OnScreen || work == 0)
        {
            // comma's "where am I" answers there (it fires with Shift held too)
            if (!Field.JokerCanMove() && !DialogueReader.DialogueOnScreen) Speech.SayAsync(ScreenWords.Get("mod.nopoll", "No poll on screen."));
            return;
        }
        var sb = new System.Text.StringBuilder();
        if (Values(work) is { } v)
        {
            sb.Append(Fill(ScreenWords.Get("mod.poll.read", "{site} poll: {yes}, {to} percent"), v));
            if (!v.Event && v.From != v.To) sb.Append(Fill(ScreenWords.Get("mod.poll.readmove", ", {dir} from {from}"), v));
        }
        else sb.Append(Fill(ScreenWords.Get("mod.poll.title", "{site} poll"), null));
        sb.Append(Native.GameLanguage.Code is "JP" or "SC" or "TC" ? '。' : '.');   // lang: id
        if (Comment(work) is { Length: > 0 } comment) sb.Append(' ').Append(comment);
        Speech.SayAsync(sb.ToString());
    }

    /// <summary>The two figures in tenths, when the poll draws one.</summary>
    private static (int From, int To, bool Event)? Values(nint work)
    {
        int from = 0, to = 0;
        uint flags = 0;
        if (!TryReadRaw(work + From, &from, 4) || !TryReadRaw(work + To, &to, 4) || !TryReadRaw(work + Flags, &flags, 4)) return null;
        if ((flags & NoFigure) != 0 || from is < 0 or > 1000 || to is < 0 or > 1000) return null;
        return (from, to, (flags & EventGauge) != 0);
    }

    private static string Percent(int tenths) => $"{tenths / 10}.{tenths % 10}";

    /// <summary>A poll phrase in the game's language (the mod's words, authored; the site and YES the poll's own art - RE §153): {site},
    /// {yes}, {dir} (up / down), {from}, {to}.</summary>
    private static string Fill(string template, (int From, int To, bool Event)? v)
        => template.Replace("{site}", ScreenWords.Get("phan.site", "Phan-Site")).Replace("{yes}", ScreenWords.Get("phan.yes", "Yes"))   // lang: id (a template's placeholders)
                   .Replace("{dir}", v is { } d && d.To > d.From ? ScreenWords.Get("mod.poll.up", "up") : ScreenWords.Get("mod.poll.down", "down"))   // lang: id (a template's placeholders)
                   .Replace("{from}", v is { } f ? Percent(f.From) : "").Replace("{to}", v is { } t ? Percent(t.To) : "");   // lang: id (a template's placeholders)

    /// <summary>The comment drawn now: the line shown, else the one appearing, else the one leaving — its text from the table
    /// (FTD: u16 count at + 0x0E, u32 offsets from + 0x10; a row = u32 group + the text).</summary>
    private static string? Comment(nint work)
    {
        int best = -1, bestRank = 0;
        foreach (int line in CommentLines)
        {
            int row = 0, step = 0;
            if (!TryReadRaw(work + line, &row, 4) || !TryReadRaw(work + line + 4, &step, 4)) continue;
            int rank = step switch { CommentShown => 3, CommentAppearing => 2, CommentLeaving => 1, _ => 0 };
            if (rank > bestRank) (best, bestRank) = (row, rank);
        }
        nint table = 0;
        ushort count = 0;
        uint offset = 0;
        if (best < 0 || !TryReadRaw(work + Comments, &table, 8) || table < 0x10000 || !TryReadRaw(table + 0x0E, &count, 2)
            || best >= count || !TryReadRaw(table + 0x10 + best * 4, &offset, 4) || offset is 0 or > 0x100000) return null;
        byte* b = stackalloc byte[0x80];
        int size = 0x80;                     // the table's last row may end near its allocation's end: a shorter read then
        while (size >= 0x20 && !TryReadRaw(table + (nint)offset + 4, b, size)) size /= 2;
        if (size < 0x20) return null;
        int len = 0;
        while (len < size && b[len] != 0) len++;
        return len == 0 ? null : GameText.Decode(new ReadOnlySpan<byte>(b, len)).Trim();
    }
}
