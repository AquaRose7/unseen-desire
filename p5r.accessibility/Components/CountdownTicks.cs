using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// THE LAST FIVE SECONDS of the game's on-screen countdown (Haru, 2026-11-24, for Okumura's timed press crossings: "the last 5 seconds plays a
/// tick that go higher in pitch, it'll be cleaner like this"): at 5, 4, 3, 2 and 1 seconds left (<see cref="GameTimer"/>: the shown countdown,
/// rounded up as TIMER_GET_TIME) a short tick, each a whole tone higher than the one before. Its own row, "Countdown ticks"
/// (<see cref="ModSound.Countdown"/>). A paused countdown stands still and ticks nothing; one set again (another shift) starts over. Any countdown
/// the game shows counts - the press shifts, a time limit. Polls on its own thread (free reads); never speaks.
/// </summary>
internal sealed class CountdownTicks
{
    private const int PollMs = 100;
    internal const int Last = 5;
    private const float Gain = 0.8f;

    private static readonly OneShot?[] Ticks = Enumerable.Range(0, Last).Select(k => OneShot.FromSamples(TickSamples(k), Gain, ModSound.Countdown)).ToArray();

    internal CountdownTicks()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.CountdownTicks" }.Start();
    }

    private static void Run()
    {
        int? last = null;
        while (true)
        {
            Thread.Sleep(PollMs);
            try
            {
                int? left = GameTimer.SecondsLeft();
                if (left == last) continue;
                int? tick = TickFor(last, left);
                if (tick is int k) Ticks[k]?.Play();
                last = left;
                if (tick != null) LogDebug($"[Countdown] {left} s left: tick {tick + 1} of {Last}");   // after the sound: the logger can block
            }
            catch (Exception ex) { LogError($"[Countdown] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(5000); }
        }
    }

    /// <summary>Which tick a change of the seconds left plays (0 = at 5 seconds, the lowest; 4 = at 1, the highest), or null: only counting DOWN into
    /// the last five (a countdown that appears inside them ticks at once; one set again higher, or gone, ticks nothing).</summary>
    internal static int? TickFor(int? was, int? now)
        => now is >= 1 and <= Last && (was is null || was > now) ? Last - now.Value : null;

    /// <summary>Tick <paramref name="k"/> (0 - 4): 70 ms, a 3 ms attack and a quick decay, with its octave above, softer; 660 Hz, then a whole
    /// tone up each step (to about 1050 Hz at 1 second left).</summary>
    internal static float[] TickSamples(int k)
    {
        int sr = NavAudio.Format.SampleRate, n = sr * 70 / 1000, attack = sr * 3 / 1000;
        float f = 660f * MathF.Pow(2f, 2f * k / 12f);
        var mono = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = (i < attack ? i / (float)attack : 1f) * MathF.Exp(-t * 55f);
            mono[i] = env * (MathF.Sin(2f * MathF.PI * f * t) + 0.3f * MathF.Sin(4f * MathF.PI * f * t)) * 0.5f;
        }
        mono[n - 1] = 0f;
        return mono;
    }

    /// <summary>The mod menu's preview: the five ticks as the last five seconds play them, a quarter second apart (sped up).</summary>
    internal static float[] PreviewSamples()
    {
        int sr = NavAudio.Format.SampleRate, gap = sr / 4;
        var all = new float[gap * Last + sr / 10];
        for (int k = 0; k < Last; k++)
        {
            var tick = TickSamples(k);
            Array.Copy(tick, 0, all, k * gap, Math.Min(tick.Length, all.Length - k * gap));
        }
        return all;
    }
}
