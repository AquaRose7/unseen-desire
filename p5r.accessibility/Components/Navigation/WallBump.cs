using System.Numerics;
using System.Runtime.InteropServices;
using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE BUMP (Haru, 2026-10-17: "make a bump sound so we know that we hit a wall while I walk"): Haru's own bump sounds
/// (bump-s2 for the real world, bump-s3 for the Metaverse, made 2026-09-22 in D:\Downloads\P5RSFX) played from the direction
/// Joker is PUSHING when he pushes and does not move — a wall, a chair the walk maps lack, a person in the way. When:
/// <see cref="BumpRules.Stuck"/>; the push = the keys bound to the four move actions (<see cref="KeyBindings"/>, read with
/// GetAsyncKeyState like every mod key) or the pad's left stick, against the camera. Quiet whenever Joker cannot move and
/// while the mod menu is open. Its own row in the mod menu's Sounds.
/// </summary>
internal sealed class WallBump
{
    internal const float Gain = 0.6f;
    private const int PollMs = 40;
    private const float WallReachCm = 70f;   // a walk-map wall this close the way Joker pushes: the short wait (BumpRules)
    private readonly BeaconVoice? _real, _meta;
    private readonly BumpRules.Stuck _stuck = new();
    private int[] _forward = Array.Empty<int>(), _back = Array.Empty<int>(), _left = Array.Empty<int>(), _right = Array.Empty<int>();
    private long _keysAt;
    private BeaconVoice? _playing;   // the bump now sounding, until _endsAt
    private long _endsAt;
    private uint _hiddenSaid;        // the cover "Hidden" was said for

    internal WallBump()
    {
        _real = Voice("bump2.wav");
        _meta = Voice("bump3.wav");
        if (_real == null && _meta == null) { Log("[Bump] bump2.wav / bump3.wav missing — no bump sound"); return; }
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.WallBump" }.Start();
    }

    private static BeaconVoice? Voice(string file)
    {
        if (!BeaconVoice.TryLoadMono(file, out var mono)) return null;
        var v = new BeaconVoice(NavAudio.Format, mono) { GapFrames = int.MaxValue / 2 };   // once per Restart
        NavAudio.AddInput(v);   // at startup: never an input added to a live mixer
        return v;
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Bump] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        long now = Environment.TickCount64;
        // the bump has played out: let the sound output go (it stayed open, silent, after the first bump)
        if (_playing is { } done && now >= _endsAt) { done.Playing = false; _playing = null; NavAudio.SetWant(this, false); }
        if (ModMenu.IsOpen || p5r.accessibility.Input.Hotkeys.MapMode || !Field.JokerCanMove() || !Field.TryGetCurrent(out int major, out int minor, out _)
            || !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z))
        {
            _stuck.Update(now, false, Vector2.Zero, 0f, false);
            return;
        }
        var (forward, right) = Push(now);
        bool pushing = forward * forward + right * right > 0.25f;
        float az = BumpRules.AzimuthOf(forward, right);
        bool wallNear = false;
        // the push is measured against the camera: keep its yaw fresh while pushing (it is refreshed only while someone asks —
        // with the NPC sound, routes and walls off nobody did, and "a wall near" was measured in a stale direction; review,
        // 2026-10-18). Only while pushing: each refresh is a game call.
        if (pushing) Camera.Request();
        // WalkMap.For, not FieldNavigator.MapFor: ClearDistance measures the mesh alone (no door state), and MapFor reads the
        // scanner's list on the Flow worker — the map is the same shared instance either way
        if (pushing && WalkMap.For(major, minor) is { } map)
        {
            var (f, r) = Camera.Axes();
            float wx = f.x * forward + r.x * right, wz = f.z * forward + r.z * right, len = MathF.Sqrt(wx * wx + wz * wz);
            wallNear = len > 0 && map.ClearDistance(new Vector3(x, y, z), wx / len, wz / len, WallReachCm + 10f) < WallReachCm;
        }
        if (!_stuck.Update(now, pushing, new Vector2(x, z), az, wallNear)) return;
        // HIDDEN: the stick looks around and moves along the cover; Joker walks nowhere. No wall is there — say what holds him, once
        // per cover (a tester pushed ten ways behind a sofa, bumped each time, and took it for stuck; 2026-11-01).
        if (Cover.TryGet(out var cover) && cover.Hidden)
        {
            if (cover.CoverId != _hiddenSaid) Speech.SayEventAsync(CoverWords.Leave(KeyBindings.Keys(KeyBindings.Cancel)));
            _hiddenSaid = cover.CoverId;
            return;
        }
        _hiddenSaid = 0;

        var voice = Field.IsMetaverse(major) ? _meta ?? _real : _real ?? _meta;
        if (voice == null || SoundSettings.Gain(ModSound.Bump) <= 0f) return;
        voice.Place(Gain * SoundSettings.Gain(ModSound.Bump), az, 0f);
        voice.Restart();
        voice.Playing = true;
        if (_playing != null && _playing != voice) _playing.Playing = false;   // the other world's bump, cut by this one
        _playing = voice;
        _endsAt = now + voice.Frames * 1000L / NavAudio.Format.SampleRate + 100;
        NavAudio.SetWant(this, true);
        LogDebug($"[Bump] pushing {az:F0} degrees against the camera at ({x:F0}, {z:F0}){(wallNear ? ", a wall" : ", no wall on the map")}");
    }

    /// <summary>Forward / right push against the camera, -1..1: the bound move keys, else the first pad's left stick.</summary>
    private (float forward, float right) Push(long now)
    {
        if (now >= _keysAt)
        {
            _keysAt = now + 2000;   // re-read the bindings now and then: the player may change them in the game's settings
            int[] Vks(int action) => KeyBindings.Usages(action).Select(Input.KeyLayout.VkOfHid).Where(v => v != 0).ToArray();
            (_forward, _back, _left, _right) = (Vks(KeyBindings.MoveForward), Vks(KeyBindings.MoveBack), Vks(KeyBindings.MoveLeft), Vks(KeyBindings.MoveRight));
        }
        static bool Down(int[] vks) { foreach (int v in vks) if ((GetAsyncKeyState(v) & 0x8000) != 0) return true; return false; }
        float f = (Down(_forward) ? 1 : 0) - (Down(_back) ? 1 : 0), r = (Down(_right) ? 1 : 0) - (Down(_left) ? 1 : 0);
        if (f != 0 || r != 0) return (f, r);

        if (!Input.PadState.TryGet(out float lx, out float ly, out _, out _)) return (0, 0);
        return lx * lx + ly * ly < 0.0576f ? (0, 0) : (ly, lx);   // the standard dead zone (7849 of 32767)
    }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
}
