namespace p5r.accessibility.Audio;

/// <summary>
/// The minigames' CUE — a short bright chime the mod makes itself (no file): the batting swing moment, placed early enough
/// that a press made when it is heard lands on time (P4G's bug-catching cue), and the fishing bite (P4G's bite chime: speech is
/// too slow for the moment), the cast's moment; and a soft TICK when the fishing arrow points at a fish. Follows the mod menu's
/// "Minigame cue" (<see cref="ModSound.MinigameCue"/>).
/// </summary>
internal static class MinigameCue
{
    /// <summary>30 ms of 880 Hz, a 2 ms attack and a fast decay — a soft wooden tick, well under the chime.</summary>
    internal static float[] TickSamples()
    {
        int sr = NavAudio.Format.SampleRate, n = sr * 30 / 1000, attack = sr * 2 / 1000;
        var mono = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = (i < attack ? i / (float)attack : 1f) * MathF.Exp(-t * 120f);
            mono[i] = env * MathF.Sin(2f * MathF.PI * 880f * t) * 0.45f;
        }
        mono[n - 1] = 0f;
        return mono;
    }

    internal static readonly OneShot? Tick = OneShot.FromSamples(TickSamples(), 1f, ModSound.MinigameCue);

    /// <summary>90 ms: 1320 Hz and its fifth, a 4 ms attack and a quick decay — short, so it marks a moment.</summary>
    internal static float[] Samples()
    {
        int sr = NavAudio.Format.SampleRate, n = sr * 90 / 1000, attack = sr * 4 / 1000;
        var mono = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr;
            float env = (i < attack ? i / (float)attack : 1f) * MathF.Exp(-t * 38f);
            mono[i] = env * (MathF.Sin(2f * MathF.PI * 1320f * t) + 0.5f * MathF.Sin(2f * MathF.PI * 1980f * t)) * 0.6f;
        }
        mono[n - 1] = 0f;
        return mono;
    }

    internal static readonly OneShot? Cue = OneShot.FromSamples(Samples(), 1f, ModSound.MinigameCue);

    /// <summary>The MISS (the retro games' wrong key / out of time, Haru: "make the fail a sound not text"): 220 ms of two low
    /// tones a semitone apart, falling a fourth, with their third harmonic — a short buzz well under the chime. Its own row,
    /// "Minigame miss sound" (<see cref="ModSound.MinigameMiss"/>).</summary>
    internal static float[] MissSamples()
    {
        int sr = NavAudio.Format.SampleRate, n = sr * 220 / 1000, attack = sr * 5 / 1000;
        var mono = new float[n];
        double phaseA = 0, phaseB = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr, fall = 1f - 0.25f * (i / (float)n);
            phaseA += 2 * Math.PI * 196.0 * fall / sr;
            phaseB += 2 * Math.PI * 207.7 * fall / sr;
            float env = (i < attack ? i / (float)attack : 1f) * MathF.Exp(-t * 11f);
            float a = (float)(Math.Sin(phaseA) + Math.Sin(3 * phaseA) / 3), b = (float)(Math.Sin(phaseB) + Math.Sin(3 * phaseB) / 3);
            mono[i] = env * (a + b) * 0.32f;
        }
        mono[n - 1] = 0f;
        return mono;
    }

    internal static readonly OneShot? Miss = OneShot.FromSamples(MissSamples(), 1f, ModSound.MinigameMiss);
}
