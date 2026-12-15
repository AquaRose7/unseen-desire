using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// ROOMS — the walkable space cut at its narrow places, so a room can be described (Haru, 2026-10-17: "yes we want the room
/// description"; the spiral-stair room of West Building 2F "was circle and one way in it is open with the stairs in it").
/// Neither of the game's own units is a room: a Palace room MODEL is a 64 m chunk of a building, and a minimap area is a room
/// together with its corridors (RE_FINDINGS §57a, §64).
///
/// Method (an opening by a disc): every cell's CLEARANCE = the walk to the nearest wall; the cells with <see cref="RoomCoreCm"/>
/// or more are CORES (a doorway narrower than twice that has none); each core grows back out by that much through the open
/// cells — to its walls — and is a piece when <see cref="RoomMinM2"/> or more. A blocked spot with open floor at its own height
/// on every side within <see cref="HoleReachCm"/> (a pillar, a table, a sofa standing free) is not a wall: neither the
/// clearance nor the shape sees it. What is left is PASSAGE: doorways, narrow corridors, stairs. Then two merges:
///   - CORRIDOR pieces (nowhere wider than 2 × <see cref="RoomPeakCm"/>) joined by a short pinch or touching, with no door
///     there, are one corridor — pilasters chopped West Building 2F's corridor into 5 m "rooms";
///   - two pieces STACKED over each other and joined by stairs are one room on two levels, the stairs included — the
///     spiral-stair tower came out as its lower floor, its upper rim and a ring of passage, none of them round.
/// A piece nowhere wider than 2 × <see cref="RoomPeakCm"/>, or 6 or more of its widest spans long, is a corridor
/// (<see cref="Room.Corridor"/>): CorridorGuide speaks for those.
/// ⚠ Tried and thrown away for the towns (§29): a clearance split gave one giant piece there — streets have no pinches.
/// Palace rooms do: their doorways.
/// </summary>
internal sealed partial class WalkMap
{
    internal static float RoomCoreCm = 150f;      // tuned offline (walktest --rooms-stats): cuts 66 of Kamoshida's 70 doors
    internal static float HoleReachCm = 200f;
    internal static float RoomPeakCm = 300f;      // a ROOM is somewhere 6 m wide or more; narrower = a corridor
    private const float NarrowCorridorWidths = 2f; // a narrow piece is a corridor once it is twice its widest span long
    internal const float RoomMinM2 = 12f;
    private const float HoleBandCm = 60f;         // furniture: open floor within this of the room's height on every side
    private const float RiseReachCm = 400f;       // how far into a passage its rise is measured
    private const float PocketM2 = 6f;            // a passage pocket smaller than this that leads nowhere is not a way out
    private const float SliverM2 = 3f, SliverM = 0.7f;   // ... nor, whatever its rise, one this small or this narrow
    private const float PinchM2 = 4f;             // a passage this small between two corridor pieces is a pinch, not a way
    private const float StairsM2 = 150f;          // the most stairs passage a two-level room takes in
    private const float StackedShare = 0.2f;      // stacked = this share of the smaller piece lies under / over the other

    internal sealed class Room
    {
        public int Id;
        public readonly List<Node> Cells = new();
        public Vector3 Centre;
        public float AreaM2, FloorY;
        /// <summary>The smallest rectangle around it seen from above (furniture filled in): its long and short side, the long
        /// side's compass bearing folded to 0..180 (north–south = 0, east–west = 90), and how much of it the room fills (a
        /// circle 0.79, a square 1).</summary>
        public float LengthM, WidthM, LongAxisDeg, Fill;
        /// <summary>How much the distance from the centre to the room's outline varies (std / mean): small for a circle.</summary>
        public float RadiusSpread;
        /// <summary>Half its widest span (cm): the most clearance any cell of it has.</summary>
        public float PeakCm;
        /// <summary>Nowhere 2 × <see cref="RoomPeakCm"/> wide: what the corridor merge joins across pinches.</summary>
        public bool Narrow;
        /// <summary>Said as a corridor: narrow and twice its span long, or narrow and joining two ways or more with no door in
        /// any (a connector). (A "6 spans long whatever its width" rule made a hall split by a divider a corridor — its widest
        /// span is half the hall, 2026-10-18.) A narrow piece with one way in, or a door, is
        /// a small ROOM (the safe room said "Corridor.", live 2026-10-18). A passage space: long (twice as long as wide) or
        /// thin-winding (filling under 45 % of its rectangle).</summary>
        public bool Corridor;
        public int Levels = 1;
        /// <summary>The parts of its smallest rectangle it leaves empty (L, T, U … shapes; <see cref="RoomRules.Notch"/>).</summary>
        public RoomRules.Notch[] Notches = Array.Empty<RoomRules.Notch>();
        /// <summary>Not a piece but PASSAGE between them (a narrow corridor, a doorway, stairs); Describable = long and flat
        /// enough to be a corridor worth a line (<see cref="PassageM2Said"/>, no flight in it).</summary>
        public bool Passage, Describable = true;
        public readonly List<Opening> Openings = new();
        /// <summary>Its cells' centres, and their bounds (x0, z0, x1, z1) — what is "in the room" for its readers.</summary>
        public Vector3[] Points = Array.Empty<Vector3>();
        public (float X0, float Z0, float X1, float Z1) Bounds;
    }

    /// <summary>A way out of a room: where it leaves the room's edge, how wide, and what is beyond.</summary>
    internal sealed class Opening
    {
        public Vector3 At;
        public float WidthM;
        public int ToRoom = -1;        // straight into another room; -1 = a passage
        public float RiseCm;           // the height change just beyond (stairs: 100 cm or more)
        public float PassageM2;        // the passage's floor
        public readonly List<int> LeadsTo = new();   // the other rooms the passage reaches
        internal List<int>? PassageNodes;            // while building: the passage's cells (node indices)
        internal int Contact = -1;                   // while building: one passage cell just outside (node index)
        public int Passage = -1;                     // the passage part it opens into (RoomMap.Passages), -1 = none
    }

    internal sealed class RoomMap
    {
        public readonly Dictionary<Node, int> RoomOf = new();
        public readonly List<Room> Rooms = new();
        public HashSet<Node> Space = new();
        /// <summary>The passage between the pieces in connected parts (Id = -1 - index), and which part a cell is in.</summary>
        public readonly List<Room> Passages = new();
        public readonly Dictionary<Node, int> PassageOf = new();
    }

    private readonly List<RoomMap> _roomMaps = new();

    /// <summary>The rooms of the island around a position (built once per island, kept until the map changes).</summary>
    /// <param name="doors">The field's doors: a pinch with a door is a doorway, never merged away.</param>
    internal RoomMap? Rooms(Vector3 around, IReadOnlyList<Vector3> doors)
    {
        if (!TrySnap(around, out Node start)) return null;
        int gen;
        lock (_roomMaps)
        {
            foreach (var known in _roomMaps) if (known.Space.Contains(start) || Beside(known.Space, start)) return known;
            gen = _roomsGen;
        }
        // Built OUTSIDE the lock — up to half a second, and SetClosedDoors (the Flow worker) waits on this lock; a build that
        // FAILS is kept as an empty map, so it is not tried again every poll (review, 2026-10-18).
        var space = Reachable(start);
        RoomMap built;
        try { built = BuildRooms(space, doors); }
        catch (Exception ex)
        {
            LogError($"[Rooms] the room cut failed ({space.Count} cells): {ex.GetType().Name}: {ex.Message}");
            built = new RoomMap { Space = space };
        }
        lock (_roomMaps)
        {
            foreach (var known in _roomMaps) if (known.Space.Contains(start)) return known;   // another thread was quicker
            if (gen == _roomsGen) _roomMaps.Add(built);   // a door locked meanwhile changed the map: use this once, keep none
            return built;
        }
    }

    /// <summary>Bumped whenever the map changes under the room cut (a door learned locked, <see cref="SetClosedDoors"/>).</summary>
    private int _roomsGen;

    /// <summary>The space a point is in: a room or corridor piece, else the passage part (a narrow corridor, a doorway,
    /// stairs); null off the island.</summary>
    internal Room? SpaceAt(RoomMap map, Vector3 position)
    {
        if (!TrySnap(position, out Node n, 2)) return null;
        return map.RoomOf.TryGetValue(n, out int id) ? map.Rooms[id] : map.PassageOf.TryGetValue(n, out int p) ? map.Passages[p] : null;
    }

    /// <summary>A POCKET: a passage part under <see cref="PocketM2"/> that no room counts as a way out — the cut's own rule (a
    /// pocket leading nowhere: behind furniture, a niche, a sliver at a wall; a small flight of stairs stays a way out). The opening
    /// winds ask it: 153_7's corridor told the niches in its walls, 1.3 m deep, as real ways — six winds in 10 m (the night of
    /// 2026-11-06).</summary>
    internal bool IsPocket(RoomMap map, Room space)
    {
        if (!space.Passage || space.Cells.Count * _cell * _cell / 10000f >= PocketM2) return false;
        int index = -1 - space.Id;
        foreach (var r in map.Rooms)
            foreach (var o in r.Openings)
                if (o.Passage == index) return false;
        return true;
    }

    /// <summary>Is a point in this space or at its edge (a cell of it within <paramref name="reach"/>, near its height)?</summary>
    internal static bool InOrBeside(Room space, Vector3 p, float reach) => Touches(space, p, reach);

    /// <summary>Is a cell of this island in the same column or next to <paramref name="n"/>, near its height? Where two
    /// floor layers lie within a step, the island's flood takes one and a spot can snap to the other: the same island was
    /// built three times over in F159_006 (offline, 2026-10-18) — each build half a second.</summary>
    private bool Beside(HashSet<Node> space, Node n)
    {
        int ci = n.Cell % _w, cj = n.Cell / _w;
        float y = HeightOf(n);
        for (int dj = -1; dj <= 1; dj++)
            for (int di = -1; di <= 1; di++)
            {
                int i = ci + di, j = cj + dj;
                if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                for (int l = 0; l < hs.Length; l++)
                    if (MathF.Abs(hs[l] - y) <= MaxStep && space.Contains(new Node(j * _w + i, l))) return true;
            }
        return false;
    }

    internal Room? RoomAt(RoomMap map, Vector3 position)
        => TrySnap(position, out Node n, 2) && map.RoomOf.TryGetValue(n, out int id) ? map.Rooms[id] : null;

    private const float DoorNearCm = 250f, StairsNearCm = 300f, WideM = 4f;
    private static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    private static bool Near(Vector3 a, Vector3 b, float r) => Flat(a, b) <= r && MathF.Abs(a.Y - b.Y) < 200f;

    /// <summary>What <see cref="RoomRules.Line"/> says about a room: its outline, and its ways out with what each is — a door
    /// of the field within 2.5 m of the opening (by its name: "door to West Building 1F"), else stairs (a flight's end within
    /// 3 m, or the passage rising / falling 1 m or more), else "wide open" (4 m or wider). A door on the room's wall that leads
    /// out of the field is a way out too. A flight that starts INSIDE a one-level room is a way out; in a room on two levels
    /// the flights are the room's own ("Stairs up on the east side." — the end at <paramref name="hereY"/>'s level), and a way
    /// out on the other level says "on the upper level" / "on the lower level". In any room only a flight's end at
    /// <paramref name="hereY"/>'s level is said: a room the cut made of a hall AND its stairs down (the prison 2F's) said
    /// "south, stairs up" for the flight's foot 2.5 m below Joker (live, 2026-10-27).</summary>
    /// <param name="hereY">The height the room is described from (Joker's).</param>
    /// <param name="map">The room cut it belongs to: each way then also knows what lies beyond it ("a corridor", "a round
    /// room"; said in full, <see cref="RoomRules.Line"/>).</param>
    /// <param name="unexplored">Whether a point lies in an area the minimap has not revealed: tested 2.5 m beyond each way.</param>
    /// <param name="shown">Whether the minimap draws a point: a way, door or flight in a part of the room still under the fog
    /// is left out (Haru, 2026-10-27: "some things are behind unexplored but we're showing them"). A way is judged by the
    /// room's own floor just inside it: the doorway itself lies on the fog's edge — the prison's "south, door, unexplored",
    /// the way to explore, went missing (live, 2026-10-27).</param>
    internal static (RoomRules.Outline, List<RoomRules.Way>) Describe(Room room, IReadOnlyList<(Vector3 At, string Name)> doors, IReadOnlyList<(Vector3 At, bool Up)> stairs, float hereY,
                                                                      RoomMap? map = null, Func<Vector3, bool>? unexplored = null, Func<Vector3, bool>? shown = null)
    {
        static string DoorWords(string name) => name.StartsWith("Door") ? "d" + name[1..] : name;   // lang: mod text
        // a door whose body reaches into the room (a measured link door, Thresholds) by its front face: its sealed body keeps the floor 1.4 m off its line
        doors = doors.Select(d => (DoorFace(d.At), d.Name)).ToList();
        var ways = new List<RoomRules.Way>();
        var said = new List<Vector3>();
        string? Level(Vector3 at) => room.Levels < 2 || MathF.Abs(at.Y - hereY) < 150f ? null : at.Y > hereY ? "on the upper level" : "on the lower level";
        RoomRules.Way Way(Vector3 at, string? what, bool inside = false)
            => new(at.X - room.Centre.X, at.Z - room.Centre.Z, inside ? what : Level(at) is { } lv ? (what == null ? lv : $"{what}, {lv}") : what, inside, Y: at.Y);
        foreach (var o in room.Openings)
        {
            if (shown != null && room.Points.Length > 0 && !shown(room.Points.MinBy(c => Flat(c, o.At)))) continue;
            string? what = null;
            if (doors.Where(d => Near(d.At, o.At, DoorNearCm)).OrderBy(d => Flat(d.At, o.At)).Select(d => d.Name).FirstOrDefault() is { } door)
                what = DoorWords(door);
            else if (stairs.Where(s => Near(s.At, o.At, StairsNearCm)).OrderBy(s => Flat(s.At, o.At)).Select(s => (bool?)s.Up).FirstOrDefault() is bool up)
                what = up ? "stairs up" : "stairs down";
            else if (MathF.Abs(o.RiseCm) >= 100f) what = o.RiseCm > 0 ? "stairs up" : "stairs down";
            else if (o.WidthM >= WideM) what = "wide open";
            if (what is "stairs up" or "stairs down") said.Add(o.At);
            var w = Way(o.At, what);
            var out2 = new Vector3(o.At.X - room.Centre.X, 0, o.At.Z - room.Centre.Z);
            var beyond = out2.LengthSquared() > 1f ? o.At + Vector3.Normalize(out2) * BeyondCm : o.At;
            string? leadsTo = what != null && what.StartsWith("door to") ? null : Beyond(o, map);   // a named door says where already; lang: mod text
            ways.Add(w with { Beyond = leadsTo, Unexplored = unexplored?.Invoke(beyond) == true });
        }
        foreach (var (at, name) in doors)   // a door on the wall with no floor of this field beyond it (it leads elsewhere)
            if (room.Openings.All(o => !Near(at, o.At, DoorNearCm)) && Touches(room, at, 150f) && shown?.Invoke(at) != false)
                ways.Add(Way(at, DoorWords(name)));
        foreach (var (at, up) in stairs)
            if (!said.Any(a => Near(a, at, StairsNearCm)) && room.Openings.All(o => !Near(o.At, at, StairsNearCm)) && Touches(room, at, 100f)
                && MathF.Abs(at.Y - hereY) < 150f && shown?.Invoke(at) != false)
            {
                ways.Add(Way(at, up ? "stairs up" : "stairs down", inside: room.Levels >= 2));
                said.Add(at);
            }
        return (OutlineOf(room), ways);
    }

    private const float BeyondCm = 250f;

    /// <summary>What an opening leads to, in a few words: the room it opens into, else the corridor of passage, else the first
    /// room that passage reaches.</summary>
    private static string? Beyond(Opening o, RoomMap? map)
    {
        if (map == null) return null;
        if (o.ToRoom >= 0 && o.ToRoom < map.Rooms.Count) return RoomRules.Brief(OutlineOf(map.Rooms[o.ToRoom]));
        if (o.Passage >= 0 && o.Passage < map.Passages.Count && map.Passages[o.Passage] is { Describable: true } p) return RoomRules.Brief(OutlineOf(p));
        return o.LeadsTo.Count > 0 && o.LeadsTo[0] < map.Rooms.Count ? RoomRules.Brief(OutlineOf(map.Rooms[o.LeadsTo[0]])) : null;
    }

    internal static RoomRules.Outline OutlineOf(Room r)
        => new(r.LengthM, r.WidthM, r.LongAxisDeg, r.Fill, r.RadiusSpread, r.AreaM2, r.Levels, r.Notches, r.Corridor);

    /// <summary>Is a point on a room's floor or at its edge (a cell of it within <paramref name="reach"/>, near its height)?</summary>
    private static bool Touches(Room room, Vector3 p, float reach)
        => p.X >= room.Bounds.X0 - reach && p.X <= room.Bounds.X1 + reach && p.Z >= room.Bounds.Z0 - reach && p.Z <= room.Bounds.Z1 + reach
           && room.Points.Any(c => (c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z) < reach * reach && MathF.Abs(c.Y - p.Y) < 200f);

    private static readonly (int di, int dj)[] Dirs8 = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1) };

    private RoomMap BuildRooms(HashSet<Node> space, IReadOnlyList<Vector3> doors)
    {
        var nodes = space.ToArray();
        int n = nodes.Length;
        var index = new Dictionary<Node, int>(n);
        for (int k = 0; k < n; k++) index[nodes[k]] = k;

        // the eight neighbours (-1 = none) and the cells next to a real wall
        var nb = new int[n * 8];
        var seed = new bool[n];
        var enclosed = new Dictionary<(int, int), bool>();
        for (int k = 0; k < n; k++)
        {
            int ci = nodes[k].Cell % _w, cj = nodes[k].Cell / _w;
            float y = HeightOf(nodes[k]);
            for (int d = 0; d < 8; d++)
            {
                var (di, dj) = Dirs8[d];
                int layer = Neighbour(ci + di, cj + dj, y);
                int other = layer >= 0 && index.TryGetValue(new Node((cj + dj) * _w + ci + di, layer), out int o) ? o : -1;
                nb[k * 8 + d] = other;
                if (other < 0 && !seed[k] && !Enclosed(ci + di, cj + dj, y, space, enclosed)) seed[k] = true;
            }
        }

        float Cost(int d) => d < 4 ? _cell : _cell * 1.4142f;

        // clearance: the walk to the nearest wall
        var clear = new float[n];
        Array.Fill(clear, float.MaxValue);
        var queue = new PriorityQueue<int, float>();
        for (int k = 0; k < n; k++) if (seed[k]) { clear[k] = _cell * 0.5f; queue.Enqueue(k, clear[k]); }
        while (queue.TryDequeue(out int k, out float dist))
        {
            if (dist > clear[k]) continue;
            for (int d = 0; d < 8; d++)
            {
                int o = nb[k * 8 + d];
                if (o >= 0 && dist + Cost(d) < clear[o]) { clear[o] = dist + Cost(d); queue.Enqueue(o, clear[o]); }
            }
        }

        // cores, then each grown back out to its walls
        var label = new int[n];
        Array.Fill(label, -1);
        int cores = 0;
        var stack = new Stack<int>();
        for (int k = 0; k < n; k++)
        {
            if (clear[k] < RoomCoreCm || label[k] >= 0) continue;
            label[k] = cores;
            stack.Push(k);
            while (stack.TryPop(out int c))
                for (int d = 0; d < 8; d++)
                {
                    int o = nb[c * 8 + d];
                    if (o >= 0 && label[o] < 0 && clear[o] >= RoomCoreCm) { label[o] = cores; stack.Push(o); }
                }
            cores++;
        }
        var grown = new float[n];
        Array.Fill(grown, float.MaxValue);
        for (int k = 0; k < n; k++) if (label[k] >= 0) { grown[k] = 0; queue.Enqueue(k, 0); }
        float reach = RoomCoreCm + _cell;
        while (queue.TryDequeue(out int k, out float dist))
        {
            if (dist > grown[k]) continue;
            for (int d = 0; d < 8; d++)
            {
                int o = nb[k * 8 + d];
                float to = dist + Cost(d);
                if (o >= 0 && to <= reach && to < grown[o]) { grown[o] = to; label[o] = label[k]; queue.Enqueue(o, to); }
            }
        }
        // the pieces big enough; the rest is passage
        float cellM2 = _cell * _cell / 10000f;
        var count = new int[cores];
        for (int k = 0; k < n; k++) if (label[k] >= 0) count[label[k]]++;
        for (int k = 0; k < n; k++) if (label[k] >= 0 && count[label[k]] * cellM2 < RoomMinM2) label[k] = -1;
        foreach (float wider in GiantCoresCm) SplitGiants(label, nb, clear, wider, cellM2);

        var map = Assemble(label, nodes, index, nb, clear, null, doors);
        // the stacked pieces first (a tower is a room before its upper rim can pass for a piece of corridor), then the corridors
        map = Merge(map, stairs: true, doors, nodes, index, nb, clear);
        map = Merge(map, stairs: false, doors, nodes, index, nb, clear);
        foreach (var r in map.Rooms) foreach (var o in r.Openings) o.PassageNodes = null;
        FindPassages(map, nodes, nb);
        var final = MergeLoops(map, doors, nodes, index, nb, clear);
        foreach (var r in final.Rooms)   // which passage part each opening leads into (for "to a corridor")
            foreach (var o in r.Openings)
                if (o.Contact >= 0 && final.PassageOf.TryGetValue(nodes[o.Contact], out int p)) o.Passage = p;
        // A real-world floor that is ONE piece — the whole space narrow between the furniture, Café Leblanc's 13 x 5 m — is a
        // ROOM, not a corridor: there is nothing for it to connect (Haru, 2026-10-18: "yes room is better"). In a Palace a
        // field that is one narrow piece IS a corridor, and keeps the rule.
        var pieces = final.Rooms.Concat(final.Passages.Where(p => p.Describable)).ToList();
        if (_realWorld && pieces.Count == 1) pieces[0].Corridor = false;
        return final;
    }

    /// <summary>
    /// A GIANT piece is cut again by a wider disc, itself alone (Haru, 2026-11-01: navigation easier "where dungeons have so many
    /// things"; Madarame's 2nd Exhibition Room read "Open area, about 119 by 111 meters": a gallery, 5.6 m corridors and another
    /// hall, all wider than a doorway and so one room). What the wider disc cannot pass (a corridor up to twice its radius wide)
    /// falls to passage, said as a corridor, and what is left stays rooms. Every other piece keeps the cut it has: a wider disc over
    /// the whole field gave 1,359 rooms and no corridors (--rooms-stats, core 300). A piece that does not come apart stays whole.
    /// </summary>
    private void SplitGiants(int[] label, int[] nb, float[] clear, float core, float cellM2)
    {
        int n = label.Length, top = -1;
        for (int k = 0; k < n; k++) top = Math.Max(top, label[k]);
        if (top < 0) return;
        var size = new int[top + 1];
        for (int k = 0; k < n; k++) if (label[k] >= 0) size[label[k]]++;
        int next = top + 1;
        for (int big = 0; big <= top; big++)
        {
            if (size[big] * cellM2 <= GiantM2) continue;
            // its cores by the wider disc, within it
            var part = new Dictionary<int, int>();
            var stack = new Stack<int>();
            int parts = 0;
            for (int k = 0; k < n; k++)
            {
                if (label[k] != big || clear[k] < core || part.ContainsKey(k)) continue;
                part[k] = parts;
                stack.Push(k);
                while (stack.TryPop(out int c))
                    for (int d = 0; d < 8; d++)
                    {
                        int o = nb[c * 8 + d];
                        if (o >= 0 && label[o] == big && clear[o] >= core && !part.ContainsKey(o)) { part[o] = parts; stack.Push(o); }
                    }
                parts++;
            }
            if (parts < 2) continue;
            // each grown back out by that disc, within it
            var grown = new Dictionary<int, float>();
            var queue = new PriorityQueue<int, float>();
            foreach (var (k, _) in part) { grown[k] = 0; queue.Enqueue(k, 0); }
            float reach = core + _cell;
            while (queue.TryDequeue(out int k, out float dist))
            {
                if (dist > grown[k]) continue;
                for (int d = 0; d < 8; d++)
                {
                    int o = nb[k * 8 + d];
                    float to = dist + (d < 4 ? _cell : _cell * 1.4142f);
                    if (o >= 0 && label[o] == big && to <= reach && (!grown.TryGetValue(o, out float was) || to < was))
                    { grown[o] = to; part[o] = part[k]; queue.Enqueue(o, to); }
                }
            }
            var cells = new int[parts];
            foreach (var (_, q) in part) cells[q]++;
            if (cells.Count(c => c * cellM2 >= RoomMinM2) < 2) continue;   // it did not come apart: as it was
            for (int k = 0; k < n; k++)
            {
                if (label[k] != big) continue;
                label[k] = part.TryGetValue(k, out int q) && cells[q] * cellM2 >= RoomMinM2 ? next + q : -1;
            }
            next += parts;
        }
    }

    private const float GiantM2 = 1500f;
    private static readonly float[] GiantCoresCm = { 450f, 700f };

    private const float LoopHoleShare = 0.25f, LoopHoleM2 = 150f, LoopFill = 0.6f, LoopMaxM2 = 1200f;

    /// <summary>
    /// Pieces and passage parts joined in a LOOP with no door on it, around something small, are ONE room (Haru, 2026-10-18,
    /// West Building 1F: "said exits 3 and they are only 2 doors, and L shaped, but not really an L" — a 2.7 m aisle behind a
    /// 5 m partition was cut off, its two ends said as ways out and the rest called an L; next door a hall with a dividing row
    /// and two side aisles came out as 2 rooms and 2 corridors with 6 ways out each, for 2 real doors). The spaces are the
    /// nodes of a graph, each doorless opening an edge; what stays joined once the BRIDGES are taken out lies on a loop. A group
    /// is merged when what the loop goes round is small: the holes inside its outline seen from above at most a quarter of
    /// its floor and 150 m² (a partition, a divider, a wall between two archways) — not a block of building a corridor rings.
    /// A door on the loop keeps the rooms apart (Palace rooms meet at their doors); one opening is never a loop (the tower).
    /// </summary>
    private RoomMap MergeLoops(RoomMap map, IReadOnlyList<Vector3> doors, Node[] nodes, Dictionary<Node, int> index, int[] nb, float[] clear)
    {
        int rooms = map.Rooms.Count, v = rooms + map.Passages.Count;
        var edges = new List<(int a, int b)>();
        foreach (var r in map.Rooms)
            foreach (var o in r.Openings)
            {
                if (doors.Any(d => Near(d, o.At, DoorNearCm))) continue;
                if (o.ToRoom >= 0) { if (r.Id < o.ToRoom) edges.Add((r.Id, o.ToRoom)); }   // each contact is listed from both sides
                else if (o.Contact >= 0 && map.PassageOf.TryGetValue(nodes[o.Contact], out int p)) edges.Add((r.Id, rooms + p));
            }
        if (edges.Count < 2) return map;

        // bridges (Tarjan, by edge, so two openings between the same two spaces are a loop)
        var adj = Enumerable.Range(0, v).Select(_ => new List<(int to, int e)>()).ToArray();
        for (int e = 0; e < edges.Count; e++) { adj[edges[e].a].Add((edges[e].b, e)); adj[edges[e].b].Add((edges[e].a, e)); }
        var disc = Enumerable.Repeat(-1, v).ToArray();
        var low = new int[v];
        var bridge = new bool[edges.Count];
        int time = 0;
        void Dfs(int u, int via)
        {
            disc[u] = low[u] = time++;
            foreach (var (w, e) in adj[u])
            {
                if (e == via) continue;
                if (disc[w] < 0) { Dfs(w, e); low[u] = Math.Min(low[u], low[w]); if (low[w] > disc[u]) bridge[e] = true; }
                else low[u] = Math.Min(low[u], disc[w]);
            }
        }
        for (int u = 0; u < v; u++) if (disc[u] < 0) Dfs(u, -1);
        var root = Enumerable.Range(0, v).ToArray();
        int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
        for (int e = 0; e < edges.Count; e++) if (!bridge[e]) root[Find(edges[e].a)] = Find(edges[e].b);

        Room SpaceOf(int x) => x < rooms ? map.Rooms[x] : map.Passages[x - rooms];
        var groups = Enumerable.Range(0, v).GroupBy(Find).Where(g => g.Count() >= 2 && g.Any(x => x < rooms))
                               .Select(g => g.ToList()).Where(g => CompactLoop(g.SelectMany(x => SpaceOf(x).Cells))).ToList();
        if (groups.Count == 0) return map;

        const int GroupLabel = 1_000_000;
        var label = new int[nodes.Length];
        var levels = new Dictionary<int, int>();
        for (int k = 0; k < nodes.Length; k++) label[k] = map.RoomOf.TryGetValue(nodes[k], out int id) ? id : -1;
        foreach (var r in map.Rooms) levels[r.Id] = r.Levels;
        for (int g = 0; g < groups.Count; g++)
        {
            levels[GroupLabel + g] = groups[g].Max(x => SpaceOf(x).Levels);
            foreach (int x in groups[g]) foreach (var c in SpaceOf(x).Cells) label[index[c]] = GroupLabel + g;
        }
        var merged = Assemble(label, nodes, index, nb, clear, levels, doors);
        foreach (var r in merged.Rooms) foreach (var o in r.Openings) o.PassageNodes = null;
        FindPassages(merged, nodes, nb);
        return merged;
    }

    /// <summary>Is this a ROOM-like whole: the holes inside its outline seen from above small (<see cref="LoopHoleShare"/> of
    /// the floor, at most <see cref="LoopHoleM2"/>), and the whole compact — <see cref="LoopFill"/> of its box, at most
    /// <see cref="LoopMaxM2"/>? Without the second test sprawling complexes merged ("119 by 111 meters", 30 % of its box).</summary>
    private bool CompactLoop(IEnumerable<Node> cells)
    {
        var at = cells.Select(c => (i: c.Cell % _w, j: c.Cell / _w)).Distinct().ToList();
        int i0 = at.Min(c => c.i) - 1, j0 = at.Min(c => c.j) - 1, bw = at.Max(c => c.i) - i0 + 2, bh = at.Max(c => c.j) - j0 + 2;
        var inside = new bool[bw * bh];
        foreach (var (i, j) in at) inside[(j - j0) * bw + (i - i0)] = true;
        var outside = new bool[bw * bh];
        var flood = new Stack<int>();
        flood.Push(0); outside[0] = true;
        while (flood.TryPop(out int p))
        {
            int x = p % bw, z = p / bw;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, nz = z + dz;
                if (nx < 0 || nz < 0 || nx >= bw || nz >= bh) continue;
                int q = nz * bw + nx;
                if (!inside[q] && !outside[q]) { outside[q] = true; flood.Push(q); }
            }
        }
        float cellM2 = _cell * _cell / 10000f;
        float holes = inside.Length - inside.Count(b => b) - outside.Count(b => b);
        float floor = at.Count * cellM2, box = (bw - 2) * (bh - 2) * cellM2;
        return holes * cellM2 <= MathF.Min(LoopHoleShare * floor, LoopHoleM2) && floor <= LoopMaxM2 && (floor + holes * cellM2) >= LoopFill * box;
    }

    private const float PassageM2Said = 10f, PassageFlatCm = 150f;

    /// <summary>The passage left between the pieces, in connected parts — a narrow corridor gets a line too (Haru, 2026-10-18:
    /// "in corridors saying corridor south north"); a doorway pinch or a flight does not.</summary>
    private void FindPassages(RoomMap map, Node[] nodes, int[] nb)
    {
        var stack = new Stack<int>();
        for (int k = 0; k < nodes.Length; k++)
        {
            if (map.RoomOf.ContainsKey(nodes[k]) || map.PassageOf.ContainsKey(nodes[k])) continue;
            int id = map.Passages.Count;
            var part = new Room { Id = -1 - id, Passage = true, Corridor = true };
            map.Passages.Add(part);
            map.PassageOf[nodes[k]] = id;
            stack.Push(k);
            while (stack.TryPop(out int c))
            {
                part.Cells.Add(nodes[c]);
                for (int d = 0; d < 8; d++)
                {
                    int o = nb[c * 8 + d];
                    if (o >= 0 && !map.RoomOf.ContainsKey(nodes[o]) && map.PassageOf.TryAdd(nodes[o], id)) stack.Push(o);
                }
            }
            float low = part.Cells.Min(HeightOf), high = part.Cells.Max(HeightOf);
            part.Describable = part.Cells.Count * _cell * _cell / 10000f >= PassageM2Said && high - low < PassageFlatCm;
            if (part.Describable) { Measure(part); part.Corridor = part.LengthM >= 2f * part.WidthM || part.Fill < 0.45f; }
            else part.Points = part.Cells.Select(CentreOf).ToArray();
            if (!part.Describable) part.Bounds = (part.Points.Min(p => p.X), part.Points.Min(p => p.Z), part.Points.Max(p => p.X), part.Points.Max(p => p.Z));
        }
    }

    /// <summary>One merge pass: <paramref name="stairs"/> = pieces stacked over each other and joined by stairs (with the
    /// stairs), else corridor pieces across a pinch with no door or touching.</summary>
    private RoomMap Merge(RoomMap map, bool stairs, IReadOnlyList<Vector3> doors, Node[] nodes, Dictionary<Node, int> index, int[] nb, float[] clear)
    {
        var root = Enumerable.Range(0, map.Rooms.Count).ToArray();
        int Find(int r) { while (root[r] != r) r = root[r] = root[root[r]]; return r; }
        var joinCells = new List<(int room, List<int> cells)>();
        foreach (var r in map.Rooms)
            foreach (var o in r.Openings)
            {
                int t = o.ToRoom >= 0 ? o.ToRoom : o.LeadsTo.Count == 1 ? o.LeadsTo[0] : -1;
                if (t < 0 || Find(t) == Find(r.Id)) continue;
                var other = map.Rooms[t];
                bool merge = stairs
                    ? o.ToRoom < 0 && MathF.Abs(o.RiseCm) >= 100f && o.PassageM2 <= StairsM2 && Stacked(r, other)
                    : r.Narrow && other.Narrow && MathF.Abs(o.RiseCm) < 100f && (o.ToRoom >= 0 || o.PassageM2 <= PinchM2)
                      && !doors.Any(d => Near(d, o.At, DoorNearCm));
                if (!merge) continue;
                root[Find(t)] = Find(r.Id);
                if (o.PassageNodes != null) joinCells.Add((r.Id, o.PassageNodes));
            }
        if (!Enumerable.Range(0, root.Length).Any(r => Find(r) != r)) return map;
        var merged = new int[nodes.Length];
        for (int k = 0; k < nodes.Length; k++) merged[k] = map.RoomOf.TryGetValue(nodes[k], out int id) ? Find(id) : -1;
        foreach (var (room, cells) in joinCells) foreach (int k in cells) if (merged[k] < 0) merged[k] = Find(room);
        var levels = new Dictionary<int, int>();
        foreach (var g in map.Rooms.GroupBy(r => Find(r.Id)))
            levels[g.Key] = stairs ? g.Select(r => (int)MathF.Round(r.FloorY / 250f)).Distinct().Count() : g.Max(r => r.Levels);
        return Assemble(merged, nodes, index, nb, clear, levels, doors);
    }

    /// <summary>The rooms of a labelling (labels are renumbered 0..): measured, kind, ways out.</summary>
    private RoomMap Assemble(int[] label, Node[] nodes, Dictionary<Node, int> index, int[] nb, float[] clear, Dictionary<int, int>? levels,
                             IReadOnlyList<Vector3> doors)
    {
        var map = new RoomMap { Space = new HashSet<Node>(nodes) };
        var number = new Dictionary<int, int>();
        var relabel = new int[label.Length];
        for (int k = 0; k < label.Length; k++)
        {
            relabel[k] = -1;
            if (label[k] < 0) continue;
            if (!number.TryGetValue(label[k], out int id))
            {
                number[label[k]] = id = map.Rooms.Count;
                map.Rooms.Add(new Room { Id = id, Levels = levels != null && levels.TryGetValue(label[k], out int lv) ? Math.Max(1, lv) : 1 });
            }
            relabel[k] = id;
            map.Rooms[id].Cells.Add(nodes[k]);
            map.Rooms[id].PeakCm = MathF.Max(map.Rooms[id].PeakCm, clear[k]);
            map.RoomOf[nodes[k]] = id;
        }
        foreach (var room in map.Rooms) { Measure(room); room.Narrow = room.PeakCm < RoomPeakCm; }
        foreach (var room in map.Rooms) FindOpenings(room, map, nodes, index, nb, relabel);
        foreach (var room in map.Rooms)
        {
            float span = 2f * room.PeakCm / 100f;
            bool connector = room.Openings.Count >= 2 && room.Openings.All(o => !doors.Any(d => Near(d, o.At, DoorNearCm)));
            room.Corridor = room.Narrow && (room.AreaM2 >= NarrowCorridorWidths * span * span || connector);
        }
        return map;
    }

    /// <summary>Does one piece lie over / under the other (seen from above, <see cref="StackedShare"/> of the smaller)?</summary>
    private static bool Stacked(Room a, Room b)
    {
        var small = a.Cells.Count <= b.Cells.Count ? a : b;
        var other = new HashSet<int>((small == a ? b : a).Cells.Select(c => c.Cell));
        return small.Cells.Count(c => other.Contains(c.Cell)) >= StackedShare * small.Cells.Count;
    }

    /// <summary>Is the blocked spot (i, j) at height y a thing standing free in a room: open floor of this island near that
    /// height on every side (8 rays, <see cref="HoleReachCm"/> each)?</summary>
    private bool Enclosed(int i, int j, float y, HashSet<Node> space, Dictionary<(int, int), bool> cache)
    {
        if (i < 0 || j < 0 || i >= _w || j >= _h) return false;
        var key = (j * _w + i, (int)MathF.Floor(y / HoleBandCm));
        if (cache.TryGetValue(key, out bool known)) return known;
        int steps = (int)(HoleReachCm / _cell);
        bool all = true;
        foreach (var (di, dj) in Dirs8)
        {
            bool hit = false;
            for (int s = 1; s <= steps && !hit; s++)
            {
                int x = i + di * s, z = j + dj * s;
                if (x < 0 || z < 0 || x >= _w || z >= _h || _heights[z * _w + x] is not { } hs) continue;
                for (int l = 0; l < hs.Length && !hit; l++)
                    hit = MathF.Abs(hs[l] - y) <= HoleBandCm && space.Contains(new Node(z * _w + x, l));
            }
            if (!hit) { all = false; break; }
        }
        return cache[key] = all;
    }

    /// <summary>Area, floor, centre, and the shape: the smallest rectangle around the room seen from above with its inner
    /// holes (furniture) filled, and how round its outline is.</summary>
    private void Measure(Room room)
    {
        float cellM2 = _cell * _cell / 10000f;
        room.AreaM2 = room.Cells.Count * cellM2;
        room.Points = room.Cells.Select(CentreOf).ToArray();
        room.Bounds = (room.Points.Min(p => p.X), room.Points.Min(p => p.Z), room.Points.Max(p => p.X), room.Points.Max(p => p.Z));
        room.FloorY = room.Cells.GroupBy(c => (int)MathF.Floor(HeightOf(c) / 20f)).MaxBy(g => g.Count())!.Average(HeightOf);

        // seen from above: occupied cells, holes filled (flood the outside from a one-cell margin)
        var cells = room.Cells.Select(c => (i: c.Cell % _w, j: c.Cell / _w)).Distinct().ToList();
        int i0 = cells.Min(c => c.i) - 1, j0 = cells.Min(c => c.j) - 1, bw = cells.Max(c => c.i) - i0 + 2, bh = cells.Max(c => c.j) - j0 + 2;
        var inside = new bool[bw * bh];
        foreach (var (i, j) in cells) inside[(j - j0) * bw + (i - i0)] = true;
        var outside = new bool[bw * bh];
        var flood = new Stack<int>();
        flood.Push(0); outside[0] = true;
        while (flood.TryPop(out int p))
        {
            int x = p % bw, z = p / bw;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = x + dx, nz = z + dz;
                if (nx < 0 || nz < 0 || nx >= bw || nz >= bh) continue;
                int q = nz * bw + nx;
                if (!inside[q] && !outside[q]) { outside[q] = true; flood.Push(q); }
            }
        }
        var filled = new List<(float x, float z)>();
        for (int p = 0; p < inside.Length; p++)
            if (!outside[p]) filled.Add((_x0 + (p % bw + i0 + 0.5f) * _cell, _z0 + (p / bw + j0 + 0.5f) * _cell));
        float cx = filled.Average(f => f.x), cz = filled.Average(f => f.z);
        room.Centre = new Vector3(cx, room.FloorY, cz);

        // the smallest rectangle around it, every 3 degrees
        // Palace rooms stand square to the compass (room models on a grid, quarter turns): the straight rectangle is taken while
        // it is within 15 % of the smallest — a slanted one hugged West Building 2F's L-shaped corridor and made it a "U".
        float best = float.MaxValue, bestA = 0, bestU = 0, bestV = 0, bestLu = 0, bestLv = 0, straight = float.MaxValue;
        for (int pass = 0; pass < 2; pass++)
        for (int deg = 0; deg < 90; deg += 3)
        {
            if (pass == 1 && (deg != 0 || straight > StraightShare * best)) break;
            if (pass == 1) best = float.MaxValue;
            float a = deg * MathF.PI / 180f, ux = MathF.Cos(a), uz = MathF.Sin(a);
            float umin = float.MaxValue, umax = float.MinValue, vmin = float.MaxValue, vmax = float.MinValue;
            foreach (var (x, z) in filled)
            {
                float u = x * ux + z * uz, v = -x * uz + z * ux;
                umin = MathF.Min(umin, u); umax = MathF.Max(umax, u); vmin = MathF.Min(vmin, v); vmax = MathF.Max(vmax, v);
            }
            float lu = umax - umin + _cell, lv = vmax - vmin + _cell;
            if (deg == 0) straight = lu * lv;
            if (lu * lv >= best) continue;
            best = lu * lv;
            (bestA, bestU, bestV, bestLu, bestLv) = (a, umin - _cell / 2f, vmin - _cell / 2f, lu, lv);
            bool uLong = lu >= lv;
            room.LengthM = MathF.Max(lu, lv) / 100f;
            room.WidthM = MathF.Min(lu, lv) / 100f;
            float lx = uLong ? ux : -uz, lz = uLong ? uz : ux;
            room.LongAxisDeg = ((MathF.Atan2(lx, -lz) * 180f / MathF.PI) % 180f + 180f) % 180f;
        }
        room.Fill = filled.Count * _cell * _cell / best;
        room.Notches = Notches(filled, bestA, bestU, bestV, bestLu, bestLv);

        // how round: the outline cells' distances from the centre
        var radii = new List<float>();
        for (int p = 0; p < inside.Length; p++)
        {
            if (outside[p]) continue;
            int x = p % bw, z = p / bw;
            if (!(outside[z * bw + x - 1] || outside[z * bw + x + 1] || outside[(z - 1) * bw + x] || outside[(z + 1) * bw + x])) continue;
            float wx = _x0 + (x + i0 + 0.5f) * _cell - cx, wz = _z0 + (z + j0 + 0.5f) * _cell - cz;
            radii.Add(MathF.Sqrt(wx * wx + wz * wz));
        }
        float mean = radii.Average();
        room.RadiusSpread = MathF.Sqrt(radii.Average(r => (r - mean) * (r - mean))) / MathF.Max(mean, 1f);
    }

    private const float NotchGridCm = 40f, NotchShare = 0.25f, NotchMinM2 = 3f, StraightShare = 1.15f, NotchSolid = 0.5f;

    /// <summary>The parts of the smallest rectangle (angle <paramref name="a"/>, corner u0 / v0, sides lu × lv) the room leaves
    /// empty, on a 40 cm grid in the rectangle's own frame: each empty part reaching at least a quarter across the rectangle
    /// both ways, 3 m² or more and a solid block (half its own box or more) is a NOTCH, named by the rectangle's sides it touches as compass bearings. A chamfered
    /// corner or an uneven wall is not a notch.</summary>
    private static RoomRules.Notch[] Notches(List<(float x, float z)> filled, float a, float u0, float v0, float lu, float lv)
    {
        float ux = MathF.Cos(a), uz = MathF.Sin(a);
        int gw = Math.Max(1, (int)MathF.Ceiling(lu / NotchGridCm)), gh = Math.Max(1, (int)MathF.Ceiling(lv / NotchGridCm));
        var full = new bool[gw * gh];
        foreach (var (x, z) in filled)
        {
            int i = Math.Clamp((int)((x * ux + z * uz - u0) / NotchGridCm), 0, gw - 1);
            int j = Math.Clamp((int)((-x * uz + z * ux - v0) / NotchGridCm), 0, gh - 1);
            full[j * gw + i] = true;
        }
        static float Bearing(float dx, float dz) => ((MathF.Atan2(dx, -dz) * 180f / MathF.PI) % 360f + 360f) % 360f;
        float uPlus = Bearing(ux, uz), vPlus = Bearing(-uz, ux);
        var seen = new bool[gw * gh];
        var notches = new List<RoomRules.Notch>();
        var stack = new Stack<int>();
        for (int s = 0; s < full.Length; s++)
        {
            if (full[s] || seen[s]) continue;
            int count = 0, i0 = gw, i1 = -1, j0 = gh, j1 = -1;
            seen[s] = true; stack.Push(s);
            while (stack.TryPop(out int c))
            {
                int i = c % gw, j = c / gw;
                count++; i0 = Math.Min(i0, i); i1 = Math.Max(i1, i); j0 = Math.Min(j0, j); j1 = Math.Max(j1, j);
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ni = i + di, nj = j + dj;
                    if (ni < 0 || nj < 0 || ni >= gw || nj >= gh) continue;
                    int q = nj * gw + ni;
                    if (!full[q] && !seen[q]) { seen[q] = true; stack.Push(q); }
                }
            }
            if (count * NotchGridCm * NotchGridCm / 10000f < NotchMinM2) continue;
            if (i1 - i0 + 1 < NotchShare * gw || j1 - j0 + 1 < NotchShare * gh) continue;
            // a SOLID block: a thin band where the walls step in reaches far but fills little of its box (West Building 1F's
            // rectangle with a 1 m step along two walls was called an L, Haru, 2026-10-18)
            if (count < NotchSolid * (i1 - i0 + 1) * (j1 - j0 + 1)) continue;
            var sides = new List<float>();
            if (i0 == 0) sides.Add((uPlus + 180f) % 360f);
            if (i1 == gw - 1) sides.Add(uPlus);
            if (j0 == 0) sides.Add((vPlus + 180f) % 360f);
            if (j1 == gh - 1) sides.Add(vPlus);
            if (sides.Count is 1 or 2) notches.Add(new RoomRules.Notch(sides.ToArray()));
        }
        return notches.ToArray();
    }

    /// <summary>The ways out of a room: the open cells just outside its edge, in connected groups; beyond each, another room
    /// or a passage (its rise within <see cref="RiseReachCm"/>, its floor, the rooms it reaches). A pocket of passage that
    /// leads nowhere (behind furniture, a niche) is not a way out.</summary>
    private void FindOpenings(Room room, RoomMap map, Node[] nodes, Dictionary<Node, int> index, int[] nb, int[] label)
    {
        // the open cells just outside, each with the height of the room's floor it touches (a two-level room: its level there)
        var edge = new Dictionary<int, float>();
        foreach (var c in room.Cells)
        {
            int k = index[c];
            for (int d = 0; d < 8; d++) { int o = nb[k * 8 + d]; if (o >= 0 && label[o] != room.Id) edge.TryAdd(o, HeightOf(c)); }
        }
        var seen = new HashSet<int>();
        foreach (int start in edge.Keys)
        {
            if (!seen.Add(start)) continue;
            var group = new List<int> { start };
            var stack = new Stack<int>();
            stack.Push(start);
            while (stack.TryPop(out int c))
                for (int d = 0; d < 8; d++) { int o = nb[c * 8 + d]; if (o >= 0 && edge.ContainsKey(o) && seen.Add(o)) { group.Add(o); stack.Push(o); } }

            float floor = group.Average(g => edge[g]);
            var points = group.Select(g => CentreOf(nodes[g])).ToList();
            var opening = new Opening { At = points.Aggregate(Vector3.Zero, (s, p) => s + p) / points.Count };
            float width = 0;
            foreach (var a in points) foreach (var b in points) width = MathF.Max(width, Flat(a, b));
            opening.WidthM = (width + _cell) / 100f;
            int other = group.Select(g => label[g]).Where(l => l >= 0).GroupBy(l => l).MaxBy(g => g.Count())?.Key ?? -1;
            if (other >= 0 && group.Count(g => label[g] == other) * 2 >= group.Count)
            {
                opening.ToRoom = other;
                opening.RiseCm = group.Where(g => label[g] == other).Average(g => HeightOf(nodes[g])) - floor;
            }
            else
            {
                // the passage beyond: its whole floor and the rooms it reaches; its rise near the opening
                var walk = new Dictionary<int, float>();
                var q = new PriorityQueue<int, float>();
                foreach (int g in group.Where(g => label[g] < 0)) { walk[g] = 0; q.Enqueue(g, 0); }
                float rise = 0;
                while (q.TryDequeue(out int c, out float dist))
                {
                    if (dist > walk[c]) continue;
                    if (dist <= RiseReachCm)
                    {
                        float dy = HeightOf(nodes[c]) - floor;
                        if (MathF.Abs(dy) > MathF.Abs(rise)) rise = dy;
                    }
                    for (int d = 0; d < 8; d++)
                    {
                        int o = nb[c * 8 + d];
                        if (o < 0) continue;
                        if (label[o] >= 0) { if (label[o] != room.Id && !opening.LeadsTo.Contains(label[o])) opening.LeadsTo.Add(label[o]); continue; }
                        float to = dist + (d < 4 ? _cell : _cell * 1.4142f);
                        if (!walk.TryGetValue(o, out float old) || to < old) { walk[o] = to; q.Enqueue(o, to); }
                    }
                }
                opening.RiseCm = rise;
                opening.PassageM2 = walk.Count * _cell * _cell / 10000f;
                opening.PassageNodes = walk.Keys.ToList();
                opening.Contact = group.FirstOrDefault(g => label[g] < 0, -1);
                // a pocket leading nowhere (behind furniture, a niche, a sliver at a wall) is not a way out
                if (opening.LeadsTo.Count == 0 && (opening.PassageM2 < SliverM2 || opening.WidthM < SliverM
                                                   || (opening.PassageM2 < PocketM2 && MathF.Abs(rise) < 100f))) continue;
            }
            room.Openings.Add(opening);
        }
    }
}
