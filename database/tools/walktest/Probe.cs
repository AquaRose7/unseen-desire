using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --probe 151 2 x y z tx ty tz : snap, open state around, route
internal static class Probe
{
    internal static void Run(string[] a)
    {
        int major = int.Parse(a[2]), minor = int.Parse(a[3]);
        var from = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]));
        var to = new Vector3(float.Parse(a[7]), float.Parse(a[8]), float.Parse(a[9]));
        var map = WalkMap.For(major, minor)!;
        Console.WriteLine($"open at start: {map.OpenAt(from.X, from.Y, from.Z)}, snap: {map.TrySnap(from, out var n)} -> {(map.TrySnap(from, out n) ? map.CentreOfNode(n).ToString() : "-")}");
        for (int dz = -300; dz <= 300; dz += 100)
        {
            var row = "";
            for (int dx = -300; dx <= 300; dx += 50) row += map.OpenAt(from.X + dx, from.Y, from.Z + dz);
            Console.WriteLine($"  z{dz,5}: {row}");
        }
        var sm = map.Streets(from, false, Array.Empty<WalkMap.Landmark>());
        if (sm != null) { var cs = sm.Regions.SelectMany(r => r.Cells).Select(map.CentreOfNode).ToList(); Console.WriteLine($"island: {sm.AreaM2:F0} m2, x {cs.Min(c => c.X):F0}..{cs.Max(c => c.X):F0}, z {cs.Min(c => c.Z):F0}..{cs.Max(c => c.Z):F0}, y {cs.Min(c => c.Y):F0}..{cs.Max(c => c.Y):F0}"); }
        var sm2 = map.Streets(to, false, Array.Empty<WalkMap.Landmark>());
        if (sm2 != null) { var cs = sm2.Regions.SelectMany(r => r.Cells).Select(map.CentreOfNode).ToList(); Console.WriteLine($"target island: {sm2.AreaM2:F0} m2, x {cs.Min(c => c.X):F0}..{cs.Max(c => c.X):F0}, z {cs.Min(c => c.Z):F0}..{cs.Max(c => c.Z):F0}, y {cs.Min(c => c.Y):F0}..{cs.Max(c => c.Y):F0}"); }
        if (sm != null && sm2 != null) {
            var A = sm.Regions.SelectMany(r => r.Cells).Select(map.CentreOfNode).ToList();
            var B = sm2.Regions.SelectMany(r => r.Cells).Select(map.CentreOfNode).Where(c => MathF.Abs(c.Y - to.Y) < 60).ToList();   // at the target's height (it was 800, one field's: the night of 2026-11-11)
            var best = A.SelectMany(p => B.Where(q => MathF.Abs(q.X - p.X) < 400 && MathF.Abs(q.Z - p.Z) < 400).Select(q => (p, q, d: Vector2.Distance(new(p.X, p.Z), new(q.X, q.Z))))).OrderBy(t => t.d).Take(5).ToList();
            foreach (var b in best) { Console.WriteLine($"gap {b.d:F0} cm: A ({b.p.X:F0},{b.p.Y:F0},{b.p.Z:F0}) B ({b.q.X:F0},{b.q.Y:F0},{b.q.Z:F0})"); var row=""; for (int s = 0; s <= 10; s++) { var m = Vector3.Lerp(b.p, b.q, s / 10f); row += map.OpenAt(m.X, m.Y, m.Z); } Console.WriteLine("   along: " + row); }
        }
        var path = map.FindPath(from, to);
        Console.WriteLine(path == null ? "route: NONE" : $"route: {path.Count} corners");
        foreach (var d in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) }) Console.WriteLine($"  clear ({d.Item1},{d.Item2}): {map.ClearDistance(from, d.Item1, d.Item2, 1000)}");
    }
}
