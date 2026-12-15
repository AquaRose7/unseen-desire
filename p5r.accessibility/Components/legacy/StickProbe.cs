// ⚠ LEGACY, NOT COMPILED: the stick walk's probe (F9 "stick RIGHT AHEAD MS [DASH]"), removed with the rail 2026-11-15; its answers are in
// StickFeed.RawFor (the two dead zones) and the Scroll Lock kick. It read the game's device flag through KeyBindings.GameDevice, removed too:
// input manager (0x142959770) + 0x20, 4 keyboard, 3 pad (KeyBindings' own reads of it remain).
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// A TEST PROBE (the stick walk's plan of 2026-11-12, Tasks 1 – 2; delete it with the rail, Task 7): the hidden battle tester's line
/// <c>stick RIGHT AHEAD MS [DASH]</c> (percent of a full push, against the camera) holds the stick for MS milliseconds the way the walk will —
/// the game's input blocked, the push fed through <see cref="StickFeed"/> (the pad's stick when the game reads a pad, the presented one
/// included) — and logs every 33 ms for 2 s past the end: where Joker is (the dungeon position: Metaverse fields only), the game's device
/// flag (4 keyboard, 3 pad) and the channel. Its own thread: the Flow worker is not held. One at a time.
/// </summary>
internal static class StickProbe
{
    private static int _busy;
    private const int SampleMs = 33, AfterMs = 2000;

    internal static void Start(float right, float ahead, int ms, bool dash)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) { Speech.SayAsync("Busy."); return; }
        new Thread(() => Run(right, ahead, ms, dash)) { IsBackground = true, Name = "P5RAccess.StickProbe" }.Start();
    }

    private static void Run(float right, float ahead, int ms, bool dash)
    {
        bool held = false;
        try
        {
            InputBlock.Block(InputBlock.AutoWalk);
            held = true;
            StickFeed.UsePad = InputBlock.PadPolled;
            StickFeed.Set(right, ahead);
            StickFeed.Dash = dash;
            Log($"[StickTest] push ({right:F2}, {ahead:F2}) {ms} ms{(dash ? " with dash" : "")} by {(StickFeed.UsePad ? "the pad" : "the keys")}, camera {Camera.Yaw:F0}");
            long t0 = Environment.TickCount64;
            while (true)
            {
                long t = Environment.TickCount64 - t0;
                if (t >= ms + AfterMs) break;
                if (held && t >= ms)
                {
                    StickFeed.Clear();                     // the stick let go FIRST, then the keyboard's way back, then the input back
                    if (StickFeed.UsePad && !KeyBindings.PadInUse)   // a keyboard player's screen back to keys; a pad player's stays
                    {
                        StickFeed.Kick();
                        for (int i = 0; i < 10 && !StickFeed.Kicked; i++) Thread.Sleep(10);
                    }
                    InputBlock.Release(InputBlock.AutoWalk);
                    held = false;
                }
                string pos = Field.TryGetDungeonPosition(out float x, out float y, out float z) ? $"({x:F0}, {y:F0}, {z:F0})" : "?";
                Log($"[StickTest] t={t} pos={pos} dev={KeyBindings.GameDevice?.ToString() ?? "?"}{(held ? "" : " released")}");
                Thread.Sleep(SampleMs);
            }
        }
        catch (Exception ex) { LogError($"[StickTest] {ex.GetType().Name}: {ex.Message}"); }
        finally
        {
            StickFeed.Clear();
            if (held) InputBlock.Release(InputBlock.AutoWalk);
            Volatile.Write(ref _busy, 0);
        }
    }
}
