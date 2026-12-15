using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The RULES behind <see cref="CorridorGuide"/>'s lines and the stairs' door sound (<see cref="WallTones"/>) — pure arithmetic
/// on a walk map's street graph, no game access, so walktest compiles this file and checks it offline (RE_FINDINGS §64g).
/// Haru, 2026-10-17: "not on every turn or junction but where does it matter with no spam" — a line is said on walking into
/// its place and again only once Joker has been <see cref="RearmCm"/> away from it (no timer: coming back after 5 s says it
/// again); a junction counts only REAL ways out (not a niche of the same room); a dead end is a real corridor, and is left to
/// the wall sounds while they are on (the wall ahead swells with no gap).
/// </summary>
internal static class CorridorRules
{
    internal const float Rise = 150f;          // cm: a neighbour this much higher / lower is a flight of stairs
    internal const float SmallM2 = 6f;         // a sliver of floor is never an arm
    internal const float NicheM2 = 15f;        // under this, a space that leads nowhere is a niche, not a way out
    internal const float DeadEndWidthM = 4f, DeadEndLengthM = 4f;
    internal const float RearmCm = 400f;       // a place's line comes back once Joker has been this far from all of it
    private const float SpotMergeCm = 150f;

    /// <summary>A neighbour that is a way out: not a sliver, and a space of its own, a passage that leads on, or a flight of
    /// stairs. The 8 m² niche off West Building 2F's spiral-stair landing made it a "junction" (2026-09-29).</summary>
    internal static bool RealArm(WalkMap.Region o, float rise)
        => o.AreaM2 >= SmallM2 && (o.AreaM2 >= NicheM2 || o.Neighbours.Count > 1 || MathF.Abs(rise) > Rise);

    /// <summary>The line for walking into region <paramref name="r"/>, or null for a plain corridor or room.</summary>
    /// <param name="height">A region's average floor height (callers cache it).</param>
    /// <param name="stairSpots">This island's fixed stairs spots (<see cref="StairSpots"/>): a stairs line points at the one
    /// this region's flight starts from — the same spot the door sound plays from.</param>
    internal static string? Line(WalkMap map, WalkMap.StreetMap sm, WalkMap.Region r, Vector3 joker, bool wallsOn,
                                 Func<WalkMap.Region, float> height, IReadOnlyList<StairSpot> stairSpots)
    {
        float h = height(r);
        var arms = r.Neighbours.Select(id => sm.Regions[id]).Select(o => (o, rise: height(o) - h)).Where(a => RealArm(a.o, a.rise))
                    .Select(a => (point: map.ArmPointOf(r, a.o), a.rise)).ToList();
        static string Kind(float rise) => rise > Rise ? "stairs up" : rise < -Rise ? "stairs down" : "";

        if (r.Kind == WalkMap.RegionKind.Crossing && arms.Count >= 3)
        {
            // two ways that land on the same compass word are said with their count: Mementos' rest area has two ways north and
            // one south — "Junction: north, south." sounded like a plain corridor (2026-10-24, heard again 10-25)
            var ways = arms.Select(a =>
            {
                string dir = Compass.Toward(a.point.X - r.Centre.X, a.point.Z - r.Centre.Z), kind = Kind(a.rise);
                return (kind, dir);
            }).GroupBy(w => w).Select(g => g.Count() switch
            {
                // said in the game's language (ModWords): "stairs up north", "two ways north", "two stairs down south"
                1 => g.Key.kind == "" ? g.Key.dir : KindSaid(g.Key.kind, g.Key.dir),
                int n => g.Key.kind == "" ? ModWords.Fill("nav.corr.n_ways", "{s1} ways {s2}", ("s1", NumberWord(n)), ("s2", g.Key.dir))
                                          : ModWords.Fill("nav.corr.n_kind", "{s1} {s2}", ("s1", NumberWord(n)), ("s2", KindSaid(g.Key.kind, g.Key.dir))),
            }).ToList();
            return ModWords.Fill("nav.corr.junction", "Junction: {s1}.", ("s1", string.Join(", ", ways)));
        }
        // A flight of stairs: pointed at its FOOT — where the ground starts to climb (or drop) — not at the landing it reaches:
        // West Building 2F's spiral stair climbs from 2 m EAST of the door and winds north to its landing; "Stairs up, north"
        // sent Joker 14 m north along the ground floor past it (2026-09-28).
        var stairs = new List<string>();
        foreach (int dir in new[] { 1, -1 })
        {
            // not an end Joker is already past — a foot below him, a top above him: a region can span a whole flight now (the
            // flights inside one, AddInnerFlights), and at the prison spiral's top its foot, 17 m straight below, was "Stairs up,
            // here" (live, 2026-10-27). Only those: every end off his level cost 45 of 307 stairs lines (a border's spot sits at
            // its region's commonest floor, not where he walks in; review, 2026-10-27).
            var here = stairSpots.Where(s => s.Region == r.Id && s.Up == dir > 0
                                             && (dir > 0 ? s.At.Y > joker.Y - Rise : s.At.Y < joker.Y + Rise)).ToList();
            if (here.Count == 0) continue;
            var spot = here.MinBy(s => (s.At.X - joker.X) * (s.At.X - joker.X) + (s.At.Z - joker.Z) * (s.At.Z - joker.Z));
            float metres = MathF.Sqrt((spot.At.X - joker.X) * (spot.At.X - joker.X) + (spot.At.Z - joker.Z) * (spot.At.Z - joker.Z)) / 100f;
            string where = metres < 1.5f ? ModWords.Get("nav.here", "here") : $"{Compass.Toward(spot.At.X - joker.X, spot.At.Z - joker.Z)}, {ModWords.Meters(metres, "F0")}";
            stairs.Add(dir > 0 ? ModWords.Fill("nav.corr.stairs_up_at", "stairs up, {s1}", ("s1", where)) : ModWords.Fill("nav.corr.stairs_down_at", "stairs down, {s1}", ("s1", where)));
        }
        if (stairs.Count > 0)
        {
            string text = string.Join("; ", stairs);
            return char.ToUpperInvariant(text[0]) + text[1..] + ".";
        }
        if (stairSpots.Any(s => s.Region == r.Id)) return null;   // its flight is on another level: still no dead end
        if (!wallsOn && r.Kind == WalkMap.RegionKind.Street && r.DeadEnd && arms.Count <= 1
            && r.WidthM < DeadEndWidthM && r.AreaM2 >= NicheM2 && r.LengthM >= DeadEndLengthM)
            return ModWords.Get("nav.corr.dead_end", "Dead end.");
        return null;
    }

    /// <summary>"stairs up north" in the game's language.</summary>
    private static string KindSaid(string kind, string dir) => kind == "stairs up"   // lang: mod text
        ? ModWords.Fill("nav.corr.stairs_up_dir", "stairs up {s1}", ("s1", dir)) : ModWords.Fill("nav.corr.stairs_down_dir", "stairs down {s1}", ("s1", dir));

    /// <summary>"two", "three", else the digits.</summary>
    private static string NumberWord(int n) => n == 2 ? ModWords.Get("nav.room.two", "two") : n == 3 ? ModWords.Get("nav.corr.three", "three") : n.ToString();

    /// <summary>Where a flight of stairs starts, in the region it leaves from: <see cref="Up"/> = the foot of a flight going up
    /// (in the lower region), else the top of a flight going down (in the upper one).</summary>
    internal readonly record struct StairSpot(Vector3 At, bool Up, int Region);

    /// <summary>Every flight's two ends on this island, fixed: the first step's cells (40–80 cm above the region's floor going
    /// up, below it going down), the group of them nearest to where the flight meets the other region, at their middle. When
    /// the flight is a region of its own, its border with this one.</summary>
    internal static List<StairSpot> StairSpots(WalkMap map, WalkMap.StreetMap sm, Func<WalkMap.Region, float> height)
    {
        var spots = new List<StairSpot>();
        foreach (var r in sm.Regions)
        {
            float h = height(r);
            foreach (var o in r.Neighbours.Select(id => sm.Regions[id]))
            {
                if (o.AreaM2 < SmallM2) continue;
                float rise = height(o) - h;
                if (MathF.Abs(rise) <= Rise) continue;
                int dir = rise > 0 ? 1 : -1;
                var arm = map.ArmPointOf(r, o);
                // a region that is ALL slope (a flight cut out on its own) has no floor to find: its lowest cell is the foot of a
                // flight going up, its highest the top of one going down — the meeting point was the far end (F155_002's "Stairs
                // up" sat at the top, 2026-10-22)
                var at = FirstStep(map, r, dir, arm) ?? EndOf(map, r, dir) ?? arm;
                if (spots.Any(s => s.Region == r.Id && s.Up == dir > 0 && Vector3.Distance(s.At, at) < SpotMergeCm)) continue;
                spots.Add(new StairSpot(at, dir > 0, r.Id));
            }
        }
        AddInnerFlights(map, sm, spots);
        return spots;
    }

    /// <summary>A cell this much higher or lower than a neighbour is on a slope or a step (cm; the walk map's cells are 20 cm).</summary>
    internal static float SteepCm = 6f;
    private const float FloorM2 = 6f;          // a flat piece this big is a floor; a smaller one is a landing or a step
    private const float SameFlightCm = 150f;   // a border's spot this near the flight's own ground is that flight's end
    private const float SameFloorCm = 650f;    // ... and on the floor it meets, this near where it meets it
    private const float LandingM2 = 25f;       // a floor smaller than this that only two slopes lead off is a landing

    /// <summary>The flights no region border shows (Haru, 2026-10-27: the prison's spiral stair was not in the scanner once the
    /// drawbridge was down — the bridge, the long hall, the corridor at the foot and the whole spiral became one 95 m street,
    /// and only a border between two regions made a stairs spot). A FLOOR = flat ground of <see cref="FloorM2"/> or more; the
    /// rest (slopes, steps, small landings), joined, is a flight where it meets floor at two places more than
    /// <see cref="Rise"/> apart in height: its foot in the middle of the lowest meeting, its top in the middle of the highest
    /// (each a floor cell). An end a border's spot already marks (one of the same way on or beside the flight) is not added again.</summary>
    private static void AddInnerFlights(WalkMap map, WalkMap.StreetMap sm, List<StairSpot> spots)
    {
        var pos = new List<Vector3>();
        var region = new List<int>();
        foreach (var r in sm.Regions)
            foreach (var n in r.Cells) { pos.Add(map.CentreOfNode(n)); region.Add(r.Id); }
        if (pos.Count == 0 || pos.Max(p => p.Y) - pos.Min(p => p.Y) <= Rise) return;

        static (int, int) Key(Vector3 c) => ((int)MathF.Floor(c.X / Cell), (int)MathF.Floor(c.Z / Cell));
        var at = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < pos.Count; i++)
        {
            if (!at.TryGetValue(Key(pos[i]), out var list)) at[Key(pos[i])] = list = new List<int>();
            list.Add(i);
        }
        // the cells a step away: beside it and near its height (another layer of floor above or below is not)
        var near = new int[pos.Count][];
        var buffer = new List<int>(8);
        for (int i = 0; i < pos.Count; i++)
        {
            buffer.Clear();
            var (kx, kz) = Key(pos[i]);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if ((dx, dz) != (0, 0) && at.TryGetValue((kx + dx, kz + dz), out var cells))
                        foreach (int j in cells)
                            if (MathF.Abs(pos[j].Y - pos[i].Y) < 50f) buffer.Add(j);
            near[i] = buffer.ToArray();
        }
        bool Flat(int i) => near[i].All(j => MathF.Abs(pos[j].Y - pos[i].Y) < SteepCm);

        // floors: the flat cells, joined where they meet level
        float cellM2 = Cell * Cell / 10000f;
        var floorOf = Enumerable.Repeat(-1, pos.Count).ToArray();
        int floors = 0;
        var floorCells = new List<int[]>();
        var flat = Enumerable.Range(0, pos.Count).Select(Flat).ToArray();
        var seen = new bool[pos.Count];
        var piece = new List<int>();
        var stack = new Stack<int>();
        for (int s = 0; s < pos.Count; s++)
        {
            if (seen[s] || !flat[s]) continue;
            piece.Clear(); stack.Push(s); seen[s] = true;
            while (stack.TryPop(out int i))
            {
                piece.Add(i);
                foreach (int j in near[i])
                    if (!seen[j] && flat[j] && MathF.Abs(pos[j].Y - pos[i].Y) < SteepCm) { seen[j] = true; stack.Push(j); }
            }
            if (piece.Count * cellM2 < FloorM2) continue;
            foreach (int i in piece) floorOf[i] = floors;
            floorCells.Add(piece.ToArray());
            floors++;
        }

        // slopes: the rest joined, each with the floor cells it meets
        var slopeOf = Enumerable.Repeat(-1, pos.Count).ToArray();
        var slopes = new List<(List<int> Cells, Dictionary<int, HashSet<int>> Meets)>();
        for (int s = 0; s < pos.Count; s++)
        {
            if (slopeOf[s] >= 0 || floorOf[s] >= 0) continue;
            var cells = new List<int>();
            var meets = new Dictionary<int, HashSet<int>>();
            stack.Push(s); slopeOf[s] = slopes.Count;
            while (stack.TryPop(out int i))
            {
                cells.Add(i);
                foreach (int j in near[i])
                {
                    if (floorOf[j] >= 0)
                    {
                        if (!meets.TryGetValue(floorOf[j], out var edge)) meets[floorOf[j]] = edge = new HashSet<int>();
                        edge.Add(j);
                    }
                    else if (slopeOf[j] < 0) { slopeOf[j] = slopes.Count; stack.Push(j); }
                }
            }
            slopes.Add((cells, meets));
        }
        // a LANDING — a small floor only two slopes lead off — joins them into one flight: a spiral tower with a landing every
        // quarter turn had a "stairs up" and a "stairs down" at each (offline F151_005)
        var chain = Enumerable.Range(0, slopes.Count).ToArray();
        int Root(int c) { while (chain[c] != c) c = chain[c] = chain[chain[c]]; return c; }
        var landing = new bool[floors];
        var off = new List<int>[floors];
        for (int c = 0; c < slopes.Count; c++)
            foreach (int f in slopes[c].Meets.Keys) (off[f] ??= new List<int>()).Add(c);
        for (int f = 0; f < floors; f++)
        {
            if (floorCells[f].Length * cellM2 >= LandingM2 || off[f] is not { Count: 2 } two) continue;
            landing[f] = true;
            chain[Root(two[0])] = Root(two[1]);
        }

        // flights: each chain, by the height WHERE it meets its floors — a floor of gentle slope spans more than its middle (a
        // ramp's floor met at -277 cm on both sides read as a flight, offline 152_2)
        int existing = spots.Count;
        var flight = new HashSet<int>();
        foreach (var group in Enumerable.Range(0, slopes.Count).GroupBy(Root))
        {
            flight.Clear();
            var meets = new Dictionary<int, HashSet<int>>();
            foreach (int c in group)
            {
                flight.UnionWith(slopes[c].Cells);
                foreach (var (f, edge) in slopes[c].Meets)
                    if (landing[f]) flight.UnionWith(floorCells[f]);
                    else if (meets.TryGetValue(f, out var all)) all.UnionWith(edge);
                    else meets[f] = new HashSet<int>(edge);
            }
            if (meets.Count < 2) continue;
            var heights = meets.ToDictionary(m => m.Key, m => m.Value.Average(i => pos[i].Y));
            int low = heights.MinBy(h => h.Value).Key, high = heights.MaxBy(h => h.Value).Key;
            if (heights[high] - heights[low] <= Rise) continue;
            int foot = Middle(meets[low]), top = Middle(meets[high]);
            if (!Marked(true, low, foot)) spots.Add(new StairSpot(pos[foot], true, region[foot]));
            if (!Marked(false, high, top)) spots.Add(new StairSpot(pos[top], false, region[top]));
        }

        // a border's spot of that way already marks this end: it stands on the flight (a landing of it too) or beside it, or on
        // the floor it meets there within SameFloorCm (a border can fall meters out on the floor: 5.8 m from the first step,
        // offline 152_2)
        bool Marked(bool up, int floor, int end)
            => spots.Take(existing).Any(sp => sp.Up == up && CellAt(sp.At) is var c
                   && ((c >= 0 && (flight.Contains(c) || (floorOf[c] == floor && Flat2(pos[c], pos[end]) < SameFloorCm * SameFloorCm)))
                       || flight.Any(i => Flat2(pos[i], sp.At) < SameFlightCm * SameFlightCm && MathF.Abs(pos[i].Y - sp.At.Y) < 100f)));
        int CellAt(Vector3 p)
            => at.TryGetValue(Key(p), out var cells) && cells.Where(j => MathF.Abs(pos[j].Y - p.Y) < 30f).DefaultIfEmpty(-1).First() is var c ? c : -1;
        static float Flat2(Vector3 a, Vector3 b) => (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);

        int Middle(HashSet<int> edge)
        {
            var mid = edge.Aggregate(Vector3.Zero, (sum, i) => sum + pos[i]) / edge.Count;
            return edge.MinBy(i => (pos[i].X - mid.X) * (pos[i].X - mid.X) + (pos[i].Z - mid.Z) * (pos[i].Z - mid.Z));
        }
    }

    /// <summary>Walks the flight DOWN (or up) from where it meets the other region, through this region's own cells, to the first
    /// cell back at this region's floor level: the step Joker gets on at. Picking by straight distance instead chose a raised
    /// platform 9 m away from West Building 2F's spiral stair (whose foot is 2 m east of the door: 2026-10-17).</summary>
    private static Vector3? FirstStep(WalkMap map, WalkMap.Region r, int dir, Vector3 arm)
    {
        var cells = r.Cells.Select(map.CentreOfNode).ToList();
        if (cells.Count == 0) return null;
        // the region's FLOOR = its most common height (20 cm bands): a landing between two flights is mostly slope, and a
        // percentile put the top of the flight Joker had just climbed on the far side of West Building 2F's landing
        float floor = cells.GroupBy(c => (int)MathF.Floor(c.Y / 20f)).MaxBy(g => g.Count())!.Average(c => c.Y);
        static (int, int) Key(Vector3 c) => ((int)MathF.Floor(c.X / Cell), (int)MathF.Floor(c.Z / Cell));
        var at = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < cells.Count; i++)
        {
            if (!at.TryGetValue(Key(cells[i]), out var list)) at[Key(cells[i])] = list = new List<int>();
            list.Add(i);
        }
        int start = Enumerable.Range(0, cells.Count).MinBy(i => Vector3.DistanceSquared(cells[i], arm));
        var seen = new bool[cells.Count];
        var queue = new Queue<int>();
        seen[start] = true;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            if (MathF.Abs(cells[i].Y - floor) < 40f) return cells[i];
            var (kx, kz) = Key(cells[i]);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (!at.TryGetValue((kx + dx, kz + dz), out var near)) continue;
                    foreach (int j in near)
                        if (!seen[j] && MathF.Abs(cells[j].Y - cells[i].Y) < 50f) { seen[j] = true; queue.Enqueue(j); }
                }
        }
        return null;
    }
    private const float Cell = 20f;   // the walk map's grid (cm)

    /// <summary>The lowest (<paramref name="dir"/> &gt; 0) or highest cell of the region, or null when it has none.</summary>
    private static Vector3? EndOf(WalkMap map, WalkMap.Region r, int dir)
    {
        var cells = r.Cells.Select(map.CentreOfNode).ToList();
        if (cells.Count == 0) return null;
        return dir > 0 ? cells.MinBy(c => c.Y) : cells.MaxBy(c => c.Y);
    }

    /// <summary>Which places have been said and wait for Joker to go <see cref="RearmCm"/> away before they are said again —
    /// so stepping back and forth across a border says a place once (the landing said its line three times in 3 s,
    /// 2026-09-29), while walking away and coming back says it again.</summary>
    internal sealed class Rearm
    {
        private readonly Dictionary<int, Vector3[]> _said = new();
        internal void Clear() => _said.Clear();
        internal bool Said(int region) => _said.ContainsKey(region);

        /// <summary>Joker walked into <paramref name="r"/>, whose place has a line: true = say it now.</summary>
        internal bool Enter(WalkMap map, WalkMap.Region r)
        {
            if (_said.ContainsKey(r.Id)) return false;
            _said[r.Id] = r.Cells.Select(map.CentreOfNode).ToArray();
            return true;
        }

        /// <summary>Every poll: a place Joker is now far from all of comes back.</summary>
        internal void Update(Vector3 joker)
        {
            if (_said.Count == 0) return;
            const float far = RearmCm * RearmCm;
            foreach (var id in _said.Where(kv => kv.Value.All(c => Vector3.DistanceSquared(c, joker) > far)).Select(kv => kv.Key).ToList())
                _said.Remove(id);
        }
    }
}
