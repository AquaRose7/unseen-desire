using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --warp-reach [filter] : how much of each field with moves inside it (navmesh\palace_warps.txt) its doors to other fields reach,
// through its climbs, jumps and hooks, without the moves and with them (the story flags from WT_FLAGS, as --plan). Ground in walk-map cells
// (20 cm), counted per island reached; an island with no door, entrance or action end on it is not counted either way.
internal static class WarpReach
{
    internal static void Run(string[] a)
    {
        string filter = a.Length > 2 ? a[2] : "F153";
        var rows = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        var fields = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_warps.txt")).Select(WarpRows.Parse).Where(r => r != null && r.Field.StartsWith(filter))
            .Select(r => r!.Field).Distinct().ToList();
        foreach (var f in fields)
        {
            int major = int.Parse(f.Substring(1, 3)), minor = int.Parse(f.Substring(5, 3));
            if (WalkMap.For(major, minor) is not { } map) continue;
            var fieldRows = rows.GetValueOrDefault(f) ?? new();
            var fixedEdges = Plan.Edges(fieldRows);
            fixedEdges.AddRange(DoorReach.Grapples(major, minor, map));
            var warps = Plan.Warps(a[0], major, minor);
            // the ways in from other fields only: the field's spawn points (entrances.txt) stand in the picture worlds too
            var sources = fieldRows.Where(p => p[1] == "16" && p.Length >= 10).Select(p => new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]))).ToList();
            int before = Cells(map, sources, fixedEdges), after = Cells(map, sources, fixedEdges.Concat(warps).ToList());
            Console.WriteLine($"{f}: {warps.Count} moves; reached {before} cells ({before * 0.04f:F0} m2) without them, {after} ({after * 0.04f:F0} m2) with them");
        }
    }

    private static int Cells(WalkMap map, List<Vector3> sources, List<RoutePlanner.Edge> edges)
    {
        var points = new Dictionary<int, Vector3>();
        void Note(Vector3 p) { int i = map.IslandOf(p, 60f); if (i >= 0) points.TryAdd(i, p); }
        foreach (var s in sources) Note(s);
        foreach (var e in edges) { Note(e.From); Note(e.To); }
        var reached = new HashSet<int>(sources.Select(s => map.IslandOf(s, 200f)).Where(i => i >= 0));
        var queue = new Queue<int>(reached);
        while (queue.TryDequeue(out int island))
            foreach (var e in edges)
                if (map.IslandOf(e.From) == island && map.IslandOf(e.To) is var to and >= 0 && reached.Add(to)) queue.Enqueue(to);
        return reached.Sum(i => points.TryGetValue(i, out var p) ? map.DistancesFrom(p)?.Dist.Count ?? 0 : 0);
    }
}
