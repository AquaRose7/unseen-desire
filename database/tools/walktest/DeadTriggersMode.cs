using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --dead-triggers <file> : REAL-WORLD TRIGGERS NO ARRIVAL REACHES (Haru, 2026-11-15: "for the room we want to remove the fake
// exit" - Leblanc's attic lists a second "Inside" whose trigger lies on a strip a wall shuts off). The file (tools\dead_triggers.py) holds,
// per field, where the game sets Joker down ("E stem x y z": every division's FBN entrance) and every trigger box ("T stem_div index" and its
// four corners, FBN block 1), and the hits whose script moves him on in the same field ("X stem_div index [dx dz]": through_exits.txt).
// The walk map's islands holding an entrance are reached; a through-exit whose trigger is reached reaches the island where it lands. A
// trigger with no reached open cell inside its box (grown 30 cm: a thin box can miss every cell centre) is printed DEAD - nobody can stand
// in it, so the game can never offer it.
internal static class DeadTriggersMode
{
    private const float MarginCm = 30f, HeightCm = 100f;

    internal static void Run(string dir, string file)
    {
        var entrances = new Dictionary<string, List<Vector3>>();
        var triggers = new List<(string Stem, int Index, Vector3[] Corners)>();
        var through = new Dictionary<(string, int), Vector2>();
        foreach (var line in File.ReadLines(file))
        {
            var p = line.Split(' ');
            float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
            switch (p[0])
            {
                case "E":
                    if (!entrances.TryGetValue(p[1], out var l)) entrances[p[1]] = l = new();
                    l.Add(new Vector3(F(2), F(3), F(4)));
                    break;
                case "T":
                    triggers.Add((p[1], int.Parse(p[2]), Enumerable.Range(0, 4).Select(k => new Vector3(F(3 + k * 3), F(4 + k * 3), F(5 + k * 3))).ToArray()));
                    break;
                case "X":
                    through[(p[1], int.Parse(p[2]))] = p.Length >= 5 ? new Vector2(F(3), F(4)) : Vector2.Zero;
                    break;
            }
        }
        int fields = 0, total = 0, dead = 0;
        foreach (var g in triggers.GroupBy(t => t.Stem[..8]).OrderBy(g => g.Key))
        {
            int major = int.Parse(g.Key.Substring(1, 3)), minor = int.Parse(g.Key.Substring(5, 3));
            if (WalkMap.For(major, minor) is not { } map) continue;
            if (!entrances.TryGetValue(g.Key, out var starts)) { Console.WriteLine($"{g.Key}: no entrance on file - not judged"); continue; }
            fields++;
            var reached = new HashSet<WalkMap.Node>();
            foreach (var s in starts) map.AddIsland(s, reached);
            // a through-exit (a ticket gate) whose trigger is reached carries him on: its landing's island is reached too, until nothing grows
            for (bool grew = true; grew;)
            {
                grew = false;
                foreach (var t in g)
                    if (through.TryGetValue((t.Stem, t.Index), out var push) && map.QuadReached(t.Corners, reached, MarginCm, HeightCm))
                    {
                        var c = Centre(t.Corners);
                        if (map.AddIsland(c + new Vector3(push.X, 0f, push.Y), reached)) grew = true;
                    }
            }
            foreach (var t in g)
            {
                total++;
                if (map.QuadReached(t.Corners, reached, MarginCm, HeightCm)) continue;
                var c = Centre(t.Corners);
                // floor the walk map HAS in the box, on an island no arrival reaches (the attic's strip behind its wall): dead. No floor in it at all:
                // the walk map lacks that ground (a raised walkway, a narrow alley) - not judged, the trigger stays listed
                if (!map.QuadReached(t.Corners, null, MarginCm, HeightCm)) { Console.WriteLine($"NOFLOOR {t.Stem} {t.Index} ({c.X:F0}, {c.Y:F0}, {c.Z:F0}) - not judged"); continue; }
                dead++;
                Console.WriteLine($"DEAD {t.Stem} {t.Index} ({c.X:F0}, {c.Y:F0}, {c.Z:F0}) - its floor's island {map.IslandCellsIn(t.Corners, MarginCm, HeightCm)} cells");
            }
        }
        Console.WriteLine($"TOTAL fields {fields}, triggers {total}, dead {dead}");
    }

    private static Vector3 Centre(Vector3[] c) => (c[0] + c[1] + c[2] + c[3]) / 4f;
}

namespace p5r.accessibility.Components.Navigation
{
    internal sealed partial class WalkMap
    {
        /// <summary>The island of the open ground <paramref name="p"/> snaps to, added to <paramref name="reached"/>; false when it was there already
        /// or nothing snaps.</summary>
        internal bool AddIsland(Vector3 p, HashSet<Node> reached)
        {
            if (!TrySnap(p, out Node n) || reached.Contains(n)) return false;
            reached.UnionWith(IslandSet(n));
            return true;
        }

        /// <summary>A reached open cell (any open cell when <paramref name="reached"/> is null) inside the four corners' hull (in x / z, grown by
        /// <paramref name="margin"/>), at a height within <paramref name="height"/> of the corners'.</summary>
        internal bool QuadReached(Vector3[] corners, HashSet<Node>? reached, float margin, float height)
        {
            var c = new Vector2(corners.Average(p => p.X), corners.Average(p => p.Z));
            var hull = corners.Select(p => new Vector2(p.X, p.Z)).OrderBy(p => MathF.Atan2(p.Y - c.Y, p.X - c.X)).ToArray();
            float lo = corners.Min(p => p.Y) - height, hi = corners.Max(p => p.Y) + height;
            int i0 = CellX(hull.Min(p => p.X) - margin), i1 = CellX(hull.Max(p => p.X) + margin);
            int j0 = CellZ(hull.Min(p => p.Y) - margin), j1 = CellZ(hull.Max(p => p.Y) + margin);
            for (int j = Math.Max(0, j0); j <= Math.Min(_h - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(_w - 1, i1); i++)
                {
                    if (_heights[j * _w + i] is not { } hs) continue;
                    var at = new Vector2(_x0 + (i + 0.5f) * _cell, _z0 + (j + 0.5f) * _cell);
                    if (!Inside(hull, at, margin)) continue;
                    for (int l = 0; l < hs.Length; l++)
                        if (hs[l] >= lo && hs[l] <= hi && _open[j * _w + i]![l] && (reached == null || reached.Contains(new Node(j * _w + i, l)))) return true;
                }
            return false;
        }

        /// <summary>How big the island under the box is (cells of 20 cm): the largest island an open cell in the box belongs to.</summary>
        internal int IslandCellsIn(Vector3[] corners, float margin, float height)
        {
            var c = new Vector2(corners.Average(p => p.X), corners.Average(p => p.Z));
            var hull = corners.Select(p => new Vector2(p.X, p.Z)).OrderBy(p => MathF.Atan2(p.Y - c.Y, p.X - c.X)).ToArray();
            float lo = corners.Min(p => p.Y) - height, hi = corners.Max(p => p.Y) + height;
            int best = 0;
            for (int j = Math.Max(0, CellZ(hull.Min(p => p.Y) - margin)); j <= Math.Min(_h - 1, CellZ(hull.Max(p => p.Y) + margin)); j++)
                for (int i = Math.Max(0, CellX(hull.Min(p => p.X) - margin)); i <= Math.Min(_w - 1, CellX(hull.Max(p => p.X) + margin)); i++)
                {
                    if (_heights[j * _w + i] is not { } hs || !Inside(hull, new Vector2(_x0 + (i + 0.5f) * _cell, _z0 + (j + 0.5f) * _cell), margin)) continue;
                    for (int l = 0; l < hs.Length; l++)
                        if (hs[l] >= lo && hs[l] <= hi && _open[j * _w + i]![l]) best = Math.Max(best, IslandSet(new Node(j * _w + i, l)).Count);
                }
            return best;
        }

        private static bool Inside(Vector2[] hull, Vector2 p, float margin)
        {
            bool inside = true;
            for (int k = 0; k < hull.Length; k++)
            {
                var a = hull[k]; var b = hull[(k + 1) % hull.Length];
                if ((b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X) < 0) { inside = false; break; }
            }
            if (inside) return true;
            for (int k = 0; k < hull.Length; k++)
            {
                var a = hull[k]; var b = hull[(k + 1) % hull.Length];
                var ab = b - a;
                float t = ab.LengthSquared() > 0 ? Math.Clamp(Vector2.Dot(p - a, ab) / ab.LengthSquared(), 0f, 1f) : 0f;
                if (Vector2.Distance(p, a + ab * t) <= margin) return true;
            }
            return false;
        }
    }
}
