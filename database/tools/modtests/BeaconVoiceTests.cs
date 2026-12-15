using p5r.accessibility.Audio;
using Xunit;

namespace modtests;

// One class: these tests flip the static BeaconVoice.Hrtf3D, and xunit runs a class's tests one after another.
public class BeaconVoiceTests
{
    private static float[] Noise(int n)
    {
        var rng = new Random(5);
        return Enumerable.Range(0, n).Select(_ => (float)(rng.NextDouble() * 2 - 1) * 0.5f).ToArray();
    }

    private static float[] Render(BeaconVoice v, int frames)
    {
        var buf = new float[frames * 2];
        v.Read(buf, 0, buf.Length);
        return buf;
    }

    private static double Rms(float[] stereo, int ear, int fromFrame)
    {
        double s = 0; int n = 0;
        for (int i = fromFrame; i < stereo.Length / 2; i++) { s += stereo[i * 2 + ear] * (double)stereo[i * 2 + ear]; n++; }
        return Math.Sqrt(s / n);
    }

    [Fact]
    public void AFadeTheOutputFroze_IsGoneAfterCut()
    {
        // Haru, 2026-10-20: the list-end knock came "like the wall sounds played for a tiny bit with it" — the walls were told to
        // stop and the output stopped before their fade ran; the next sound's output played the rest of it. Cut = silence.
        BeaconVoice.Hrtf3D = false;
        BeaconVoice Faded()
        {
            var v = new BeaconVoice(NavAudio.Format, Noise(20000)) { Playing = true, Smooth = 0.00015f };
            v.Set(0.8f, 0f);
            Render(v, 44100);                               // faded in
            v.Playing = false;                              // told to stop … and the output stops here: no Read ran the fade
            return v;
        }
        Assert.True(Rms(Render(Faded(), 4096), 0, 0) > 0.05);   // without the cut the frozen fade plays on (the bug)
        var cut = Faded();
        cut.Cut();                                          // the output starts again
        Assert.All(Render(cut, 4096), x => Assert.Equal(0f, x));
    }

    [Fact]
    public void PanMode_Place_EqualsOldSet()
    {
        BeaconVoice.Hrtf3D = false;
        var mono = Noise(20000);
        foreach (float az in new[] { 0f, 60f, 135f, 270f })
        {
            float rad = az * MathF.PI / 180f;
            var old = new BeaconVoice(NavAudio.Format, mono) { Playing = true };
            old.Openness = 0.05f + 0.95f * BeaconVoice.Front(MathF.Cos(rad));
            old.Set(0.8f, MathF.Sin(rad));
            var now = new BeaconVoice(NavAudio.Format, mono) { Playing = true, Muffle = BackMuffle.Strong };
            now.Place(0.8f, az, 0f);
            var a = Render(old, 8192); var b = Render(now, 8192);
            for (int i = 0; i < a.Length; i++) Assert.True(a[i] == b[i], $"az {az}, sample {i}: {a[i]} vs {b[i]}");
        }
    }

    [Fact]
    public void PlayingAtZeroGain_FadesToExactSilence()
    {
        // the wall and door voices stay Playing with a target gain of 0: once the fade is over they must give EXACT zeros,
        // or the 3D path never skips them and their dying gain sinks into denormals (+11 % of a core live, 2026-10-17)
        NavAudio.Hrtf = HrtfSet.Load(TestPaths.Grid);
        foreach (bool hrtf in new[] { false, true })
        {
            BeaconVoice.Hrtf3D = hrtf;
            try
            {
                var v = new BeaconVoice(NavAudio.Format, Noise(20000)) { Playing = true, Smooth = 0.00015f };
                v.Place(0.3f, 45f, 0f);
                Render(v, 4410);
                v.Place(0f, 45f, 0f);
                var y = Render(v, 88200);                       // two seconds: the walls' slow fade reaches 1e-5 of 0.3 in ~1.56 s
                for (int i = 77175 * 2; i < y.Length; i++) Assert.True(y[i] == 0f, $"3D {hrtf}: sample {i / 2} is {y[i]}");
            }
            finally { BeaconVoice.Hrtf3D = false; }
        }
    }

    [Fact]
    public void ASilentVoice_WritesZerosWithoutItsLoop_AndSoundsAgainWhenTold()
    {
        // full review 2026-10-26: the field's ~45 voices ran their per-sample work at gain 0 (the mixer, 9 % of a core); once
        // quiet past every filter's memory a voice writes zeros at once — and must still sound the moment it is placed again
        NavAudio.Hrtf = HrtfSet.Load(TestPaths.Grid);
        foreach (bool hrtf in new[] { false, true })
        {
            BeaconVoice.Hrtf3D = hrtf;
            try
            {
                var v = new BeaconVoice(NavAudio.Format, Noise(20000)) { Playing = true, Smooth = 0.00015f };
                v.Place(0.3f, 45f, 0f);
                Render(v, 4410);
                v.Place(0f, 45f, 0f);
                Render(v, 88200);                               // faded out and quiet
                var silent = new float[8192];
                Array.Fill(silent, 1f);                         // what the mixer's buffer held before
                v.Read(silent, 0, silent.Length);
                Assert.All(silent, x => Assert.Equal(0f, x));   // the fast path clears the buffer itself
                v.Place(0.3f, -45f, 0f);
                Assert.True(Rms(Render(v, 44100), 0, 22050) > 0.01, $"3D {hrtf}: the voice did not come back");
            }
            finally { BeaconVoice.Hrtf3D = false; }
        }
    }

    // review 2026-10-18: one NaN gain poisoned a voice for good (NaN in its gain, filter and history; the denormal flush never
    // clears NaN), and a NaN azimuth reached the HRTF lookup, which could throw on the audio thread and stop ALL mod sound
    [Fact]
    public void NonFiniteValues_NeitherThrowNorPoisonTheVoice()
    {
        NavAudio.Hrtf = HrtfSet.Load(TestPaths.Grid);
        foreach (bool hrtf in new[] { false, true })
        {
            BeaconVoice.Hrtf3D = hrtf;
            try
            {
                var v = new BeaconVoice(NavAudio.Format, Noise(20000)) { Playing = true };
                v.Place(float.NaN, float.NaN, float.NaN);
                var bad = Render(v, 4410);
                Assert.All(bad, s => Assert.True(float.IsFinite(s), $"3D {hrtf}: a non-finite sample"));
                v.Place(0.5f, float.PositiveInfinity, 0f);
                Render(v, 2205);
                v.Place(0.5f, 30f, 0f);                          // good values again: the voice must sound
                var good = Render(v, 22050);
                Assert.All(good, s => Assert.True(float.IsFinite(s), $"3D {hrtf}: a non-finite sample after recovery"));
                Assert.True(Rms(good, 0, 11025) + Rms(good, 1, 11025) > 0.01, $"3D {hrtf}: silent after a NaN");
            }
            finally { BeaconVoice.Hrtf3D = false; }
        }
    }

    [Fact]
    public void HrtfMode_Right_NotHardPanned()
    {
        NavAudio.Hrtf = HrtfSet.Load(TestPaths.Grid);
        BeaconVoice.Hrtf3D = true;
        try
        {
            var v = new BeaconVoice(NavAudio.Format, Noise(20000)) { Playing = true, Muffle = BackMuffle.Strong };
            v.Place(0.8f, 90f, 0f);
            var y = Render(v, 22050);
            double l = Rms(y, 0, 4410), r = Rms(y, 1, 4410);
            Assert.True(r > l, $"right {r} left {l}");
            Assert.True(l > 0.01 * r, $"left {l} is silent next to right {r}: hard panned");
        }
        finally { BeaconVoice.Hrtf3D = false; }
    }

    [Fact]
    public void PanMode_Side_FarEarQuieter_NeverSilent()
    {
        // darkvision's head (2026-11-26): the far ear at most 12 dB down; the old sin / cos law left it silent at the side
        BeaconVoice.Hrtf3D = false;
        var v = new BeaconVoice(NavAudio.Format, Noise(20000)) { Playing = true };
        v.Place(0.8f, 90f, 0f);
        var y = Render(v, 22050);
        double l = Rms(y, 0, 4410), r = Rms(y, 1, 4410);
        Assert.True(r > 2.5 * l, $"right {r} left {l}: not to the right");
        Assert.True(l > 0.12 * r, $"left {l} next to right {r}: the far ear is too quiet");
    }

    [Fact]
    public void PanMode_Head_CentreIsTheOldMiddle_SideIsCapped()
    {
        var (l, r, itd, shadow) = BeaconVoice.Head(0f);
        Assert.Equal(0.7071f, l, 3); Assert.Equal(0.7071f, r, 3); Assert.Equal(0f, itd); Assert.Equal(1f, shadow);
        (l, r, itd, _) = BeaconVoice.Head(1f);
        Assert.Equal(-BeaconVoice.MaxIldDb, 20f * MathF.Log10(l / r), 2);
        Assert.Equal(1f, l * l + r * r, 3);          // constant power
        Assert.True(itd > 27f && itd <= 28f);        // the left ear lags its full delay
        (l, r, itd, _) = BeaconVoice.Head(-1f);
        Assert.True(l > r && itd < -27f);
    }
}
