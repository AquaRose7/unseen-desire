using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A SHADOW IN LINE, in Mementos and the Palaces (Haru, 2026-10-25: "a sound when a shadow is strate from you like strate north
/// east south and west, like the p4g shadows radare"; then "I really liked them I want to add them to the normal palices as well
/// but not from 40 like the other make it 15"): TICKS from a Shadow while it stands straight north, east, south or west of
/// Joker — within <see cref="LateralIn"/> (and 12 degrees) of the compass line through him, at most 40 m away in Mementos
/// (<see cref="MementosRange"/>) and 15 m in a Palace (<see cref="PalaceRange"/>), on his level, with nothing between them
/// on the walk map (a Shadow in the next corridor is not in line) — faster as it nears, from the nearest such Shadow. It leaves the line only past <see cref="LateralOut"/> (one walking along the edge does not flicker).
/// The first build pinged ONCE per lining up, a 0.45 s sonar ping at half volume and fading with distance: unheard under the
/// Shadows' own loops (Haru, 2026-10-25 afternoon: "when a shadow is right left ahead or behind me the tiks I told you about
/// doesn't play"; nine pings in eight minutes in the log). Mementos' tracks run north–south and east–west, so in line = right,
/// left, ahead or behind on the track. A sound only, placed against the camera; its own row in the mod menu.
/// Sound: Claude's shadowLine.wav (tools\make_shadow_line_sound.py, a 70 ms tick).
/// </summary>
internal sealed class ShadowLine
{
    internal const string File = "shadowLine.wav";
    internal const float Gain = 0.8f;
    private const int PollMs = 40;
    private const int TickNearMs = 250, TickFarMs = 900;     // between ticks: at 3 m / at the far end
    private const float MementosRange = SpotSounds.MementosShadowRange;   // the Mementos Shadows' own reach (40 m)
    private const float PalaceRange = 1500f;                               // Haru: "not from 40 like the other make it 15"
    private const float Nearest = 300f;     // closer than 3 m the game's own prompt or the fight takes over
    private const float LateralIn = 300f, LateralOut = 500f;   // cm off the compass line: in line / out of it again
    // ... and at most this far off it as an angle: up close 3 m sideways is a diagonal ("north west, 4 m" pinged, live 2026-10-25)
    private const float SlopeIn = 0.21f, SlopeOut = 0.36f;     // tan 12 / 20 degrees
    private const float MementosLevelCm = 700f;                // a ramp's rise: Mementos' pieces sit at 15, 18, 21 m and never stack
    private const float PalaceLevelCm = 250f;                  // a Palace's floors DO stack: the spot sounds' "on his floor"
    private const float ClearSlackCm = 200f;                   // the walk map may end a little short of the Shadow
    private readonly BeaconVoice? _voice;
    private readonly List<Shadows.Symbol> _symbols = new();
    private readonly HashSet<int> _inLine = new();             // the slots lined up now
    private long _endsAt, _nextTick;

    internal ShadowLine()
    {
        if (!BeaconVoice.TryLoadMono(File, out var mono)) { Log($"[ShadowLine] {File} missing — no in-line sound"); return; }
        _voice = new BeaconVoice(NavAudio.Format, mono) { GapFrames = int.MaxValue / 2, Muffle = BackMuffle.Strong };   // once per Restart
        NavAudio.AddInput(_voice);   // at startup: never an input added to a live mixer
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ShadowLine" }.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[ShadowLine] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        long now = Environment.TickCount64;
        if (_endsAt != 0 && now >= _endsAt) { _voice!.Playing = false; _endsAt = 0; NavAudio.SetWant(this, false); }
        if (SoundSettings.Gain(ModSound.ShadowLine) <= 0f || ModMenu.IsOpen || Input.Hotkeys.MapMode || !Field.JokerCanMove()
            || !Field.TryGetCurrent(out int major, out int minor, out _) || !Field.IsMetaverse(major)
            || !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float px, out float py, out float pz)
            || !Shadows.TryGet(_symbols))
        {
            _inLine.Clear();
            _nextTick = 0;
            return;
        }
        bool mementos = MementosFloor.IsGenerated(major, minor);
        float range = mementos ? MementosRange : PalaceRange, level = mementos ? MementosLevelCm : PalaceLevelCm;
        var map = WalkMap.For(major, minor);
        (Shadows.Symbol s, float d)? ping = null;
        foreach (int slot in _inLine.Where(k => !_symbols.Any(s => s.Slot == k)).ToList()) _inLine.Remove(slot);
        foreach (var s in _symbols)
        {
            float dx = s.X - px, dz = s.Z - pz, d = MathF.Sqrt(dx * dx + dz * dz);
            float lateral = MathF.Min(MathF.Abs(dx), MathF.Abs(dz));   // off the nearer compass line (north–south: dx, east–west: dz)
            bool wasIn = _inLine.Contains(s.Slot);
            float limit = wasIn ? MathF.Min(LateralOut, d * SlopeOut) : MathF.Min(LateralIn, d * SlopeIn);
            bool lined = d >= Nearest && d <= range && MathF.Abs(s.Y - py) <= level && lateral <= limit
                         && map != null && map.ClearDistance(new Vector3(px, py, pz), dx / d, dz / d, d) >= d - ClearSlackCm;   // no map: no wall test, no tick
            if (!lined) { _inLine.Remove(s.Slot); continue; }
            if (!wasIn) LogDebug($"[ShadowLine] Shadow slot {s.Slot} in line, {Compass.Toward(dx, dz)}, {d / 100f:F0} m");
            _inLine.Add(s.Slot);
            if (ping is not { } p || d < p.d) ping = (s, d);
        }
        if (ping is not { } hit || _voice == null) { _nextTick = 0; return; }
        if (now < _nextTick) return;
        float near = Math.Clamp((hit.d - Nearest) / (range - Nearest), 0f, 1f);   // 0 at 3 m, 1 at the far end (40 m / 15 m)
        _nextTick = now + TickNearMs + (long)((TickFarMs - TickNearMs) * near);

        Camera.Request();
        float hx = hit.s.X - px, hy = hit.s.Y - py, hz = hit.s.Z - pz;
        var (ahead, _) = Camera.Relative(hx, hz);
        var (az, el) = Camera.SourceDirection(hx, hy, hz);
        // clearly over the Shadow loops at any distance: 1.0 near, 0.6 at the far end, a little softer behind
        float gain = Gain * (1f - 0.4f * near) * (0.75f + 0.25f * BeaconVoice.Front(ahead)) * SoundSettings.Gain(ModSound.ShadowLine);
        _voice.Place(gain, az, el);
        _voice.Restart();
        _voice.Playing = true;
        _endsAt = now + _voice.Frames * 1000L / NavAudio.Format.SampleRate + 100;
        NavAudio.SetWant(this, true);
    }
}
