using System.Numerics;
using p5r.accessibility.Components.Navigation;

/// <summary>walktest &lt;dir&gt; --gaps [filter]: every climb, jump and door of a Palace field that NO door or entrance of that field reaches, on foot or through the field's actions and
/// grappling hooks. Either the place is really shut until the story opens it, or the walk map is missing a way ("No walking route" rows: a tester's Roof, 2026-11-01).
/// WT_ALLPOSE=0: every moving model of the field in that pose. Lists each cut-off island once, with what stands on it.</summary>
internal static class GapsMode
{
    internal static void Run(string[] a)
    {
        var rows = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")).Select(l => l.Split(' '))
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        var entrances = File.ReadAllLines(Path.Combine(a[0], "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
            .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList());
        string filter = a.Length > 2 ? a[2] : "F151";
        int totalRows = 0, totalCut = 0;
        foreach (var (name, fieldRows) in rows.OrderBy(k => k.Key))
        {
            if (!name.Contains(filter)) continue;
            int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
            PoseAll(major, minor);
            if (WalkMap.For(major, minor) is not { } map) continue;
            var edges = Plan.Edges(fieldRows);
            edges.AddRange(DoorReach.Grapples(major, minor, map));
            if (Environment.GetEnvironmentVariable("WT_WARPS") == "1") edges.AddRange(Plan.Warps(a[0], major, minor));   // the moves inside the field (palace_warps.txt; WT_FLAGS)
            var sources = fieldRows.Where(p => p[1] == "16").Select(V).ToList();
            if (entrances.TryGetValue(name, out var ents)) sources.AddRange(ents);
            sources = sources.Where(s => map.IslandOf(s, 200f) >= 0).ToList();
            var targets = fieldRows.Where(p => p[1] != "1").Select(p => (Kind: p[1], At: V(p))).ToList();
            var cut = new Dictionary<int, List<string>>();
            foreach (var t in targets)
            {
                totalRows++;
                int island = map.IslandOf(t.At, 200f);
                if (island < 0) { if (!cut.ContainsKey(-1)) cut[-1] = new(); cut[-1].Add($"{Word(t.Kind)} ({t.At.X:F0}, {t.At.Y:F0}, {t.At.Z:F0})"); totalCut++; continue; }
                if (sources.Any(s => map.IslandOf(s, 200f) == island)) continue;
                if (sources.Any(s => RoutePlanner.Plan(map, s, t.At, edges) != null)) continue;
                if (!cut.ContainsKey(island)) cut[island] = new();
                cut[island].Add($"{Word(t.Kind)} ({t.At.X:F0}, {t.At.Y:F0}, {t.At.Z:F0})");
                totalCut++;
            }
            foreach (var (island, things) in cut.OrderBy(k => k.Key))
                Console.WriteLine($"{name} {(island < 0 ? "no ground" : $"island {island}")}: {things.Count}: {string.Join("; ", things.Take(6))}{(things.Count > 6 ? " ..." : "")}");
        }
        Console.WriteLine($"TOTAL rows {totalRows}, cut off from every way in {totalCut}");
    }

    /// <summary>WT_ALLPOSE=n: every moving model of this field in pose n, for a sweep that walks many fields (WT_POSES is one field's).</summary>
    internal static void PoseAll(int major, int minor)
    {
        if (!int.TryParse(Environment.GetEnvironmentVariable("WT_ALLPOSE"), out int pose)) return;
        var poses = WalkMap.MovingIn(major, minor).ToDictionary(m => m.ResId, m => pose);
        WalkMap.LivePoses = new(major, minor, poses, string.Join(",", poses.Select(kv => $"{kv.Key}:{kv.Value}")));
    }

    private static Vector3 V(string[] p) => new(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
    private static string Word(string id) => id switch { "2" => "Climb", "3" => "Jump Down", "4" => "Jump", "5" => "Slide", "16" => "Door", _ => id };
}
