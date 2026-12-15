using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --plan [filter] | --plan 151 2 x y z tx ty tz : routes THROUGH climbs and jumps (the mod's RoutePlanner),
// with the action edges built the way FieldNavigator.Edges builds them from navmesh\palace_actions.txt: each end that is a
// doable action (not a "Target" landing marker, not a door) leads to its pair's other end.
internal static class Plan
{
    private static readonly string[] Names = { "", "Target", "Climb", "Jump Down", "Jump", "Slide" };

    internal static void Run(string[] a)
    {
        var rows = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")).Select(l => l.Split(' '))
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        if (a.Length >= 10)
        {
            int major = int.Parse(a[2]), minor = int.Parse(a[3]);
            var map = WalkMap.For(major, minor)!;
            var from = V(a, 4); var goal = V(a, 7);
            // + the Grappling Hooks, as FieldNavigator.Edges has them (they were missing here: a plan through a hook showed "NO PLAN")
            var edges = Edges(rows.GetValueOrDefault($"F{major:D3}_{minor:D3}") ?? new()).Concat(Lasers.Steps(major, minor)).Concat(Warps(a[0], major, minor))
                .Concat(DoorReach.Grapples(major, minor, map)).ToList();
            Console.WriteLine($"{edges.Count} action edges; start island {map.IslandOf(from, 200f)}, goal island {map.IslandOf(goal)}");
            if (Environment.GetEnvironmentVariable("WT_EDGES") == "1")
                foreach (var e in edges) Console.WriteLine($"  {e.Name}{(e.Hit >= 0 ? $" (hit {e.Hit})" : "")}: island {map.IslandOf(e.From)} -> {map.IslandOf(e.To)}");
            var plan = RoutePlanner.Plan(map, from, goal, edges);
            if (plan == null) { Console.WriteLine("NO PLAN"); return; }
            var at = from;
            foreach (var s in plan)
            {
                var path = map.FindPath(at, s.Goal);
                float len = 0; var p = at;
                if (path != null) foreach (var c in path) { len += Vector3.Distance(p, c); p = c; }
                Console.WriteLine($"walk {(path == null ? "NO PATH" : $"{len / 100:F1} m")} to ({s.Goal.X:F0}, {s.Goal.Y:F0}, {s.Goal.Z:F0})" +
                    (s.Action == null ? " = the target" : $", then {s.Action} -> lands ({s.Land.X:F0}, {s.Land.Y:F0}, {s.Land.Z:F0}), island {map.IslandOf(s.Land, 200f)}"));
                at = s.Land;
            }
            return;
        }
        string filter = a.Length > 2 ? a[2] : "";
        var entrances = File.ReadAllLines(Path.Combine(a[0], "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
            .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList());
        int direct = 0, via = 0, none = 0, broken = 0;
        foreach (var (name, ents) in entrances.OrderBy(k => k.Key))
        {
            if (!name.Contains(filter) || !rows.TryGetValue(name, out var fieldRows)) continue;
            GapsMode.PoseAll(int.Parse(name.Substring(1, 3)), int.Parse(name.Substring(5, 3)));
            var map = WalkMap.For(int.Parse(name.Substring(1, 3)), int.Parse(name.Substring(5, 3)));
            if (map == null || ents.Count == 0) continue;
            var edges = Edges(fieldRows);
            var targets = ents.Skip(1).Concat(edges.Select(e => e.From)).ToList();
            // the routes as the mod plans them also take the field's warps and ducts (palace_warps.txt) and its Grappling Hooks (WT_WARPS=0: without)
            int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
            if (Environment.GetEnvironmentVariable("WT_WARPS") != "0") edges = edges.Concat(Warps(a[0], major, minor)).Concat(DoorReach.Grapples(major, minor, map)).ToList();
            int d = 0, v = 0, n = 0, b = 0, most = 0;
            foreach (var t in targets)
            {
                var plan = RoutePlanner.Plan(map, ents[0], t, edges);
                if (plan == null)
                {
                    n++;
                    // WT_NONE=1: the targets no plan reaches, an entrance or the action whose spot it is, and its island
                    if (Environment.GetEnvironmentVariable("WT_NONE") == "1")
                        Console.WriteLine($"  none: ({t.X:F0}, {t.Y:F0}, {t.Z:F0}) {edges.FirstOrDefault(e => e.From == t)?.Name ?? "entrance"}, island {map.IslandOf(t, 200f)}");
                    continue;
                }
                if (plan.Count == 1) { d++; continue; }
                v++; most = Math.Max(most, plan.Count - 1);
                // every leg must really be walkable, or the plan lies
                var at = ents[0];
                foreach (var s in plan) { if (map.FindPath(at, s.Goal) == null) { b++; break; } at = s.Land; }
            }
            direct += d; via += v; none += n; broken += b;
            Console.WriteLine($"{name}: {edges.Count} edges, targets {targets.Count}: walk {d}, via actions {v} (up to {most}), none {n}{(b > 0 ? $", BROKEN LEGS {b}" : "")}");
        }
        Console.WriteLine($"TOTAL walk {direct}, via actions {via}, none {none}, plans with a leg that has no path {broken}");
    }

    private static Vector3 V(string[] a, int i) => new(float.Parse(a[i]), float.Parse(a[i + 1]), float.Parse(a[i + 2]));

    /// <summary>The field's warps (navmesh\palace_warps.txt) as the mod builds them, the story flags from WT_FLAGS ("7123=1,7124=0"; a flag not
    /// named is off).</summary>
    internal static List<RoutePlanner.Edge> Warps(string dir, int major, int minor)
    {
        string path = Path.Combine(dir, "navmesh", "palace_warps.txt"), field = $"F{major:D3}_{minor:D3}";
        if (!File.Exists(path)) return new();
        var on = (Environment.GetEnvironmentVariable("WT_FLAGS") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Split('=')).Where(kv => kv.Length == 2 && kv[1] == "1").Select(kv => uint.Parse(kv[0])).ToHashSet();
        return File.ReadLines(path).Select(WarpRows.Parse).Where(r => r != null && r.Field == field)
            .Select(r => (Row: r!, Land: WarpRows.Landing(r!, f => on.Contains(f))))
            .Where(w => w.Land != null).Select(w => new RoutePlanner.Edge(w.Row.Word, w.Row.Stand, w.Land!.Value, null, w.Row.Hit)).Concat(HitEdges(dir, major, minor)).ToList();
    }

    /// <summary>The field's trigger-list climbs and jumps (navmesh\hit_actions.txt, tools\hit_actions.py) as the mod takes them (FieldTargets.HitLandings): from the
    /// hit's place to where its script lands Joker. WT_HITS=0: without (the routes before them). They ride with the warps wherever the warps are taken.</summary>
    internal static List<RoutePlanner.Edge> HitEdges(string dir, int major, int minor)
    {
        string path = Path.Combine(dir, "navmesh", "hit_actions.txt"), field = $"F{major:D3}_{minor:D3}";
        if (Environment.GetEnvironmentVariable("WT_HITS") == "0" || !File.Exists(path)) return new();
        string[] names = { "", "", "Climb", "Jump Down", "Jump" };
        float F(string v) => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture);
        return File.ReadLines(path).Where(l => !l.StartsWith('#')).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 9 && p[0] == field)
            .Select(p => new RoutePlanner.Edge(names[Math.Clamp(int.Parse(p[8]), 0, 4)], new(F(p[5]), F(p[6]), F(p[7])), new(F(p[2]), F(p[3]), F(p[4])))).ToList();
    }

    internal static List<RoutePlanner.Edge> Edges(List<string[]> rows)
    {
        var other = new int[rows.Count];
        Array.Fill(other, -1);
        for (int i = 0; i < rows.Count; i++)
        {
            int pair = int.Parse(rows[i][5]);
            if (pair >= 0 && pair < rows.Count) { other[i] = pair; if (other[pair] < 0) other[pair] = i; }
        }
        var edges = new List<RoutePlanner.Edge>();
        for (int i = 0; i < rows.Count; i++)
        {
            int id = int.Parse(rows[i][1]);
            if (other[i] < 0 || id <= 1 || id >= Names.Length) continue;   // Target = a landing marker; doors are not actions
            edges.Add(new(Names[id], V(rows[i], 2), V(rows[other[i]], 2)));
        }
        return edges;
    }
}
