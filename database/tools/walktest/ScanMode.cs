using System.Diagnostics;
using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --scan [filter] : THE SCANNER'S DISTANCE vs THE ROUTE'S (plan 2026-10-27 item 2). Per field (WT_GLOB, default
// F1*.tri; F0*.tri = the real world): from a start on open ground (the first entrance, or a seeded open point when the field
// has none), to every other entrance and to 40 seeded open points: the old scanner number (WalkMap.WalkDistance), the new one
// (WalkMap.RouteDistance) and the route P walks (WalkMap.PathLength). Prints how often each is off by 2 m+ and the cost of
// the flood (DistancesFrom) — what a key press pays where Joker moved since the last one.
internal static class ScanMode
{
    internal static void Run(string dir, string filter)
    {
        var entrances = File.Exists(Path.Combine(dir, "navmesh", "entrances.txt"))
            ? File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
                .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList())
            : new();
        int fields = 0, targets = 0, oldOff = 0, newOff = 0, noRoute = 0, oldGross = 0, newGross = 0;
        double pathMs = 0;
        double worstFlood = 0, sumFlood = 0, worstNewOff = 0;
        string worstField = "";
        foreach (string file in Directory.GetFiles(Path.Combine(dir, "navmesh"), Environment.GetEnvironmentVariable("WT_GLOB") ?? "F1*.tri").OrderBy(f => f))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!name.Contains(filter)) continue;
            int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
            var map = WalkMap.For(major, minor);
            if (map == null) continue;
            var pts = new List<Vector3>();
            if (entrances.TryGetValue(name, out var ents)) pts.AddRange(ents.Where(e => map.OpenAt(e.X, e.Y, e.Z) > 0));
            pts.AddRange(Seeded(file, map, 41 - Math.Min(pts.Count, 20)));
            if (pts.Count < 2) continue;
            fields++;
            var from = pts[0];
            var sw = Stopwatch.StartNew();
            var field = map.DistancesFrom(from);
            double floodMs = sw.Elapsed.TotalMilliseconds;
            if (field == null) continue;
            sumFlood += floodMs;
            if (floodMs > worstFlood) (worstFlood, worstField) = (floodMs, name);
            int fOld = 0, fNew = 0, n = 0;
            foreach (var to in pts.Skip(1))
            {
                var ps = Stopwatch.StartNew();
                float? path = map.PathLength(from, to);
                pathMs += ps.Elapsed.TotalMilliseconds;
                float? w = map.WalkDistance(field, to), r = map.RouteDistance(field, to);
                if (path == null) { if (r != null) noRoute++; continue; }
                n++;
                if (w == null || MathF.Abs(w.Value - path.Value) >= 200f) fOld++;
                if (r == null || MathF.Abs(r.Value - path.Value) >= 200f)
                {
                    fNew++;
                    if (Environment.GetEnvironmentVariable("WT_SCANV") == "1")
                        Console.WriteLine($"    {name} to ({to.X:F0}, {to.Y:F0}, {to.Z:F0}): route {path / 100:F1} m, old {w / 100:F1}, new {r / 100:F1}");
                }
                float gross = MathF.Max(200f, path.Value * 0.15f);
                if (w == null || MathF.Abs(w.Value - path.Value) >= gross) oldGross++;
                if (r == null || MathF.Abs(r.Value - path.Value) >= gross) newGross++;
                if (r != null) worstNewOff = Math.Max(worstNewOff, MathF.Abs(r.Value - path.Value) / MathF.Max(path.Value, 100f));
            }
            targets += n; oldOff += fOld; newOff += fNew;
            Console.WriteLine($"{name}: flood {floodMs:F0} ms, {field.Dist.Count} cells; {n} routes: old off by 2 m+ {fOld}, new {fNew}");
        }
        Console.WriteLine($"TOTAL fields {fields}, routes {targets}: old scanner off by 2 m+ {oldOff}, new {newOff}; off by 15 % and 2 m+ old {oldGross}, new {newGross}; reachable by the new " +
                          $"rule but no route {noRoute}; worst new error {worstNewOff:P0}; flood mean {sumFlood / Math.Max(fields, 1):F0} ms, " +
                          $"worst {worstFlood:F0} ms ({worstField}); a route {pathMs / Math.Max(targets, 1):F1} ms");
    }

    /// <summary>Open points spread over the field (a fixed seed per field: the same points every run).</summary>
    internal static IEnumerable<Vector3> Seeded(string file, WalkMap map, int count)
    {
        byte[] d = File.ReadAllBytes(file);
        int tris = BitConverter.ToInt32(d, 4);
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < tris * 3; i++)
        {
            float x = BitConverter.ToSingle(d, 8 + i * 12), y = BitConverter.ToSingle(d, 12 + i * 12), z = BitConverter.ToSingle(d, 16 + i * 12);
            minX = MathF.Min(minX, x); maxX = MathF.Max(maxX, x); minZ = MathF.Min(minZ, z); maxZ = MathF.Max(maxZ, z);
            minY = MathF.Min(minY, y); maxY = MathF.Max(maxY, y);
        }
        var rng = new Random(Path.GetFileName(file).Aggregate(17, (h, ch) => h * 31 + ch) & 0x7FFF);   // a STABLE seed: string.GetHashCode changes every run
        int found = 0;
        for (int tries = 0; tries < 4000 && found < count; tries++)
        {
            float x = minX + (float)rng.NextDouble() * (maxX - minX), z = minZ + (float)rng.NextDouble() * (maxZ - minZ);
            foreach (var p in map.OpenPointsAt(x, z, minY - 1, maxY + 1)) { found++; yield return p; break; }
        }
    }
}
