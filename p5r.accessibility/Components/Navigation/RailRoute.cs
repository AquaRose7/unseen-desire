namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The STATION MAP's routes (Haru, 2026-12-05: "when you press p other than a beacon a route will start that will tell you where to go like 2 up
/// 1 right, then while you move it tell you like 1 up 1 right"). The game's own cursor follows a NEIGHBOUR TABLE - fld_lmap work + 0x1B20 +
/// station * 8: four signed bytes, the station above, right, below and left (inputs 0x10 / 0x20 / 0x40 / 0x80, FUN_1412253F0, which moves only
/// on a byte > 0) - so the presses that reach a station are exact, planned here from those bytes. Pure: tested in modtests (RailRouteTests).
/// The route's target lives here too, shared by the scanner that sets it (RailScanner) and the map's reader that counts it down (FieldMap).
/// </summary>
internal static class RailRoute
{
    /// <summary>The game's four bytes, in their order.</summary>
    internal enum Dir { Up, Right, Down, Left }

    /// <summary>The stations the table holds (FUN_141223E90's loops: 0 .. 0x23).</summary>
    internal const int Stations = 36;

    private static string[] DirWords => ModWords.List("nav.rail.dir", "up", "right", "down", "left");

    private static int Next(ReadOnlySpan<sbyte> links, int at, int dir)
    {
        int i = at * 4 + dir;
        if (i >= links.Length) return -1;
        int to = links[i];
        return to > 0 && to < Stations ? to : -1;
    }

    /// <summary>The presses from <paramref name="from"/> to <paramref name="to"/>: the fewest, then the fewest changes of direction (a run of one
    /// direction is said as one, "2 up"). Empty when they are the same station; null when no link reaches it.</summary>
    internal static List<Dir>? Path(ReadOnlySpan<sbyte> links, int from, int to)
    {
        if ((uint)from >= Stations || (uint)to >= Stations) return null;
        if (from == to) return new List<Dir>();
        // Dijkstra over (station, the direction pressed last): a press costs 64, a change of direction 1 more
        const int States = Stations * 5;   // last direction 0..3, or 4 = none yet
        var cost = new int[States];
        var back = new int[States];
        Array.Fill(cost, int.MaxValue);
        Array.Fill(back, -1);
        var queue = new PriorityQueue<int, int>();
        int start = from * 5 + 4;
        cost[start] = 0;
        queue.Enqueue(start, 0);
        int end = -1;
        while (queue.TryDequeue(out int state, out int c))
        {
            if (c != cost[state]) continue;
            int at = state / 5, last = state % 5;
            if (at == to) { end = state; break; }
            for (int d = 0; d < 4; d++)
            {
                int next = Next(links, at, d);
                if (next < 0) continue;
                int ns = next * 5 + d, nc = c + 64 + (last != 4 && last != d ? 1 : 0);
                if (nc >= cost[ns]) continue;
                cost[ns] = nc;
                back[ns] = state;
                queue.Enqueue(ns, nc);
            }
        }
        if (end < 0) return null;
        var path = new List<Dir>();
        for (int s = end; back[s] >= 0; s = back[s]) path.Add((Dir)(s % 5));
        path.Reverse();
        return path;
    }

    /// <summary>The presses from <paramref name="from"/> to every station; -1 where no link reaches.</summary>
    internal static int[] Presses(ReadOnlySpan<sbyte> links, int from)
    {
        var presses = new int[Stations];
        Array.Fill(presses, -1);
        if ((uint)from >= Stations) return presses;
        var queue = new Queue<int>();
        presses[from] = 0;
        queue.Enqueue(from);
        while (queue.TryDequeue(out int at))
            for (int d = 0; d < 4; d++)
            {
                int next = Next(links, at, d);
                if (next < 0 || presses[next] >= 0) continue;
                presses[next] = presses[at] + 1;
                queue.Enqueue(next);
            }
        return presses;
    }

    /// <summary>"2 up, 1 right"; "here" for no presses.</summary>
    internal static string Words(IReadOnlyList<Dir> path)
    {
        if (path.Count == 0) return ModWords.Get("nav.rail.here", "here");
        var parts = new List<string>();
        for (int i = 0; i < path.Count;)
        {
            int run = 1;
            while (i + run < path.Count && path[i + run] == path[i]) run++;
            parts.Add(ModWords.Fill("nav.rail.run", "{s1} {s2}", ("s1", run), ("s2", DirWords[(int)path[i]])));
            i += run;
        }
        return string.Join(", ", parts);
    }

    /// <summary>A scanner row: name, kind, "dimmed" for a station the player can't go to now, the route, "N of M" (Haru: "the name > type > how to
    /// go to it", "demt before the route").</summary>
    internal static string Row(string name, string kind, bool dimmed, string route, int index, int count)
        => $"{name}, {kind}{(dimmed ? ModWords.Get("nav.rail.dimmed", ", dimmed") : "")}, {route}, {ModWords.Of(index + 1, count)}";

    // ── the route's target, for the map work AND the visit it was set on: a reopened map is another visit, even at the same address, and a
    // target set in the moment the map closed belongs to the visit that ended (review, 2026-12-05) ──
    private sealed record Target(nint Map, int Visit, int Station);
    private static Target? _target;

    internal static void SetTarget(nint map, int visit, int station) => Volatile.Write(ref _target, new Target(map, visit, station));

    internal static void ClearTarget() => Volatile.Write(ref _target, null);

    // the map's VISITS: counted up as the station map closes, so a map reopened at the same work address is a new visit for the scanner's
    // selection (review, 2026-12-05; CLAUDE.md: a new task can land at a freed address)
    private static int _visit;

    internal static int Visit => Volatile.Read(ref _visit);

    /// <summary>The station map closed: the route ends and the next opening is a new visit.</summary>
    internal static void MapClosed()
    {
        ClearTarget();
        Interlocked.Increment(ref _visit);
    }

    /// <summary>The station the route leads to on this map, in this visit; -1 for none.</summary>
    internal static int TargetFor(nint map)
    {
        var t = Volatile.Read(ref _target);
        return t != null && t.Map == map && t.Visit == Visit ? t.Station : -1;
    }
}
