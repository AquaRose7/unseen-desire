using p5r.accessibility.Audio;
using Xunit;

namespace modtests;

public class HrtfTests
{
    private static readonly HrtfSet Set = HrtfSet.Load(TestPaths.Grid)!;

    private static (float[] Left, float[] Right, float Itd) F(float az, float el)
    {
        var l = new float[Set.Taps]; var r = new float[Set.Taps];
        Set.Filter(az, el, l, r, out float itd);
        return (l, r, itd);
    }

    private static double Power(float[] h) => h.Sum(v => (double)v * v);

    private static void Same(float[] a, float[] b, double tol)
    {
        Assert.Equal(a.Length, b.Length);
        for (int i = 0; i < a.Length; i++) Assert.True(Math.Abs(a[i] - b[i]) <= tol, $"tap {i}: {a[i]} vs {b[i]}");
    }

    [Fact]
    public void Load_ReadsHeader()
    {
        Assert.NotNull(Set);
        Assert.Equal(128, Set.Taps);
        Assert.Equal(44100, Set.SampleRate);
    }

    [Fact]
    public void Load_BadHeader_ReturnsNull()
    {
        string p = Path.GetTempFileName();
        try { File.WriteAllBytes(p, new byte[40]); Assert.Null(HrtfSet.Load(p)); }
        finally { File.Delete(p); }
    }

    [Fact]
    public void Load_MissingFile_ReturnsNull() => Assert.Null(HrtfSet.Load(Path.Combine(Path.GetTempPath(), "no-such-head.p5rh")));

    [Fact]
    public void Filter_OnGridPoint_EqualsRecord()
    {
        // az 45 el 0 = row (0 - -60) / 5 = 12, column 45 / 5 = 9; a record = itd, 128 left, 128 right (floats)
        byte[] b = File.ReadAllBytes(TestPaths.Grid);
        int rec = (12 * 72 + 9) * 257;
        float At(int i) => BitConverter.ToSingle(b, 36 + (rec + i) * 4);
        var (l, r, itd) = F(45, 0);
        Assert.Equal(At(0), itd, 6);
        Same(l, Enumerable.Range(1, 128).Select(At).ToArray(), 1e-6);
        Same(r, Enumerable.Range(129, 128).Select(At).ToArray(), 1e-6);
    }

    [Fact]
    public void Filter_Front_HalfPowerPerEar()
    {
        var (l, r, _) = F(0, 0);
        Assert.InRange(Power(l), 0.47, 0.53);
        Assert.InRange(Power(r), 0.47, 0.53);
    }

    [Fact]
    public void Filter_Right_RightEarLouder()
    {
        var (l, r, itd) = F(90, 0);
        Assert.True(Power(r) > 4 * Power(l), $"right {Power(r)} left {Power(l)}");
        Assert.True(itd < -20, $"itd {itd}");          // the LEFT ear hears it later: negative
    }

    [Fact]
    public void Filter_Midway_IsAverage()
    {
        var a = F(0, 0); var b = F(5, 0); var m = F(2.5f, 0);
        Same(m.Left, a.Left.Zip(b.Left, (x, y) => (x + y) / 2).ToArray(), 1e-6);
        Same(m.Right, a.Right.Zip(b.Right, (x, y) => (x + y) / 2).ToArray(), 1e-6);
        Assert.Equal((a.Itd + b.Itd) / 2, m.Itd, 4);
    }

    [Fact]
    public void Filter_AzimuthWraps()
    {
        var a = F(-1, 10); var b = F(359, 10);
        Same(a.Left, b.Left, 1e-6); Same(a.Right, b.Right, 1e-6);
    }

    [Fact]
    public void Filter_ElevationClamped()
    {
        Same(F(30, -80).Left, F(30, -60).Left, 1e-6);
        Same(F(30, 95).Right, F(30, 90).Right, 1e-6);
    }
}
