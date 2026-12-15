using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// MOVING COLLISION (RE_FINDINGS §82; Haru, 2026-10-19, at the Castle Gate: "one is one I can use and the other not … a
/// shortcut"). A Palace room lays out collision models that the field's script MOVES — the Castle Gate's `m151_002atari`
/// is the raised right side's floor: animation 1 while the shortcut is shut puts it 50 m north, so the climb onto it has
/// nowhere to land; animation 0 puts it in place. The static <c>.tri</c> leave these models out; <c>navmesh\movable.bin</c>
/// (tools\movable_collision.py) holds each one's triangles in each pose, and the map is built with the pose the GAME plays
/// now (<see cref="LivePoses"/>, read by MovingCollision from the model table) — a model with no animation set (-1) whose nodes
/// stand as laid out, or one not found, stays out, as before. A pose's triangles outside the static map's bounds are dropped (the "away" pose:
/// it must not stretch the grid). The pose set changing (the shortcut opening) builds the map again (<see cref="For"/>).
/// </summary>
internal sealed partial class WalkMap
{
    /// <summary>One moving collision model of a field: its table id (room key × 1600 + the layout's resId, the script's
    /// FLD_OBJ_CNV_RESHND id), its model, and its triangles (3 corners each) per pose — -1 = as laid out, else an animation.</summary>
    internal sealed record Moving(int ResId, int ModelMajor, int ModelMinor, IReadOnlyDictionary<int, Vector3[]> Poses);

    /// <summary>The animation each moving model of a field plays now (keyed by <see cref="Moving.ResId"/>), published whole by
    /// MovingCollision; walktest leaves it empty (the static map).</summary>
    internal sealed record PoseSet(int Major, int Minor, IReadOnlyDictionary<int, int> AnimByRes, string Key, IReadOnlyDictionary<int, Spin>? Spins = null,
                                   IReadOnlyDictionary<int, int>? Doors = null);

    /// <summary>A SPINNING model's live turn (navmesh\moving_spin.txt): its laid-out triangles (pose -1) turned by <paramref name="TurnDeg"/> about
    /// <paramref name="From"/> (its laid-out pivot) and set at <paramref name="To"/> (where the game has the pivot now). Kaneshiro's vault rings: the
    /// game's own facing, read live, instead of animations the reader cannot reach (RE_FINDINGS §125).</summary>
    internal readonly record struct Spin(float TurnDeg, Vector3 From, Vector3 To);

    /// <summary>navmesh\moving_spin.txt (tools\movable_spin.py): (field, resId) -> the collision node's laid-out yaw and pivot.</summary>
    internal static IReadOnlyDictionary<(int, int, int), (float Yaw, Vector3 Pivot)> SpinTable => _spinTable ??= LoadSpins();
    private static Dictionary<(int, int, int), (float Yaw, Vector3 Pivot)>? _spinTable;

    private static Dictionary<(int, int, int), (float Yaw, Vector3 Pivot)> LoadSpins()
    {
        var table = new Dictionary<(int, int, int), (float, Vector3)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "moving_spin.txt");
            if (!File.Exists(path)) return table;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            foreach (string line in File.ReadLines(path))
            {
                string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (p.Length < 6 || line.StartsWith('#') || p[0].Length < 8) continue;
                table[(int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)), int.Parse(p[1]))] =
                    (float.Parse(p[2], c), new Vector3(float.Parse(p[3], c), float.Parse(p[4], c), float.Parse(p[5], c)));
            }
        }
        catch (Exception ex) { LogError($"[WalkMap] moving_spin.txt: {ex.Message}"); }
        return table;
    }

    /// <summary>The turn from a laid-out yaw to a live one, in -180 .. 180.</summary>
    internal static float Turn(float liveYaw, float laidYaw)
    {
        float t = (liveYaw - laidYaw) % 360f;
        return t >= 180f ? t - 360f : t < -180f ? t + 360f : t;
    }

    private static Vector3[] Spun(Vector3[] laid, Spin s)
    {
        float r = s.TurnDeg * MathF.PI / 180f, cos = MathF.Cos(r), sin = MathF.Sin(r);
        var v = new Vector3[laid.Length];
        for (int i = 0; i < laid.Length; i++)
        {
            float x = laid[i].X - s.From.X, z = laid[i].Z - s.From.Z;   // a turn that raises atan2(z, x) by the turn: the yaw's sense
            v[i] = new Vector3(s.To.X + x * cos - z * sin, laid[i].Y - s.From.Y + s.To.Y, s.To.Z + x * sin + z * cos);
        }
        return v;
    }
    internal static volatile PoseSet LivePoses = new(-1, -1, new Dictionary<int, int>(), "");

    private static Dictionary<(int, int), List<Moving>>? _movingTable;
    private static readonly List<Moving> NoMoving = new();
    private List<Moving> _movingHere = NoMoving;   // this field's moving models (any pose), for MovingCovers

    // THE TABLES' OWN LOCK, never _cacheLock (the session review, 2026-12-15): Load runs under _buildLock and asks for these, while WalkMap.For holds _cacheLock
    // and then takes _buildLock for a field's first map - the two orders froze both threads (walktest --locks). They guard only their one-time load.
    private static readonly object _tablesLock = new();

    /// <summary>The field's moving collision models (navmesh\movable.bin, read once).</summary>
    internal static IReadOnlyList<Moving> MovingIn(int major, int minor)
    {
        lock (_tablesLock)
        {
            _movingTable ??= LoadMoving();
            return _movingTable.TryGetValue((major, minor), out var list) ? list : NoMoving;
        }
    }

    private static Dictionary<(int, int), List<Moving>>? _doorTable;

    /// <summary>OPEN DOORS (navmesh\door_leaves.bin, tools\door_leaves.py; Haru, 2026-11-13: the "doors left out" rule changed): every Palace door whose
    /// model has an open pose with its doorway's middle free — the laid-out (shut) pose -1, never added, to match the live door by its place, and the open
    /// poses. Kept apart from <see cref="MovingIn"/>: what a moving model gets (a part not found live ends a walk, "stood on", a climb's landing) is
    /// not a door's. A shut door adds nothing; the walk still ends at one on its way (FieldNavigator.WalkToShutDoor).</summary>
    internal static IReadOnlyList<Moving> DoorsIn(int major, int minor)
    {
        lock (_tablesLock)
        {
            _doorTable ??= LoadPoseFile("door_leaves.bin", "P5DL");
            return _doorTable.TryGetValue((major, minor), out var list) ? list : NoMoving;
        }
    }

    /// <summary>A walk map for a test with EVERY door open (walktest's WT_DOORS=open): each door in its first open pose, or in
    /// <see cref="AllDoorsPose"/> where it has that one (WT_DOORS=open:4 — the other side's swing).</summary>
    internal static bool AllDoorsOpen;
    internal static int AllDoorsPose = -1;

    private static Dictionary<(int, int), List<Moving>> LoadMoving() => LoadPoseFile("movable.bin", "P5MV");

    private static Dictionary<(int, int), List<Moving>> LoadPoseFile(string file, string magic)
    {
        var table = new Dictionary<(int, int), List<Moving>>();
        string path = Path.Combine(ModDir, "navmesh", file);
        if (!File.Exists(path)) return table;
        byte[] d = File.ReadAllBytes(path);
        if (d.Length < 8 || d[0] != magic[0] || d[1] != magic[1] || d[2] != magic[2] || d[3] != magic[3]) return table;
        int o = 8, entries = BitConverter.ToInt32(d, 4);
        for (int e = 0; e < entries && o + 12 <= d.Length; e++)
        {
            int major = BitConverter.ToUInt16(d, o), minor = BitConverter.ToUInt16(d, o + 2), res = BitConverter.ToUInt16(d, o + 4);
            int mj = BitConverter.ToUInt16(d, o + 6), mn = BitConverter.ToUInt16(d, o + 8), poses = BitConverter.ToUInt16(d, o + 10);
            o += 12;
            var byPose = new Dictionary<int, Vector3[]>();
            for (int p = 0; p < poses; p++)
            {
                int anim = BitConverter.ToInt32(d, o), n = BitConverter.ToInt32(d, o + 4);
                o += 8;
                var v = new Vector3[n * 3];
                for (int i = 0; i < n * 3; i++, o += 12)
                    v[i] = new Vector3(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4), BitConverter.ToSingle(d, o + 8));
                byPose[anim] = v;
            }
            (table.TryGetValue((major, minor), out var list) ? list : table[(major, minor)] = new()).Add(new Moving(res, mj, mn, byPose));
        }
        return table;
    }

    /// <summary>The triangles the moving models add now: for each model whose live animation has a pose, that pose's
    /// triangles lying wholly inside the static bounds.</summary>
    private static List<Vector3> MovingTris(IReadOnlyList<Moving> here, IReadOnlyDictionary<int, int>? anims, IReadOnlyDictionary<int, Spin>? spins,
                                            float minX, float maxX, float minZ, float maxZ, out string used)
    {
        var add = new List<Vector3>();
        var names = new List<string>();
        if (anims != null)
            foreach (var m in here)
            {
                // -1 (as laid out) reaches here only for a model Joker has stood on (MovingCollision), or a spinning one: turned as the game has it
                if (!anims.TryGetValue(m.ResId, out int anim) || !m.Poses.TryGetValue(anim, out var v)) continue;
                bool spun = false;
                // turned or moved as the game has it: the pose it plays (a moved whole model, 156_11's elevator car), or as laid out (the vault rings play none)
                if (spins != null && spins.TryGetValue(m.ResId, out var spin)) (v, spun) = (Spun(v, spin), true);
                int before = add.Count;
                for (int i = 0; i + 2 < v.Length; i += 3)
                    if (Inside(v[i]) && Inside(v[i + 1]) && Inside(v[i + 2])) { add.Add(v[i]); add.Add(v[i + 1]); add.Add(v[i + 2]); }
                names.Add($"{m.ResId} (model {m.ModelMajor}_{m.ModelMinor}) " + (spun && spins![m.ResId] is var sp   // lang: id (logged)
                              ? sp.TurnDeg == 0f && sp.From == Vector3.Zero ? $"pose {anim} moved ({sp.To.X:F0}, {sp.To.Y:F0}, {sp.To.Z:F0})" : $"turned {sp.TurnDeg:F0}"   // lang: id (logged)
                              : $"pose {anim}")
                          + $": {ModWords.Of((add.Count - before) / 3, v.Length / 3)}");
            }
        used = string.Join("; ", names);
        return add;
        bool Inside(Vector3 p) => p.X >= minX && p.X <= maxX && p.Z >= minZ && p.Z <= maxZ;
    }

    /// <summary>Is <paramref name="p"/> standing on this model as laid out? A floor triangle under it within <see cref="StandsOnCm"/>, and none just over his head: inside a solid
    /// model there is a face above him as well as below.</summary>
    internal static bool StandsOn(Moving m, Vector3 p)
    {
        if (!m.Poses.TryGetValue(-1, out var v)) return false;
        bool under = false;
        for (int i = 0; i + 2 < v.Length; i += 3)
        {
            Vector3 a = v[i], b = v[i + 1], c = v[i + 2];
            var n = Vector3.Cross(b - a, c - a);
            if (MathF.Abs(n.Y) < 0.7f * n.Length() || MathF.Abs(n.Y) < 1e-3f) continue;      // a wall
            float d1 = Side(p, a, b), d2 = Side(p, b, c), d3 = Side(p, c, a);
            if ((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0)) continue;       // not over it
            float y = a.Y + (n.X * (a.X - p.X) + n.Z * (a.Z - p.Z)) / n.Y;
            if (MathF.Abs(y - p.Y) < StandsOnCm) under = true;
            else if (y > p.Y && y - p.Y < HeadRoomCm) return false;
        }
        return under;
        static float Side(Vector3 q, Vector3 u, Vector3 w) => (q.X - w.X) * (u.Z - w.Z) - (u.X - w.X) * (q.Z - w.Z);
    }
    private const float StandsOnCm = 40f, HeadRoomCm = 260f;

    /// <summary>Does some pose of a moving model have ground at <paramref name="p"/> (within a metre, at about its height)? A
    /// climb or jump that lands there is offered only while the map has ground there NOW (FieldNavigator.LandsNowhere).</summary>
    internal bool MovingCovers(Vector3 p)
    {
        foreach (var m in _movingHere)
            foreach (var v in m.Poses.Values)
                for (int i = 0; i + 2 < v.Length; i += 3)
                {
                    Vector3 a = v[i], b = v[i + 1], c = v[i + 2];
                    if (p.X < MathF.Min(a.X, MathF.Min(b.X, c.X)) - 100f || p.X > MathF.Max(a.X, MathF.Max(b.X, c.X)) + 100f
                        || p.Z < MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) - 100f || p.Z > MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) + 100f) continue;
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    float len = n.Length();
                    if (len < 1e-3f || MathF.Abs(n.Y) / len < MinUpNormal) continue;
                    for (float dx = -100f; dx <= 100f; dx += 50f)
                        for (float dz = -100f; dz <= 100f; dz += 50f)
                            if (Barycentric(p.X + dx, p.Z + dz, a, b, c, out float y) && MathF.Abs(y - p.Y) <= SnapHeight) return true;
                }
        return false;
    }
}
