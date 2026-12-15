using System.Numerics;
using System.Reflection;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --act-reach [F150] : for every Palace action (navmesh\palace_actions.txt: Climb, Jump Down, Jump, Slide) the
// distance from the spot to the nearest walkable ground (IslandOf's rule) — what reach the scanner's walk rule needs to keep
// every action listed. Then the scanner's walk rule old vs new (2026-10-19: an action spot counts only on Joker's island),
// Joker standing at each action spot in turn: every action the new rule drops, with its island's size (a small island =
// a sliver of walk map that may be a fault, not a real ledge).
internal static class ActReach
{
    private static readonly float Reach = float.Parse(Environment.GetEnvironmentVariable("WT_ACTREACH") ?? "100");

    internal static void Run(string[] a)
    {
        string filter = a.Length > 2 ? a[2] : "";
        string[] names = { "", "Target", "Climb", "Jump Down", "Jump", "Slide" };
        var hist = new SortedDictionary<int, int>();
        var byField = new Dictionary<string, List<(int id, Vector3 at)>>();
        foreach (var line in File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")))
        {
            var p = line.Split(' ');
            if (p.Length < 6 || p[0].Length != 8 || !p[0].StartsWith(filter)) continue;
            int id = int.Parse(p[1]);
            if (id < 2 || id > 5) continue;
            int major = int.Parse(p[0].Substring(1, 3)), minor = int.Parse(p[0].Substring(5, 3));
            if (WalkMap.For(major, minor) is not { } map) continue;
            var at = new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
            int need = -1;
            for (int r = 25; r <= 300; r += 25)
                if (map.IslandOf(at, r) >= 0) { need = r; break; }
            hist[need] = hist.GetValueOrDefault(need) + 1;
            if (need < 0 || need > 100)
                Console.WriteLine($"{p[0]} {names[id],-9} at ({at.X:F0}, {at.Y:F0}, {at.Z:F0}) ground within {(need < 0 ? "none" : need + " cm")}");
            if (!byField.TryGetValue(p[0], out var list)) byField[p[0]] = list = new();
            list.Add((id, at));
        }
        foreach (var (r, n) in hist) Console.WriteLine($"ground within {(r < 0 ? "none" : r + " cm"),8}: {n} spots");

        var islandsField = typeof(WalkMap).GetField("_islands", BindingFlags.NonPublic | BindingFlags.Instance)!;
        int pairs = 0, kept = 0, dropped = 0, droppedSmall = 0;
        foreach (var (key, spots) in byField.OrderBy(k => k.Key))
        {
            int major = int.Parse(key.Substring(1, 3)), minor = int.Parse(key.Substring(5, 3));
            var map = WalkMap.For(major, minor)!;
            var islands = (System.Collections.IList)islandsField.GetValue(map)!;
            int Size(int k) => k < 0 ? 0 : ((System.Collections.IEnumerable)islands[k]!).Cast<object>().Count();
            var stands = spots.Where(s => map.IslandOf(s.at, 200f) >= 0).Select(s => s.at).Distinct().ToList();
            var seen = new HashSet<(int, int)>();
            foreach (var stand in stands)
            {
                int mine = map.IslandOf(stand, 200f);
                if (map.DistancesFrom(stand) is not { } field) continue;
                foreach (var (id, at) in spots)
                {
                    if (map.WalkDistance(field, at) is not { } walk) continue;
                    pairs++;
                    int theirs = map.IslandOf(at);
                    // the mod's rule (FieldNavigator.WalkTo)
                    if ((map.WalkDistance(field, at, Reach) ?? (map.IslandOf(at, Reach) < 0 ? map.WalkDistance(field, at) : null)) != null) { kept++; continue; }
                    dropped++;
                    if (!seen.Add((mine, theirs))) continue;
                    float flat = MathF.Sqrt((at.X - stand.X) * (at.X - stand.X) + (at.Z - stand.Z) * (at.Z - stand.Z));
                    bool small = Size(theirs) < 40;
                    if (small) droppedSmall++;
                    Console.WriteLine($"{key} DROP {names[id],-9} at ({at.X:F0}, {at.Y:F0}, {at.Z:F0}) island {theirs} ({Size(theirs)} cells){(small ? " SMALL" : "")}"
                                      + $" | from ({stand.X:F0}, {stand.Y:F0}, {stand.Z:F0}) island {mine} ({Size(mine)} cells): old walk {walk / 100:F1} m, straight {flat / 100:F1} m");
                }
            }
        }
        Console.WriteLine($"stand x action pairs the old rule listed: {pairs}; new rule keeps {kept}, drops {dropped} (distinct island pairs on small islands: {droppedSmall})");
    }
}
