using System.Numerics;
using p5r.accessibility.Components.Navigation;

/// <summary>walktest &lt;dir&gt; --plan-chain [filter]: a guided route re-plans from where each action lands Joker. Every plan from a field's first entrance to its entrances and action
/// spots is followed that way, leg by leg, as RouteGuide does: does the plan from the landing still reach the target? ("Lost the route" came right after an action in 16 of
/// 21 cases, a tester's log, 2026-11-01.) WT_CHAIN=1 lists the failures: the action, where it landed, the island it landed on, the target.</summary>
internal static class PlanChain
{
    internal static void Run(string[] a)
    {
        var rows = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")).Select(l => l.Split(' '))
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        string filter = a.Length > 2 ? a[2] : "";
        bool list = Environment.GetEnvironmentVariable("WT_CHAIN") == "1";
        var entrances = File.ReadAllLines(Path.Combine(a[0], "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
            .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList());
        int plans = 0, ok = 0, lost = 0, offIsland = 0;
        foreach (var (name, ents) in entrances.OrderBy(k => k.Key))
        {
            if (!name.Contains(filter) || !rows.TryGetValue(name, out var fieldRows)) continue;
            var map = WalkMap.For(int.Parse(name.Substring(1, 3)), int.Parse(name.Substring(5, 3)));
            if (map == null || ents.Count == 0) continue;
            var edges = Plan.Edges(fieldRows);
            int fieldLost = 0;
            foreach (var start in ents.Take(4))
                foreach (var goal in ents.Concat(edges.Select(e => e.From)))
                {
                    var plan = RoutePlanner.Plan(map, start, goal, edges);
                    if (plan is not { Count: > 1 }) continue;
                    plans++;
                    var at = start;
                    bool good = true;
                    for (int hop = 0; hop < 8 && good; hop++)
                    {
                        var p = RoutePlanner.Plan(map, at, goal, edges);
                        if (p == null) { good = false; break; }
                        if (p.Count == 1) break;
                        var step = p[0];
                        if (map.IslandOf(step.Land, 200f) < 0) offIsland++;
                        at = step.Land;
                        var next = RoutePlanner.Plan(map, at, goal, edges);
                        if (next == null || (next.Count == 1 && map.FindPath(at, goal) == null))
                        {
                            good = false;
                            fieldLost++;
                            if (list) Console.WriteLine($"  {name}: {step.Action} from ({step.Goal.X:F0}, {step.Goal.Y:F0}, {step.Goal.Z:F0}) lands ({at.X:F0}, {at.Y:F0}, {at.Z:F0}) island {map.IslandOf(at, 200f)}, target ({goal.X:F0}, {goal.Y:F0}, {goal.Z:F0}) island {map.IslandOf(goal)}");
                        }
                    }
                    if (good) ok++; else lost++;
                }
            if (fieldLost > 0) Console.WriteLine($"{name}: {fieldLost} plans lost at a landing");
        }
        Console.WriteLine($"TOTAL plans through actions {plans}: followed to the end {ok}, lost at a landing {lost}; landings on no island {offIsland}");
    }
}
