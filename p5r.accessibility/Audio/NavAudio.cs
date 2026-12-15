using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace p5r.accessibility.Audio;

/// <summary>
/// The single shared audio output for every navigation sound (route beacon, wall tones,
/// …). Carried over from P4G Access, where it was proved that opening MULTIPLE
/// WaveOut/Wasapi outputs in the game's process breaks the game's own sound — so
/// everything feeds ONE <see cref="MixingSampleProvider"/> driven by ONE
/// <see cref="WaveOutEvent"/> here.
///
/// Each feature adds its persistent inputs once via <see cref="AddInput"/> (at
/// construction, before any output exists — so no input is added to a live
/// mixer, which NAudio mixing isn't thread-safe for) and calls
/// <see cref="SetWant"/> to declare whether it currently needs audio. The shared
/// output runs only while at least one feature wants it, so nothing is allocated
/// on the main menu / overworld.
/// </summary>
internal static class NavAudio
{
    public static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);

    /// <summary>The measured head for 3D sound (hrtf\ku100.p5rh), loaded at startup by <see cref="LoadHrtf"/> BEFORE any voice is
    /// built (each voice makes its own <see cref="Spatializer"/> from it); null = the file is missing: pan only.</summary>
    internal static HrtfSet? Hrtf;

    /// <summary>The mod menu's "3D sound (HRTF)" (saved; default <c>Defaults.Hrtf3D</c>).</summary>
    internal const string Hrtf3DKey = "hrtf_3d";

    internal static void LoadHrtf()
    {
        string path = Utils.DataPath(System.IO.Path.Combine("hrtf", "ku100.p5rh"));
        Hrtf = HrtfSet.Load(path);
        // a head measured at another rate would place every sound wrong (its delays and filters are in samples): pan only
        if (Hrtf != null && Hrtf.SampleRate != Format.SampleRate)
        {
            Utils.Log($"[3D] head NOT used ({path}): measured at {Hrtf.SampleRate} Hz, the mixer runs at {Format.SampleRate} Hz — panning only");
            Hrtf = null;
            return;
        }
        Utils.Log(Hrtf != null ? $"[3D] head loaded: {path} ({Hrtf.Taps} taps)" : $"[3D] head NOT loaded ({path}): 3D sound unavailable, panning only");
    }

    private static readonly object _lock = new();
    private static MixingSampleProvider? _mixer;
    private static WaveOutEvent? _out;
    private static readonly HashSet<object> _wanters = new();

    private static MixingSampleProvider Mixer()
    {
        _mixer ??= new MixingSampleProvider(Format) { ReadFully = true };
        return _mixer;
    }

    /// <summary>Add a persistent input. Call once at startup, before any SetWant.</summary>
    public static void AddInput(ISampleProvider provider)
    {
        lock (_lock)
        {
            Mixer().AddMixerInput(provider);
            if (provider is BeaconVoice v) _voices.Add(v);
        }
    }

    private static readonly List<BeaconVoice> _voices = new();

    /// <summary>Declare whether <paramref name="who"/> currently needs audio.</summary>
    public static void SetWant(object who, bool want)
    {
        lock (_lock)
        {
            bool changed = want ? _wanters.Add(who) : _wanters.Remove(who);
            if (!changed) return;
            bool run = _wanters.Count > 0;
            if (run && _out == null)
            {
                // A fade runs only while the output plays: a voice silenced just before the output stopped kept its gain, and
                // the next sound to start the output played it on (Haru, 2026-10-20: the list-end knock came "like the wall
                // sounds played for a tiny bit with it" — the walls' fade frozen when Joker left the field). Nothing plays now,
                // so every looping voice starts again from silence (one-shots keep their just-started sample).
                foreach (var v in _voices) v.Cut();
                _out = new WaveOutEvent { DesiredLatency = 120 };
                _out.Init(Mixer());
                _out.Play();
            }
            else if (!run && _out != null)
            {
                _out.Stop();
                _out.Dispose();
                _out = null;
            }
        }
    }
}
