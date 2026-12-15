using p5r.accessibility.Components;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The camera's yaw — the frame every sound is placed in (the stick moves Joker relative to the
/// camera) — and the HOLD that keeps that frame still.
///
/// Why a hold (Haru, Shibuya, 2026-09-19): setting the camera to north once is not enough. The
/// log showed it back at 83, 52, 124, 163, -116 degrees within seconds — P5R swings the camera
/// on its own as Joker runs, and some stretches of a street have scripted cameras — so "north"
/// seemed to be a different way in different parts of one map. While a hold is on, this thread
/// watches the yaw and puts the camera back on the held compass point whenever it has drifted.
/// Where the game refuses (FLD_ROT_WORLD_CAMERA only acts in the normal camera modes), the hold
/// cannot win — then the NEW direction is spoken once, so the player always knows the frame.
///
/// THE PLAYER's OWN TURNS (Haru, 2026-10-17, with 3D sound: turning the camera is turning your head — "when they move the
/// camera themselves they'll hear it like north north east … above etc"; RE_FINDINGS §66). While camWork + 0x30C says the
/// player is turning (keys I / J / K / L, the right stick), the hold steps aside, the yaw comes from memory every poll (the
/// sounds turn with the camera), and each new one of 16 compass points is spoken, each cutting the last (~230 degrees a
/// second: queued lines would trail the turn). 400 ms after the turn the hold keeps the camera where the player LEFT it —
/// not snapped to the named point: FLD_ROT_WORLD_CAMERA also levels the tilt, and a snap would undo a tilt just made.
/// The TILT (camWork + 0x300) is spoken by class, in the camera's own words as the keys name them (Haru: I is up): "Camera up."
/// (I: the camera rises — the view looks down at Joker), "Camera down." (K), "Camera level." — 12 degrees from the normal view.
///
/// A FREE camera (no hold) is the game's to swing as Joker walks: after a single Shift + I to north it was at 97 degrees ten
/// seconds later and nothing said so (Haru, 2026-10-22: "when I move the camera to north and move, it shifted … the mod doesn't
/// say if it changed and where it's pointing now"). So the direction it ends up in is said, queued, once it has SETTLED (the same
/// for <see cref="FreeSettleMs"/>) more than <see cref="FreeMargin"/> degrees from the point last said — the margin keeps a yaw
/// that hovers at the edge between two points from saying both by turns. What the player last heard (a Shift key's line, their
/// own turn, a field's arrival — silent) is the reference.
///
/// No memory read for the yaw outside a player's turn, so it is FLD_CAMERA_GET_YAW (one game frame) through
/// <see cref="Flow"/>, idle-only: a key press never waits for it.
/// Convention (RE_FINDINGS.md §24): degrees, 0 = looking along +Z, 90 = along +X; north = 180.
/// </summary>
internal static class Camera
{
    // ⚠ The first hold put the camera back only after 6 degrees of drift, ten times a second. The
    // game turns the camera as Joker moves, so "forward" swung through those 6 degrees over and
    // over and he walked in a shallow zigzag — Haru: "when I hold WASD the player doesn't move
    // straight, they tilt a little". Now 1.5 degrees, checked every 40 ms.
    private const float Drift = 1.5f;               // degrees off the held point before it is put back
    //
    // ⚠ Tried and REMOVED the same day: also calling FLD_CAMERA_LOCK while holding. It did stop
    // every tilt, but a locked camera stops following Joker — Haru lost the footstep sounds (the
    // game's 3D audio listens from the camera). Not an option.
    //
    // FIXED CAMERAS. Much of Yongen-Jaya's streets runs on cameras the MAP places (camera mode 5):
    // the log showed 539 refused turns and a yaw pinned at 61.2 — the same 61.2 on different
    // days. There the game owns the view; the hold does not fight it (no call is made), and the
    // direction the game chose is SPOKEN whenever it changes, so the stick's frame is known.
    private static float _yaw;
    // The player's turns write _yaw from memory (PlayerView); a builtin read queued on the Flow worker before such a write is
    // older and must not overwrite it (a one-poll jump of every sound after a turn; review, 2026-10-17).
    private static int _viewWrites;
    private static float _heldYaw = float.NaN;     // the held direction (game yaw); NaN = free
    private static int _spokenWind = -1, _lastWind = -1;
    private static readonly string[] Winds = { "north", "north east", "east", "south east", "south", "south west", "west", "north west" };   // the log's

    /// <summary>"Camera north east." in the game's language.</summary>
    private static string CameraLine(int wind) => ModWords.Fill("nav.cam.camera", "Camera {s1}.", ("s1", Components.Navigation.Compass.Say(Winds[wind])));
    private static long _requestedAt;
    private static Thread? _thread;

    private const long SettleAfterTurnMs = 400;
    // a free camera's new direction is said once it has STOOD STILL this long — within FreeStillDeg of where it stopped. Was 800 ms
    // within ± 15 degrees: on a Mementos platform the game swings the camera back along the track a second after Shift + I put it
    // north, and "Camera east." came 2 – 3 s late; a 180-degree sweep as the car's prompt came up was never said — the player's own
    // turn began before it had held for 800 ms (Haru, 2026-10-24: "the camera will move without speaking weirdly"). A slow drift
    // (the follow camera while Joker walks) moves more than FreeStillDeg in that time, so it is still not called out mid-turn.
    private const long FreeSettleMs = 300;
    private const float FreeStillDeg = 3f;
    private const float FreeMargin = 30f;           // … when it lies this far from the point last said (a point spans ± 22.5)
    private static float _freeSaidYaw = float.NaN;  // the free camera's direction the player last heard (game yaw); NaN = none yet
    private static float _freeCandidate = float.NaN;
    private static long _freeSince;
    private static (int, int, int) _freeField = (-1, -1, -1);
    private const float TiltBand = 12f;
    private static bool _playerTurning;
    private static long _standDownUntil;
    private static int _turnWind = -1, _tiltClass = int.MinValue, _tiltCandidate, _tiltPolls;
    private static (int, int, int) _viewField = (-1, -1, -1);

    internal static float Yaw => Volatile.Read(ref _yaw);

    /// <summary>Sounding features call this every tick: keeps the yaw fresh while anyone listens.</summary>
    internal static void Request()
    {
        Volatile.Write(ref _requestedAt, Environment.TickCount64);
        EnsureThread();
    }

    /// <summary>Start watching (Mod.cs, once): the player's own camera turns are spoken even when nothing else asks.</summary>
    internal static void Start() => EnsureThread();

    /// <summary>Hold the camera on a compass quarter (0 = north … 3 = west), or -1 to let it go.</summary>
    internal static void Hold(int quarter) => HoldYaw(quarter < 0 ? float.NaN : GameYawOf(quarter));

    /// <summary>Hold the camera at a game yaw (NaN = let it go).</summary>
    internal static void HoldYaw(float gameYaw)
    {
        // let go: the camera stays where it was held — that is the point the player last heard
        float was = Volatile.Read(ref _heldYaw);
        if (float.IsNaN(gameYaw) && !float.IsNaN(was)) Volatile.Write(ref _freeSaidYaw, was);
        Volatile.Write(ref _heldYaw, gameYaw);
        Volatile.Write(ref _spokenWind, float.IsNaN(gameYaw) ? -1 : Wind8(gameYaw));
        EnsureThread();
    }

    internal static float HeldYaw => Volatile.Read(ref _heldYaw);

    /// <summary>The player is turning the camera now (keys I J K L, the right stick): who steers the hold waits (ShadowHunt).</summary>
    internal static bool PlayerTurning => Volatile.Read(ref _playerTurning);

    /// <summary>TARGETING (ShadowHunt) holds the camera FOR the player: <see cref="OwnerHeldYaw"/> is the player's own hold from before it
    /// (NaN = a free camera) - what their camera keys go by, and what their own turn returns to (review, 2026-11-25: a free camera stayed
    /// held after "Target off.", and a single Shift + I locked north). The player's own camera action ends the borrow.</summary>
    internal static bool Borrowed => Volatile.Read(ref _borrowed);
    private static bool _borrowed;
    private static float _ownerHeld = float.NaN;
    internal static void Borrow(float ownerHeld) { Volatile.Write(ref _ownerHeld, ownerHeld); Volatile.Write(ref _borrowed, true); }
    internal static void GiveBack() => Volatile.Write(ref _borrowed, false);
    internal static float OwnerHeldYaw => Borrowed ? Volatile.Read(ref _ownerHeld) : HeldYaw;

    /// <summary>The player has just heard the camera named at <paramref name="gameYaw"/> (a single Shift + I): a free camera's swing
    /// is measured from there.</summary>
    internal static void Said(float gameYaw) => Volatile.Write(ref _freeSaidYaw, gameYaw);

    /// <summary>The mod menu's "Always lock the camera to north" (saved): Mod.cs starts a north hold at launch.</summary>
    internal const string AlwaysNorthKey = "always_camera_north";
    internal static int GameYawOf(int quarter) => ((180 - quarter * 90) % 360 + 360) % 360;
    private static int Wind8(float gameYaw) => (int)MathF.Round(CompassWords.BearingOf(gameYaw) / 45f) % 8;

    private static void EnsureThread()
    {
        if (_thread != null) return;
        var t = new Thread(Watch) { IsBackground = true, Name = "P5RAccess.Camera" };
        if (Interlocked.CompareExchange(ref _thread, t, null) == null) t.Start();
    }

    private static void Watch()
    {
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                if (!Field.TryGetCurrent(out int major, out int minor, out int div)) continue;   // loading screen, title: a free memory read, no frame spent
                // ⚠ In a BATTLE the field still reports a map and this thread spoke every step of the
                // battle camera ("Camera south. Camera south west. …", 14 lines in 16 s while the victory
                // camera circled Joker — Palace test, 2026-09-27) and kept turning the field camera under
                // the fight. Neither the hold nor the announcement belongs there — nor in a menu, a conversation or a field
                // scene (the rooftop meeting said "Camera north west. Camera south east." while the scene moved its camera):
                // the hold waits until Joker can move, then puts the camera back.
                // nor while an ACTION plays (JokerCanMove stays true through a Climb, a Jump, the Grappling Hook's swing): its own camera
                // said "Camera west. Camera north. Camera north west." mid-swing (Haru, 2026-11-28: "silent the north south etc mid
                // animation"); once he has landed the camera is said as it settles, if it moved
                if (!Field.JokerCanMove() || Field.InAction()) { _playerTurning = false; _tiltClass = int.MinValue; continue; }   // back in control: the tilt as it is, unspoken

                long now = Environment.TickCount64;
                PlayerView((major, minor, div), now);
                float held = Volatile.Read(ref _heldYaw);
                bool wanted = now - Volatile.Read(ref _requestedAt) < 500;
                if (float.IsNaN(held) && !wanted) continue;
                if (now < _standDownUntil) continue;   // the player is turning: the hold steps aside

                int viewWrites = Volatile.Read(ref _viewWrites);
                var field = (major, minor, div);
                Flow.TryPostIfIdle(f =>
                {
                    float yaw = f.FLD_CAMERA_GET_YAW(); Flow.Settle();
                    float want = Volatile.Read(ref _heldYaw);
                    bool free = !Field.TryGetCamera(out int mode, out _) || Field.CameraIsFree(mode);
                    if (!float.IsNaN(want) && free && MathF.Abs(Delta(yaw, want)) > Drift && Environment.TickCount64 >= _standDownUntil)
                    {
                        f.FLD_ROT_WORLD_CAMERA((int)MathF.Round(want), 0); Flow.Settle();
                        yaw = f.FLD_CAMERA_GET_YAW(); Flow.Settle();
                    }
                    if (Volatile.Read(ref _viewWrites) == viewWrites) Volatile.Write(ref _yaw, yaw);

                    // Where the GAME put the camera (a fixed-camera stretch): say it once it has
                    // settled — same wind on two checks — and differs from what was last said, by more than FreeMargin from
                    // the point last said (a yaw on the edge between west and north west said both by turns, four times in
                    // 10 s on a Mementos platform, 2026-10-23). And when the game gives the camera back and the hold has it on
                    // the held point again, that is said too: it was silent, and the player's last word was the game's
                    // direction (Haru, 2026-10-24: "the camera I think change or fixed but the mod don't read").
                    int wind = Wind8(yaw);
                    bool settled = wind == _lastWind;
                    _lastWind = wind;
                    int spoken = Volatile.Read(ref _spokenWind);
                    bool back = free && wind == Wind8(want);
                    if (!float.IsNaN(want) && settled && wind != spoken
                        && (back || spoken < 0 || MathF.Abs(Delta(yaw, CompassWords.YawOfBearing(spoken * 45f))) > FreeMargin))
                    {
                        Volatile.Write(ref _spokenWind, wind);
                        Speech.SayEventAsync(CameraLine(wind));
                    }
                    if (float.IsNaN(want)) FreeSwing(yaw, field, Environment.TickCount64);
                });
            }
            catch (Exception ex) { LogError($"[Camera] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    /// <summary>A FREE camera the game swung: its new point, said once it has settled away from the one last heard (Flow worker).</summary>
    private static void FreeSwing(float yaw, (int, int, int) field, long now)
    {
        float said = Volatile.Read(ref _freeSaidYaw);
        if (field != _freeField || float.IsNaN(said))
        {
            // a new field (or nothing heard yet): the camera as it is, unspoken
            _freeField = field;
            Volatile.Write(ref _freeSaidYaw, yaw);
            _freeCandidate = float.NaN;
            return;
        }
        if (MathF.Abs(Delta(yaw, said)) <= FreeMargin) { _freeCandidate = float.NaN; return; }
        if (float.IsNaN(_freeCandidate) || MathF.Abs(Delta(yaw, _freeCandidate)) > FreeStillDeg) { _freeCandidate = yaw; _freeSince = now; return; }
        if (now - _freeSince < FreeSettleMs) return;
        int wind = Wind8(yaw);
        Volatile.Write(ref _freeSaidYaw, CompassWords.YawOfBearing(wind * 45f));   // the point named, so the next swing is measured from it
        _freeCandidate = float.NaN;
        Speech.SayEventAsync(CameraLine(wind));
        LogDebug($"[Camera] free camera swung by the game to {Winds[wind]} (yaw {yaw:F1})");
    }

    /// <summary>The player's own turns and tilt, from free memory reads (RE_FINDINGS §66).</summary>
    private static void PlayerView((int, int, int) field, long now)
    {
        if (!Field.TryGetCameraView(out float tilt, out float yaw, out bool turning, out int mode)) return;
        if (field != _viewField) { _viewField = field; _tiltClass = int.MinValue; _playerTurning = false; _turnWind = -1; }

        if (turning)
        {
            if (!_playerTurning) { _playerTurning = true; _turnWind = CompassWords.Wind16(yaw); }
            _standDownUntil = now + SettleAfterTurnMs;
            Volatile.Write(ref _yaw, yaw);                     // the sounds turn with the camera, poll by poll
            Interlocked.Increment(ref _viewWrites);
            int w = CompassWords.Wind16(yaw);
            if (w != _turnWind) { _turnWind = w; Speech.SayAsync(Capital(CompassWords.Name16(w)) + "."); }
        }
        else if (_playerTurning && now >= _standDownUntil)
        {
            _playerTurning = false;
            Volatile.Write(ref _yaw, yaw);
            Interlocked.Increment(ref _viewWrites);
            if (Borrowed)
            {
                // the player turned during TARGETING: theirs again - free if it was free, else held where they left it
                bool ownerFree = float.IsNaN(Volatile.Read(ref _ownerHeld));
                GiveBack();
                if (ownerFree) { HoldYaw(float.NaN); Volatile.Write(ref _freeSaidYaw, yaw); }
                else if (Field.CameraIsFree(mode)) HoldYaw(yaw);
            }
            else if (!float.IsNaN(Volatile.Read(ref _heldYaw)) && Field.CameraIsFree(mode)) HoldYaw(yaw);   // held where the player left it
            else Volatile.Write(ref _freeSaidYaw, yaw);   // a free camera: where the player left it is what they heard
            LogDebug($"[Camera] the player turned to {CompassWords.Name16(CompassWords.Wind16(yaw))} (yaw {yaw:F1}, tilt {tilt:F0})");
        }

        int cls = tilt <= -TiltBand ? -1 : tilt >= TiltBand ? 1 : 0;   // -35 = the camera raised (key I); +45 = lowered (key K)
        if (_tiltClass == int.MinValue) { _tiltClass = cls; return; }   // a new field: as it is, unspoken
        // Only the PLAYER's tilt is said: a climb moved the camera itself and said "Camera down. Camera level." (2026-10-17)
        if (TiltInput(now)) _playerTiltUntil = now + 600;
        if (cls != _tiltClass && now >= _playerTiltUntil) { _tiltClass = cls; _tiltPolls = 0; return; }
        if (cls == _tiltClass) { _tiltPolls = 0; return; }
        if (cls != _tiltCandidate) { _tiltCandidate = cls; _tiltPolls = 1; return; }
        if (++_tiltPolls < 2) return;                                   // two polls: settled, not passing through
        _tiltClass = cls;
        Speech.SayEventAsync(cls < 0 ? ModWords.Get("nav.cam.up", "Camera up.") : cls > 0 ? ModWords.Get("nav.cam.down", "Camera down.") : ModWords.Get("nav.cam.level", "Camera level."));
    }

    private static string Capital(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static long _playerTiltUntil, _tiltKeysAt;
    private static int[] _tiltVks = Array.Empty<int>();
    private const int CameraUp = 0x1C, CameraDown = 0x1D;   // KeyBindings actions: I / K by default (RE_FINDINGS §66)

    /// <summary>Is the player tilting the camera now: its bound up / down keys, or the right stick up / down.</summary>
    private static bool TiltInput(long now)
    {
        if (now >= _tiltKeysAt)
        {
            _tiltKeysAt = now + 2000;
            _tiltVks = KeyBindings.Usages(CameraUp).Concat(KeyBindings.Usages(CameraDown))
                .Select(Input.KeyLayout.VkOfHid).Where(v => v != 0).ToArray();
        }
        // with Shift down I / J / K / L are the mod's camera keys (the game does not see them): not the player's tilt; nor
        // while the map cursor is open (they move it; the game sees no key)
        if (Input.Hotkeys.MapMode) return false;
        if ((GetAsyncKeyState(0x10) & 0x8000) == 0)
            foreach (int vk in _tiltVks) if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
        return Input.PadState.TryGet(out _, out _, out _, out float ry) && MathF.Abs(ry) > 0.3f;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    private static float Delta(float a, float b) => ((a - b) % 360f + 540f) % 360f - 180f;

    /// <summary>Unit vectors of the view on the ground plane: forward and right, as (x, z).
    /// Looking along +Z the viewer's RIGHT is -X (map: up = -Z, right = +X).</summary>
    internal static ((float x, float z) forward, (float x, float z) right) Axes()
    {
        float yaw = Volatile.Read(ref _yaw) * MathF.PI / 180f;
        float s = MathF.Sin(yaw), c = MathF.Cos(yaw);
        return ((s, c), (-c, s));
    }

    /// <summary>A world offset as the listener hears it: azimuth clockwise from the camera's forward, elevation up (degrees).</summary>
    internal static (float azimuthDeg, float elevationDeg) Direction(float dx, float dy, float dz) => Bearing.Of(Yaw, dx, dy, dz);

    /// <summary><see cref="Direction"/> for a sound that comes from a PLACE: <see cref="Bearing.Source"/>'s near glide and sharper centre.</summary>
    internal static (float azimuthDeg, float elevationDeg) SourceDirection(float dx, float dy, float dz) => Bearing.Source(Yaw, dx, dy, dz);

    /// <summary>How far ahead (+1) / behind (-1) and right (+1) / left (-1) a world offset lies.</summary>
    internal static (float ahead, float right) Relative(float dx, float dz)
    {
        float len = MathF.Max(MathF.Sqrt(dx * dx + dz * dz), 1f);
        var (f, r) = Axes();
        return ((dx * f.x + dz * f.z) / len, (dx * r.x + dz * r.z) / len);
    }
}
