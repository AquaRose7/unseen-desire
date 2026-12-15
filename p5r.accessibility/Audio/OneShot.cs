using NAudio.Wave;

namespace p5r.accessibility.Audio;

/// <summary>
/// A short UI sound played once per trigger (the list keys: category flip, item step). One
/// voice per sample on the shared <see cref="NavAudio"/> output; a new trigger restarts the
/// sample from the top. Loaded once at startup; silent if the file is missing.
/// With a <see cref="ModSound"/> it follows that sound's volume and on / off in the mod menu.
/// </summary>
internal sealed class OneShot : ISampleProvider
{
    public WaveFormat WaveFormat { get; }
    private readonly float[] _mono;
    private readonly float _gain;
    private readonly ModSound? _sound;
    private volatile float _playGain;
    private volatile int _pos;            // read position; >= length = silent
    private readonly object _owner = new();

    private OneShot(float[] mono, float gain, ModSound? sound)
    {
        WaveFormat = NavAudio.Format;
        _mono = mono;
        _gain = gain;
        _sound = sound;
        _pos = mono.Length;
        NavAudio.AddInput(this);
    }

    /// <summary>Load <paramref name="file"/> from the mod's sounds; null when it is not there.</summary>
    internal static OneShot? Load(string file, float gain = 1f, ModSound? sound = null)
        => BeaconVoice.TryLoadMono(file, out var mono) && mono.Length > 0 ? new OneShot(mono, gain, sound) : null;

    /// <summary>A sound made by the mod itself (a synthesized preview), as a one-shot.</summary>
    internal static OneShot? FromSamples(float[] mono, float gain = 1f, ModSound? sound = null)
        => mono.Length > 0 ? new OneShot(mono, gain, sound) : null;

    /// <summary>Play at the player's setting for this sound (nothing when it is turned off).</summary>
    internal void Play() => PlayAt(_sound is ModSound s ? SoundSettings.Gain(s) : 1f);

    /// <summary>Play at <paramref name="scale"/> × the tuned gain — the mod menu's preview, heard even
    /// while the sound is turned off.</summary>
    internal void PlayAt(float scale)
    {
        if (scale <= 0f) return;
        _playGain = _gain * scale;
        _pos = 0;
        NavAudio.SetWant(_owner, true);
        // Release the output after the sample has played. Never from the audio callback itself:
        // SetWant(false) may stop and dispose the output, which must not happen inside its Read.
        int ms = _mono.Length * 1000 / WaveFormat.SampleRate + 200;
        new Thread(() => { Thread.Sleep(ms); if (_pos >= _mono.Length) NavAudio.SetWant(_owner, false); }) { IsBackground = true }.Start();
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int frames = count / 2, pos = _pos;
        float gain = _playGain;
        for (int n = 0; n < frames; n++)
        {
            float s = pos < _mono.Length ? _mono[pos++] * gain : 0f;
            buffer[offset + n * 2] = s;
            buffer[offset + n * 2 + 1] = s;
        }
        _pos = pos;
        return count;
    }
}

/// <summary>
/// The one-shot sounds more than one feature plays, loaded once. Gains are Haru's tuning
/// (2026-09-22 / 23); the mod menu's volumes scale them.
/// </summary>
internal static class UiSounds
{
    /// <summary>Category change — the scanner's - / =, and a section change in the mod menu. 20 % (Haru).</summary>
    internal static readonly OneShot? Category = OneShot.Load("categoryFlip.wav", gain: 0.2f, ModSound.Category);
    /// <summary>Entry step — the scanner's [ / ], and a row change in the mod menu. -5 % (Haru).</summary>
    internal static readonly OneShot? Item = OneShot.Load("categoryItem.wav", gain: 0.45f, ModSound.Item);
    /// <summary>A turn passed while the Third Eye is held: Haru's thirdEyeSwitch (2026-09-28; the original's 3.5 s of silence
    /// after its 0.3 s click trimmed off, so the output is not held open).</summary>
    internal static readonly OneShot? TurnCue = OneShot.Load("thirdEyeSwitch.wav", gain: 1.0f, ModSound.TurnCue);
    /// <summary>Haru's "reached" sound (2026-09-23) — played instead of saying "Arrived at …".</summary>
    internal static readonly OneShot? Arrival = OneShot.Load("beaconReach.wav", gain: 0.7f, ModSound.Arrival);
    /// <summary>Past the END of a list (Haru, 2026-10-18: "when you go to the last item and press not playing the same sound"):
    /// the scanner's [ / ] on its first or last entry, the battle panels' I J K L on an edge (not - / =: the categories loop).
    /// A placeholder low double knock (listEdge.wav).</summary>
    internal static readonly OneShot? Edge = OneShot.Load("listEdge.wav", gain: 0.5f, ModSound.ListEnd);
}
