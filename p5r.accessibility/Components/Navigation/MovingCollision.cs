using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// Which pose the field's MOVING collision is in (RE_FINDINGS §82): for every moving model of the current Palace field
/// (<see cref="WalkMap.MovingIn"/>), the animation the game's own model plays now (<see cref="LayoutModels"/>: the layout
/// model with its resId and model ids, + 0xA8), or where its nodes say it stands when that says -1 (<see cref="MovingPose"/>),
/// published whole as <see cref="WalkMap.LivePoses"/> — WalkMap builds the
/// field's map with those poses, and again when one changes (the Castle Gate's shortcut opening). Free reads on its own
/// thread, a few times a second; nothing here speaks. A model matched by two live ones (the same resId and model in two
/// rooms) is left out rather than guessed.
/// </summary>
internal sealed class MovingCollision
{
    private const int PollMs = 300;
    private const float NoGroundCm = 60f;
    // twelve, not three: the game does not always list a model's collision nodes first - after a reload the open 153_3 shutter's grill came later and its first
    // three stood at its base, so it read shut (a player's log, 2026-12-13). MovingPose.Plausible keeps only the model's own.
    private const int NodesRead = 12;
    private readonly List<LayoutModels.Laid> _laid = new();
    private readonly System.Numerics.Vector3[] _nodes = new System.Numerics.Vector3[NodesRead];
    // A MODEL THE GAME HAS NOT ANIMATED (+ 0xA8 = -1) may be a floor that is there or a wall its script switched off: adding them all cut routes in six fields offline. Joker standing on
    // one proves it: the Hidden Chamber's elevator (live 3:-1) is the floor of Pull Lever 1, where a tester heard "No route" from 3 m (2026-11-01). Kept for the field while he plays it.
    private readonly HashSet<(int, int, int)> _stoodOn = new();
    private readonly HashSet<(int, int, int)> _built = new();   // logged once: a laid-out part whose collision the game has built
    private int _loads;
    private readonly Dictionary<int, float> _lastYaw = new();   // a spinning model's facing at the last poll: it rests when two agree
    private const float StillDeg = 0.5f;
    private readonly Dictionary<int, System.Numerics.Vector3> _lastShift = new();   // a model moved whole: its offset at the last poll (it rests when two agree)
    private const float StillCm = 1f;
    private (int, int) _yawField;

    /// <summary>navmesh\moving_rests.txt: (field, resId) -> the script flag that moves it from its laid-out pose, and its pose then.</summary>
    private static Dictionary<(int, int, int), (int Flag, int Open)> Rests => _rests ??= LoadRests();
    private static Dictionary<(int, int, int), (int Flag, int Open)>? _rests;

    private static Dictionary<(int, int, int), (int Flag, int Open)> LoadRests()
    {
        var table = new Dictionary<(int, int, int), (int, int)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "moving_rests.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 4 || line.StartsWith('#') || p[0].Length < 8) continue;
                    table[(int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)), int.Parse(p[1]))] = (int.Parse(p[2]), int.Parse(p[3]));
                }
            else Log("[Moving] navmesh\\moving_rests.txt missing");
        }
        catch (Exception ex) { LogError($"[Moving] moving_rests.txt: {ex.Message}"); }
        return table;
    }

    /// <summary>navmesh\moving_nodes.txt (tools\moving_nodes.py): (field, resId) -> pose -> its collision nodes' places: which pose a model stands in when the game says -1
    /// (MovingPose.ByPlaces; Madarame's 153_3 shutter, 2026-11-24).</summary>
    private static Dictionary<(int, int, int), Dictionary<int, System.Numerics.Vector3[]>> Places => _places ??= LoadPlaces();
    private static Dictionary<(int, int, int), Dictionary<int, System.Numerics.Vector3[]>>? _places;

    private static Dictionary<(int, int, int), Dictionary<int, System.Numerics.Vector3[]>> LoadPlaces()
    {
        var table = new Dictionary<(int, int, int), Dictionary<int, System.Numerics.Vector3[]>>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "moving_nodes.txt");
            if (!File.Exists(path)) { Log("[Moving] navmesh\\moving_nodes.txt missing"); return table; }
            foreach (string line in File.ReadLines(path))
            {
                if (MovingPose.ParsePlaces(line) is not { } p) continue;
                if (!table.TryGetValue((p.Major, p.Minor, p.ResId), out var poses)) table[(p.Major, p.Minor, p.ResId)] = poses = new();
                poses[p.Pose] = p.Places;
            }
        }
        catch (Exception ex) { LogError($"[Moving] moving_nodes.txt: {ex.Message}"); }
        return table;
    }

    internal MovingCollision()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.MovingCollision" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Moving] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(5000); }
        }
    }

    private void Tick()
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out _) || !Field.IsMetaverse(major)) return;
        // a load can be another story: what he stood on in that one proves nothing here, and a shelf still in its place would cut a room off again (the review, 2026-11-02)
        if (SaveLoadMenu.LoadOpenings != _loads) { _loads = SaveLoadMenu.LoadOpenings; _stoodOn.Clear(); }
        if (WalkMap.IsAssembled(major)) return;   // Mementos: no moving collision (its floor: MementosTracker)
        var here = WalkMap.MovingIn(major, minor);
        var doorsHere = WalkMap.DoorsIn(major, minor);
        var last = WalkMap.LivePoses;
        if (here.Count == 0 && doorsHere.Count == 0)
        {
            if (last.Major != major || last.Minor != minor) WalkMap.LivePoses = new(major, minor, new Dictionary<int, int>(), "");
            return;
        }
        if (here.Count > 0 && !LayoutModels.TryGet(_laid)) return;

        var anims = new Dictionary<int, int>();
        var spins = new Dictionary<int, WalkMap.Spin>();
        var shifted = new HashSet<int>();
        if (_yawField != (major, minor)) { _lastYaw.Clear(); _lastShift.Clear(); _yawField = (major, minor); }   // a resId names another model in another field
        foreach (var m in here)
        {
            // the game keeps the WHOLE id (room key × 1600 + resId: the prison's drawbridge is 1607, live 2026-10-27); matching
            // only resId % 1600 found nothing in any room after the first — the drawbridge stayed out of the walk map
            int found = 0, anim = -1;
            nint laid = 0;
            foreach (var l in _laid)
                if (l.ResId == m.ResId && l.Major == m.ModelMajor && l.Minor == m.ModelMinor) { found++; anim = l.Anim; laid = l.At; }
            if (found == 0)
                foreach (var l in _laid)
                    if (l.ResId == m.ResId % 1600 && l.Major == m.ModelMajor && l.Minor == m.ModelMinor) { found++; anim = l.Anim; laid = l.At; }
            // (155_2's platform, model 155_021, was 6420 in movable.bin and 4820 live - "no walking route" to everything, Haru 2026-11-13: the data's
            // room key was one off, dungeon_map.read_map, fixed at its cause 2026-11-14; a bare-on-both-sides match had stood in for it)
            if (found != 1) continue;
            // A SPINNING model (navmesh\moving_spin.txt): Kaneshiro's vault rings turn about their centre, three by their PINs and three by the Control Panel
            // (FINI_154_005: animations 2, 4, 5, past data the reader cannot step over). The game's own facing of its node 0, read now, turns its laid-out
            // triangles (Haru, 2026-11-11: "I need to move then check the way but the mod still see all the way open"). While it is turning, the last still
            // facing stands: the map is built again only once it rests.
            if (WalkMap.SpinTable.TryGetValue((major, minor, m.ResId), out var spinRef) && LayoutModels.TryReadFacing(laid, 0, out float yaw, out var place))
            {
                bool still = _lastYaw.TryGetValue(m.ResId, out float was) && MathF.Abs(WalkMap.Turn(yaw, was)) < StillDeg;
                _lastYaw[m.ResId] = yaw;
                // turning: the facing it last rested at stands; never seen at rest (the first poll in the field): where it is now — left out, the ring was open
                // ground for a poll (the review, 2026-11-11)
                if (!still && last.Major == major && last.Minor == minor && last.Spins?.TryGetValue(m.ResId, out var held) == true) spins[m.ResId] = held;
                else spins[m.ResId] = new WalkMap.Spin(MathF.Round(WalkMap.Turn(yaw, spinRef.Yaw)), spinRef.Pivot, place);
                anims[m.ResId] = MovingPose.LaidOut;
                continue;
            }
            // A model the game leaves AS LAID OUT until a flag (navmesh\moving_rests.txt): Kaneshiro's vault rings stand closed, -1, until their PIN; a ring is a circle,
            // so its nodes prove no pose. Its flag decides: clear = laid out, set = the opened pose (Haru, 2026-11-11: "they are closed till you open them by the right password")
            bool rests = false;
            if (anim < 0 && Rests.TryGetValue((major, minor, m.ResId), out var rest))
            {
                if (Native.GameFlags.IsSet(MementosGates.FullId(rest.Flag)) is not { } set) continue;
                (anim, rests) = (set ? rest.Open : MovingPose.LaidOut, true);
            }
            // -1 says only that no animation is playing: the Throne Room's portcullis stands lowered with it, and the map took it for raised (Haru's pocket, 2026-11-02)
            int nodes = anim < 0 && !rests ? MovingPose.Plausible(_nodes.AsSpan(0, LayoutModels.ReadNodes(laid, _nodes))) : 0;
            var places = Places.TryGetValue((major, minor, m.ResId), out var pl) ? pl : null;
            if (anim < 0 && !rests) anim = MovingPose.FromNodes(m.Poses, _nodes.AsSpan(0, nodes), places);
            if (anim < 0 && !rests)
            {
                // THE GAME'S OWN WORD on a part that plays nothing: its collision object is built (model + 0x4A8: FLD_OBJ_MODEL_COLLIS on builds it, off frees
                // it - FUN_1541b0360 / FUN_1541ae950) and its nodes stand where it is laid out: it is there. The fourth Palace's Great Corridor stands on
                // such a platform (155_021) - left out until Joker stood on it, every row of 155_2 said "no walking route" (Haru, 2026-11-13)
                if (!_stoodOn.Contains((major, minor, m.ResId)) && LayoutModels.CollisionBuilt(laid) == true && MovingPose.StandsLaidOut(m.Poses, _nodes.AsSpan(0, nodes), places))
                {
                    if (_built.Add((major, minor, m.ResId)))
                        Log($"[Moving] field {major}_{minor}: {m.ResId} (model {m.ModelMajor}_{m.ModelMinor}) stands as laid out, its collision on: it joins the walk map");
                }
                else if (!_stoodOn.Contains((major, minor, m.ResId)))
                {
                    // Only where the map has no ground under him: standing inside a solid wall's place proves the story moved it (the library's hidden room: its shelf, resId 1602,
                    // joined the map, cut the room off, and U said "Nothing new here").
                    if (!Field.TryGetDungeonPosition(out float x, out float y, out float z)) continue;
                    var at = new System.Numerics.Vector3(x, y, z);
                    if (WalkMap.For(major, minor) is not { } map || map.IslandOf(at, NoGroundCm) >= 0 || !WalkMap.StandsOn(m, at)) continue;
                    _stoodOn.Add((major, minor, m.ResId));
                    Log($"[Moving] field {major}_{minor}: Joker stands on {m.ResId} as laid out (model {m.ModelMajor}_{m.ModelMinor}): it joins the walk map");
                }
            }
            // A MODEL MOVED WHOLE by its script (156_11's elevator car, twelve meters up in its pose 3): its nodes on its pose's places, all moved by one offset -
            // the pose's triangles moved with them (a Spin with no turn), as the vault rings are turned
            if (anim >= 0 && places != null && places.TryGetValue(anim, out var posePlaces))
            {
                if (nodes == 0) nodes = MovingPose.Plausible(_nodes.AsSpan(0, LayoutModels.ReadNodes(laid, _nodes)));
                if (MovingPose.Shift(posePlaces, _nodes.AsSpan(0, nodes)) is { } offset)
                {
                    // taken once it RESTS (two polls agree), as a turning ring: a car on its way moves every poll, and each would build the map again; on its way
                    // the last resting offset stands
                    bool still = _lastShift.TryGetValue(m.ResId, out var was) && System.Numerics.Vector3.Distance(was, offset) < StillCm;
                    _lastShift[m.ResId] = offset;
                    WalkMap.Spin? held = last.Major == major && last.Minor == minor && last.Spins?.TryGetValue(m.ResId, out var h) == true ? h : null;
                    if (still) spins[m.ResId] = new WalkMap.Spin(0f, System.Numerics.Vector3.Zero, offset);
                    else if (held is { } keep) spins[m.ResId] = keep;
                    if (spins.ContainsKey(m.ResId)) shifted.Add(m.ResId);
                }
                else _lastShift.Remove(m.ResId);
            }
            anims[m.ResId] = anim;
        }
        // A KICK DOWN not kicked yet (KickParts): the part as the kick leaves it, so routes go across where it will lie; the walk ends at the Kick Down first
        foreach (var kick in KickParts.In(FieldTargets.KickTable(), major, minor))
            if (anims.ContainsKey(kick.Res) && KickParts.PlannedPose(kick, GameFlags.IsSet(MementosGates.FullId(kick.Bit))) is { } planned && anims[kick.Res] != planned)
                anims[kick.Res] = planned;
        // a moved model's offset to the decimeter: its nodes' reads must not rebuild the map at every poll
        string key = string.Join(",", anims.OrderBy(a => a.Key).Select(a => !spins.TryGetValue(a.Key, out var s) ? $"{a.Key}:{a.Value}"
            : shifted.Contains(a.Key) ? $"{a.Key}:{a.Value}@{MathF.Round(s.To.X / 10f) * 10:F0},{MathF.Round(s.To.Y / 10f) * 10:F0},{MathF.Round(s.To.Z / 10f) * 10:F0}"
            : $"{a.Key}:t{s.TurnDeg:F0}"));
        var doors = doorsHere.Count > 0 ? OpenDoors(doorsHere) : null;
        if (doorsHere.Count > 0) SealedDoors(doorsHere, ref doors);
        if (doors is { Count: > 0 }) key += "|doors " + string.Join(",", doors.OrderBy(d => d.Key).Select(d => $"{d.Key}:{d.Value}"));
        if (last.Major == major && last.Minor == minor && last.Key == key) return;
        WalkMap.LivePoses = new(major, minor, anims, key, spins.Count > 0 ? spins : null, doors is { Count: > 0 } ? doors : null);
        Log($"[Moving] field {major}_{minor}: {here.Count} moving model(s), {doorsHere.Count} door(s) that open; live {(key == "" ? "none found" : key)}");
    }

    // SEALED DOORS (Haru, 2026-11-13, at Futaba's Great Corridor: "this door is sealed now, but I can see the routes behind it and the mod thinks that
    // I can walk past it"): the walk map leaves every door out, so a door the player cannot open now was open ground - routes and lists went through it.
    // The game's own word that it cannot be opened: an enabled, present prompt naming it Sealed / Locked / Closed (FLDDNGCHECKNAME ids; the check table:
    // sub-types other than action, talk and place) within SealedNearCm of the door. Its SHUT pose then joins the map as walls (door id -> -1), unless the
    // game has it in an open pose. A door the player opens ("Open Door", "Unlock" - actions) stays out: a walk ends in front of it (WalkToShutDoor).
    private static readonly HashSet<int> SealedNameIds = new() { 49, 69, 86, 91, 113, 119, 157, 187, 189, 247, 253 };
    private const float SealedNearCm = 400f, SealedLevelCm = 300f;
    private const long SealedEveryMs = 1000;
    private long _sealedAt;
    private List<System.Numerics.Vector3> _sealedPrompts = new();

    private void SealedDoors(IReadOnlyList<WalkMap.Moving> doorsHere, ref Dictionary<int, int>? doors)
    {
        long now = Environment.TickCount64;
        if (now - _sealedAt >= SealedEveryMs)
        {
            _sealedAt = now;
            var found = new List<System.Numerics.Vector3>();
            foreach (var t in HitRecords.Read())
            {
                if (t.Sub is FieldTargets.SubTypeAction or FieldTargets.SubTypeTalk or FieldTargets.SubTypePlace || !SealedNameIds.Contains(t.TextId)) continue;
                if (!Present(t)) continue;
                found.Add(new System.Numerics.Vector3(t.Zone.Centre.X, t.Y, t.Zone.Centre.Y));
            }
            _sealedPrompts = found;
        }
        if (_sealedPrompts.Count == 0) return;
        foreach (var d in doorsHere)
        {
            if (doors != null && doors.ContainsKey(d.ResId)) continue;                       // the game has it open
            if (!d.Poses.TryGetValue(MovingPose.LaidOut, out var laid) || laid.Length == 0) continue;
            float midX = (laid.Min(v => v.X) + laid.Max(v => v.X)) / 2f, midZ = (laid.Min(v => v.Z) + laid.Max(v => v.Z)) / 2f, lowY = laid.Min(v => v.Y);
            foreach (var s in _sealedPrompts)
                if (MathF.Abs(s.X - midX) < SealedNearCm && MathF.Abs(s.Z - midZ) < SealedNearCm && MathF.Abs(s.Y - lowY) < SealedLevelCm)
                {
                    (doors ??= new Dictionary<int, int>())[d.ResId] = MovingPose.LaidOut;
                    break;
                }
        }
    }

    /// <summary>The hit's own presence flags, as the scanner reads them: its first three set, its last three clear (FieldNavigator.IsPresent);
    /// a flag that cannot be read: not present.</summary>
    private static bool Present(HitRecords.Hit t)
    {
        for (int s = 0; s < t.Flags.Length; s++)
        {
            if (!FieldTargets.IsUsed(t.Flags[s])) continue;
            if (GameFlags.IsSet(t.Flags[s]) is not bool on || (s < 3 ? !on : on)) return false;
        }
        return true;
    }

    /// <summary>The OPEN doors (WalkMap.DoorsIn) by the game's own door list (<see cref="DoorModels"/>): id -> the open pose it stands in (<see cref="DoorMatch"/>).</summary>
    private static Dictionary<int, int> OpenDoors(IReadOnlyList<WalkMap.Moving> doorsHere)
    {
        var open = new Dictionary<int, int>();
        var live = DoorModels.Read().Select(l => new DoorMatch.LiveDoor(l.ResId, l.At.X, l.At.Z, l.State)).ToList();
        if (live.Count == 0) return open;
        foreach (var d in doorsHere)
        {
            if (!d.Poses.TryGetValue(MovingPose.LaidOut, out var laid) || laid.Length == 0) continue;
            float minX = laid.Min(p => p.X), maxX = laid.Max(p => p.X), minZ = laid.Min(p => p.Z), maxZ = laid.Max(p => p.Z);
            var openPoses = d.Poses.Keys.Where(k => k >= 0).ToList();
            if (DoorMatch.OpenPose(d.ResId, (minX + maxX) / 2f, (minZ + maxZ) / 2f, openPoses, live) is { } pose) open[d.ResId] = pose;
        }
        return open;
    }
}
