using System.Numerics;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE AUTO DRIVE (Haru, 2026-11-09: "auto walk in the car isn't working good, it's like joker is moving, we need to make it auto drive"; plan
/// `2026-11-09-auto-drive.md`, option 2). Backspace in Mementos' car: the mod holds the LEFT STICK toward the next corner of the route
/// (<see cref="StickFeed"/>, answered in the game's own input reads) and the GAME drives — its speed, its engine, its turning, its collision.
/// The rail it replaces moved the car as a model with Joker's run motion, through anything, at the wrong speed. Nothing moves the car but the
/// game; the game sees none of the player's own input while the drive holds the stick (<see cref="InputBlock.AutoDrive"/>), and the mod's keys
/// still work (Backspace again stops it).
/// Ends on every path with the stick let go: arrived (the route's end, or the target's own prompt), Backspace again, no progress for
/// <see cref="StuckMs"/>, Joker taken by the game (a battle, a scene, a menu), the game losing focus, out of the car, the field changed, an error.
/// The route is the walk map's (the beacon's); a car driven well off it plans again from where it is. The mod menu's 20 m limit applies here too, and
/// the player's own move ends a drive as it ends a walk (Haru, 2026-11-12; the stick walk's plan, Task 5).
/// </summary>
internal sealed class AutoDrive
{
    private const int TickMs = 33;
    private const long StuckMs = 2000;
    private const float StuckCm = 30f;              // moved less than this in StuckMs = stuck
    private const float OffRouteCm = 500f;          // this far off the leg: plan again from here
    private const long ReplanMs = 2000;
    private const long NoPositionMs = 1000;
    private const long LogEveryMs = 500;

    private readonly object _lock = new();
    private volatile bool _active;
    private bool _holding;                          // the game's input taken (Keep; this thread only)
    private WalkMap? _map;
    private List<Vector2> _corners = new();
    private Vector2 _start;
    private Vector3 _goal;
    private int _aim;
    private string _name = "", _said = "";
    private (int, int, int) _field;
    private bool _promptAtStart;
    private Vector2 _lastSeen;
    private long _lastMovedAt, _lastReplan, _noPositionSince, _loggedAt, _startedAt;
    private Vector2 _loggedAtPos;

    internal AutoDrive() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.AutoDrive" }.Start();

    internal bool Active => _active;

    /// <summary>Drive to <paramref name="goal"/> along the walk map's route. False: no route (the caller says so).</summary>
    /// <param name="name">The target's name as the game's prompt says it (the drive ends on that prompt).</param>
    /// <param name="said">What is said for it (the scanner's label).</param>
    internal bool Start(WalkMap map, string name, string said, Vector3 from, Vector3 goal, (int, int, int) field)
    {
        var path = map.FindPath(from, goal);
        if (path == null) return false;
        if (path.Count == 0) { Speech.SayAsync(ModWords.Fill("nav.fn.here", "{s1}, here.", ("s1", said))); return true; }
        float length = 0; Vector3 at = from;
        foreach (var c in path) { length += Vector3.Distance(at, c); at = c; }
        // THE 20 M LIMIT in the car too (Haru, 2026-11-12: "keep the limit and apply it for both the mementos and real world"): handled, not a missing route
        if (StickWalker.LimitOn && length > StickWalker.LimitCm)
        {
            Speech.SayAsync(ModWords.Fill("nav.drive.too_far", "{s1}: {s2} to drive. Auto drive goes up to {s3}; {s4}.", ("s1", said),
                ("s2", ModWords.Meters(length / 100f, "F0")), ("s3", ModWords.Meters(StickWalker.LimitCm / 100f, "F0")), ("s4", StickWalker.GuidesYouThere())));
            return true;
        }
        // the game's own movement keys, read here and not in the input hook: a keyboard player's drive presses what the game moves by
        StickFeed.SetKeys(Key(KeyBindings.MoveForward), Key(KeyBindings.MoveBack), Key(KeyBindings.MoveLeft), Key(KeyBindings.MoveRight));
        InputBlock.SetMoveKeys(KeyBindings.MoveDiks());   // the player's own move ends the drive too (one system, one rule)
        lock (_lock)
        {
            (_map, _goal, _name, _said, _field) = (map, goal, name, said, field);
            _corners = path.Select(p => new Vector2(p.X, p.Z)).ToList();
            _start = new Vector2(from.X, from.Z);
            _aim = 0;
            _promptAtStart = StickWalker.PromptMeans(CheckPrompt.CurrentName, name);
            (_lastSeen, _lastMovedAt, _lastReplan, _noPositionSince) = (_start, Environment.TickCount64, Environment.TickCount64, 0);
            (_loggedAt, _loggedAtPos) = (Environment.TickCount64, _start);
            _startedAt = Environment.TickCount64;
            _active = true;
        }
        Log($"[AutoDrive] to '{said}': {path.Count} corners, {length / 100f:F1} m, from ({from.X:F0}, {from.Z:F0}) to ({path[^1].X:F0}, {path[^1].Z:F0}), "
            + $"{Vector2.Distance(new(path[^1].X, path[^1].Z), new(goal.X, goal.Z)) / 100f:F1} m from it; the stick by {(InputBlock.PadPolled ? "the pad" : "the keys")}");
        Speech.SayAsync(ModWords.Fill("nav.drive.driving_to", "Driving to {s1}, {s2}.", ("s1", said), ("s2", ModWords.Meters(length / 100f, length < 1000 ? "F1" : "F0"))));
        return true;
    }

    private static int Key(int action) => KeyBindings.Usages(action) is { Length: > 0 } u ? StickFeed.DikOfHid(u[0]) : 0;

    /// <summary>Stop: the stick let go. Safe when idle.</summary>
    /// <param name="byMovement">Ended by the drive itself (stuck), not a key: the line queues instead of cutting speech.</param>
    internal void Stop(string? say, bool byMovement = false)
    {
        lock (_lock) { if (!_active) return; _active = false; }
        StickFeed.Clear();
        if (say == null) return;
        if (byMovement) Speech.SayEventAsync(say); else Speech.SayAsync(say);
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(TickMs);
            // a tick whole under the lock: a new drive (or a stop) from the Flow worker never meets a tick halfway through the old route
            try { lock (_lock) Tick(); }
            catch (Exception ex)
            {
                lock (_lock) _active = false;
                StickFeed.Clear();
                LogError($"[AutoDrive] {ex.GetType().Name}: {ex.Message}");
                Keep();   // the input back first: the player's keys were dead through the second's pause (review, 2026-11-14)
                Thread.Sleep(1000);
            }
            finally { Keep(); }
        }
    }

    /// <summary>The game sees none of the player's input while the stick is held — and the stick is let go BEFORE the input comes back.
    /// Only the drive's OWN stick: let go as the drive ends, never every idle tick — the stick is shared, and an idle drive clearing it every
    /// 33 ms left any other push standing still (the stick walk's probe, 2026-11-12: the hook fed a centred stick on every read).</summary>
    private void Keep()
    {
        bool want = _active;
        if (want == _holding) return;
        if (!want)
        {
            StickFeed.Clear();
            // a keyboard player's screen its keys back: the fed stick turned the game's device flag to the pad (the stick walk's gate, 2026-11-12)
            if (StickFeed.UsePad && !KeyBindings.PadInUse)
            {
                StickFeed.Kick();
                for (int i = 0; i < 10 && !StickFeed.Kicked; i++) Thread.Sleep(10);
            }
        }
        if (want) InputBlock.Block(InputBlock.AutoDrive); else InputBlock.Release(InputBlock.AutoDrive);
        _holding = want;
    }

    private void End(string why, string? say = null, bool byMovement = false)
    {
        Log($"[AutoDrive] to '{_said}' ended: {why}");
        Stop(say, byMovement);
    }

    private void Tick()
    {
        if (!_active) return;
        if (!GameHasFocus()) { End("the game lost focus"); return; }
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _field) { End("the field changed"); return; }
        // a battle (a Shadow caught the car), a scene, a menu: the stick let go at once, nothing said — the game's own screen speaks
        if (!Field.JokerCanMove()) { End("the game took Joker"); return; }
        if (MementosFloor.For(major, minor) is { InCar: false }) { End("out of the car"); return; }
        // the mod menu or the map cursor opened over the drive: the stick would go on driving under it (review, 2026-11-10); that screen speaks
        if (InputBlock.HeldByOthers(InputBlock.AutoDrive)) { End("a screen of the mod took the input"); return; }
        // the player's own stick or move key: theirs at once, nothing said (Haru, 2026-11-12)
        if (InputBlock.PlayerMovedAt > _startedAt) { End("the player moved"); return; }
        long now = Environment.TickCount64;
        // in the car the dungeon code's player position is the CAR's (Field.TryGetDungeonPosition)
        if (!Field.TryGetDungeonPosition(out float x, out float y, out float z))
        {
            StickFeed.Clear();
            if (_noPositionSince == 0) _noPositionSince = now;
            else if (now - _noPositionSince > NoPositionMs) End("no position");
            return;
        }
        _noPositionSince = 0;
        var here = new Vector2(x, z);

        // the target's own prompt: arrived, as the walk does (not one up as the drive set off, until it has gone)
        bool promptUp = StickWalker.PromptMeans(CheckPrompt.CurrentName, _name);
        if (_promptAtStart) _promptAtStart = promptUp;
        else if (promptUp) { Arrive(here, "its prompt is up"); return; }
        if (DriveSteer.Arrived(here, _corners, _start, SteerProfile.Drive)) { Arrive(here, "the route's end"); return; }

        if (Vector2.Distance(here, _lastSeen) > StuckCm) { _lastSeen = here; _lastMovedAt = now; }
        else if (now - _lastMovedAt > StuckMs)
        {
            End($"stuck at ({x:F0}, {y:F0}, {z:F0}), corner {ModWords.Of(_aim + 1, _corners.Count)}", ModWords.Get("nav.drive.in_the_way", "Auto drive stopped, something is in the way."), byMovement: true);
            return;
        }

        _aim = DriveSteer.Aim(here, _corners, _start, _aim, SteerProfile.Drive);
        var corner = _corners[_aim];
        var legFrom = _aim == 0 ? _start : _corners[_aim - 1];
        // well off the leg (a wall slid it aside, a turn taken wide): the route again from here
        if (DistanceToSegment(here, legFrom, corner) > OffRouteCm && now - _lastReplan > ReplanMs && _map is { } map)
        {
            _lastReplan = now;
            if (map.FindPath(new Vector3(x, y, z), _goal) is { Count: > 0 } again)
            {
                Log($"[AutoDrive] off the route at ({x:F0}, {z:F0}): planned again, {again.Count} corners");
                lock (_lock) { _corners = again.Select(p => new Vector2(p.X, p.Z)).ToList(); _start = here; _aim = 0; }
                return;
            }
        }

        Camera.Request();
        float yaw = Camera.Yaw;
        bool last = _aim == _corners.Count - 1;
        float turn = last ? 0f : DriveSteer.TurnDeg(legFrom, corner, _corners[_aim + 1]);
        float toCorner = Vector2.Distance(here, corner);
        var (right, ahead) = DriveSteer.Push(corner.X - x, corner.Y - z, yaw, DriveSteer.Tilt(toCorner, last, turn, SteerProfile.Drive));
        StickFeed.UsePad = InputBlock.PadPolled;
        StickFeed.Set(right, ahead);

        // what the car does with the stick, for the log: its way and speed over the last half second against the camera
        if (now - _loggedAt >= LogEveryMs)
        {
            var moved = here - _loggedAtPos;
            float secs = (now - _loggedAt) / 1000f;
            float heading = moved.LengthSquared() > 25f ? MathF.Atan2(moved.X, moved.Y) * 180f / MathF.PI : float.NaN;
            LogDebug($"[AutoDrive] at ({x:F0}, {z:F0}), corner {_aim + 1}/{_corners.Count} {toCorner / 100f:F1} m, camera {yaw:F0}, push ({right:F2}, {ahead:F2}) by {(StickFeed.UsePad ? "pad" : "keys")}; "
                     + $"moving {(float.IsNaN(heading) ? "-" : $"{heading:F0}")} at {moved.Length() / secs / 100f:F1} m/s");
            (_loggedAt, _loggedAtPos) = (now, here);
        }
    }

    private void Arrive(Vector2 here, string why)
    {
        End($"arrived ({why}) at ({here.X:F0}, {here.Y:F0}), {Vector2.Distance(here, new(_goal.X, _goal.Z)) / 100f:F1} m from it");
        Audio.UiSounds.Arrival?.Play();
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        float len2 = ab.LengthSquared();
        float k = len2 < 1f ? 0f : Math.Clamp(Vector2.Dot(p - a, ab) / len2, 0f, 1f);
        return Vector2.Distance(p, a + ab * k);
    }
}
