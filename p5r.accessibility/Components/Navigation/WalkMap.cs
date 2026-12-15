using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// Where the player can walk in a field, and the way from A to B — OUR pathfinder, because the
/// game has none to borrow (RE_FINDINGS.md §19: RUN_TRANSLATE is a straight rail; only 17 path
/// files ship).
///
/// Source: the field's own collision triangles (<c>navmesh\Fmmm_nnn.tri</c>, extracted offline by
/// <c>database\tools\build_navmesh.py</c> from the <c>fldCollisObj</c> meshes of the field model —
/// COLLISION_RESEARCH.md). One file holds the WHOLE field: every division and every floor. So
/// the map is LAYERED: each 20 cm cell keeps every walkable surface height found in it, and two
/// neighbouring surfaces connect only when the step between them is small. Floors stacked above
/// each other stay separate, and a ramp or staircase is simply a run of small steps.
///
///   walkable surface = triangle whose normal points mostly up
///   blocker          = every other triangle (walls, furniture sides), with the height range it covers IN THAT CELL
///                      (so the frame around a doorway does not seal the doorway — <see cref="ColumnSpan"/>)
///   a surface cell is OPEN when no blocker and no other surface crosses the body space above it
///   a surface cell is SAFE when all eight neighbours are open too — paths prefer safe cells, so
///   routes keep a body-width off walls but can still squeeze through a narrow gap
///
/// Not in the mesh, so not known here: doors that are shut, NPCs, story barricades.
/// Pure computation on a worker thread — nothing here touches the game.
/// </summary>
internal sealed partial class WalkMap
{
    private const float MinUpNormal = 0.6f;      // ~53 degrees: steeper than this is a wall
    private const float BodyLow = 25f, BodyHigh = 160f;   // cm above the surface that must be free
    // Two surfaces closer than this in one cell are ONE (a rug on a floor); a surface this far or more above another COVERS it.
    // ⚠ The cover once began at BodyLow too: a floor running on under a ramp stayed open where the ramp was 10–25 cm above it,
    // the step from the floor took the floor (the first surface in reach), and one cell on the ramp was out of a step's reach —
    // the Throne Room's grand staircase (F151_011) was its own island, unlisted and unroutable (Haru, 2026-10-22).
    private const float SameSurface = 10f;
    private const float MaxStep = 35f;           // height change allowed between neighbouring cells
    private const float SnapHeight = 120f;       // how far from the asked height a surface may be
    private const float UnsafeCost = 3f;
    private const float WideSafeCost = 2.5f, WideUnsafeCost = 4f;   // the stick walk's wide route: a cell under two rings of open ground costs more
    private const float ZoneMargin = 10f;        // cm a stop keeps inside a prompt's zone when it can
    private const float ZoneNudgeCm = 12f;       // how far past a cell centre a stop may go to reach a thin zone (a stop 12 cm from a wall went through it: the cell has 30 to spare)
    private const float GoalReach = 300f;        // a target may sit this far from walkable ground
    // 8 since 2026-11-06 (was 6): a one-cell seam in 153_9's passage out of the swing's south pocket kept six levels (two below the
    // floor, a 10 m surface, decorations) and FillSeams could not add the 12 m floor across it — the walk map read a 2 m drop where
    // Joker walks over, and the pocket was an island with "no walking route" anywhere (Haru, 2026-11-06)
    private const int MaxLayers = 8;
    private const float JogLength = 90f;         // legs shorter than this are grid artefacts, not turns
    private const float StopBackCm = 100f;       // how far back along its last leg a walk's stop may move off a wall
    private const int StopRing = 2;              // cells of open ground all round a walk's stop (2 = 50 cm off any wall)
    private const int BodyCells = 4;             // cells of open ground across, on both axes, for a body to fit between two walls (80 cm)
    private const float TightGainCm = 100f;      // how much nearer a tight stop must be than a roomy one to be taken

    private readonly float _cell, _x0, _z0;
    private readonly int _w, _h;
    private readonly float[]?[] _heights;        // per cell: walkable surface heights
    private readonly bool[]?[] _open, _safe;
    private bool _realWorld;                     // a real-world field, not a Palace (the room cut's one-piece rule)

    internal readonly record struct Node(int Cell, int Layer);

    private WalkMap(float cell, float x0, float z0, int w, int h)
    {
        (_cell, _x0, _z0, _w, _h) = (cell, x0, z0, w, h);
        _heights = new float[]?[w * h];
        _open = new bool[]?[w * h];
        _safe = new bool[]?[w * h];
    }

    // ── loading ──────────────────────────────────────────────────────────────────────────

    private static readonly object _cacheLock = new();
    private static (int major, int minor) _cachedField = (-1, -1);
    private static string _cachedPoses = "";
    private static WalkMap? _cached;
    private static PoseSet? _seenLive;      // the published poses and floor the cached map was last asked with
    private static FloorSet? _seenFloor;

    /// <summary>A NEW POSE AFTER, A MAP MEANWHILE (Haru, 2026-11-25: "the first time I use it lag a little ... when I press = it doesn't move"): when the
    /// SAME field's moving collision changes pose, the new map is built in the background and every caller keeps the map it had until it is
    /// ready - a key press waited 0.69 s on the vault rings' first live poses (154_5), 0.31 s in 154_3. Off (walktest, modtests): built in the
    /// caller, as before. Set by the mod at its start.</summary>
    internal static bool BuildAside;
    private static readonly object _buildLock = new();   // every Load, so two never run at once (the sync one takes it inside _cacheLock; the aside one alone)
    private static string _buildingPoses = "";           // under _cacheLock: the poses an aside build is making
    private static string _askedPoses = "";              // under _cacheLock: the poses last asked for (a pose that went back before the aside build ended)

    /// <summary>The current field's map, built once and shared by every feature that needs it — again when the field's
    /// moving collision changes pose (<see cref="LivePoses"/>; the locked doors carried over), and in Mementos when the floor's
    /// layout changes (<see cref="LiveFloor"/>; none yet = no map).</summary>
    internal static WalkMap? For(int major, int minor)
    {
        var live = LivePoses;
        var floor = LiveFloor;
        // Both are published whole, and only when they change: the same two objects as the last call = the same key, without
        // building it (in Mementos ~700 characters per call, many calls a second: full review, 2026-10-26).
        lock (_cacheLock)
            if (_cachedField == (major, minor) && ReferenceEquals(live, _seenLive) && ReferenceEquals(floor, _seenFloor)) return _cached;
        bool ours = live.Major == major && live.Minor == minor;
        bool assembled = IsAssembled(major), onFloor = assembled && floor.Major == major && floor.Minor == minor && floor.Parts.Count > 0;
        string poses = (ours ? live.Key : "") + (onFloor ? "|" + floor.Key : "");
        lock (_cacheLock)
        {
            _askedPoses = poses;
            if (_cachedField != (major, minor) || _cachedPoses != poses)
            {
                // the same field, a moving part's new pose: built aside, the map it had served meanwhile
                if (BuildAside && !assembled && _cached != null && _cachedField == (major, minor))
                {
                    if (_buildingPoses != poses)
                    {
                        _buildingPoses = poses;
                        var (anims, spins, doorPoses) = (ours ? live.AnimByRes : null, ours ? live.Spins : null, ours ? live.Doors : null);
                        Task.Run(() => BuildAsideNow(major, minor, poses, anims, spins, doorPoses));
                    }
                    (_seenLive, _seenFloor) = (live, floor);
                    return _cached;
                }
                var doors = _cachedField == (major, minor) && !assembled ? _cached?._doorList : null;
                var walls = _cachedField == (major, minor) && !assembled ? _cached?._wallList : null;
                lock (_buildLock)
                    _cached = assembled ? (onFloor ? Load(major, minor, null, floor) : null)
                        : Load(major, minor, ours ? live.AnimByRes : null, null, ours ? live.Spins : null, ours ? live.Doors : null);
                (_cachedField, _cachedPoses, _buildingPoses) = ((major, minor), poses, "");
                if (doors != null) _cached?.SetClosedDoors(doors, walls);
            }
            (_seenLive, _seenFloor) = (live, floor);
            return _cached;
        }
    }

    /// <summary>THIS FIELD WITH ITS MOVING PARTS IN OTHER POSES (<see cref="Drawbridges"/>: would a route go with the bridge down?): a map of its own,
    /// never the shared one, with this map's closed doors and laser walls carried over. Built in the caller (152_1: ~130 ms), kept by the caller.
    /// Null when the live poses are another field's. <paramref name="live"/>: the caller's read of <see cref="LivePoses"/>, the one its cache key was
    /// made from (two reads could be two poses: a map kept under the older pose's key).</summary>
    internal WalkMap? WithPoses(int major, int minor, IReadOnlyDictionary<int, int> anims, PoseSet live)
    {
        if (live.Major != major || live.Minor != minor) return null;
        WalkMap? built;
        lock (_buildLock) built = Load(major, minor, anims, null, live.Spins, live.Doors);
        List<(Vector3 At, float NX, float NZ)>? doors;
        List<BeamLine.Beam>? walls;
        lock (_cacheLock) (doors, walls) = (_doorList, _wallList);
        if (built != null && doors != null) built.SetClosedDoors(doors, walls);
        return built;
    }

    /// <summary>The aside build (<see cref="BuildAside"/>): Load without the cache's lock, then the swap - only if the field and the poses it was
    /// built for are still the ones asked (else the next call asks again); the closed doors carried over as the sync build does.</summary>
    private static void BuildAsideNow(int major, int minor, string poses, IReadOnlyDictionary<int, int>? anims, IReadOnlyDictionary<int, Spin>? spins,
                                      IReadOnlyDictionary<int, int>? doorPoses)
    {
        WalkMap? built = null;
        try { lock (_buildLock) built = Load(major, minor, anims, null, spins, doorPoses); }
        catch (Exception ex) { LogError($"[WalkMap] the aside build failed: {ex.GetType().Name}: {ex.Message}"); }
        lock (_cacheLock)
        {
            bool current = _buildingPoses == poses;
            if (current) _buildingPoses = "";
            if (built == null || !current || _cachedField != (major, minor) || _askedPoses != poses) return;   // asked since for other poses: the next call builds those
            var (doors, walls) = (_cached?._doorList, _cached?._wallList);
            (_cached, _cachedPoses) = (built, poses);
            if (doors != null) built.SetClosedDoors(doors, walls);
        }
    }

    private static WalkMap? Load(int major, int minor, IReadOnlyDictionary<int, int>? anims = null, FloorSet? floor = null, IReadOnlyDictionary<int, Spin>? spins = null,
                                 IReadOnlyDictionary<int, int>? doors = null)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        Vector3[] tris;
        string pieces = "";
        if (floor != null)
        {
            tris = FloorTris(floor, out string missing);
            pieces = $"; {floor.Parts.Count} floor pieces" + (missing != "" ? $", no tile for {missing}" : "");   // lang: id (logged)
        }
        else
        {
            string path = Path.Combine(ModDir, "navmesh", $"F{major:D3}_{minor:D3}.tri");
            if (!File.Exists(path)) { Log($"[WalkMap] no collision file for field {major}_{minor}"); return null; }
            if (ReadTri(path) is not { } read) return null;
            tris = read;
        }
        int count = tris.Length / 3;
        if (count == 0) return null;

        float minX = tris.Min(p => p.X), maxX = tris.Max(p => p.X), minZ = tris.Min(p => p.Z), maxZ = tris.Max(p => p.Z);
        float cell = MathF.Max(maxX - minX, maxZ - minZ) > 24000f ? 40f : 20f;   // huge fields: coarser cells
        var map = new WalkMap(cell, minX - cell, minZ - cell, (int)((maxX - minX) / cell) + 3, (int)((maxZ - minZ) / cell) + 3);
        map._realWorld = !(major is >= 100 and < 200);   // Field.IsMetaverse's rule (WalkMap stays pure for walktest); before Build
        // the moving collision in the pose the game plays now — inside the static bounds, so the grid is the same
        map._movingHere = MovingIn(major, minor) is { Count: > 0 } here ? here.ToList() : NoMoving;
        var moving = MovingTris(map._movingHere, anims, spins, minX, maxX, minZ, maxZ, out string used);
        if (moving.Count > 0) { tris = tris.Concat(moving).ToArray(); count = tris.Length / 3; }
        // the OPEN doors' leaves (DoorsIn; the live door list's state, MovingCollision): 151_11's double door stands both leaves 2.85 m out of the wall
        if (floor == null && DoorsIn(major, minor) is { Count: > 0 } doorsHere)
        {
            if (AllDoorsOpen) doors = doorsHere.Where(d => d.Poses.Keys.Any(k => k >= 0))
                .ToDictionary(d => d.ResId, d => AllDoorsPose >= 0 && d.Poses.ContainsKey(AllDoorsPose) ? AllDoorsPose : d.Poses.Keys.Where(k => k >= 0).Min());
            var leaves = MovingTris(doorsHere, doors, null, minX, maxX, minZ, maxZ, out string open);
            if (leaves.Count > 0) { tris = tris.Concat(leaves).ToArray(); count = tris.Length / 3; }
            if (open != "") used += (used != "" ? "; " : "") + "doors open: " + open;
        }
        int thresholds = map.Build(tris, count, floor == null ? ThresholdDoors(major, minor) : Array.Empty<(Vector3, float, float)>());
        if (floor == null) map._closed = map._sealed = map.SealedCells(LinkDoors(major, minor));
        Log($"[WalkMap] field {major}_{minor}: {count} triangles, grid {map._w}x{map._h} at {cell:F0} cm, built in {started.ElapsedMilliseconds} ms"
            + (used != "" ? $"; moving: {used}" : "") + pieces + (thresholds > 0 ? $"; {thresholds} threshold cells" : ""));
        return map;
    }

    /// <returns>How many doorway cells got a threshold floor (WalkMap.Thresholds).</returns>
    private int Build(Vector3[] tris, int count, IReadOnlyList<(Vector3 At, float NX, float NZ)> doors)
    {
        var surfaces = new List<float>?[_w * _h];
        var blockers = new List<(float lo, float hi)>?[_w * _h];
        var lintels = new List<float>?[_w * _h];   // flat faces looking DOWN: a doorway's lintel (FillSeams)
        Vector3[] clipA = new Vector3[8], clipB = new Vector3[8];   // polygon buffers for ColumnSpan (a triangle clipped 4 times: at most 7 corners)

        for (int t = 0; t < count; t++)
        {
            Vector3 a = tris[t * 3], b = tris[t * 3 + 1], c = tris[t * 3 + 2];
            Vector3 n = Vector3.Cross(b - a, c - a);
            float len = n.Length();
            bool walkable = len > 1e-3f && MathF.Abs(n.Y) / len >= MinUpNormal;

            int i0 = Math.Max(CellX(MathF.Min(a.X, MathF.Min(b.X, c.X))) - 1, 0), i1 = Math.Min(CellX(MathF.Max(a.X, MathF.Max(b.X, c.X))) + 1, _w - 1);
            int j0 = Math.Max(CellZ(MathF.Min(a.Z, MathF.Min(b.Z, c.Z))) - 1, 0), j1 = Math.Min(CellZ(MathF.Max(a.Z, MathF.Max(b.Z, c.Z))) + 1, _h - 1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float px = _x0 + (i + 0.5f) * _cell, pz = _z0 + (j + 0.5f) * _cell;
                    if (walkable)
                    {
                        if (!Barycentric(px, pz, a, b, c, out float y)) continue;
                        var list = surfaces[j * _w + i] ??= new List<float>(1);
                        if (!list.Any(s => MathF.Abs(s - y) < SameSurface) && list.Count < MaxLayers) list.Add(y);
                        if (n.Y / len < -0.99f) (lintels[j * _w + i] ??= new List<float>(1)).Add(y);
                    }
                    else if (ColumnSpan(a, b, c, px, pz, _cell * 0.5f, clipA, clipB, out float lo, out float hi))
                        (blockers[j * _w + i] ??= new List<(float, float)>(2)).Add((lo, hi));
                }
        }
        int thresholds = FillThresholds(surfaces, doors);
        FillSeams(surfaces, lintels);

        if (StepRisers) AddRiserTops(surfaces, blockers);

        for (int k = 0; k < surfaces.Length; k++)
        {
            var list = surfaces[k];
            if (list == null) continue;
            list.Sort();
            _heights[k] = list.ToArray();
            _open[k] = list.Select(y =>
                !(blockers[k]?.Any(bl => bl.hi > y + BodyLow && bl.lo < y + BodyHigh) ?? false)
                && !list.Any(other => other >= y + SameSurface && other < y + BodyHigh)).ToArray();
        }

        for (int j = 0; j < _h; j++)
            for (int i = 0; i < _w; i++)
            {
                int k = j * _w + i;
                if (_heights[k] is not { } hs) continue;
                _safe[k] = new bool[hs.Length];
                for (int l = 0; l < hs.Length; l++)
                {
                    bool safe = _open[k]![l];
                    for (int dj = -1; dj <= 1 && safe; dj++)
                        for (int di = -1; di <= 1 && safe; di++)
                            if ((di != 0 || dj != 0) && Neighbour(i + di, j + dj, hs[l]) < 0) safe = false;
                    _safe[k]![l] = safe;
                }
            }
        return thresholds;
    }

    /// <summary>A step's riser no wall (<see cref="AddRiserTops"/>); walktest WT_RISERS=0 builds the maps as they were before 2026-11-14.</summary>
    internal static bool StepRisers = true;

    /// <summary>
    /// A STEP'S RISER is no wall: a steep face that starts at a cell's floor, rises more than <see cref="BodyLow"/> but no more than
    /// <see cref="MaxStep"/>, onto walkable ground at its top (in this cell or one beside it), stands under the cell's centre as the step itself —
    /// the cell gets that top as its surface (its floor under it is then covered, as a ramp over a floor is). 155_11's way up to the Pyramid
    /// Entrance meets its last ramp over a 31 cm riser (F055_030, x 600..1000, z 2600..2620): BodyLow closed the landing's cells in front of it,
    /// and the cell centres read the rise 600 -> 636 (36 cm, past MaxStep) - the ground and the upper level were two islands, "no walking route"
    /// to the way out Haru had just walked up (2026-11-14). Read from the faces as built (an added top adds no other).
    /// </summary>
    private void AddRiserTops(List<float>?[] surfaces, List<(float lo, float hi)>?[] blockers)
    {
        bool TopAt(int k, float top)
        {
            int i = k % _w, j = k / _w;
            foreach (var (di, dj) in RiserReach)
            {
                int ni = i + di, nj = j + dj;
                if (ni < 0 || nj < 0 || ni >= _w || nj >= _h || surfaces[nj * _w + ni] is not { } s) continue;
                foreach (float y in s)
                    if (MathF.Abs(y - top) <= SameSurface) return true;
            }
            return false;
        }
        var add = new List<(int Cell, float Y)>();
        for (int k = 0; k < surfaces.Length; k++)
        {
            if (surfaces[k] is not { } list || blockers[k] is not { } bls) continue;
            foreach (var bl in bls)
                if (list.Any(y => bl.lo >= y - SameSurface && bl.hi > y + BodyLow && bl.hi - y <= MaxStep)
                    && !list.Any(y => MathF.Abs(y - bl.hi) < SameSurface) && TopAt(k, bl.hi))
                    add.Add((k, bl.hi));
        }
        foreach (var (k, y) in add)
        {
            var list = surfaces[k]!;
            if (list.Count < MaxLayers && !list.Any(s => MathF.Abs(s - y) < SameSurface)) list.Add(y);
        }
    }
    private static readonly (int, int)[] RiserReach = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    /// <summary>The widest CRACK <see cref="FillSeams"/> bridges, cm (walktest WT_SEAM=20 builds the maps as they were before 2026-11-11).</summary>
    internal static float SeamCm = 60f;
    private const float HoleDepthCm = 300f;

    /// <summary>
    /// A CRACK between two floors at the same height gets floor: the game's body rests on both edges and walks over it — one cell anywhere,
    /// up to <see cref="SeamCm"/> under a DOORWAY's flat lintel over a hole. 153_3's Control Terminal stands behind a thin wall (two faces, z 580 and 600, no floor between them); where the wall
    /// ends at its west end the floor keeps the wall's 20 cm gap, and the terminal's nook was an island no route reached — the walk stopped
    /// 2 m short on the wall's other side while Haru walked round through the gap (2026-11-04). Kaneshiro's vault (154_9): its two room
    /// tiles meet in a doorway with 69 cm of no floor (z -9481 to -9550), and the vault's second half was an island from the door from 154_5
    /// while Joker walks straight through it (live, the night of 2026-11-11) — up to 60 cm (3 cells; a 40 cm map keeps 1). Inside a wall the new
    /// floor stays closed: the wall's faces block that cell's column as they always did. From the floors as read only (a filled cell fills no
    /// other).
    /// </summary>
    private void FillSeams(List<float>?[] surfaces, List<float>?[] lintels)
    {
        var add = new List<(int Cell, float Y)>();
        int widest = Math.Max(1, (int)(SeamCm / _cell));
        bool Near(List<float>? l, float y)
        {
            if (l == null) return false;
            foreach (float s in l) if (MathF.Abs(s - y) < MaxStep) return true;
            return false;
        }
        // (i, j) is the first cell past a floor at y going (di, dj): a crack when floor near y comes back within `widest` cells
        void Across(int i, int j, int di, int dj)
        {
            int ai = i - di, aj = j - dj;
            if (ai < 0 || aj < 0 || surfaces[aj * _w + ai] is not { } side) return;
            var own = surfaces[j * _w + i];
            foreach (float y in side)
            {
                if (Near(own, y)) continue;
                for (int n = 1; n <= widest; n++)
                {
                    int bi = i + di * n, bj = j + dj * n;
                    if (bi >= _w || bj >= _h) break;
                    if (!Near(surfaces[bj * _w + bi], y)) continue;
                    // wider than a cell: only a DOORWAY's — under a flat lintel 1 – 6 m up, over a hole (nothing under the crack within 3 m).
                    // The first sweep bridged any 60 cm: between raised pieces with the floor under them (162_9's step tops at y 71: a layer
                    // over the floor, an island the entrance below snapped to) and onto a slanted underside (151_6, y 720: two new "rooms")
                    bool doorway = true;
                    for (int m = 0; m < n && doorway && n > 1; m++)
                    {
                        int k = (j + dj * m) * _w + i + di * m;
                        if (surfaces[k] is { } under && under.Any(u => u < y - MaxStep && u > y - HoleDepthCm)) doorway = false;
                        else if (lintels[k] is not { } over || !over.Any(o => o > y + 100f && o < y + 600f)) doorway = false;
                    }
                    if (!doorway) break;
                    for (int m = 0; m < n; m++) add.Add(((j + dj * m) * _w + i + di * m, y));
                    break;
                }
            }
        }
        for (int j = 0; j < _h; j++)
            for (int i = 0; i < _w; i++)
            {
                if (surfaces[j * _w + i] is { } full && full.Count >= MaxLayers) continue;
                Across(i, j, 1, 0);
                Across(i, j, 0, 1);
            }
        foreach (var (cell, y) in add)
        {
            var list = surfaces[cell] ??= new List<float>(1);
            if (list.Count < MaxLayers && !list.Any(s => MathF.Abs(s - y) < SameSurface)) list.Add(y);
        }
    }

    private int CellX(float x) => (int)MathF.Floor((x - _x0) / _cell);
    private int CellZ(float z) => (int)MathF.Floor((z - _z0) / _cell);

    private static bool Barycentric(float px, float pz, Vector3 a, Vector3 b, Vector3 c, out float y)
    {
        y = 0;
        float det = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
        if (MathF.Abs(det) < 1e-4f) return false;
        float u = ((b.Z - c.Z) * (px - c.X) + (c.X - b.X) * (pz - c.Z)) / det;
        float v = ((c.Z - a.Z) * (px - c.X) + (a.X - c.X) * (pz - c.Z)) / det;
        float w = 1 - u - v;
        if (u < -1e-3f || v < -1e-3f || w < -1e-3f) return false;
        y = u * a.Y + v * b.Y + w * c.Y;
        return true;
    }

    /// <summary>
    /// The HEIGHT RANGE a wall / furniture triangle really covers inside one cell's column (|x − px| ≤ h, |z − pz| ≤ h),
    /// or false when it does not reach into the column: the triangle clipped by the column's four sides.
    /// ⚠ The first builder blocked a cell with the triangle's WHOLE height range whenever the cell touched the triangle's
    /// XZ footprint. Walls are big vertical triangles, and the ones that FRAME a doorway span the opening's width, so the
    /// frame sealed the doorway: Kamoshida's Central Hall 2F (F051_020, wall plane x = 880, opening z 2000–2300, y 800–
    /// 1200) cut the safe room's bridge off from the hall — "No route" — while Joker walked straight through (2026-09-28).
    /// The column is the cell itself (h = half a cell). Offline, against the old rule (walktest harness, every Palace
    /// field + the 45 overworld fields with two or more entrances): Palace routes 665 → 674 of 1,278, islands 444 → 441;
    /// overworld routes unchanged (635 / 710), entrances on open ground 607 → 618 of 755; no field worse. A column of
    /// 0.71 cells (the old edge distance) made three fields slightly worse — its corners reach past the cell.
    /// </summary>
    private static bool ColumnSpan(Vector3 a, Vector3 b, Vector3 c, float px, float pz, float h, Vector3[] bufA, Vector3[] bufB, out float lo, out float hi)
    {
        lo = hi = 0;
        Vector3[] src = bufA, dst = bufB;
        (src[0], src[1], src[2]) = (a, b, c);
        int n = 3;
        n = ClipSide(src, n, dst, onX: true, px - h, +1f); (src, dst) = (dst, src); if (n == 0) return false;
        n = ClipSide(src, n, dst, onX: true, px + h, -1f); (src, dst) = (dst, src); if (n == 0) return false;
        n = ClipSide(src, n, dst, onX: false, pz - h, +1f); (src, dst) = (dst, src); if (n == 0) return false;
        n = ClipSide(src, n, dst, onX: false, pz + h, -1f); (src, dst) = (dst, src); if (n == 0) return false;
        lo = float.MaxValue; hi = float.MinValue;
        for (int k = 0; k < n; k++) { lo = MathF.Min(lo, src[k].Y); hi = MathF.Max(hi, src[k].Y); }
        return true;
    }

    /// <summary>One Sutherland–Hodgman step: keep the part of the polygon where sign × (x or z − bound) ≥ 0.</summary>
    private static int ClipSide(Vector3[] src, int n, Vector3[] dst, bool onX, float bound, float sign)
    {
        int m = 0;
        for (int k = 0; k < n; k++)
        {
            Vector3 p = src[k], q = src[(k + 1) % n];
            float dp = sign * ((onX ? p.X : p.Z) - bound), dq = sign * ((onX ? q.X : q.Z) - bound);
            if (dp >= 0) dst[m++] = p;
            if ((dp >= 0) != (dq >= 0)) dst[m++] = Vector3.Lerp(p, q, dp / (dp - dq));
        }
        return m;
    }

    // ── queries ──────────────────────────────────────────────────────────────────────────

    /// <summary>Layer of the OPEN surface in cell (i, j) reachable by a step from height y, or -1.</summary>
    private int Neighbour(int i, int j, float y)
    {
        if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) return -1;
        var closed = _closed;
        for (int l = 0; l < hs.Length; l++)
            if (MathF.Abs(hs[l] - y) <= MaxStep && _open[j * _w + i]![l]
                && !(closed != null && closed.TryGetValue(j * _w + i, out float doorY) && MathF.Abs(hs[l] - doorY) < 200f)) return l;
        return -1;
    }

    // ── doors known to be LOCKED: walls in this map until they are walked through ────────────────

    // cell -> the door's floor height. Replaced whole, never changed after it is published (read from several threads).
    private volatile Dictionary<int, float>? _closed;
    private Dictionary<int, float>? _sealed;   // the doors to another field (WalkMap.Thresholds): closed always
    private string _closedKey = "";
    internal string ClosedDoorsKey => _closedKey;
    private List<(Vector3 At, float NX, float NZ)>? _doorList;   // what was closed: a rebuild for a new pose closes it again
    private List<BeamLine.Beam>? _wallList;
    private const float DoorHalfWidth = 160f, DoorThick = 30f;   // cm: the strip each locked door closes
    private const float WallMarginCm = 50f;                      // round a laser wall: Joker's centre stays 40 - 45 cm off what blocks him

    /// <summary>
    /// Close the doorways of these LOCKED doors (DoorStates). A Palace door model stands in its doorway and is not in the
    /// collision mesh, so the map walked straight through Kamoshida's locked lock door — the Central Hall's west rooms
    /// "reached" the whole 2F through it and its actions were listed (Haru, 2026-09-28: "we still have actions that are
    /// not walkable"). Each door closes a strip across its doorway: <see cref="DoorHalfWidth"/> either side along its
    /// width, <see cref="DoorThick"/> through, at its floor. Lists, routes, auto-walk and the wall sounds all see it.
    /// </summary>
    /// <param name="walls">Infrared lasers the game offers no way through (<see cref="BeamLine.Wall"/>): their whole rectangle closes.</param>
    internal void SetClosedDoors(IReadOnlyList<(Vector3 At, float NX, float NZ)> doors, IReadOnlyList<BeamLine.Beam>? walls = null)
    {
        walls ??= Array.Empty<BeamLine.Beam>();
        string key = string.Join(";", doors.Select(d => $"{d.At.X:F0},{d.At.Z:F0}").Concat(walls.Select(w => $"beam {w.Middle.X:F0},{w.Middle.Y:F0}")));
        lock (_cacheLock) { if (key == _closedKey) return; _closedKey = key; _doorList = doors.ToList(); _wallList = walls.ToList(); }
        Dictionary<int, float>? closed = _sealed != null ? new(_sealed) : doors.Count == 0 && walls.Count == 0 ? null : new();
        foreach (var (at, nx, nz) in doors)
        {
            float wx = -nz, wz = nx;   // along the door's width
            for (float s = -DoorHalfWidth; s <= DoorHalfWidth; s += _cell * 0.5f)
                for (float t = -DoorThick; t <= DoorThick; t += _cell * 0.5f)
                {
                    int i = CellX(at.X + wx * s + nx * t), j = CellZ(at.Z + wz * s + nz * t);
                    if (i >= 0 && j >= 0 && i < _w && j < _h) closed![j * _w + i] = at.Y;
                }
        }
        // a body's width more on every side: the trigger tests his centre, and a route 16 cm past a laser line's end put him there all the same, the emitter's pillar (not in the
        // map) pushing him in; the hit froze him (153_2, the night of 2026-11-03)
        foreach (var w in walls)
        {
            float width = Vector2.Distance(w.A, w.B), depth = Vector2.Distance(w.A, w.C);
            if (width <= 0f || depth <= 0f) continue;
            for (float s = -WallMarginCm; s <= width + WallMarginCm; s += _cell * 0.5f)
                for (float t = -WallMarginCm; t <= depth + WallMarginCm; t += _cell * 0.5f)
                {
                    var p = w.A + (w.B - w.A) * (s / width) + (w.C - w.A) * (t / depth);
                    int i = CellX(p.X), j = CellZ(p.Y);
                    if (i >= 0 && j >= 0 && i < _w && j < _h) closed![j * _w + i] = w.Y;
                }
        }
        _closed = closed;
        // the wide route's rings were measured against the doors closed before (ClearRing reads _closed): measured again on next use (review, 2026-11-14)
        lock (_roomyLock) Volatile.Write(ref _roomy, null);
        lock (_cacheLock) _lastField = null;
        lock (_streetMaps) { _streetMaps.Clear(); _streetsGen++; }
        lock (_islands) _islands.Clear();
        lock (_roomMaps) { _roomMaps.Clear(); _roomsGen++; }
        Log($"[WalkMap] {doors.Count} locked door(s), {walls.Count} beam(s) closed: {key}");
    }

    private float HeightOf(Node n) => _heights[n.Cell]![n.Layer];
    internal Vector3 CentreOfNode(Node n) => CentreOf(n);
    private Vector3 CentreOf(Node n) => new(_x0 + (n.Cell % _w + 0.5f) * _cell, HeightOf(n), _z0 + (n.Cell / _w + 0.5f) * _cell);

    /// <summary>Is there open walkable ground exactly here (no snapping)? 2 = open and a body
    /// width clear of walls, 1 = open, 0 = not walkable.</summary>
    internal int OpenAt(float x, float y, float z)
    {
        int i = CellX(x), j = CellZ(z), layer = Neighbour(i, j, y);
        if (layer < 0) return 0;
        return _safe[j * _w + i]![layer] ? 2 : 1;
    }

    /// <summary>Where a walk on the rail may STOP: <paramref name="end"/> (a route's last corner) moved back along the leg from
    /// <paramref name="before"/>, at most <see cref="StopBackCm"/>, to the centre of the first cell on it as far off every wall
    /// as the game keeps Joker's centre (<see cref="StopRing"/> cells of open ground all round: 50 cm — pressed against a wall
    /// his centre stays 40 – 45 cm off it, 559 of 707 bumps in Haru's logs); failing that, the first SAFE cell (30 cm);
    /// unchanged when the end is that clear already or nothing on the leg is. The rail has no collision and ends exactly:
    /// ended 12 cm from the Central Tower's wall (a minimap mark against it), Joker was pushed THROUGH the wall into a gap with
    /// no way out, and Haru lost their play since the last save (151_7, 2026-10-28).</summary>
    internal Vector3 SafeStop(Vector3 before, Vector3 end)
    {
        int ei = CellX(end.X), ej = CellZ(end.Z), el = Neighbour(ei, ej, end.Y);
        if (el < 0) return end;
        float y = _heights[ej * _w + ei]![el];
        if (ClearRing(ei, ej, y, StopRing)) return end;
        float dx = before.X - end.X, dz = before.Z - end.Z, len = MathF.Sqrt(dx * dx + dz * dz);
        if (len < 1f) return end;
        Vector3? safe = null;
        for (float d = _cell * 0.5f; d <= MathF.Min(len, StopBackCm); d += _cell * 0.5f)
        {
            float x = end.X + dx / len * d, z = end.Z + dz / len * d;
            int i = CellX(x), j = CellZ(z), layer = Neighbour(i, j, y);
            if (layer < 0) break;
            y = _heights[j * _w + i]![layer];
            if (ClearRing(i, j, y, StopRing)) return CentreOf(new Node(j * _w + i, layer));
            if (safe == null && _safe[j * _w + i]![layer]) safe = CentreOf(new Node(j * _w + i, layer));
        }
        return safe ?? end;
    }

    /// <summary>The room a body has at <paramref name="p"/>: rings of open ground all round it, up to <see cref="StopRing"/> (0 = a
    /// wall or an edge in the next cell, or no ground here). Joker stays 40 - 45 cm off a wall, so under <see cref="StopRing"/> his
    /// body overlaps something.</summary>
    internal int BodyRoom(Vector3 p)
    {
        int i = CellX(p.X), j = CellZ(p.Z), l = Neighbour(i, j, p.Y);
        if (l < 0) return 0;
        float y = _heights[j * _w + i]![l];
        for (int ring = StopRing; ring > 0; ring--)
            if (ClearRing(i, j, y, ring)) return ring;
        return 0;
    }

    /// <summary>The auto walk's route: to the reachable cell nearest the target where Joker's body FITS, within <see cref="GoalReach"/>.
    /// Best a cell with <see cref="StopRing"/> rings of open ground; a tighter one (<see cref="BodyFits"/>) only when it stands at
    /// least <see cref="TightGainCm"/> nearer. Null: nothing near the target can hold him. FindPath's goal is simply the nearest
    /// cell, so it went round into the 20 cm slit BEHIND a shelf rather than stop in front of it: the rail ends exactly where it
    /// is sent, the game pushed his body out through the room's wall, and he walked off into the void (151_3's Shelf 1, a tester's
    /// log, 2026-11-01). Doors and things against a wall stop a body's width off it, as SafeStop did.</summary>
    /// <param name="keepOff">Cells whose centre this says true for are no stop (the route may still pass them): a shut door's own body, which the map leaves
    /// out (FieldNavigator.ShutDoorBody; DoorMatch).</param>
    /// <param name="avoid">Ground the route never crosses, nor stops on (<see cref="AStar"/>): a chase's other trigger line (FieldNavigator, the bandit's sides).</param>
    internal List<Vector3>? FindStandingPath(Vector3 from, Vector3 to, bool wide = false, Func<float, float, bool>? keepOff = null, Func<float, float, bool>? avoid = null)
    {
        if (!TrySnap(from, out Node start)) return null;
        var island = IslandSet(start);
        bool Free(int i, int j) => (keepOff == null || !keepOff(_x0 + (i + 0.5f) * _cell, _z0 + (j + 0.5f) * _cell))
                                   && (avoid == null || !avoid(_x0 + (i + 0.5f) * _cell, _z0 + (j + 0.5f) * _cell));
        bool full = NearestWhere(to, island, (i, j, y) => ClearRing(i, j, y, StopRing) && Free(i, j), out Node roomy, out float roomyD);
        bool tight = NearestWhere(to, island, (i, j, y) => ClearRing(i, j, y, 1) && BodyFits(i, j, y) && Free(i, j), out Node close, out float closeD);
        if (!full && !tight)
        {
            // Nothing that holds him within reach of the target, but a way toward it: where the route ends, as near as he fits. "Too tight" was wrong on 151_6's roof walk, a metre wide and
            // 31 m long, its target 2.9 m off its end past a wall (a player run from slot 3, 2026-11-02).
            if (FindPath(from, to, avoid: avoid) is not { Count: > 0 } way) return null;
            return NearestWhere(way[^1], island, (i, j, y) => ClearRing(i, j, y, 1) && BodyFits(i, j, y) && Free(i, j), out Node end, out _) ? AStar(start, end, wide, avoid) : null;
        }
        return AStar(start, !full || (tight && closeD + TightGainCm <= roomyD) ? close : roomy, wide, avoid);
    }

    /// <summary>The way to a climb's or jump's ledge: from its spot straight along its own line while the ground goes on, up to <paramref name="reach"/>. The game raises the prompt
    /// in a narrow strip against the ledge; aiming past the spot and taking the nearest open cell drifted sideways out of it (151_4's Jump Down, 24 cm off: the walk arrived, no
    /// prompt; one step and it came).</summary>
    internal Vector3 ToLedge(Vector3 spot, float fx, float fz, float reach)
    {
        if (!TrySnap(spot, out Node n, 3)) return spot + new Vector3(fx, 0f, fz) * reach;
        float y = HeightOf(n);
        // the spot itself on closed ground: the first open ground back along the line
        if (Neighbour(CellX(spot.X), CellZ(spot.Z), y) < 0)
        {
            for (float d = LedgeStepCm; d <= reach; d += LedgeStepCm)
            {
                float x = spot.X - fx * d, z = spot.Z - fz * d;
                int i = CellX(x), j = CellZ(z), l = Neighbour(i, j, y);
                if (l >= 0) return new Vector3(x, _heights[j * _w + i]![l], z);
            }
            return new Vector3(spot.X, y, spot.Z);
        }
        var last = new Vector3(spot.X, y, spot.Z);
        for (float d = LedgeStepCm; d <= reach; d += LedgeStepCm)
        {
            float x = spot.X + fx * d, z = spot.Z + fz * d;
            int i = CellX(x), j = CellZ(z), l = Neighbour(i, j, y);
            if (l < 0) break;
            y = _heights[j * _w + i]![l];
            last = new Vector3(x, y, z);
        }
        // a body's limit, not the map's: sent to the last open cell the game pushed him 35 cm back, past the strip (the same Jump Down). Behind the spot too, if the spot lies that close:
        // the Annex's Jump Down at (3584, -1344) has the wall's margin 10 cm past it; sent to the spot he was thrown 24 cm back, out of the prompt, every time (a player run from slot 3).
        var back = last - new Vector3(fx, 0f, fz) * LedgeBackCm;
        return Neighbour(CellX(back.X), CellZ(back.Z), y) >= 0 ? back : last;
    }
    private const float LedgeStepCm = 10f, LedgeBackCm = 20f;

    /// <summary>Where to stand for the game's prompt: the cell of the zone nearest its centre where Joker's body fits, on his own island; well
    /// inside the zone if it can be, as <see cref="FindStandingPath"/> otherwise. A THIN zone along furniture can miss every cell centre by a
    /// few cm (the Velvet Room's bed: x from 8 at the body's limit, the cell at x 6): then the nearest cell with room, and a nudge of up to
    /// <see cref="ZoneNudgeCm"/> into it, its neighbours all open ground. Null: nothing near (a thing's zone across a gap or behind bars).</summary>
    internal Vector3? StandIn(PromptZone zone, Vector3 from, float y, Func<float, float, bool>? keepOff = null)
        => TrySnap(from, out Node start) && TryStand(zone, start, y, out _, out Vector3 stop, keepOff) ? stop : null;

    /// <summary>A place to stand IN a trigger on any island but a pocket, nearest its centre — where a route through actions is planned to when Joker's own island
    /// does not reach the trigger (153_2's Art Piece 3: its circle is round the painting, open only on the east side, past two lasers; the painting's own spot is
    /// the alcove's pocket and the room south of it, 1.9 m off, is outside the circle — 2026-11-04). Null when none.</summary>
    /// <param name="widest">the place on the WIDEST ground in it, then nearest its centre: the test teleport's landing - the ground nearest a Pull
    /// Jaw's centre is a pocket behind its bust nothing walks out of (Haru, 2026-12-15).</param>
    /// <param name="near">nearest THIS point (x, z) rather than the zone's centre: the thing itself, at the edge of a big zone (the teleport landed
    /// across one, the review of 2026-12-15).</param>
    internal Vector3? StandAnywhere(PromptZone zone, float y, bool widest = false, Vector2? near = null)
    {
        if (!zone.HasArea) return null;
        float reach = zone.Shape == PromptZone.Quad
            ? new[] { zone.C0, zone.C1, zone.C2, zone.C3 }.Max(c => Vector2.Distance(c, zone.Centre)) : zone.Radius;
        // the radius is the game's zone data: never wider than the map (review, 2026-11-04)
        if (!float.IsFinite(reach) || reach < 0f) return null;
        int ci = CellX(zone.Centre.X), cj = CellZ(zone.Centre.Y), r = (int)MathF.Min(MathF.Ceiling((reach + _cell) / _cell), Math.Max(_w, _h));
        var to = near ?? zone.Centre;
        Vector3? best = null;
        float bestGap = float.MaxValue;
        int bestSize = 0;
        lock (_islands)
            for (int j = cj - r; j <= cj + r; j++)
                for (int i = ci - r; i <= ci + r; i++)
                {
                    if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                    float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                    float gap = (cx - to.X) * (cx - to.X) + (cz - to.Y) * (cz - to.Y);
                    if ((!widest && gap >= bestGap) || !zone.Contains(cx, cz)) continue;
                    for (int l = 0; l < hs.Length; l++)
                        if (_open[j * _w + i]![l] && MathF.Abs(hs[l] - y) <= SnapHeight && Neighbour(i, j, hs[l]) == l && ClearRing(i, j, hs[l], 1)
                            && _islands[IslandIndex(new Node(j * _w + i, l))].Count is var size && size >= PocketCells
                            && (!widest || size > bestSize || size == bestSize && gap < bestGap))
                        { best = new Vector3(cx, hs[l], cz); bestGap = gap; bestSize = size; break; }
                }
        return best;
    }

    private bool TryStand(PromptZone zone, Node start, float y, out Node cell, out Vector3 stop, Func<float, float, bool>? keepOff = null)
    {
        var island = IslandSet(start);
        var fromCell = CentreOf(start);
        var aim = zone.AimFrom(fromCell.X, fromCell.Z);
        var to = new Vector3(aim.X, y, aim.Y);
        float Cx(int i) => _x0 + (i + 0.5f) * _cell;
        float Cz(int j) => _z0 + (j + 0.5f) * _cell;
        bool Free(int i, int j) => keepOff == null || !keepOff(Cx(i), Cz(j));
        stop = default;
        if (NearestWhere(to, island, (i, j, h) => zone.ContainsWell(Cx(i), Cz(j), ZoneMargin) && ClearRing(i, j, h, StopRing) && Free(i, j), out cell, out _)
            || NearestWhere(to, island, (i, j, h) => zone.Contains(Cx(i), Cz(j)) && ClearRing(i, j, h, StopRing) && Free(i, j), out cell, out _)
            || NearestWhere(to, island, (i, j, h) => zone.Contains(Cx(i), Cz(j)) && ClearRing(i, j, h, 1) && BodyFits(i, j, h) && Free(i, j), out cell, out _))
        {
            stop = CentreOf(cell);
            return true;
        }
        if (!NearestWhere(to, island, (i, j, h) => ClearRing(i, j, h, 1) && Free(i, j) && Nudged(zone, Cx(i), Cz(j)) is { } nudge
                                                   && (keepOff == null || !keepOff(nudge.X, nudge.Y)), out cell, out _)) return false;
        var c = CentreOf(cell);
        var n = Nudged(zone, c.X, c.Z)!.Value;
        stop = new Vector3(n.X, c.Y, n.Y);
        return true;
    }

    private static Vector2? Nudged(PromptZone zone, float x, float z)
    {
        for (float d = 2f; d <= ZoneNudgeCm; d += 2f)
            for (int a = 0; a < 8; a++)
            {
                float t = a * MathF.PI / 4f, px = x + MathF.Cos(t) * d, pz = z + MathF.Sin(t) * d;
                if (zone.ContainsWell(px, pz, 2f)) return new Vector2(px, pz);
            }
        return null;
    }

    /// <summary>The auto walk's route into the zone: no corners when he stands in it already. Null: no stop in it (<see cref="StandIn"/>).</summary>
    internal List<Vector3>? FindStandingPathIn(Vector3 from, PromptZone zone, float y, bool wide = false, Func<float, float, bool>? keepOff = null,
                                               Func<float, float, bool>? avoid = null)
    {
        if (zone.Reaches(from.X, from.Z) && MathF.Abs(from.Y - y) < SnapHeight) return new List<Vector3>();
        var stopOff = avoid == null ? keepOff : (x, z) => avoid(x, z) || keepOff != null && keepOff(x, z);
        if (!TrySnap(from, out Node start)) return null;
        // a person who must face him with no standable cell in their view (one facing a wall): the ring all round, as before the cone - the walk's
        // fallback past a null was a walk to their own spot, into their body (review, 2026-11-28)
        if (!TryStand(zone, start, y, out Node cell, out Vector3 stop, stopOff)
            && !(zone.ViewCos >= -1f && TryStand(zone with { ViewCos = -2f }, start, y, out cell, out stop, stopOff))) return null;
        if (AStar(start, cell, wide, avoid) is not { } path) return null;
        if (Vector2.Distance(new(stop.X, stop.Z), new(CentreOf(cell).X, CentreOf(cell).Z)) > 0.5f) path.Add(stop);
        return path;
    }

    /// <summary>Open ground a body wide across this cell on both axes: no slit between two walls. Joker's centre stays 40 - 45 cm off
    /// a wall, so two walls nearer together than <see cref="BodyCells"/> cells cannot hold him.</summary>
    private bool BodyFits(int i, int j, float y)
    {
        int Span(int di, int dj)
        {
            int n = 1;
            foreach (int sign in new[] { 1, -1 })
            {
                float h = y;
                for (int s = 1; s < BodyCells; s++)
                {
                    int ni = i + di * sign * s, nj = j + dj * sign * s, l = Neighbour(ni, nj, h);
                    if (l < 0) break;
                    h = _heights[nj * _w + ni]![l];
                    n++;
                }
            }
            return n;
        }
        return Span(1, 0) >= BodyCells && Span(0, 1) >= BodyCells;
    }

    private bool NearestWhere(Vector3 to, HashSet<Node> island, Func<int, int, float, bool> holds, out Node goal, out float distance)
    {
        goal = default;
        distance = float.MaxValue;
        int ci = CellX(to.X), cj = CellZ(to.Z), r = (int)MathF.Ceiling(GoalReach / _cell);
        float nearest = GoalReach * GoalReach;
        for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                float d = (cx - to.X) * (cx - to.X) + (cz - to.Z) * (cz - to.Z);
                if (d >= nearest) continue;
                for (int l = 0; l < hs.Length; l++)
                    if (MathF.Abs(hs[l] - to.Y) <= SnapHeight && island.Contains(new Node(j * _w + i, l)) && holds(i, j, hs[l]))
                    { nearest = d; goal = new Node(j * _w + i, l); break; }
            }
        if (nearest >= GoalReach * GoalReach) return false;
        distance = MathF.Sqrt(nearest);
        return true;
    }

    /// <summary>Where a TELEPORT may put Joker near <paramref name="p"/> (the test teleport; the rail's rule, <see cref="SafeStop"/>):
    /// the nearest cell within <see cref="StopBackCm"/> with open ground <see cref="StopRing"/> cells all round, at the height p
    /// snaps to; else that open cell itself; else p.</summary>
    internal Vector3 SafeNear(Vector3 p)
    {
        if (!TrySnap(p, out Node near)) return p;
        float y = HeightOf(near), best = float.MaxValue;
        Vector3? found = null;
        int ci = CellX(p.X), cj = CellZ(p.Z), r = (int)(StopBackCm / _cell);
        for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                int l = Neighbour(i, j, y);
                if (l < 0 || !ClearRing(i, j, _heights[j * _w + i]![l], StopRing)) continue;
                var c = CentreOf(new Node(j * _w + i, l));
                float d = (c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z);
                if (d < best) (best, found) = (d, c);
            }
        return found ?? CentreOf(near);
    }

    /// <summary>Open ground within a step of <paramref name="y"/> in every cell up to <paramref name="ring"/> cells round (i, j).</summary>
    /// <summary>The wide route's ring: three cells (60 cm) of open ground all round — near objects the game's collision reached 45 - 50 cm past the
    /// map's edge of them (the night sweep, 2026-11-13).</summary>
    private const int RoomyRing = 3;
    private bool[]?[]? _roomy;
    private readonly object _roomyLock = new();

    /// <summary><see cref="RoomyRing"/> rings of open ground all round the cell (60 cm: a body's width and the game's margin) — the wide route's preference. Computed for the whole map
    /// on first use (a field load does not pay for it), then read-only.</summary>
    private bool Roomy(Node n)
    {
        var roomy = Volatile.Read(ref _roomy);
        if (roomy == null)
            lock (_roomyLock)
            {
                roomy = _roomy;
                if (roomy == null)
                {
                    roomy = new bool[]?[_w * _h];
                    for (int j = 0; j < _h; j++)
                        for (int i = 0; i < _w; i++)
                        {
                            int k = j * _w + i;
                            if (_heights[k] is not { } hs) continue;
                            roomy[k] = new bool[hs.Length];
                            for (int l = 0; l < hs.Length; l++) roomy[k]![l] = _open[k]![l] && ClearRing(i, j, hs[l], RoomyRing);
                        }
                    Volatile.Write(ref _roomy, roomy);
                }
            }
        return roomy[n.Cell]?[n.Layer] == true;
    }

    private bool ClearRing(int i, int j, float y, int ring)
    {
        for (int dj = -ring; dj <= ring; dj++)
            for (int di = -ring; di <= ring; di++)
                if (Neighbour(i + di, j + dj, y) < 0) return false;
        return true;
    }

    /// <summary>CAN A BODY STAND IN AN ACTION'S ZONE? The game offers a room action only with Joker over its quad, his y within 100 cm of it (FUN_1410AD4B0's
    /// vertical segment, RE_FINDINGS §117e). A cell of the quad counts when it has open ground within that height and no HIGHER ground (a step up past
    /// <see cref="MaxStep"/>, up to a body's height) within <see cref="BodyRadiusCm"/>: his centre stays that far off a wall. A drop or a cell with no
    /// floor is not counted against it - a Jump Down's zone lies at a drop's edge, and no floor can be a pit as well as a wall: so this can miss a dead
    /// action, never kill one a body reaches. 155_5's Jump 4 (zone x 300..400) sits under a 1.2 m strip whose face stops him at x 416: the game never
    /// offers it, and the list sent Haru there (2026-11-14).</summary>
    internal bool BodyStandsIn(PromptZone zone, float y)
    {
        if (zone.Shape != PromptZone.Quad) return true;
        float minX = MathF.Min(MathF.Min(zone.C0.X, zone.C1.X), MathF.Min(zone.C2.X, zone.C3.X)), maxX = MathF.Max(MathF.Max(zone.C0.X, zone.C1.X), MathF.Max(zone.C2.X, zone.C3.X));
        float minZ = MathF.Min(MathF.Min(zone.C0.Y, zone.C1.Y), MathF.Min(zone.C2.Y, zone.C3.Y)), maxZ = MathF.Max(MathF.Max(zone.C0.Y, zone.C1.Y), MathF.Max(zone.C2.Y, zone.C3.Y));
        if (!float.IsFinite(minX + maxX + minZ + maxZ)) return true;
        int i0 = Math.Max(0, CellX(minX)), i1 = Math.Min(_w - 1, CellX(maxX)), j0 = Math.Max(0, CellZ(minZ)), j1 = Math.Min(_h - 1, CellZ(maxZ));
        if (i1 < i0 || j1 < j0) return true;   // off this map: not known (150_2's 32 jumps read that way at first)
        int ring = (int)MathF.Ceiling(BodyRadiusCm / _cell);
        bool floor = false;
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                if (!zone.Contains(cx, cz) || _heights[j * _w + i] is not { } hs) continue;
                for (int l = 0; l < hs.Length; l++)
                {
                    if (!_open[j * _w + i]![l] || MathF.Abs(hs[l] - y) > ZoneReachCm) continue;
                    floor = true;
                    if (!HigherNear(i, j, hs[l], ring)) return true;
                }
            }
        // NO FLOOR at its level in the zone at all is not known to be dead: 155_4's jumps at 900 stand on pillars the game raises and the static map lacks
        // (the sweep's first run dropped 128, most of them such) - only floor that is there and boxed in by higher ground says no body stands in it
        return !floor;
    }
    private const float BodyRadiusCm = 40f, ZoneReachCm = 100f, BodyHeightCm = 180f;

    private bool HigherNear(int i, int j, float h, int ring)
    {
        for (int dj = -ring; dj <= ring; dj++)
            for (int di = -ring; di <= ring; di++)
            {
                if (di * di + dj * dj > ring * ring) continue;
                int ni = i + di, nj = j + dj;
                if (ni < 0 || nj < 0 || ni >= _w || nj >= _h || _heights[nj * _w + ni] is not { } hs) continue;
                foreach (float other in hs)
                    if (other > h + MaxStep && other <= h + BodyHeightCm) return true;
            }
        return false;
    }

    /// <summary>The open ground in the cell under (x, z), every layer between two heights (cell centres) — PalaceMap puts a
    /// minimap area's sample points on real floor with it. Read-only.</summary>
    internal IEnumerable<Vector3> OpenPointsAt(float x, float z, float low, float high)
    {
        int i = CellX(x), j = CellZ(z);
        if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) yield break;
        for (int l = 0; l < hs.Length; l++)
            if (_open[j * _w + i]![l] && hs[l] >= low && hs[l] < high) yield return CentreOf(new Node(j * _w + i, l));
    }

    /// <summary>The open surface cell nearest to a world position — targets are often the centre
    /// of a trigger volume, which can sit inside a counter or on a wall plane. Nearest in SPACE: the rings go on while a further one could still
    /// hold something nearer. The first ring with anything used to win, and the SP Exhibition Room's door (153_1, in the plane of a wall) took the
    /// roof slanting 86 cm over it instead of the floor 35 cm beside it: "no walking route" on the Palace's way on (the night of 2026-11-03).</summary>
    // A cell a locked door or a laser wall closes (SetClosedDoors) is no ground to snap to, as it is none to walk on: Joker may stand in a laser's
    // 50 cm margin (the game stops him only at the beam), and snapped into it every route and list from there said "no walking route" — the
    // margin is a pocket no neighbour joins (153_3 after the lasers came on, Haru's play of 2026-11-04).
    internal bool TrySnap(Vector3 p, out Node node, int searchCells = 8)
    {
        node = default;
        int ci = CellX(p.X), cj = CellZ(p.Z);
        float best = float.MaxValue;
        var closed = _closed;
        for (int r = 0; r <= searchCells && (r == 0 || best == float.MaxValue || (r - 0.5f) * _cell * ((r - 0.5f) * _cell) < best); r++)
            for (int j = cj - r; j <= cj + r; j++)
                for (int i = ci - r; i <= ci + r; i++)
                {
                    if (Math.Max(Math.Abs(i - ci), Math.Abs(j - cj)) != r) continue;
                    if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                    for (int l = 0; l < hs.Length; l++)
                    {
                        if (!_open[j * _w + i]![l] || MathF.Abs(hs[l] - p.Y) > SnapHeight) continue;
                        if (closed != null && closed.TryGetValue(j * _w + i, out float shutAt) && MathF.Abs(hs[l] - shutAt) < 200f) continue;
                        var n = new Node(j * _w + i, l);
                        float d = Vector3.DistanceSquared(CentreOf(n), p);
                        if (d < best) { best = d; node = n; }
                    }
                }
        return best != float.MaxValue;
    }

    /// <summary>The walking route as a few straight legs (corner points, the last one at the goal
    /// side), or null when the two places do not connect on this map.</summary>
    /// <param name="avoid">Ground the route never crosses (<see cref="AStar"/>); null: as it always was.</param>
    internal List<Vector3>? FindPath(Vector3 from, Vector3 to, bool wide = false, Func<float, float, bool>? avoid = null)
    {
        if (!TrySnap(from, out Node start)) return null;

        // The goal is the reachable cell nearest to the target, NOT simply the nearest open cell:
        // a target on a wall plane (the TV) or inside a counter snaps just as easily to a pocket
        // on the far side of that wall, and then no route exists.
        // The start's island comes from the island cache — the whole island was flooded again for every route and re-plan
        // (full review, 2026-10-26). An island holds everything its first cell reaches, so at least what this start reaches:
        // a goal it holds that this start cannot reach (a one-way step between two layers) falls back to the exact flood.
        if (!NearestGoal(to, IslandSet(start), out Node goal)) return null;
        if (AStar(start, goal, wide, avoid) is { } path) return path;
        var reachable = Reachable(start);
        return NearestGoal(to, reachable, out goal) ? AStar(start, goal, wide, avoid) : null;
    }

    /// <summary>The cell of <paramref name="island"/> nearest to <paramref name="to"/> on the ground (within
    /// <see cref="GoalReach"/>, at most <see cref="SnapHeight"/> off its height).</summary>
    private bool NearestGoal(Vector3 to, HashSet<Node> island, out Node goal)
    {
        goal = default;
        int ci = CellX(to.X), cj = CellZ(to.Z), r = (int)MathF.Ceiling(GoalReach / _cell);
        float nearest = GoalReach * GoalReach;
        for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                float d = (cx - to.X) * (cx - to.X) + (cz - to.Z) * (cz - to.Z);
                if (d >= nearest) continue;
                for (int l = 0; l < hs.Length; l++)
                    if (MathF.Abs(hs[l] - to.Y) <= SnapHeight && island.Contains(new Node(j * _w + i, l)))
                    { nearest = d; goal = new Node(j * _w + i, l); break; }
            }
        return nearest < GoalReach * GoalReach;
    }

    /// <param name="wide">THE STICK WALK'S ROUTE (plan 2026-11-12-stick-walk.md; the night sweep, 151_6's Wooden Box 2): the game walks his body, and
    /// a leg one 20 cm cell off blocked ground had him held beside a crate whose collision is a little larger than the map's (the rail went
    /// through it). Wide prefers cells with two rings of open ground (<see cref="Roomy"/>, a body's width) and keeps the straight legs on
    /// them where it can; in narrow places it is the ordinary route. False: as it always was.</param>
    /// <param name="avoid">AVOIDED GROUND (Haru, 2026-11-14, the bandit's chase: "the game want me to go from a side but the mod make a strate route to it"): no
    /// step onto a cell whose centre this says true for, and no smoothed leg across one; the start may stand in it. Null: as it always was.</param>
    private List<Vector3>? AStar(Node start, Node goal, bool wide = false, Func<float, float, bool>? avoid = null)
    {
        var open = new PriorityQueue<Node, float>();
        var cost = new Dictionary<Node, float> { [start] = 0 };
        var parent = new Dictionary<Node, Node>();
        Vector3 goalPos = CentreOf(goal);
        open.Enqueue(start, 0);

        while (open.TryDequeue(out Node cur, out _))
        {
            if (cur == goal) return Smooth(Unwind(parent, cur), wide, avoid);
            int ci = cur.Cell % _w, cj = cur.Cell / _w;
            float y = HeightOf(cur), g = cost[cur];

            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int layer = Neighbour(ci + di, cj + dj, y);
                    if (layer < 0) continue;
                    // no cutting a corner: a diagonal needs both of its straight neighbours
                    if (di != 0 && dj != 0 && (Neighbour(ci + di, cj, y) < 0 || Neighbour(ci, cj + dj, y) < 0)) continue;

                    var next = new Node((cj + dj) * _w + ci + di, layer);
                    if (avoid != null && avoid(_x0 + (ci + di + 0.5f) * _cell, _z0 + (cj + dj + 0.5f) * _cell)) continue;
                    float step = (di != 0 && dj != 0 ? 1.4142f : 1f) * _cell
                                 * (wide ? (Roomy(next) ? 1f : _safe[next.Cell]![layer] ? WideSafeCost : WideUnsafeCost) : _safe[next.Cell]![layer] ? 1f : UnsafeCost);
                    float ng = g + step;
                    if (cost.TryGetValue(next, out float old) && old <= ng) continue;
                    cost[next] = ng;
                    parent[next] = cur;
                    open.Enqueue(next, ng + Vector3.Distance(CentreOf(next), goalPos));
                }
        }
        return null;
    }

    // ── what Joker can walk to, and how far (the Palace scanner, Haru 2026-09-28) ─────────────────

    /// <summary>Walking distance (cm) from one start cell to every open cell it connects to.</summary>
    internal sealed class DistanceField
    {
        internal readonly Dictionary<Node, float> Dist = new();
        internal Node Start;
    }

    private DistanceField? _lastField;

    /// <summary>
    /// The walking distances from <paramref name="from"/> (Dijkstra over the open cells; 8 neighbours, no corner
    /// cutting — the same moves the routes use). Cached: the same start cell answers from memory, so a key press that
    /// finds Joker standing still costs nothing. Null when the position is not on the map.
    /// </summary>
    internal DistanceField? DistancesFrom(Vector3 from)
    {
        if (!TrySnap(from, out Node start)) return null;
        lock (_cacheLock)
            if (_lastField is { } known && known.Start == start) return known;
        var field = new DistanceField { Start = start };
        var open = new PriorityQueue<Node, float>();
        field.Dist[start] = 0;
        open.Enqueue(start, 0);
        while (open.TryDequeue(out Node cur, out float d))
        {
            if (d > field.Dist[cur]) continue;
            int ci = cur.Cell % _w, cj = cur.Cell / _w;
            float y = HeightOf(cur);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int layer = Neighbour(ci + di, cj + dj, y);
                    if (layer < 0) continue;
                    if (di != 0 && dj != 0 && (Neighbour(ci + di, cj, y) < 0 || Neighbour(ci, cj + dj, y) < 0)) continue;
                    var next = new Node((cj + dj) * _w + ci + di, layer);
                    float nd = d + (di != 0 && dj != 0 ? 1.4142f : 1f) * _cell;
                    if (field.Dist.TryGetValue(next, out float old) && old <= nd) continue;
                    field.Dist[next] = nd;
                    open.Enqueue(next, nd);
                }
        }
        lock (_cacheLock) _lastField = field;
        return field;
    }

    /// <summary>
    /// How far Joker walks to <paramref name="to"/>, or null when it is not in the area he can walk to — the same goal
    /// rule as <see cref="FindPath"/> (the reachable cell nearest the target within <see cref="GoalReach"/>, at most
    /// <see cref="SnapHeight"/> off its height), so the scanner lists exactly what a route can be made to. A tighter
    /// <paramref name="reach"/> for a climb's or a jump's spot (the scanner's walk rule).
    /// </summary>
    internal float? WalkDistance(DistanceField field, Vector3 to, float reach = GoalReach)
    {
        int ci = CellX(to.X), cj = CellZ(to.Z), r = (int)MathF.Ceiling(reach / _cell);
        float best = float.MaxValue;
        for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                float gap = MathF.Sqrt((cx - to.X) * (cx - to.X) + (cz - to.Z) * (cz - to.Z));
                if (gap > reach) continue;
                for (int l = 0; l < hs.Length; l++)
                    if (MathF.Abs(hs[l] - to.Y) <= SnapHeight && field.Dist.TryGetValue(new Node(j * _w + i, l), out float d) && d + gap < best)
                        best = d + gap;
            }
        return best == float.MaxValue ? null : best;
    }

    /// <summary>
    /// How far the ROUTE walks to <paramref name="to"/> (cm): <see cref="FindPath"/>'s own goal — the reachable cell NEAREST
    /// the target (within <paramref name="reach"/>, at most <see cref="SnapHeight"/> off its height) — its walk, where the
    /// route ends too (the gap past it is not walked); null when none. <see cref="WalkDistance"/> takes the cell with the
    /// shortest walk + gap instead: a target on a wall
    /// counted from Joker's side while the route went round to the far side ("Unexplored area, 3.7 meters", then "Route to
    /// Unexplored area, 7.9 meters": the escape, 2026-10-27). The scanner orders and filters by this one.
    /// </summary>
    internal float? RouteDistance(DistanceField field, Vector3 to, float reach = GoalReach)
    {
        int ci = CellX(to.X), cj = CellZ(to.Z), r = (int)MathF.Ceiling(reach / _cell);
        float nearest = reach * reach, walk = 0;
        bool found = false;
        for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                float g = (cx - to.X) * (cx - to.X) + (cz - to.Z) * (cz - to.Z);
                if (g > nearest || (found && g == nearest)) continue;
                for (int l = 0; l < hs.Length; l++)
                    if (MathF.Abs(hs[l] - to.Y) <= SnapHeight && field.Dist.TryGetValue(new Node(j * _w + i, l), out float d))
                    { nearest = g; walk = d; found = true; break; }
            }
        return found ? walk : null;
    }

    /// <summary>The length (cm) of the route <see cref="FindPath"/> walks from <paramref name="from"/> to
    /// <paramref name="to"/> — what P says — or null when there is none.</summary>
    internal float? PathLength(Vector3 from, Vector3 to, Func<float, float, bool>? avoid = null)
    {
        if (FindPath(from, to, avoid: avoid) is not { Count: > 0 } corners) return null;
        float total = 0; var p = from;
        foreach (var c in corners) { total += MathF.Sqrt((c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z)); p = c; }
        return total;
    }

    // ── ISLANDS: the pieces a Palace's walkable ground falls into (ledges, balconies, the far side of a gap) ──────

    private readonly List<HashSet<Node>> _islands = new();

    /// <summary>
    /// Which island the ground at <paramref name="p"/> belongs to — the same goal rule as <see cref="FindPath"/> (the
    /// open cell nearest the point within <paramref name="reach"/>, at most <see cref="SnapHeight"/> off its height) —
    /// or -1 when there is none. Islands are found on demand (one flood fill each) and kept until the map changes (a
    /// door is closed). The routes through climbs and jumps are planned over them (RoutePlanner).
    /// </summary>
    internal int IslandOf(Vector3 p, float reach = GoalReach)
    {
        int ci = CellX(p.X), cj = CellZ(p.Z), r = (int)MathF.Ceiling(reach / _cell);
        Node best = default;
        float bestGap = float.MaxValue;
        for (int j = cj - r; j <= cj + r; j++)
            for (int i = ci - r; i <= ci + r; i++)
            {
                if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                float gap = (cx - p.X) * (cx - p.X) + (cz - p.Z) * (cz - p.Z);
                if (gap > reach * reach || gap >= bestGap) continue;
                for (int l = 0; l < hs.Length; l++)
                    if (_open[j * _w + i]![l] && MathF.Abs(hs[l] - p.Y) <= SnapHeight && Neighbour(i, j, hs[l]) == l
                        && gap + (hs[l] - p.Y) * (hs[l] - p.Y) is var inSpace && inSpace < bestGap)
                    { best = new Node(j * _w + i, l); bestGap = inSpace; }
            }
        if (bestGap == float.MaxValue) return -1;
        lock (_islands) return IslandIndex(best);
    }

    /// <summary>Do <paramref name="a"/> and <paramref name="b"/> stand on ONE island? Both looked up under one lock: the islands are numbered on demand and
    /// renumbered when the map changes (SetClosedDoors clears them), so a number kept from one call to another can name another island - PaintingNames
    /// kept them, and the scaffold outside Madarame's paintings read as the ship painting (2026-11-28).</summary>
    internal bool SameIsland(Vector3 a, Vector3 b, float reach = GoalReach)
    {
        lock (_islands)
        {
            int ia = IslandOf(a, reach);
            return ia >= 0 && ia == IslandOf(b, reach);
        }
    }

    /// <summary>THE ISLANDS A TARGET IS REACHED FROM (RoutePlanner): its nearest island, as <see cref="IslandOf"/> says — unless that is a POCKET of a few cells (153_2's
    /// Art Piece 3 stands over a 0 m² one no route reaches, and every painting said "no walking route" through the lasers, 2026-11-04): then every island near it.
    /// Not every island always: a thin wall put the room on its far side within reach too, and the walk ended there, 2.4 m from a painting whose prompt is
    /// only on this side.</summary>
    internal HashSet<int> GoalIslands(Vector3 p, float reach = GoalReach)
    {
        // the lookup and its size under ONE lock: SetClosedDoors clears the islands under it, and between two sections the index was stale (review, 2026-11-04)
        lock (_islands)
        {
            int nearest = IslandOf(p, reach);
            if (nearest >= 0 && nearest < _islands.Count && _islands[nearest].Count >= PocketCells) return new HashSet<int> { nearest };
            return IslandsNear(p, reach);
        }
    }
    private const int PocketCells = 50;   // 2 m² at 20 cm cells: less is a pocket, not a place to stand

    /// <summary>EVERY island with ground near <paramref name="p"/> (the goal rule of <see cref="IslandOf"/>, each island once).</summary>
    internal HashSet<int> IslandsNear(Vector3 p, float reach = GoalReach)
    {
        var found = new HashSet<int>();
        int ci = CellX(p.X), cj = CellZ(p.Z), r = (int)MathF.Ceiling(reach / _cell);
        lock (_islands)
            for (int j = cj - r; j <= cj + r; j++)
                for (int i = ci - r; i <= ci + r; i++)
                {
                    if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                    float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                    if ((cx - p.X) * (cx - p.X) + (cz - p.Z) * (cz - p.Z) > reach * reach) continue;
                    for (int l = 0; l < hs.Length; l++)
                    {
                        if (!_open[j * _w + i]![l] || MathF.Abs(hs[l] - p.Y) > SnapHeight || Neighbour(i, j, hs[l]) != l) continue;
                        var n = new Node(j * _w + i, l);
                        bool known = false;
                        foreach (int k in found) if (_islands[k].Contains(n)) { known = true; break; }
                        if (!known) found.Add(IslandIndex(n));
                    }
                }
        return found;
    }

    /// <summary>The island holding <paramref name="n"/>, flooded the first time (under the lock of <see cref="_islands"/>).</summary>
    private int IslandIndex(Node n)
    {
        for (int k = 0; k < _islands.Count; k++) if (_islands[k].Contains(n)) return k;
        _islands.Add(Reachable(n));
        return _islands.Count - 1;
    }

    private HashSet<Node> IslandSet(Node n) { lock (_islands) return _islands[IslandIndex(n)]; }

    /// <summary>Every open cell that can be walked to from <paramref name="start"/>.</summary>
    private HashSet<Node> Reachable(Node start)
    {
        var seen = new HashSet<Node> { start };
        var queue = new Queue<Node>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out Node cur))
        {
            int ci = cur.Cell % _w, cj = cur.Cell / _w;
            float y = HeightOf(cur);
            for (int d = 0; d < 4; d++)
            {
                int i = ci + (d == 0 ? 1 : d == 1 ? -1 : 0), j = cj + (d == 2 ? 1 : d == 3 ? -1 : 0);
                int layer = Neighbour(i, j, y);
                if (layer >= 0 && seen.Add(new Node(j * _w + i, layer))) queue.Enqueue(new Node(j * _w + i, layer));
            }
        }
        return seen;
    }

    private static List<Node> Unwind(Dictionary<Node, Node> parent, Node end)
    {
        var path = new List<Node> { end };
        while (parent.TryGetValue(path[^1], out Node p)) path.Add(p);
        path.Reverse();
        return path;
    }

    /// <summary>Cell path -> corner points. Pass 1 keeps a point only where the straight walk
    /// from the last kept point stops being clear of walls by a body width. Pass 2 removes the
    /// 20 cm jogs pass 1 leaves in tight places (where no cell is "safe"): a point between two
    /// SHORT legs goes when the walk past it is at least open.</summary>
    private List<Vector3> Smooth(List<Node> path, bool wide = false, Func<float, float, bool>? avoid = null)
    {
        var kept = new List<Node> { path[0] };
        int anchor = 0;
        while (anchor < path.Count - 1)
        {
            int far = anchor + 1;
            // wide: a leg that keeps a body's width off blocked ground; where no such leg goes on past the next cell, the ordinary one
            if (wide)
                for (int k = path.Count - 1; k > anchor + 1; k--)
                    if (ClearWalk(path[anchor], path[k], needSafe: true, needRoomy: true, avoid)) { far = k; break; }
            if (far == anchor + 1)
                for (int k = path.Count - 1; k > anchor + 1; k--)
                    if (ClearWalk(path[anchor], path[k], needSafe: true, avoid: avoid)) { far = k; break; }
            kept.Add(path[far]);
            anchor = far;
        }

        for (int i = 1; i < kept.Count - 1; )
        {
            bool shortLegs = Vector3.Distance(CentreOf(kept[i - 1]), CentreOf(kept[i])) < JogLength
                          || Vector3.Distance(CentreOf(kept[i]), CentreOf(kept[i + 1])) < JogLength;
            if (shortLegs && ClearWalk(kept[i - 1], kept[i + 1], needSafe: false, avoid: avoid)) kept.RemoveAt(i);
            else i++;
        }
        return kept.Skip(1).Select(CentreOf).ToList();
    }

    /// <summary>Can the straight line between two nodes be walked?</summary>
    private bool ClearWalk(Node a, Node b, bool needSafe, bool needRoomy = false, Func<float, float, bool>? avoid = null)
    {
        Vector3 pa = CentreOf(a), pb = CentreOf(b);
        int steps = Math.Max(1, (int)(Vector3.Distance(pa, pb) / (_cell * 0.5f)));
        float y = pa.Y;
        for (int s = 1; s <= steps; s++)
        {
            Vector3 p = Vector3.Lerp(pa, pb, s / (float)steps);
            int i = CellX(p.X), j = CellZ(p.Z), layer = Neighbour(i, j, y);
            if (layer < 0 || (needSafe && !_safe[j * _w + i]![layer]) || (needRoomy && !Roomy(new Node(j * _w + i, layer)))) return false;
            if (avoid != null && avoid(p.X, p.Z)) return false;
            y = _heights[j * _w + i]![layer];
        }
        return MathF.Abs(y - pb.Y) <= MaxStep;
    }

    /// <summary>Distance (cm) one can walk from a position along a direction before the walkable
    /// surface ends, up to <paramref name="max"/> — the measurement wall tones are made of.</summary>
    internal float ClearDistance(Vector3 from, float dirX, float dirZ, float max)
    {
        if (!TrySnap(from, out Node n, 2)) return 0;
        float y = HeightOf(n), stepLen = _cell * 0.5f;
        for (float d = stepLen; d <= max; d += stepLen)
        {
            int i = CellX(from.X + dirX * d), j = CellZ(from.Z + dirZ * d), layer = Neighbour(i, j, y);
            if (layer < 0) return d - stepLen;
            y = _heights[j * _w + i]![layer];
        }
        return max;
    }
}
