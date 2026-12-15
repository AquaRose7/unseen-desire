namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// What the mod knows about each Palace DOOR (Haru, 2026-09-28: "if you walk pass a door it'll be opened and the pitch
/// will rise … closed doors lower pitch", as P4G did). ⚠ 2026-11-28 (Haru: "the mod can't tell if a door is open or closed ... when you open doors
/// then go to the safe room, the game closes the doors after that point and the mod still thinks they are open"): a door the GAME'S door list has
/// (Native.DoorModels, at its doorway: <see cref="DoorMatch.Doorway"/>) is told by the game - open now = Passed, barred (10) = Locked, shut = Unknown
/// unless the game refused it (below) - and what the mod learned of a field is forgotten when Joker enters it anew (a load shuts the game's doors).
/// The learning below is for a door the list does not have. The files cannot tell an open door from a shut one, and the game's
/// own "locked" mark — a minimap icon whose flag is set when the door is tried (0x2000023A for Kamoshida's lock door,
/// RE_FINDINGS §57e) — is not tied to a door position yet. So the mod LEARNS, like a sighted player does:
///   Passed — Joker WALKED THROUGH: he came within <see cref="Zone"/> of the door on one side of it and left it on the
///            other (sides by the door model's facing, palace_actions.txt). ⚠ Nearness alone lied: auto-walk put him
///            45 cm from Kamoshida's shut lock door's centre, and a door he walks PAST along the wall stays on one side;
///   Locked — the game said the door will not open (DialogueReader.LastLine: "This door's locked from the other
///            side...", "the lock's on the other side?", "It ain't openin'?" — <see cref="WontOpen"/>) within 3 s,
///            while Joker stood within <see cref="Zone"/> of a door. ⚠ English text match.
/// Walking through a locked-marked door makes it Passed (it is open now). Kept for this session, per field and door
/// position; the Doors list and the wall sounds' door tone read it. Fed by <see cref="ZoneTracker"/>'s poll (it runs in
/// every field whatever the settings), read from any thread.
/// </summary>
internal static class DoorStates
{
    internal enum State { Unknown, Passed, Locked }

    private const float Zone = 150f, SameFloor = 150f, SideMargin = 20f;   // cm
    private static readonly object _lock = new();
    private static readonly Dictionary<(int, int, int, int), State> _states = new();
    private static (int, int, int, int)? _inZone;    // the door whose zone Joker is in
    private static int _entrySide;                    // the side he came in on: +1 / -1 (0 = not yet clear of the plane)
    private static long _lineSeen;
    private static int _goals;

    // Every way the game has said a door will not open (Haru's logs, 2026-09-28): "This door's locked from the other
    // side...", "Huh, the lock's on the other side?" — the FIRST try, which "locked" alone missed (Haru had to press
    // twice) — "It ain't openin'?" (a room the party is done with), the door scripts' "The door is tightly sealed."
    // The Palace scripts' other refusals (read from FSCR015x - 016x, 2026-11-02; Ann's "...We can't get in this way." sent a walk and U to the Throne Room's door twice in Haru's log):
    // "We can't go in this room right now.", "Looks like we can't go that way.", "We can't get through here.", "It does not seem to be opening...", "there is no way to open this door".
    // The heist day's locked hall door, tried again after its scene (FSCR0153_009_150, 2026-11-06): "Leaving this way will be impossible. We must hurry
    // and search for another exit!" — the scene's new goal had forgotten the lock, and this second refusal did not teach it back.
    // \block = lock, locked, lock's — not "unlock" or "block". ⚠ English text match.
    private static readonly System.Text.RegularExpressions.Regex WontOpen = new(@"\block|ain't openin|won't open|not open|sealed|won't budge|can't get in|can't get through|can't go in|can't go that way|no way to open|seem to be opening|this way will be impossible",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    private static (int, int, int, int) Key(int major, int minor, float x, float z) => (major, minor, (int)MathF.Round(x), (int)MathF.Round(z));

    /// <summary>A door of the game's list at its doorway (<see cref="DoorMatch.Doorway"/>), with the animation it plays (DoorModels).</summary>
    internal readonly record struct Doorway(float X, float Y, float Z, int State, float HalfWidth = 0f)
    {
        internal bool Open => DoorLocks.OpenInGame(State);
        internal bool Barred => State == 10;
    }

    private static List<Doorway> _live = new();
    private static (int, int) _liveField = (-1, -1);
    private static long _liveAt;
    private const long LiveEveryMs = 300;
    internal const float DoorwayCm = 150f;   // as FieldNavigator.DoorSameCm: a door listed at its prompt, 1.1 m before its frame (152_1)

    /// <summary>The game's doors of this field now, each at its doorway. Free reads; asked by a poll or a key, never per sample.</summary>
    internal static List<Doorway> LiveDoorways(int major, int minor)
    {
        var data = Data(major, minor);
        var list = new List<Doorway>();
        foreach (var d in Native.DoorModels.Read())
        {
            var (x, z, half) = DoorMatch.Doorway(new DoorMatch.LiveDoor(d.ResId, d.At.X, d.At.Z, d.State), data);
            // never under the old fixed 120 cm: a small door, or one turned across the axes (its box's longer side understates it), keeps that (review)
            list.Add(new Doorway(x, d.At.Y, z, d.State, half > 0f ? MathF.Max(half + DoorEdgeCm, MinHalfCm) : 0f));
        }
        return list;
    }

    /// <summary>One live door's doorway.</summary>
    internal static (float X, float Z) DoorwayOf(int major, int minor, Native.DoorModels.Door d)
    {
        var (x, z, _) = DoorMatch.Doorway(new DoorMatch.LiveDoor(d.ResId, d.At.X, d.At.Z, d.State), Data(major, minor));
        return (x, z);
    }

    private const float DoorEdgeCm = 30f, MinHalfCm = 120f;   // past the frame's half width: a path that grazes its edge

    private static readonly Dictionary<(int, int), List<(int Id, float MidX, float MidZ, float Half)>> _data = new();

    /// <summary>The field's door frames from door_leaves.bin (static data): read once per field (review: MapFor rebuilt them per spot per barred door).</summary>
    private static List<(int Id, float MidX, float MidZ, float Half)> Data(int major, int minor)
    {
        lock (_data)
        {
            if (!_data.TryGetValue((major, minor), out var list)) _data[(major, minor)] = list = Frames(major, minor);
            return list;
        }
    }

    private static List<(int Id, float MidX, float MidZ, float Half)> Frames(int major, int minor)
        => WalkMap.DoorsIn(major, minor)
            .Where(m => m.Poses.TryGetValue(MovingPose.LaidOut, out var laid) && laid.Length > 0)
            .Select(m =>
            {
                var laid = m.Poses[MovingPose.LaidOut];
                float minX = laid.Min(v => v.X), maxX = laid.Max(v => v.X), minZ = laid.Min(v => v.Z), maxZ = laid.Max(v => v.Z);
                return (m.ResId, (minX + maxX) / 2f, (minZ + maxZ) / 2f, MathF.Max(maxX - minX, maxZ - minZ) / 2f);
            }).ToList();

    /// <summary>The state a door is told by: the game's (<paramref name="liveState"/>: open, barred) over what was learned; a refusal learned holds while
    /// it is shut. Pure.</summary>
    internal static State Merge(int liveState, State learned)
        => liveState == -1 ? learned                                         // playing nothing: no word from the game (review)
           : DoorLocks.OpenInGame(liveState) ? State.Passed : liveState == 10 ? State.Locked : learned == State.Locked ? State.Locked : State.Unknown;

    internal static State Of(int major, int minor, float x, float z)
    {
        lock (_lock)
        {
            var learned = _states.TryGetValue(Key(major, minor, x, z), out var s) ? s : State.Unknown;
            if ((major, minor) != _liveField) return learned;
            Doorway? best = null;
            float bestD = float.MaxValue;
            foreach (var d in _live)
            {
                if (MathF.Abs(d.X - x) >= DoorwayCm || MathF.Abs(d.Z - z) >= DoorwayCm) continue;
                float dist = (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z);
                // the nearest; a double door's two leaves a hair apart: the open one (review)
                if (best == null || dist < bestD - 1f || (MathF.Abs(dist - bestD) <= 1f && d.Open && !best.Value.Open)) (best, bestD) = (d, dist);
            }
            return best is { } b ? Merge(b.State, learned) : learned;
        }
    }

    /// <summary>One poll: Joker at (x, y, z) among this field's places.</summary>
    internal static void Observe(int major, int minor, float x, float y, float z, FieldNavigator.Place[] places)
    {
        // the game's doors, a few times a second; a field entered anew forgets what was learned of it (the load shut its doors)
        long now = Environment.TickCount64;
        if ((major, minor) != _liveField || now - _liveAt >= LiveEveryMs)
        {
            var live = LiveDoorways(major, minor);
            lock (_lock)
            {
                // ... only what was PASSED (the load shut the doors): a refusal ("locked from the other side") still holds - a safe room's round trip forgot
                // it (review, 2026-11-28); a new goal from the game clears refusals, below
                if ((major, minor) != _liveField)
                    foreach (var k in _states.Where(d => d.Key.Item1 == major && d.Key.Item2 == minor && d.Value == State.Passed).Select(d => d.Key).ToList())
                        _states.Remove(k);
                (_live, _liveField, _liveAt) = (live, (major, minor), now);
            }
        }

        FieldNavigator.Place? nearest = null;
        float best = float.MaxValue;
        foreach (var d in places)
        {
            if (!d.IsDoor || MathF.Abs(d.Y - y) > SameFloor) continue;
            float dist = MathF.Sqrt((d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z));
            if (dist < best) { best = dist; nearest = d; }
        }

        long at = Volatile.Read(ref DialogueReader.LastLineAt);
        bool lockedLine = at != _lineSeen && Environment.TickCount64 - at < 3000 && WontOpen.IsMatch(DialogueReader.LastLine);
        _lineSeen = at;

        lock (_lock)
        {
            // a new goal from the game: a door that refused may open now ("We can't go in this room right now. Let's check elsewhere."). One still locked says so again
            if (DayChange.GoalsSeen != _goals)
            {
                _goals = DayChange.GoalsSeen;
                foreach (var refused in _states.Where(d => d.Value == State.Locked).Select(d => d.Key).ToList()) _states.Remove(refused);
            }
            if (nearest is { } door && best < Zone)
            {
                var key = Key(major, minor, door.X, door.Z);
                if (_inZone != key) { _inZone = key; _entrySide = 0; }
                // which side of the door plane: along its facing, clear of a margin
                float along = (x - door.X) * door.NX + (z - door.Z) * door.NZ;
                int side = door.NX == 0 && door.NZ == 0 ? 0 : along > SideMargin ? 1 : along < -SideMargin ? -1 : 0;
                if (_entrySide == 0) _entrySide = side;
                else if (side != 0 && side != _entrySide)
                {
                    _entrySide = side;
                    if (!_states.TryGetValue(key, out var was) || was != State.Passed)
                    {
                        _states[key] = State.Passed;
                        Utils.Log($"[Doors] {major}_{minor} door at ({door.X:F0}, {door.Z:F0}) walked through");
                    }
                }
                if (lockedLine && (!_states.TryGetValue(key, out var s) || s != State.Locked))
                {
                    _states[key] = State.Locked;
                    Utils.Log($"[Doors] {major}_{minor} door at ({door.X:F0}, {door.Z:F0}) is LOCKED (\"{DialogueReader.LastLine}\")");
                }
            }
            else _inZone = null;
        }
    }
}
