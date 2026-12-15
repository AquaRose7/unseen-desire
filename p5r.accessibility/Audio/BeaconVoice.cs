using System.IO;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Audio;

/// <summary>
/// A looping mono sample for the proximity beacons. While <see cref="Playing"/>,
/// it loops the whole sample at its natural rate (no chopping/pulsing), with
/// smoothed gain + stereo pan (no clicks when it starts, stops, or pans). Shared
/// by the navigation beacons, mixed through
/// <see cref="NavAudio"/>.
/// Placed by DIRECTION (<see cref="Place"/>: azimuth clockwise from the camera's forward, elevation up): with 3D sound on
/// (<see cref="Hrtf3D"/>, the mod menu's "3D sound (HRTF)") through the measured head (<see cref="Spatializer"/>), else
/// the PAN mode: a stereo head (darkvision-wotr's model, 2026-11-26: plans\2026-11-26-big-jobs-research.md) - the far ear at most
/// <see cref="MaxIldDb"/> quieter (never silent: a silent far ear reads "inside one ear" and loses the delay), the far ear's delay on
/// the Woodworth curve, its highs shadowed by the head - and the back muffle the owner asked for (<see cref="Muffle"/>).
/// </summary>
internal enum BackMuffle { None, Strong }

internal sealed class BeaconVoice : ISampleProvider
{
    /// <summary>3D sound on (the setting, when the head file loaded): every voice goes through the head.</summary>
    public static volatile bool Hrtf3D;

    /// <summary>The pan mode's muffle behind (3D sound uses the tiny one for every voice): Strong = the beacons' and
    /// the spots' (openness 0.05 + 0.95 * front), None = the walls' and doors'.</summary>
    public BackMuffle Muffle = BackMuffle.None;

    /// <summary>Pan mode only: how far to the side a sound at 90 degrees pans (the walls' and doors' 0.9, as before).</summary>
    public float PanWidth = 1f;

    private readonly Spatializer? _spatial;
    private volatile float _tgtAz, _tgtEl;
    private bool _wasHrtf;
    public WaveFormat WaveFormat { get; }
    public volatile bool Playing;

    private readonly float[] _mono;
    private volatile int _gapFrames;     // silent frames inserted between loops (runtime-settable = tick rate)
    private int _gapLeft;

    /// <summary>Silent frames between loops = the TICK interval. Larger = slower
    /// ticks (used by the overworld beacon to encode distance).</summary>
    public int GapFrames { set => _gapFrames = Math.Max(0, value); }
    private volatile float _tgtGain, _tgtRate = 1f, _tgtOpen = 1f;
    // the pan mode's head, worked out from the pan in Set (off the audio thread: two powers and an arcsine) and glided per sample
    private volatile float _tgtL = Centre, _tgtR = Centre, _tgtItd, _tgtShadow = 1f;
    private float _gain, _rate = 1f, _open = 1f, _gL = Centre, _gR = Centre, _itd, _shadow = 1f;
    private float _shLow;                    // the far ear's head shadow: a one-pole split at ShadowCornerHz
    private readonly float _shA;
    private const float Centre = 0.70710678f;          // both ears at the centre: the constant-power middle, as before
    internal const float MaxIldDb = 12f;               // the far ear at the side: 12 dB down (a real head: 8 - 20), never silent
    private const float ShadowMaxDb = 8f, ShadowCornerHz = 1500f;   // the far ear's highs (above ~1.5 kHz) a further 8 dB down at the side
    private const float WoodworthMax = MathF.PI / 2f + 1f;          // (theta + sin theta) at 90 degrees
    private float _posF;     // fractional read position (for pitch/rate resampling)
    private float _lpState;  // one-pole low-pass state (front/back "muffle")
    private readonly float[] _hist = new float[64];   // short history for the inter-aural delay
    private int _histPos;
    // FULLY SILENT (full review, 2026-10-26: the ~45 field voices ran their per-sample work at gain 0 — the mixer was 9 % of a
    // core in the field): after this many frames with no signal in or out, every filter's memory (the 64-sample ITD history,
    // the low-pass, the HRTF's 128 taps) is empty, and the voice writes zeros without the per-sample loop.
    private int _silentRun;
    private const int QuietFrames = 4096;
    private const float MaxItd = 28f;                 // max inter-aural delay in samples (~0.6 ms)

    /// <summary>Tone openness 0..1: 1 = bright (target ahead), 0 = muffled (behind).
    /// A cheap one-pole low-pass; left at 1 it's transparent (dungeon beacons).</summary>
    public float Openness { set => _tgtOpen = Math.Clamp(value, 0f, 1f); }

    /// <summary>How much of a target is IN FRONT (1) or BEHIND (0), from Camera.Relative's "ahead" (the cosine of its angle off
    /// the view) — what every beacon muffles by. Haru, 2026-09-28: muffled "as long as the thing you targeted is behind",
    /// behind-left and behind-right too: the old blend ((ahead + 1) / 2) was clear only dead ahead, half-muffled at the side
    /// and fully muffled only dead behind. Now the whole back half is muffled and the whole front half clear, with a short
    /// blend across the sides (about 81 to 99 degrees) so a target crossing the shoulder does not click.</summary>
    public static float Front(float ahead) => Math.Clamp((ahead + 0.15f) / 0.3f, 0f, 1f);

    public BeaconVoice(WaveFormat fmt, float[] mono, int gapFrames = 0)
    {
        WaveFormat = fmt;
        // No sample supplied → synthesize a short sine "ping" so a beacon can still
        // sound (used by the door beacon, which has no WAV). Pitch is set via the
        // rate knob; a brief fade in/out avoids clicks at the loop seam.
        if (mono == null || mono.Length == 0)
        {
            int n = (int)(fmt.SampleRate * 0.15f);
            var m = new float[n];
            int fade = Math.Max(1, n / 16);
            for (int i = 0; i < n; i++)
            {
                float env = i < fade ? i / (float)fade : (i > n - fade ? (n - i) / (float)fade : 1f);
                m[i] = MathF.Sin(2f * MathF.PI * 520f * i / fmt.SampleRate) * 0.7f * env;
            }
            mono = m;
        }
        _mono = mono;
        _gapFrames = Math.Max(0, gapFrames);
        _shA = 1f - MathF.Exp(-2f * MathF.PI * ShadowCornerHz / fmt.SampleRate);
        if (NavAudio.Hrtf is { } head) _spatial = new Spatializer(head);
    }

    /// <summary>How fast gain / pan / pitch follow a new setting, per sample (0.0009 ≈ 25 ms). The wall and door tones
    /// use a slower one: their swaps were heard as cuts (Haru, 2026-09-28: "the sounds stutter and cut").</summary>
    public float Smooth = 0.0009f;

    private volatile int _restartAt = -1;
    /// <summary>Start the sample over, <paramref name="at"/> frames in, at the next read — a one-shot from the top, or voices of
    /// one sample kept out of step (the Shadow sounds).</summary>
    public void Restart(int at = 0) => _restartAt = Math.Clamp(at, 0, Math.Max(0, _mono.Length - 1));
    public int Frames => _mono.Length;

    /// <summary><paramref name="rate"/> = playback speed = PITCH (1 = natural; &gt;1 higher, &lt;1 lower).</summary>
    /// A non-finite value is taken as silence (gain), centre (pan) or natural pitch: one NaN would poison the voice for good —
    /// gain, filter and history all NaN, which the denormal flush never clears (review, 2026-10-18).
    public void Set(float gain, float pan, float rate = 1f)
    {
        _tgtGain = float.IsFinite(gain) ? gain : 0f;
        _tgtRate = float.IsFinite(rate) ? Math.Clamp(rate, 0.4f, 2.2f) : 1f;
        var (l, r, itd, shadow) = Head(float.IsFinite(pan) ? pan : 0f);
        _tgtL = l; _tgtR = r; _tgtItd = itd; _tgtShadow = shadow;
    }

    /// <summary>The pan mode's head for a pan (-1 left .. +1 right): the two ears' gains (constant power, the far ear at most
    /// <see cref="MaxIldDb"/> down), the far ear's delay in samples (signed: + = the source on the right, the LEFT ear lags; the
    /// Woodworth curve, theta + sin theta), and the gain of the far ear's highs (the head's shadow).</summary>
    internal static (float left, float right, float itd, float shadow) Head(float pan)
    {
        float p = Math.Clamp(pan, -1f, 1f), mag = MathF.Abs(p);
        float far = MathF.Pow(10f, -MaxIldDb * mag / 20f), norm = 1f / MathF.Sqrt(1f + far * far);
        float near = norm; far *= norm;
        float itd = MathF.Sign(p) * MaxItd * (MathF.Asin(mag) + mag) / WoodworthMax;
        float shadow = MathF.Pow(10f, -ShadowMaxDb * mag / 20f);
        return p >= 0f ? (far, near, itd, shadow) : (near, far, itd, shadow);
    }

    /// <summary>Gain, DIRECTION (azimuth clockwise from the camera's forward, elevation up; degrees) and pitch. In pan mode
    /// the azimuth gives today's pan (its sideways part) and the owner's muffle; elevation is heard only in 3D.</summary>
    public void Place(float gain, float azimuthDeg, float elevationDeg, float rate = 1f)
    {
        // a direction that is not a number (a camera yaw read wrong) is silence, never "straight ahead" — and must not reach
        // the HRTF lookup, whose index it would break on the audio thread (review, 2026-10-18)
        if (!float.IsFinite(azimuthDeg) || !float.IsFinite(elevationDeg)) { gain = 0f; azimuthDeg = elevationDeg = 0f; }
        float rad = azimuthDeg * MathF.PI / 180f;
        _tgtOpen = Muffle == BackMuffle.Strong ? Math.Clamp(0.05f + 0.95f * Front(MathF.Cos(rad)), 0f, 1f) : 1f;
        _tgtAz = azimuthDeg; _tgtEl = elevationDeg;
        Set(gain, MathF.Sin(rad) * PanWidth, rate);
    }

    /// <summary>Back to silence with nothing held — called by <see cref="NavAudio"/> only while NO output runs (as it starts one),
    /// so no audio thread reads it: a fade the last stop froze must not play on under the next sound.</summary>
    internal void Cut()
    {
        _gain = 0f;
        _lpState = 0f;
        _shLow = 0f;
        Array.Clear(_hist);
        _spatial?.Reset();
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int frames = count / 2;
        bool hrtf = Hrtf3D && _spatial != null;
        if (hrtf != _wasHrtf) { _wasHrtf = hrtf; _spatial?.Reset(); }
        if (hrtf) _spatial!.Aim(_tgtAz, _tgtEl);
        float smooth = Smooth;
        int restart = _restartAt;
        if (restart >= 0) { _posF = restart; _gapLeft = 0; _restartAt = -1; }
        bool silentTarget = !Playing || _tgtGain == 0f;
        if (restart < 0 && silentTarget && _gain == 0f && _silentRun >= QuietFrames)
        {
            _gL = _tgtL; _gR = _tgtR; _itd = _tgtItd; _shadow = _tgtShadow;   // where the smoothing would have arrived
            _rate = _tgtRate; _open = _tgtOpen; _lpState = 0f; _shLow = 0f;
            Array.Clear(buffer, offset, frames * 2);
            return count;
        }
        for (int n = 0; n < frames; n++)
        {
            float target = Playing ? _tgtGain : 0f;
            _gain += (target - _gain) * smooth;
            // A fade to silence must END: the walls' and doors' voices stay Playing at gain 0, and a gain that only tends to 0
            // kept them computing forever — in 3D never skipped as silent, and sinking into denormals (+11 % of a core live,
            // 2026-10-17)
            if (target == 0f && _gain < 1e-5f) _gain = 0f;
            _gL += (_tgtL - _gL) * smooth;
            _gR += (_tgtR - _gR) * smooth;
            _itd += (_tgtItd - _itd) * smooth;
            _shadow += (_tgtShadow - _shadow) * smooth;
            _rate += (_tgtRate - _rate) * smooth;
            _open += (_tgtOpen - _open) * smooth;
            // arrived: snap, or the last step sinks into denormals (100× the cost) and stays there (full review)
            if (MathF.Abs(_tgtL - _gL) < 1e-6f) _gL = _tgtL;
            if (MathF.Abs(_tgtR - _gR) < 1e-6f) _gR = _tgtR;
            if (MathF.Abs(_tgtItd - _itd) < 1e-5f) _itd = _tgtItd;
            if (MathF.Abs(_tgtShadow - _shadow) < 1e-6f) _shadow = _tgtShadow;
            if (MathF.Abs(_tgtRate - _rate) < 1e-6f) _rate = _tgtRate;
            if (MathF.Abs(_tgtOpen - _open) < 1e-6f) _open = _tgtOpen;

            float s = 0f;
            if (_mono.Length > 0 && (Playing || _gain > 1e-4f))
            {
                if (_gapLeft > 0) { _gapLeft--; s = 0f; }   // silent gap between loops
                else
                {
                    int i0 = (int)_posF; if (i0 >= _mono.Length) i0 = 0;
                    int i1 = i0 + 1 < _mono.Length ? i0 + 1 : 0;
                    float frac = _posF - (int)_posF;
                    s = (_mono[i0] + (_mono[i1] - _mono[i0]) * frac) * _gain;   // pitch = resample by _rate
                    _posF += _rate > 0f ? _rate : 1f;
                    if (_posF >= _mono.Length) { _posF -= _mono.Length; _gapLeft = _gapFrames; }   // loop + start gap
                }
            }
            else { _posF = 0; _gapLeft = 0; }

            if (hrtf)
            {
                _spatial!.Process(s, out buffer[offset + n * 2], out buffer[offset + n * 2 + 1]);
                continue;
            }

            // One-pole low-pass: a≈1 passes everything (bright), small a muffles.
            float a = 0.08f + 0.92f * _open;
            _lpState += a * (s - _lpState);
            if (MathF.Abs(_lpState) < 1e-15f) _lpState = 0f;   // a dying tail must not turn into denormals
            s = _lpState;

            // Inter-aural time delay (ITD): the ear FARTHER from the source hears it a fraction of a ms later — the cue that
            // makes direction feel 3D, not just "panned" (Head: the Woodworth curve). The far ear's highs are shadowed by the head.
            int size = _hist.Length;
            _hist[_histPos] = s;
            float d = MathF.Abs(_itd);
            int di = (int)d; float df = d - di;
            int j0 = ((_histPos - di) % size + size) % size;
            int j1 = ((j0 - 1) % size + size) % size;
            float delayed = _hist[j0] + (_hist[j1] - _hist[j0]) * df;
            _histPos = (_histPos + 1) % size;
            _shLow += _shA * (delayed - _shLow);
            if (MathF.Abs(_shLow) < 1e-15f) _shLow = 0f;          // a dying tail must not turn into denormals
            float far = _shLow + (delayed - _shLow) * _shadow;

            float lSig = _itd > 0f ? far : s;   // source on the right → left ear lags
            float rSig = _itd < 0f ? far : s;   // source on the left  → right ear lags
            buffer[offset + n * 2]     = lSig * _gL;
            buffer[offset + n * 2 + 1] = rSig * _gR;
        }
        _silentRun = silentTarget && _gain == 0f && (!Playing || _tgtGain == 0f) ? Math.Min(_silentRun + frames, QuietFrames) : 0;
        return count;
    }

    /// <summary>
    /// Load a WAV from database/sounds, downmix to mono at the mixer rate.
    /// Handles the path quirk (database is in the nested "Persona 5 Royal Access"
    /// subfolder, not under the game-exe CurrentDirectory).
    /// </summary>
    public static bool TryLoadMono(string fileName, out float[] mono)
    {
        mono = Array.Empty<float>();
        try
        {
            // RELEASE: bundled flat in the mod folder. DEV: database/sounds.
            string path = DataPath(fileName, "sounds");
            // a release keeps its sounds locked in sounds.pak (Audio\SoundPack); a loose file (the developer's) wins
            WaveStream reader;
            if (File.Exists(path)) reader = new AudioFileReader(path);
            else if (SoundPack.TryGet(fileName, out var wav)) reader = new WaveFileReader(new MemoryStream(wav));
            else { Log($"[Beacon] {fileName} not found (tried: {path} and the sound pack)"); return false; }
            using var _ = reader;
            ISampleProvider sp = reader is AudioFileReader afr ? afr : reader.ToSampleProvider();
            if (sp.WaveFormat.SampleRate != NavAudio.Format.SampleRate)
                sp = new WdlResamplingSampleProvider(sp, NavAudio.Format.SampleRate);
            int ch = sp.WaveFormat.Channels;

            var all = new List<float>();
            var buf = new float[8192];
            int n;
            while ((n = sp.Read(buf, 0, buf.Length)) > 0)
                for (int i = 0; i < n; i++) all.Add(buf[i]);

            int frames = all.Count / ch;
            var m = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float a = 0; for (int c = 0; c < ch; c++) a += all[i * ch + c];
                m[i] = a / ch;
            }
            mono = m;
            Log($"[Beacon] loaded {fileName} ({frames} frames, {frames / (float)NavAudio.Format.SampleRate:F2}s)");
            return m.Length > 0;
        }
        catch (Exception ex) { Log($"[Beacon] load error {fileName}: {ex.GetType().Name}: {ex.Message}"); return false; }
    }
}
