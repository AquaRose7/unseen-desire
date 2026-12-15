using System.Diagnostics;
using p5r.accessibility.Audio;
using Xunit;

namespace modtests;

public class SpatializerTests
{
    private static readonly HrtfSet Set = HrtfSet.Load(TestPaths.Grid)!;

    private static (float[] L, float[] R) Run(Spatializer sp, float[] input, Func<int, (float az, float el)>? aim = null)
    {
        var l = new float[input.Length]; var r = new float[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            if (aim != null && i % Spatializer.Block == 0) { var (az, el) = aim(i); sp.Aim(az, el); }
            sp.Process(input[i], out l[i], out r[i]);
        }
        return (l, r);
    }

    private static float[] Noise(int n, int seed = 1)
    {
        var rng = new Random(seed);
        return Enumerable.Range(0, n).Select(_ => (float)(rng.NextDouble() * 2 - 1) * 0.5f).ToArray();
    }

    private static double Rms(ReadOnlySpan<float> x) { double s = 0; foreach (var v in x) s += v * v; return Math.Sqrt(s / x.Length); }
    private static double Db(double a, double b) => 20 * Math.Log10(a / b);
    private static double MaxStep(float[] y, int from) { double m = 0; for (int i = from + 1; i < y.Length; i++) m = Math.Max(m, Math.Abs(y[i] - y[i - 1])); return m; }

    // brightness: power of the first difference (rises with frequency) over the power — treble against the whole
    private static double Brightness(float[] y, int from)
    {
        double d = 0, p = 0;
        for (int i = from + 1; i < y.Length; i++) { d += (y[i] - y[i - 1]) * (double)(y[i] - y[i - 1]); p += y[i] * (double)y[i]; }
        return d / p;
    }

    [Fact]
    public void Impulse_Right_MatchesFilterAndItd()
    {
        var sp = new Spatializer(Set, muffle: false);
        sp.Aim(90, 0);
        var input = new float[600]; input[300] = 1f;
        var (l, r) = Run(sp, input);
        var hl = new float[Set.Taps]; var hr = new float[Set.Taps];
        Set.Filter(90, 0, hl, hr, out float itd);
        for (int k = 0; k < Set.Taps; k++) Assert.True(Math.Abs(r[300 + k] - hr[k]) < 1e-4, $"right tap {k}: {r[300 + k]} vs {hr[k]}");
        int peakL = Array.IndexOf(l, l.Max()) - 300, peakH = Array.IndexOf(hl, hl.Max());
        Assert.InRange(peakL - peakH, -itd - 1, -itd + 1);          // the left ear is the later one, by -itd samples
    }

    [Fact]
    public void Front_Noise_IsCentreLoud()
    {
        var sp = new Spatializer(Set);
        sp.Aim(0, 0);
        var x = Noise(44100);
        var (l, r) = Run(sp, x);
        double inRms = Rms(x.AsSpan(4410)) * 0.7071;
        Assert.InRange(Db(Rms(l.AsSpan(4410)), inRms), -1, 1);
        Assert.InRange(Db(Rms(r.AsSpan(4410)), inRms), -1, 1);
    }

    [Fact]
    public void Behind_IsDuller()
    {
        var x = Noise(44100, 2);
        var front = new Spatializer(Set); front.Aim(0, 0);
        var back = new Spatializer(Set); back.Aim(180, 0);
        var (fl, _) = Run(front, x); var (bl, _) = Run(back, x);
        double drop = 10 * Math.Log10(Brightness(fl, 4410) / Brightness(bl, 4410));
        Assert.True(drop >= 3, $"behind only {drop:F1} dB duller");
    }

    [Fact]
    public void Sweep_ThroughWrap_NoClick()
    {
        int n = 22050;
        var sine = Enumerable.Range(0, n).Select(i => 0.5f * MathF.Sin(2 * MathF.PI * 440 * i / 44100f)).ToArray();
        double still = 0;
        foreach (float az in new[] { 300f, 330f, 0f, 30f, 60f })
            foreach (float el in new[] { 0f, 60f, 89f })
            {
                var sp = new Spatializer(Set); sp.Aim(az, el);
                var (l, r) = Run(sp, sine);
                still = Math.Max(still, Math.Max(MaxStep(l, 2000), MaxStep(r, 2000)));
            }
        var moving = new Spatializer(Set);
        var (ml, mr) = Run(moving, sine, i => (300f + 120f * i / n, 0f));                 // 300 -> 60 through 0
        var tilting = new Spatializer(Set);
        var (tl, tr) = Run(tilting, sine, i => (0f, i < n / 2 ? 60f + 58f * i / (n / 2) : 118f - 58f * (i - n / 2) / (n / 2)));
        double worst = new[] { MaxStep(ml, 200), MaxStep(mr, 200), MaxStep(tl, 200), MaxStep(tr, 200) }.Max();
        Assert.True(worst <= 1.5 * still, $"moving step {worst:F4} vs still {still:F4}");
    }

    [Fact]
    public void Cost_SixteenVoices()
    {
        var voices = Enumerable.Range(0, 16).Select(i => { var s = new Spatializer(Set); s.Aim(i * 22.5f, 10); return s; }).ToArray();
        var x = Noise(44100, 3);
        foreach (var v in voices) for (int i = 0; i < 4410; i++) v.Process(x[i], out _, out _);     // warm-up (JIT)
        // the fastest of three passes: the machine is shared (the game itself may be running), and a benchmark keeps its best
        long best = long.MaxValue;
        for (int pass = 0; pass < 3; pass++)
        {
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < x.Length; i++)
                foreach (var v in voices) { if (i % Spatializer.Block == 0) v.Aim((i / 100f) % 360f, 10); v.Process(x[i], out _, out _); }
            best = Math.Min(best, sw.ElapsedMilliseconds);
        }
        Assert.True(best < 80, $"16 voices, one second of audio: {best} ms (the fastest of three)");
    }

    [Fact]
    public void Cost_SilentVoices_AreFree()
    {
        var voices = Enumerable.Range(0, 16).Select(i => { var s = new Spatializer(Set); s.Aim(i * 22.5f, 0); return s; }).ToArray();
        foreach (var v in voices) for (int i = 0; i < 4410; i++) v.Process(i < 100 ? 0.3f : 0f, out _, out _);   // a sound, then its tail dies
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < 44100; i++) foreach (var v in voices) v.Process(0f, out _, out _);
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 8, $"16 silent voices, one second of audio: {sw.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void Tail_IsKeptWhole_BeforeSilence()
    {
        var sp = new Spatializer(Set, muffle: false); sp.Aim(90, 0);
        var input = new float[400]; input[10] = 1f;
        var (l, r) = Run(sp, input);
        var hl = new float[Set.Taps]; var hr = new float[Set.Taps];
        Set.Filter(90, 0, hl, hr, out _);
        for (int k = 0; k < Set.Taps; k++) Assert.True(Math.Abs(r[10 + k] - hr[k]) < 1e-4, $"right tap {k}");
        Assert.Equal(0f, r[10 + Set.Taps + 70]);               // after the whole tail (and the delay ring), silence
    }
}
