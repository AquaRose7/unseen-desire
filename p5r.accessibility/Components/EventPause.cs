using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// AN ANIME CUTSCENE PAUSED (a player's report, 2026-11-27: "cutscene pause screen is unnarrated"). The game dims the movie and draws one
/// thing, the skip key in the bottom right corner ("F Skip", screenshot 3040_cutscene_pause.png). Read in Haru's game on an anime movie,
/// paused / playing / paused: the task <c>EventSkip</c>'s work + 0x40 = 1 / 0 / 1 (update FUN_140E23BF0, `C:\p5r_re\scripts\
/// event_skip_140e23bf0.out`). ⚠ Outside a movie that value is 1 while a scene merely OFFERS a skip (Haru's interrogation room, nothing
/// paused): the first build said "Paused" at every scene's start (Haru, the same evening: "reading weirdly a lot and in weird places"). So
/// only while the movie player's task <c>scrMoviePlayProc</c> is up (it exists only while a movie plays), and only on a change from 0 to 1
/// within that movie - its value when the movie starts is taken without a word. The key is the Key Configuration's action 24
/// "Pause/Skip" (`frida\keycfg_capture.txt`), for the device in the player's hands. Open: a paused in-engine scene (no movie).
/// </summary>
internal sealed unsafe class EventPause
{
    private const string TaskName = "EventSkip", MovieTask = "scrMoviePlayProc";
    private const int OffShown = 0x40, SkipAction = 24;

    internal EventPause()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.EventPause" }.Start();
    }

    private void Poll()
    {
        int was = -1;   // -1: no movie (or its first poll still to come)
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                if (TaskRegistry.FindNode(MovieTask) == 0) { was = -1; continue; }
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                int shown = 0;
                // no skip task yet (or unreadable): nothing known - its first value, when it comes, is taken without a word (review,
                // 2026-11-27: a task that appeared with a skip OFFERED read as a pause)
                if (work == 0 || !TryReadRaw(work + OffShown, &shown, 4)) continue;
                int now = shown == 1 ? 1 : 0;
                if (was == 0 && now == 1)
                    Speech.SayAsync(KeyBindings.Keys(SkipAction) is { } key ? ModWords.Fill("scene.paused_skip", "Cutscene paused. Skip, {s1}.", ("s1", key)) : ModWords.Get("scene.paused", "Cutscene paused."));
                was = now;
            }
            catch (Exception ex)
            {
                LogError($"[EventPause] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
