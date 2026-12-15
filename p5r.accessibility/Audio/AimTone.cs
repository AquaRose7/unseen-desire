using System.Runtime.CompilerServices;
using NAudio.Wave;

namespace p5r.accessibility.Audio;

/// <summary>
/// The minigames' AIM TONE — P4G's reel gauge tone (Haru, 2026-10-21: "same as p4g"): one synthesized voice on the shared
/// output. A poll thread calls <see cref="Set"/> with how far the aim is from its target (0 = on it … 1 = as far as it goes)
/// and its side (−1 left … +1 right); <see cref="Off"/> fades it out. The pitch rises with the distance (260 → 1160 Hz) and a
/// pulse quickens with it; ON TARGET the pulse stops and a sub-octave joins, with a short tick as it arrives. Follows the mod
/// menu's "Minigame aim tone" (<see cref="ModSound.MinigameTone"/>). Audio-thread rules (RE_FINDINGS §67): no allocation,
/// every fade ends at exact 0, tails flushed.
/// </summary>
internal sealed class AimTone : ISampleProvider
{
    public WaveFormat WaveFormat => NavAudio.Format;

    private const float Level = 0.12f;
    private volatile bool _on, _target;
    private volatile float _dist, _side;
    private readonly object _owner = new();
    private readonly bool _preview;
    private bool _wasTarget;
    private float _phase, _subPhase, _pulsePhase, _tickPhase, _gain, _sub, _freq = 260f, _panL = 0.707f, _panR = 0.707f;
    private int _tickLeft;

    internal AimTone() => NavAudio.AddInput(this);

    /// <summary>The aim now: <paramref name="distance"/> 0 … 1 from the target, <paramref name="side"/> −1 … +1.</summary>
    internal void Set(float distance, float side, bool onTarget)
    {
        // a garbage float from the game (NaN, ±Inf) would stay in the smoothing for good and reach the shared mixer (review)
        _dist = float.IsFinite(distance) ? Math.Clamp(distance, 0f, 1f) : 1f;
        _side = float.IsFinite(side) ? Math.Clamp(side, -1f, 1f) : 0f;
        _target = onTarget;
        if (_on) return;
        _on = true;
        NavAudio.SetWant(_owner, true);
    }

    /// <summary>Fade out; the shared output is released a moment later (never from the audio thread).</summary>
    internal void Off()
    {
        if (!_on) return;
        _on = false;
        new Thread(() => { Thread.Sleep(400); if (!_on) NavAudio.SetWant(_owner, false); }) { IsBackground = true }.Start();
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public int Read(float[] buffer, int offset, int count)
    {
        int sr = WaveFormat.SampleRate, frames = count / 2;
        bool on = _on, target = _target && on;
        if (!on && _gain == 0f)
        {
            Array.Clear(buffer, offset, count);
            return count;
        }
        if (target && !_wasTarget) _tickLeft = sr * 25 / 1000;
        _wasTarget = target;

        float dist = _dist, volume = _preview ? 1f : SoundSettings.Gain(ModSound.MinigameTone);
        float wantFreq = 260f + 900f * dist;
        float pulse = target ? 0f : 5f + 13f * dist;
        float wantGain = on ? (target ? 1.4f : 1f + dist) * Level * volume : 0f;
        float wantSub = target ? 0.6f : 0f;
        float angle = (_side + 1f) * 0.25f * MathF.PI;   // 0 = left … π/2 = right
        float wantL = MathF.Cos(angle), wantR = MathF.Sin(angle);

        for (int n = 0; n < frames; n++)
        {
            _gain += (wantGain - _gain) * 0.002f;
            _sub += (wantSub - _sub) * 0.004f;
            _freq += (wantFreq - _freq) * 0.004f;
            _panL += (wantL - _panL) * 0.003f;
            _panR += (wantR - _panR) * 0.003f;

            _phase += _freq / sr;
            if (_phase >= 1f) _phase -= 1f;
            _subPhase += _freq * 0.5f / sr;
            if (_subPhase >= 1f) _subPhase -= 1f;
            float s = MathF.Sin(2f * MathF.PI * _phase) + _sub * MathF.Sin(2f * MathF.PI * _subPhase);

            float env = 1f;
            if (pulse > 0f)
            {
                _pulsePhase += pulse / sr;
                if (_pulsePhase >= 1f) _pulsePhase -= 1f;
                env = 0.15f + 0.85f * (0.5f + 0.5f * MathF.Sin(2f * MathF.PI * _pulsePhase));
            }
            float v = s * _gain * env;
            if (_tickLeft > 0)
            {
                _tickPhase += 1500f / sr;
                if (_tickPhase >= 1f) _tickPhase -= 1f;
                v += MathF.Sin(2f * MathF.PI * _tickPhase) * 0.25f * volume * (_tickLeft / (float)(sr * 25 / 1000));
                _tickLeft--;
            }
            buffer[offset + n * 2] = v * _panL;
            buffer[offset + n * 2 + 1] = v * _panR;
        }
        // a fade to silence ends at exact 0, the smoothing tails are flushed (denormals cost ~100x, RE §67)
        if (!on && _gain < 1e-5f) { _gain = 0f; _sub = 0f; _tickLeft = 0; }
        if (MathF.Abs(_sub) < 1e-6f) _sub = 0f;
        return count;
    }

    /// <summary>The mod menu's preview: a second of the tone sweeping onto its target.</summary>
    internal static float[] PreviewSamples()
    {
        var tone = new AimTone(preview: true);
        int sr = NavAudio.Format.SampleRate, block = sr / 50;
        var mono = new float[sr * 3 / 2];
        var buf = new float[block * 2];
        for (int at = 0; at + block <= mono.Length; at += block)
        {
            float t = at / (float)mono.Length;
            tone._dist = MathF.Max(0f, 1f - t * 1.6f);
            tone._target = tone._dist == 0f;
            tone._on = true;
            tone.Read(buf, 0, buf.Length);
            for (int n = 0; n < block; n++) mono[at + n] = (buf[n * 2] + buf[n * 2 + 1]) * 0.5f;
        }
        return mono;
    }

    private AimTone(bool preview) => _preview = preview;   // not on the mixer: only renders the preview
}
