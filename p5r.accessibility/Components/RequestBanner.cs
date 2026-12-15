using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE REQUEST BANNER — "REQUEST COMPLETED" over a request's name, with OK, after a Mementos target is dealt with (Haru,
/// 2026-10-23: "the request complete/take this baner we want it to read"; RE_FINDINGS §101e). Task <c>msn_window_proc</c>
/// (update FUN_141485A30, its sprites mission/missionIssue.pak; `C:\p5r_re\scripts\msn_window1-3.out`):
///   int + 0x04 the state — 6 = shown, waiting for OK · int + 0x08 the REQUEST · int + 0x0C the kind (1 = completed, read off
///   the screen with request 3; 0 = RECEIVED, the same request as Mishima's chat gave it, screenshot 2321, 2026-10-25; others:
///   the name said alone)
/// The request's name = cmpQuestName.ctd (static 0x1428C4188, 0x40 a row) at the request − 1 — "The Bark and Bite of a Bully"
/// = 3, as drawn. The banner's own words are artwork.
/// </summary>
internal sealed unsafe class RequestBanner
{
    private const string Task = "msn_window_proc";
    private const int TaskFunction = 0x1485A30, Shown = 6, Received = 0, Completed = 1;
    private static readonly nint QuestNames = unchecked((nint)0x1428C4188L);
    private const string Look = "A yellow card stamped REQUEST COMPLETED sits on a black disc pierced by a golden dagger, the "
                              + "request's name on a yellow strip beside it, and OK below.";
    private const string ReceivedLook = "A white card stamped REQUEST RECEIVED sits on a black disc pierced by a dagger, the "
                                      + "request's name on a black strip beside it, and OK below.";

    internal RequestBanner()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.RequestBanner" }.Start();
    }

    private void Poll()
    {
        nint spoken = 0;
        int* w = stackalloc int[3];   // once, outside the loop (a stackalloc per poll grows the stack until the game dies)
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task, TaskFunction));
                if (work == 0) { spoken = 0; continue; }
                if (!TryReadRaw(work + 4, w, 12)) continue;
                // gone from the screen (its task may stay): the next banner is a new one, even on this work (full review, 2026-10-26)
                if (w[0] != Shown) { spoken = 0; continue; }
                if (work == spoken) continue;
                spoken = work;
                int request = w[1], kind = w[2];
                string? name = request > 0 ? FtdTable.Text(QuestNames, (uint)(request - 1), 0x40) : null;
                if (name is null or "") { LogDebug($"[Request] banner kind {kind}, request {request}: no name"); continue; }
                Speech.SayAsync(kind switch
                {
                    // the card's words in the game's language, off its own art (MISSION\MISSIONISSUE.PAK missionIssue 8 9; ScreenWords, RE §153)
                    Completed => Looks.After($"{ScreenWords.Get("request.completed", "Request completed")}: {name}.", "request.completed", Look),
                    Received => Looks.After($"{ScreenWords.Get("request.received", "Request received")}: {name}.", "request.received", ReceivedLook),
                    _ => ModWords.Fill("request.line", "Request: {s1}.", ("s1", name)),
                });
                LogDebug($"[Request] banner kind {kind}, request {request}");
            }
            catch (Exception ex)
            {
                LogError($"[Request] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
