using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --stops [filter] : WHERE THE AUTO WALK WOULD STOP (the tester's void, 2026-11-01). For every Palace action / door
// (palace_actions.txt) and every placed object with a name (palace_objects.txt: shelves, barrels, vases ... the treasures among
// them), per island that reaches it: a route from a clear cell at least 4 m off, then the stop the stick walk plans (StickWalker:
// WalkMap.FindStandingPath, wide). Counted: a stop with no room for Joker's body (he stays 40 - 45 cm off a wall, so a stop nearer than
// that is INSIDE collision, and the game pushes him out on whichever side). WT_STOPS=1 lists each bad one. OLD = the plain stop rule
// (WalkMap.SafeStop, the teleport's), NEW = the stick walk's stand on its wide route. Since 2026-11-15 (the rail
// removed) the route is the wide one and the rail's legs under the floor are not counted: compare --stops only between builds after that.
internal static class StopsMode
{
    internal static void Run(string dir, string filter)
    {
        bool list = Environment.GetEnvironmentVariable("WT_STOPS") == "1";
        var targets = new Dictionary<string, List<(string Name, Vector3 At)>>();
        void Add(string f, string n, Vector3 p) { if (!targets.TryGetValue(f, out var l)) targets[f] = l = new(); l.Add((n, p)); }
        string[] act = { "", "Target", "Climb", "Jump Down", "Jump", "Slide" };
        foreach (var line in File.ReadLines(Path.Combine(dir, "navmesh", "palace_actions.txt")))
        {
            var p = line.Split(' ');
            int id = int.Parse(p[1]);
            if (id == 1) continue;   // a Target is a landing marker, not somewhere one walks to
            Add(p[0], id < act.Length ? act[id] : id == 16 ? "Door" : $"Action {id}", new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4])));
        }
        var objFile = Path.Combine(dir, "navmesh", "palace_objects.txt");
        if (File.Exists(objFile))
            foreach (var line in File.ReadLines(objFile))
            {
                var p = line.Split(' ');
                if (p.Length < 8) continue;
                int n = p.Length;
                string name = string.Join(' ', p[1..(n - 6)]);
                if (name is "Stairs" or "Pillar") continue;   // scenery no list names
                Add(p[0], name, new Vector3((float.Parse(p[n - 6]) + float.Parse(p[n - 5])) / 2, float.Parse(p[n - 4]), (float.Parse(p[n - 2]) + float.Parse(p[n - 1])) / 2));
            }

        int fields = 0, walks = 0, slitOld = 0, tightOld = 0, slitNew = 0, tightNew = 0, none = 0, far = 0;
        float sumOff = 0, worstOff = 0;
        foreach (var (field, things) in targets.OrderBy(k => k.Key))
        {
            if (!field.Contains(filter) || !File.Exists(Path.Combine(dir, "navmesh", field + ".tri"))) continue;
            int major = int.Parse(field.Substring(1, 3)), minor = int.Parse(field.Substring(5, 3));
            if (WalkMap.For(major, minor) is not { } map) continue;
            fields++;
            int fw = 0, fs = 0, ft = 0, fn = 0;
            foreach (var (name, at) in things)
                foreach (var from in map.ApproachesTo(at))
                {
                    if (map.FindPath(from, at) is not { Count: > 0 } corners) continue;
                    fw++; walks++;
                    var old = map.SafeStop(corners.Count > 1 ? corners[^2] : from, corners[^1]);
                    int room = map.BodyRoom(old);
                    if (room == 0) { fs++; slitOld++; if (list) Console.WriteLine($"    {field} {name} at ({at.X:F0}, {at.Y:F0}, {at.Z:F0}): old stop ({old.X:F0}, {old.Z:F0}) touches a wall"); }
                    else if (room == 1) { ft++; tightOld++; }
                    var path = map.FindStandingPath(from, at, wide: true);
                    if (path is not { Count: > 0 }) { if (path == null) { none++; fn++; if (list) Console.WriteLine($"    {field} {name} at ({at.X:F0}, {at.Y:F0}, {at.Z:F0}): nowhere near it holds a body"); } continue; }
                    var stop = path[^1];
                    int r2 = map.BodyRoom(stop);
                    if (r2 == 0) slitNew++; else if (r2 == 1) tightNew++;
                    float off = Vector2.Distance(new(stop.X, stop.Z), new(at.X, at.Z));
                    sumOff += off; worstOff = MathF.Max(worstOff, off);
                    if (off > 200f) far++;
                }
            Console.WriteLine($"{field}: {things.Count} things, {fw} walks; old stop touching a wall {fs}, 30 cm off {ft}; nowhere to stand {fn}");
        }
        Console.WriteLine($"TOTAL fields {fields}, walks {walks}: OLD stops touching a wall {slitOld}, 30 cm off {tightOld}; NEW touching {slitNew}, 30 cm off {tightNew}; nowhere to stand {none}; "
                        + $"new stop over 2 m from its thing {far}; mean {sumOff / Math.Max(1, walks) / 100:F1} m, worst {worstOff / 100:F1} m");
    }
}

namespace p5r.accessibility.Components.Navigation
{
    internal sealed partial class WalkMap
    {
        /// <summary>The ground under a point, the layer a step from <paramref name="y"/>: null off the map.</summary>
        internal float? GroundAt(float x, float z, float y)
        {
            int i = CellX(x), j = CellZ(z), l = Neighbour(i, j, y);
            return l < 0 ? null : _heights[j * _w + i]![l];
        }

        /// <summary>One start per island that reaches <paramref name="at"/>: a cell with room for a body, 4 m or more off when it can.</summary>
        internal List<Vector3> ApproachesTo(Vector3 at)
        {
            var starts = new List<Vector3>();
            var seen = new HashSet<Node>();
            int ci = CellX(at.X), cj = CellZ(at.Z), r = (int)MathF.Ceiling(GoalReach / _cell);
            for (int j = cj - r; j <= cj + r; j++)
                for (int i = ci - r; i <= ci + r; i++)
                {
                    if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                    for (int l = 0; l < hs.Length; l++)
                    {
                        if (MathF.Abs(hs[l] - at.Y) > SnapHeight || !_open[j * _w + i]![l]) continue;
                        var n = new Node(j * _w + i, l);
                        if (seen.Contains(n)) continue;
                        var island = IslandSet(n);
                        seen.UnionWith(island);
                        Vector3? best = null; float bestD = float.MaxValue;
                        foreach (var c in island)
                        {
                            int ii = c.Cell % _w, jj = c.Cell / _w;
                            if (!ClearRing(ii, jj, HeightOf(c), StopRing)) continue;
                            var p = CentreOf(c);
                            float d = MathF.Abs(Vector2.Distance(new(p.X, p.Z), new(at.X, at.Z)) - 400f);
                            if (d < bestD) (bestD, best) = (d, p);
                        }
                        if (best is { } b) starts.Add(b);
                    }
                }
            return starts;
        }
    }
}
