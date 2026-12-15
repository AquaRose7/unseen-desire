// RETIRED 2026-09-19: landmark zones ("Near Coffee Siphon") worked but Haru judged the labels meaningless for a mental map;
// replaced by WalkMap.Streets.cs (streets / crossings / doorways). Kept as documentation; excluded from compilation.
using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// ZONES — every walkable cell belongs to the LANDMARK it is nearest to BY WALKING (not as the
/// crow flies: the far side of a counter belongs to whatever you can actually reach from there).
/// Landmarks are the game's own named spots and exits, so a zone has a real name for free —
/// "near Coffee Siphon", "near Attic" — and authored descriptions can be hung on those names
/// later. This is the foundation for Haru's 2.5D-map design (zones described as you move) and
/// for memorising big maps.
///
/// ⚠ The first attempt split the space by SHAPE (clearance watershed, the wotr-access method).
/// Tested offline it was useless here: Leblanc came out as 2 zones and the whole of Shujin's
/// second floor as one "stairs" — P5R's interiors are corridor networks with no real pinches,
/// and a shape has no name anyway. Removed, not kept (CLAUDE.md hook rule 5).
/// </summary>
internal sealed partial class WalkMap
{
    internal sealed class ZoneSet
    {
        public readonly Dictionary<Node, int> Owner = new();     // node -> landmark index
        public string[] Names = Array.Empty<string>();
        public string Key = "";
    }

    private ZoneSet? _zones;

    /// <summary>The landmark split of the space connected to <paramref name="around"/>. Rebuilt
    /// only when the landmark list or the connected space changes.</summary>
    internal ZoneSet? Zones(Vector3 around, IReadOnlyList<(string Name, Vector3 Position)> landmarks)
    {
        if (landmarks.Count == 0 || !TrySnap(around, out Node start)) return null;
        string key = string.Join("|", landmarks.Select(l => $"{l.Name}@{l.Position.X:F0},{l.Position.Z:F0}"));
        lock (this)
        {
            if (_zones != null && _zones.Key == key && _zones.Owner.ContainsKey(start)) return _zones;

            var space = Reachable(start);
            var set = new ZoneSet { Key = key, Names = landmarks.Select(l => l.Name).ToArray() };
            var distance = new Dictionary<Node, float>(space.Count);
            var open = new PriorityQueue<Node, float>();

            // Each landmark starts from the reachable cell nearest to it (a trigger's centre can
            // sit inside a counter or on a wall plane).
            for (int i = 0; i < landmarks.Count; i++)
            {
                Node seed = default; float best = GoalReach * GoalReach;
                foreach (Node n in space)
                {
                    Vector3 c = CentreOf(n), p = landmarks[i].Position;
                    float d = (c.X - p.X) * (c.X - p.X) + (c.Z - p.Z) * (c.Z - p.Z);
                    if (d < best && MathF.Abs(c.Y - p.Y) <= SnapHeight) { best = d; seed = n; }
                }
                if (best == GoalReach * GoalReach || distance.ContainsKey(seed)) continue;
                distance[seed] = 0; set.Owner[seed] = i; open.Enqueue(seed, 0);
            }

            while (open.TryDequeue(out Node cur, out float d))
            {
                if (d > distance[cur]) continue;
                int ci = cur.Cell % _w, cj = cur.Cell / _w;
                float y = HeightOf(cur);
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        if (di == 0 && dj == 0) continue;
                        int layer = Neighbour(ci + di, cj + dj, y);
                        if (layer < 0) continue;
                        if (di != 0 && dj != 0 && (Neighbour(ci + di, cj, y) < 0 || Neighbour(ci, cj + dj, y) < 0)) continue;
                        var next = new Node((cj + dj) * _w + ci + di, layer);
                        float nd = d + (di != 0 && dj != 0 ? 1.4142f : 1f) * _cell;
                        if (distance.TryGetValue(next, out float old) && old <= nd) continue;
                        distance[next] = nd; set.Owner[next] = set.Owner[cur]; open.Enqueue(next, nd);
                    }
            }
            return _zones = set;
        }
    }

    /// <summary>The landmark whose zone a position is in, or -1. Steady near borders: the answer
    /// is the owner of most of the cells around the position, not of the one cell under it.</summary>
    internal int ZoneAt(ZoneSet set, Vector3 position)
    {
        if (!TrySnap(position, out Node n, 2) || !set.Owner.TryGetValue(n, out int own)) return -1;
        var votes = new Dictionary<int, int> { [own] = 2 };
        int ci = n.Cell % _w, cj = n.Cell / _w;
        float y = HeightOf(n);
        for (int dj = -2; dj <= 2; dj++)
            for (int di = -2; di <= 2; di++)
            {
                int layer = Neighbour(ci + di, cj + dj, y);
                if (layer >= 0 && set.Owner.TryGetValue(new Node((cj + dj) * _w + ci + di, layer), out int z))
                    votes[z] = votes.GetValueOrDefault(z) + 1;
            }
        return votes.MaxBy(v => v.Value).Key;
    }
}
