namespace p5r.accessibility.Audio;

/// <summary>
/// THE MOD MENU'S OWN SOUNDS (Haru, 2026-11-24: "now in the mod menu when we open it, close it, turn something on or off we don't have any sound
/// for these ... in the game style, P5 style is based on papers, papercut and chains"), made by the mod itself (no file):
///   OPEN   a paper swish sweeping UP and a short rattle of chain links;
///   CLOSE  a paper swish sweeping DOWN and one low link;
///   ON     a papercut snip (two quick sharp cuts) and a bright latch link;
///   OFF    a dull snip and a low link;
///   ENTER  a sub menu (a section, Help, a Help branch): a page turned - lifted, laid down - and a light link (Haru, 2026-11-24, after hearing
///          the four: "a sound for when you enter a sub menu and when you move the choice between the choiced settings");
///   CHOICE a choice row moved: a card flicked and a short link, higher to the right (the next choice), lower to the left;
///   BACK   out of a sub menu (Haru, 2026-11-24: "a sound for when you enter a submenu and go back"): the page turned back - laid down, then a
///          short lift - and a lower link.
///   UPDATE a new version (Haru, 2026-12-05: "a chain like sound with paper cuts"; the title's notice and Check for updates): two papercuts, a
///          paper swish up, then three links rising, ringing longer than the menu's - a chime.
/// The swish is noise through a band filter whose centre sweeps; a link is metal's partials (1, 2.76, 5.40, 8.93 - a struck bar) that die fast, after
/// a two-millisecond click. All four follow the mod menu's "Mod menu sounds" row (<see cref="ModSound.MenuSounds"/>).
/// </summary>
internal static class MenuSounds
{
    private const float Gain = 0.45f;   // as the row step (UiSounds.Item); its row's volume scales it

    internal static readonly OneShot? Open = OneShot.FromSamples(OpenSamples(), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? Close = OneShot.FromSamples(CloseSamples(), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? On = OneShot.FromSamples(OnSamples(), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? Off = OneShot.FromSamples(OffSamples(), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? Enter = OneShot.FromSamples(EnterSamples(), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? Back = OneShot.FromSamples(BackSamples(), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? Update = OneShot.FromSamples(UpdateSamples(), Gain, ModSound.MenuSounds);

    /// <summary>THE CHASE IS OVER (ChaseWatch; Haru, 2026-11-25: "a chain sound ... when no Shadows chase you"): links falling free, each lower,
    /// and a soft settle - its own Sounds row, "Lost you sound".</summary>
    internal static readonly OneShot? ChaseLost = OneShot.FromSamples(ChaseLostSamples(), 0.6f, ModSound.ChaseLost);

    internal static float[] ChaseLostSamples()
    {
        var s = new float[Ms(620)];
        float[] f = { 2900f, 2550f, 2250f, 1950f, 1700f, 1450f };
        int[] at = { 0, 55, 105, 160, 225, 300 };
        for (int k = 0; k < f.Length; k++) Link(s, Ms(at[k]), f[k], 0.34f - k * 0.035f, 70f + k * 10f);
        Swish(s, Ms(280), Ms(160), 2400f, 900f, 0.22f, 71);   // the chain settling
        return Finish(s);
    }
    /// <summary>YOU, in the top-down map cursor (SpotSounds' SpotKind.You; Haru, 2026-11-25): where Joker stands, heard from the cursor - two knocks on
    /// wood, the second higher, unlike every metal link and paper here; its own Sounds row, "You in the map cursor".</summary>
    internal static float[] YouSamples()
    {
        var s = new float[Ms(300)];
        Knock(s, 0, 660f, 0.5f);
        Knock(s, Ms(120), 880f, 0.45f);
        return Finish(s);
    }

    /// <summary>The knocks once, from no place (the map cursor brought back onto Joker by its Player row); the gain is SpotSounds.YouGain's.</summary>
    internal static readonly OneShot? You = OneShot.FromSamples(YouSamples(), 0.5f, ModSound.CursorYou);

    /// <summary>A knock on wood: a 1.5 ms click, then a marimba bar's partials (1, 3.98, 9.1) dying in ~35 ms.</summary>
    private static void Knock(float[] s, int at, float f, float level)
    {
        float[] ratio = { 1f, 3.98f, 9.1f }, amp = { 1f, 0.3f, 0.1f };
        uint r = (uint)f + 11;
        int n = Ms(160);
        for (int i = 0; i < n && at + i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float v = 0f;
            for (int k = 0; k < ratio.Length; k++) v += amp[k] * MathF.Sin(2f * MathF.PI * f * ratio[k] * t) * MathF.Exp(-t * 1000f / 35f * (1f + k));
            if (t < 0.0015f) v += Noise(ref r) * (1f - t / 0.0015f) * 0.6f;
            s[at + i] += v * level;
        }
    }

    internal static readonly OneShot? ChoiceNext = OneShot.FromSamples(ChoiceSamples(+1), Gain, ModSound.MenuSounds);
    internal static readonly OneShot? ChoicePrevious = OneShot.FromSamples(ChoiceSamples(-1), Gain, ModSound.MenuSounds);

    /// <summary>The choice sound for a move to the right (+1) or the left (-1).</summary>
    internal static OneShot? Choice(int dir) => dir < 0 ? ChoicePrevious : ChoiceNext;

    private static int Rate => NavAudio.Format.SampleRate;

    internal static float[] OpenSamples()
    {
        var s = new float[Ms(340)];
        Swish(s, 0, Ms(180), 1100f, 5200f, 0.55f, 17);
        Link(s, Ms(120), 2400f, 0.35f, 55f);
        Link(s, Ms(155), 2050f, 0.30f, 60f);
        Link(s, Ms(185), 2700f, 0.28f, 70f);
        return Finish(s);
    }

    internal static float[] CloseSamples()
    {
        var s = new float[Ms(300)];
        Swish(s, 0, Ms(160), 5000f, 1000f, 0.5f, 23);
        Link(s, Ms(115), 1500f, 0.35f, 45f);
        Link(s, Ms(150), 1250f, 0.22f, 40f);
        return Finish(s);
    }

    internal static float[] OnSamples()
    {
        var s = new float[Ms(170)];
        Snip(s, 0, Ms(7), 0.45f, true, 31);
        Snip(s, Ms(18), Ms(9), 0.6f, true, 37);
        Link(s, Ms(30), 3100f, 0.32f, 70f);
        return Finish(s);
    }

    internal static float[] OffSamples()
    {
        var s = new float[Ms(160)];
        Snip(s, 0, Ms(12), 0.55f, false, 41);
        Link(s, Ms(16), 1300f, 0.33f, 55f);
        return Finish(s);
    }

    internal static float[] EnterSamples()
    {
        var s = new float[Ms(230)];
        Swish(s, 0, Ms(75), 1800f, 4600f, 0.45f, 43);         // the page lifted
        Swish(s, Ms(60), Ms(65), 3600f, 1700f, 0.35f, 47);    // and laid down
        Link(s, Ms(105), 2900f, 0.2f, 45f);
        return Finish(s);
    }

    internal static float[] BackSamples()
    {
        var s = new float[Ms(230)];
        Swish(s, 0, Ms(75), 4400f, 1600f, 0.45f, 61);         // the page laid back
        Swish(s, Ms(60), Ms(55), 1500f, 3000f, 0.25f, 67);    // a short lift as it settles
        Link(s, Ms(100), 2000f, 0.2f, 45f);
        return Finish(s);
    }

    internal static float[] UpdateSamples()
    {
        var s = new float[Ms(1250)];
        Snip(s, 0, Ms(8), 0.5f, true, 71);
        Snip(s, Ms(40), Ms(8), 0.55f, true, 73);
        Swish(s, Ms(60), Ms(170), 1400f, 5600f, 0.4f, 79);
        Link(s, Ms(160), 2200f, 0.34f, 130f);
        Link(s, Ms(270), 2750f, 0.36f, 140f);
        Link(s, Ms(380), 3300f, 0.42f, 210f);
        return Finish(s);
    }

    internal static float[] ChoiceSamples(int dir)
    {
        var s = new float[Ms(150)];
        Snip(s, 0, Ms(5), 0.5f, true, dir < 0 ? 53u : 59u);
        Link(s, Ms(8), dir < 0 ? 2000f : 2600f, 0.28f, 35f);
        return Finish(s);
    }

    /// <summary>The menu row's preview: the sounds as they come - open, into a sub menu, a choice right and left, on, off, back out, close - half
    /// a second apart.</summary>
    internal static float[] PreviewSamples()
    {
        var parts = new[] { OpenSamples(), EnterSamples(), ChoiceSamples(+1), ChoiceSamples(-1), OnSamples(), OffSamples(), BackSamples(), CloseSamples(), UpdateSamples() };
        int gap = Ms(500);
        var all = new float[gap * (parts.Length - 1) + parts[^1].Length];
        for (int k = 0; k < parts.Length; k++)
            for (int i = 0; i < parts[k].Length && k * gap + i < all.Length; i++) all[k * gap + i] += parts[k][i];
        return all;
    }

    private static int Ms(int ms) => Rate * ms / 1000;

    /// <summary>A paper swish: noise through a band filter whose centre sweeps from <paramref name="f0"/> to <paramref name="f1"/>, its grain
    /// (the paper's rustle) a slow random wobble of the level.</summary>
    private static void Swish(float[] s, int at, int n, float f0, float f1, float level, uint seed)
    {
        uint r = seed * 2654435761u + 1;
        float x1 = 0, x2 = 0, y1 = 0, y2 = 0, grain = 1f;
        for (int i = 0; i < n && at + i < s.Length; i++)
        {
            float t = i / (float)n;
            float f = f0 * MathF.Pow(f1 / f0, t);
            float w = 2f * MathF.PI * f / Rate, q = 1.6f;
            float alpha = MathF.Sin(w) / (2f * q), cos = MathF.Cos(w), a0 = 1f + alpha;
            float x = Noise(ref r);
            float y = (alpha * x - alpha * x2 + 2f * cos * y1 - (1f - alpha) * y2) / a0;
            (x2, x1, y2, y1) = (x1, x, y1, y);
            if ((i & 63) == 0) grain = 0.65f + 0.35f * (Noise(ref r) * 0.5f + 0.5f);
            float env = MathF.Min(1f, t / 0.12f) * MathF.Pow(1f - t, 1.6f);
            s[at + i] += y * env * grain * level * 3f;
        }
    }

    /// <summary>A papercut: a burst of noise a few milliseconds long, bright (high-passed) or dull (low-passed).</summary>
    private static void Snip(float[] s, int at, int n, float level, bool bright, uint seed)
    {
        uint r = seed * 2654435761u + 7;
        float prevX = 0, y = 0;
        for (int i = 0; i < n && at + i < s.Length; i++)
        {
            float x = Noise(ref r);
            y = bright ? 0.82f * (y + x - prevX) : y + 0.25f * (x - y);
            prevX = x;
            float t = i / (float)n;
            s[at + i] += y * MathF.Exp(-t * 4f) * level * (bright ? 1.4f : 2.2f);
        }
    }

    /// <summary>One chain link struck: a 2 ms click, then metal's partials dying away over ~<paramref name="decayMs"/>.</summary>
    private static void Link(float[] s, int at, float f, float level, float decayMs)
    {
        float[] ratio = { 1f, 2.756f, 5.404f, 8.933f }, amp = { 1f, 0.55f, 0.3f, 0.15f };
        uint r = (uint)(f * 13) + 3;
        int n = Ms((int)(decayMs * 4));
        for (int i = 0; i < n && at + i < s.Length; i++)
        {
            float t = i / (float)Rate;
            float v = 0f;
            for (int k = 0; k < ratio.Length; k++)
                v += amp[k] * MathF.Sin(2f * MathF.PI * f * ratio[k] * t) * MathF.Exp(-t * 1000f / decayMs * (1f + k * 0.6f));
            if (t < 0.002f) v += Noise(ref r) * (1f - t / 0.002f) * 0.8f;
            s[at + i] += v * level;
        }
    }

    private static float Noise(ref uint r)
    {
        r ^= r << 13; r ^= r >> 17; r ^= r << 5;
        return (r & 0xFFFFFF) / (float)0x800000 - 1f;
    }

    /// <summary>Peak to 0.9, a 3 ms fade at the end, the last sample exactly 0 (the audio thread's rule).</summary>
    private static float[] Finish(float[] s)
    {
        float peak = 0f;
        foreach (float v in s) peak = MathF.Max(peak, MathF.Abs(v));
        if (peak > 0f) for (int i = 0; i < s.Length; i++) s[i] *= 0.9f / peak;
        int fade = Math.Min(s.Length, Ms(3));
        for (int i = 0; i < fade; i++) s[s.Length - 1 - i] *= i / (float)fade;
        s[^1] = 0f;
        return s;
    }
}
