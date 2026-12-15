using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --reach 151 2 x y z : every Palace action / door (navmesh\palace_actions.txt) the walk map says Joker can
// walk to from there — walk distance, and the route's heights (a route that climbs a ledge in "small steps" shows here).
internal static class Reach
{
    internal static void Run(string[] a)
    {
        int major = int.Parse(a[2]), minor = int.Parse(a[3]);
        var from = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]));
        var map = WalkMap.For(major, minor)!;
        var field = map.DistancesFrom(from)!;
        string key = $"F{major:D3}_{minor:D3}";
        string[] names = { "", "Target", "Climb", "Jump Down", "Jump", "Slide" };
        foreach (var line in File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")))
        {
            var p = line.Split(' ');
            if (p[0] != key) continue;
            int id = int.Parse(p[1]);
            var at = new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4]));
            var walk = map.WalkDistance(field, at);
            if (walk == null) continue;
            var path = map.FindPath(from, at);
            string heights = path == null ? "no path" : string.Join(" ", path.Select(c => $"({c.X:F0},{c.Y:F0},{c.Z:F0})"));
            Console.WriteLine($"{(id < names.Length ? names[id] : id == 16 ? "Door" : id.ToString()),-10} at ({at.X:F0}, {at.Y:F0}, {at.Z:F0}) walk {walk / 100:F0} m | route heights: {heights}");
        }
    }
}
