using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --streets F151_002 : the street graph of each island reached from the field's entrances (no landmarks); WT_PATHS=1 names it as open ground
internal static class StreetDump
{
    internal static void Run(string dir, string name)
    {
        var ents = File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' '))
            .Where(p => p[0] == name).Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList();
        int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
        var map = WalkMap.For(major, minor)!;
        var seen = new HashSet<WalkMap.StreetMap>();
        foreach (var e in ents)
        {
            var sm = map.Streets(e, name.StartsWith("F0"), Array.Empty<WalkMap.Landmark>(), paths: Environment.GetEnvironmentVariable("WT_PATHS") == "1");   // WT_PATHS=1: open ground (a beach)
            if (sm == null || !seen.Add(sm)) continue;
            Console.WriteLine($"island at ({e.X:F0}, {e.Y:F0}, {e.Z:F0}): {sm.AreaM2:F0} m2, {sm.Regions.Count} regions");
            foreach (var r in sm.Regions.OrderByDescending(r => r.AreaM2).Take(14))
            {
                Console.WriteLine($"   {r.Kind,-8} {r.AreaM2,6:F0} m2  L {r.LengthM,4:F0} W {r.WidthM,4:F1}  '{r.Name}'");
                // WT_SPOT=1: a standing spot on the region (the cell nearest its centre), for place renders (tools\place_render)
                if (Environment.GetEnvironmentVariable("WT_SPOT") == "1" && r.Cells.Count > 0)
                {
                    var c = r.Cells.Select(map.CentreOfNode).MinBy(p => (p.X - r.Centre.X) * (p.X - r.Centre.X) + (p.Z - r.Centre.Z) * (p.Z - r.Centre.Z));
                    Console.WriteLine($"            SPOT {c.X:F0},{c.Y:F0},{c.Z:F0}");
                }
                var (axis, ways) = map.StreetShape(sm, r);
                Console.WriteLine($"            Shift + slash: {StreetWords.Line(r.Name, r.LengthM, axis, Array.Empty<StreetWords.Spot>(), ways)}");
            }
        }
    }
}
