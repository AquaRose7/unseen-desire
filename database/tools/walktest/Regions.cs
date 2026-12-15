using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --regions 151 3 x y z : the street graph's regions of the island at a point — kind, size, height span, dead
// end, and each neighbour by compass and rise, with the line CorridorGuide says there (the mod's own CorridorRules)
internal static class Regions
{
    private static readonly string[] Winds = { "north", "north east", "east", "south east", "south", "south west", "west", "north west" };
    private static string Wind(float dx, float dz) => Winds[(int)MathF.Round(((MathF.Atan2(dx, -dz) * 180f / MathF.PI + 360f) % 360f) / 45f) % 8];

    /// <summary>walktest dir --regions-stats : per Palace field, over the islands its entrances reach — the OLD rules (before
    /// 2026-10-17: junctions = a crossing with 3+ arms of 6 m²+, dead end = a narrow street over 6 m²) against the NEW
    /// (CorridorRules: real arms only, dead ends 15 m²+ and 4 m+ long, stairs spots for the door sound). WT_SPOTS=1 lists
    /// every stairs spot (diff the old rules' output against the new).</summary>
    internal static void Stats(string dir)
    {
        var ents = File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0]);
        int tj = 0, td = 0, nj = 0, nd = 0, ns = 0, tf = 0, worse = 0, nst = 0;
        double slowest = 0;
        foreach (var g in ents.OrderBy(g => g.Key))
        {
            int major = int.Parse(g.Key.Substring(1, 3)), minor = int.Parse(g.Key.Substring(5, 3));
            var map = WalkMap.For(major, minor);
            if (map == null) continue;
            var seen = new HashSet<WalkMap.StreetMap>();
            int j = 0, d = 0, j2 = 0, d2 = 0, s2 = 0; float area = 0;
            foreach (var p in g)
            {
                var sm = map.Streets(new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3])), false, Array.Empty<WalkMap.Landmark>());
                if (sm == null || !seen.Add(sm)) continue;
                area += sm.AreaM2;
                var h = sm.Regions.ToDictionary(r => r.Id, r => map.AverageHeight(r));
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var spots = CorridorRules.StairSpots(map, sm, r => h[r.Id]);
                slowest = Math.Max(slowest, sw.Elapsed.TotalMilliseconds);
                s2 += spots.Count;
                if (Environment.GetEnvironmentVariable("WT_SPOTS") == "1")   // each spot, to diff old and new rules
                    foreach (var s in spots.OrderBy(s => s.At.X).ThenBy(s => s.At.Z))
                        Console.WriteLine($"    {g.Key} {(s.Up ? "UP  " : "DOWN")} ({s.At.X:F0}, {s.At.Y:F0}, {s.At.Z:F0})");
                foreach (var r in sm.Regions)
                {
                    int oldArms = r.Neighbours.Count(id => sm.Regions[id].AreaM2 >= 6f);
                    if (r.Kind == WalkMap.RegionKind.Crossing && oldArms >= 3) j++;
                    if (r.Kind == WalkMap.RegionKind.Street && r.DeadEnd && oldArms <= 1 && r.WidthM < 4f && r.AreaM2 > 6f) d++;
                    string? line = CorridorRules.Line(map, sm, r, r.Centre, false, o => h[o.Id], spots);
                    if (line == null) continue;
                    if (Environment.GetEnvironmentVariable("WT_LINES") == "1")   // each region's line, to diff old and new maps
                        Console.WriteLine($"    {g.Key} ({r.Centre.X:F0}, {r.Centre.Z:F0}) {line}");
                    if (line.StartsWith("Junction")) j2++;
                    else if (line == "Dead end.") d2++;
                    else if (line.StartsWith("Stairs")) nst++;
                }
            }
            tj += j; td += d; nj += j2; nd += d2; ns += s2; tf++;
            if (j2 > j || d2 > d) worse++;
            Console.WriteLine($"{g.Key}: {area,6:F0} m2  junctions {j,3} -> {j2,3}  dead ends {d,3} -> {d2,3}  stairs spots {s2,3}");
        }
        Console.WriteLine($"{tf} fields: junctions {tj} -> {nj}, dead ends {td} -> {nd}, stairs spots {ns}; fields with MORE lines than before: {worse}; stairs lines {nst}; slowest StairSpots {slowest:F0} ms");
    }

    internal static void Run(string[] a)
    {
        int major = int.Parse(a[2]), minor = int.Parse(a[3]);
        var at = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]));
        var map = WalkMap.For(major, minor)!;
        var sm = map.Streets(at, false, Array.Empty<WalkMap.Landmark>());
        if (sm == null) { Console.WriteLine("no open ground there"); return; }
        var here = map.RegionAt(sm, at);
        var h = sm.Regions.ToDictionary(r => r.Id, r => map.AverageHeight(r));
        var spots = CorridorRules.StairSpots(map, sm, r => h[r.Id]);
        Console.WriteLine($"island {sm.AreaM2:F0} m2, {sm.Regions.Count} regions, {spots.Count} stairs spots; at ({at.X:F0}, {at.Y:F0}, {at.Z:F0}) = region {here?.Id}");
        float radius = a.Length > 7 ? float.Parse(a[7]) : 2500f;
        foreach (var r in sm.Regions.Where(r => Vector3.Distance(r.Centre * new Vector3(1, 0, 1), at * new Vector3(1, 0, 1)) < radius).OrderBy(r => Vector3.Distance(r.Centre, at)))
        {
            var ys = r.Cells.Select(n => map.CentreOfNode(n).Y).ToList();
            var ns = r.Neighbours.Select(id => sm.Regions[id]).Select(o =>
            {
                float rise = h[o.Id] - h[r.Id];
                var p = map.ArmPointOf(r, o);
                return $"{o.Id}:{o.Kind.ToString()[0]} {Wind(p.X - r.Centre.X, p.Z - r.Centre.Z)}{(MathF.Abs(rise) > 150 ? (rise > 0 ? " UP" : " DOWN") + $" {rise:F0}" : "")}{(CorridorRules.RealArm(o, rise) ? "" : " (niche)")}";
            });
            Console.WriteLine($"  {r.Id,3} {r.Kind,-8}{(r.DeadEnd ? " dead-end" : "        ")} {r.AreaM2,5:F0} m2 L {r.LengthM,4:F0} W {r.WidthM,4:F1}  centre ({r.Centre.X:F0}, {r.Centre.Y:F0}, {r.Centre.Z:F0})  y {ys.Min():F0}..{ys.Max():F0}  -> {string.Join(" | ", ns)}");
            var probe = r == here ? at : r.Centre;
            string? off = CorridorRules.Line(map, sm, r, probe, false, o => h[o.Id], spots), on = CorridorRules.Line(map, sm, r, probe, true, o => h[o.Id], spots);
            if (off != null) Console.WriteLine($"        says: {off}{(on == off ? "" : $"   (wall sounds on: {on ?? "nothing"})")}");
            foreach (var s in spots.Where(s => s.Region == r.Id))
                Console.WriteLine($"        stairs {(s.Up ? "UP foot" : "DOWN top")} at ({s.At.X:F0}, {s.At.Y:F0}, {s.At.Z:F0})");
        }
    }

    /// <summary>walktest dir --corridor-sim 151 3 x1 y1 z1 x2 y2 z2 : CorridorGuide's poll loop over a walk A → B → A → B
    /// (one poll per 24 cm, a run at 4 m/s and 60 ms polls), shuffling back and forth across every region border on the
    /// first leg — prints each line it would say. Stepping over a border must not repeat a line; coming back from 4 m+ away
    /// must.</summary>
    internal static void Sim(string[] a)
    {
        int major = int.Parse(a[2]), minor = int.Parse(a[3]);
        var from = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]));
        var to = new Vector3(float.Parse(a[7]), float.Parse(a[8]), float.Parse(a[9]));
        bool walls = a.Contains("--walls");
        var map = WalkMap.For(major, minor)!;
        var sm = map.Streets(from, false, Array.Empty<WalkMap.Landmark>())!;
        var h = sm.Regions.ToDictionary(r => r.Id, r => map.AverageHeight(r));
        var spots = CorridorRules.StairSpots(map, sm, r => h[r.Id]);

        List<Vector3> Leg(Vector3 p, Vector3 q)
        {
            var corners = map.FindPath(p, q) ?? throw new Exception("no path");
            var pts = new List<Vector3>();
            var prev = p;
            foreach (var c in corners)
            {
                int n = Math.Max(1, (int)(Vector3.Distance(prev, c) / 24f));
                for (int i = 1; i <= n; i++) pts.Add(Vector3.Lerp(prev, c, i / (float)n));
                prev = c;
            }
            return pts;
        }
        var first = Leg(from, to);
        var walk = new List<(Vector3 p, string tag)>();
        int? last = null;
        foreach (var p in first)
        {
            int? id = map.RegionAt(sm, p)?.Id;
            if (last != null && id != null && id != last && walk.Count > 3)
            {
                var back = walk[^3].p;   // ~70 cm back, in the region just left; two polls on each side so both count
                walk.Add((p, "go"));
                for (int k = 0; k < 4; k++) { walk.Add((back, "shuffle")); walk.Add((back, "shuffle")); walk.Add((p, "shuffle")); walk.Add((p, "shuffle")); }
            }
            else walk.Add((p, "go"));
            if (id != null) last = id;
        }
        walk.AddRange(Leg(to, from).Select(p => (p, "back")));
        walk.AddRange(Leg(from, to).Select(p => (p, "again")));

        var rearm = new CorridorRules.Rearm();
        int region = -1, candidate = -1, said = 0;
        for (int i = 0; i < walk.Count; i++)
        {
            var (p, tag) = walk[i];
            rearm.Update(p);
            var r = map.RegionAt(sm, p);
            if (r == null || r.Id == region) { candidate = -1; continue; }
            if (r.Id != candidate) { candidate = r.Id; continue; }
            region = r.Id; candidate = -1;
            if (CorridorRules.Line(map, sm, r, p, walls, o => h[o.Id], spots) is { } line && rearm.Enter(map, r))
            {
                said++;
                Console.WriteLine($"  poll {i,4} ({tag,-7}) at ({p.X:F0}, {p.Y:F0}, {p.Z:F0}) region {r.Id}: {line}");
            }
        }
        Console.WriteLine($"{walk.Count} polls, {said} lines");
    }
}
