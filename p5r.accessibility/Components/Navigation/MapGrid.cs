namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE MAP GRID (Haru, 2026-10-27: "make the cursor bigger in the map … adapt to the map you are in so you can move in it all";
/// plan database\plans\2026-10-27-map-grid.md): the map cut into squares sized to it, swept like a finger on a raised map. One
/// SQUARE of samples read and worded — everything in it, not what most of it is (Haru: "the doors are small in the map and what
/// about small corridors in a big map"): its pieces of floor, each with the sides it runs out through. The samples are the
/// drawing's pixels (a Palace, the real world) or the walk map's points a meter apart (Mementos): the caller says what each is.
/// Pure.
/// </summary>
internal static class MapGrid
{
    /// <summary>About this many squares across a map's longest drawn side (Haru's ~20 presses edge to edge), whole meters,
    /// 1 – <see cref="MaxMeters"/> m: 312 drawn sheet floors give 34 at 1 m, 54 at 3 m, 36 capped at 10 (ledger).</summary>
    internal const int Across = 20, MaxMeters = 10;

    /// <summary>A piece of floor is WIDE (a room's floor, said by its walls) when, within a square round the square, it widens
    /// somewhere over the square to a block of floor this share of a square across; else NARROW (a corridor, said by its ways).
    /// Its share of the square alone could not tell a room's edge or corner (a thin strip or a small chunk of floor in the
    /// square, the room going on beyond) from a corridor; half a square round it missed a hall's floor beyond a one-pixel
    /// sliver (live, the Castle Gate: "Corridor, north, south and west." at a room's edge, 2026-10-27).</summary>
    private const float WideBlock = 0.6f;

    /// <summary>A square whose only floor is a room's (wide) and covers less than this share of it is a wall with floor
    /// beside it ("Wall, floor east."): the square on a hall's wall.</summary>
    private const float WallShare = 0.15f;

    internal static int SquareMeters(float longestSideCm) => Math.Clamp((int)MathF.Round(longestSideCm / 100f / Across), 1, MaxMeters);

    /// <summary>THE MAP'S GRID: the middle of its first square, at the corner of what the drawing draws — the same squares at
    /// every opening (laid from where Joker stood, a place read "Floor" once and walls the next time: Haru, 2026-10-27).</summary>
    internal static (float X, float Y) Origin(int minX, int minY, float sq) => (minX + sq / 2f, minY + sq / 2f);

    /// <summary>The middle of the grid's square holding (<paramref name="px"/>, <paramref name="py"/>).</summary>
    internal static (float X, float Y) SnapTo(float px, float py, float gx, float gy, float sq)
        => (gx + MathF.Round((px - gx) / sq) * sq, gy + MathF.Round((py - gy) / sq) * sq);

    /// <summary>The pixels a square of <paramref name="sq"/> round <paramref name="c"/> reads: from floor(c - sq/2), ceil(sq) of
    /// them — the next square starts no later than this one ends, so no pixel lies in none (round(sq) from floor(c - n/2) left
    /// every 13th column of 6.4 px squares out: a 1 px wall or a door's middle there never said; review, 2026-10-27). Where
    /// two overlap by a pixel a wall line there is a wall of both.</summary>
    internal static (int X0, int N) Span(float c, float sq) => ((int)MathF.Floor(c - sq / 2f), Math.Max(1, (int)MathF.Ceiling(sq)));

    /// <summary>Which square of the grid from <paramref name="g"/> a point is in (a square's middle = its own index): a door's
    /// middle is said in exactly one.</summary>
    internal static int SquareOf(float p, float g, float sq) => (int)MathF.Floor((p - g) / sq + 0.5f);

    /// <summary>A room's size by the map's directions, the box round it in meters: "Room, about 39 meters east to west and 50
    /// north to south." — "Corridor, about 19 meters east to west." when it is at most 3 m across and three times as long.</summary>
    internal static string SizeWords(float eastWestM, float northSouthM)
    {
        int ew = Math.Max(1, (int)MathF.Round(eastWestM)), ns = Math.Max(1, (int)MathF.Round(northSouthM));
        float shorter = MathF.Min(eastWestM, northSouthM), longer = MathF.Max(eastWestM, northSouthM);
        if (shorter <= 3f && longer >= 3f * shorter)
            return eastWestM >= northSouthM ? ModWords.Fill("nav.grid.corridor_ew", "Corridor, about {s1} east to west.", ("s1", Meters(ew)))
                                            : ModWords.Fill("nav.grid.corridor_ns", "Corridor, about {s1} north to south.", ("s1", Meters(ns)));
        return ModWords.Fill("nav.grid.room", "Room, about {s1} east to west and {s2} north to south.", ("s1", Meters(ew)), ("s2", ns));
    }

    private static string Meters(int m) => ModWords.Meters(m, "0");

    /// <summary>A 4-connected piece of floor in the square: its samples, its middle (square-local), the sides it runs out
    /// through — a side is OPEN where a floor sample on it has floor just across it (the floor goes on into the next square) —
    /// and whether it is <see cref="WideBlock"/> wide.</summary>
    internal readonly record struct Part(int Count, float Cx, float Cy, bool North, bool East, bool South, bool West, bool Wide);

    /// <summary>One square: n × n samples; its pieces of floor (the biggest first), how many samples are drawn at all, how many
    /// of those lie under the fog, and whether a door is drawn in it.</summary>
    internal sealed record Square(int N, IReadOnlyList<Part> Parts, int Drawn, int Hidden, bool Door);

    /// <summary>The n × n samples from (<paramref name="x0"/>, <paramref name="y0"/>): <paramref name="floor"/> walkable and
    /// shown (a door is floor), <paramref name="drawn"/> anything drawn, <paramref name="hidden"/> under the fog,
    /// <paramref name="door"/> a door. Specks — under max(2, n²/100) samples, open on no side — are dropped.</summary>
    internal static Square Read(int x0, int y0, int n, Func<int, int, bool> floor, Func<int, int, bool> drawn, Func<int, int, bool> hidden, Func<int, int, bool> door)
    {
        var open = new bool[n * n];
        int drawnCount = 0, hiddenCount = 0;
        bool anyDoor = false;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int wx = x0 + x, wy = y0 + y;
                open[y * n + x] = floor(wx, wy);
                if (!drawn(wx, wy)) continue;
                drawnCount++;
                if (hidden(wx, wy)) hiddenCount++;
                if (!anyDoor && door(wx, wy)) anyDoor = true;
            }
        var parts = new List<Part>();
        var seen = new bool[n * n];
        var queue = new Queue<int>();
        var members = new List<int>();
        int speck = Math.Max(2, n * n / 100);
        for (int start = 0; start < open.Length; start++)
        {
            if (!open[start] || seen[start]) continue;
            seen[start] = true; queue.Enqueue(start);
            members.Clear();
            long sx = 0, sy = 0;
            bool north = false, east = false, south = false, west = false;
            while (queue.Count > 0)
            {
                int i = queue.Dequeue(), x = i % n, y = i / n;
                members.Add(i); sx += x; sy += y;
                if (y == 0 && floor(x0 + x, y0 - 1)) north = true;
                if (y == n - 1 && floor(x0 + x, y0 + n)) south = true;
                if (x == 0 && floor(x0 - 1, y0 + y)) west = true;
                if (x == n - 1 && floor(x0 + n, y0 + y)) east = true;
                if (x > 0) Visit(i - 1);
                if (x < n - 1) Visit(i + 1);
                if (y > 0) Visit(i - n);
                if (y < n - 1) Visit(i + n);
            }
            int count = members.Count;
            if (count < speck && !(north || east || south || west)) continue;
            bool wide = Wide(x0, y0, n, members, floor);
            parts.Add(new Part(count, sx / (float)count + 0.5f, sy / (float)count + 0.5f, north, east, south, west, wide));
        }
        parts.Sort((a, b) => b.Count.CompareTo(a.Count));
        return new Square(n, parts, drawnCount, hiddenCount, anyDoor);

        void Visit(int j) { if (open[j] && !seen[j]) { seen[j] = true; queue.Enqueue(j); } }
    }

    /// <summary>The floor joined to the piece within a square round the square holds a block of floor
    /// <see cref="WideBlock"/> of a square across that reaches into the square.</summary>
    private static bool Wide(int x0, int y0, int n, List<int> members, Func<int, int, bool> floor)
    {
        int m = n, w = n + 2 * m, b = Math.Max(1, (int)MathF.Ceiling(WideBlock * n));
        var at = new sbyte[w * w];   // 0 not asked, 1 floor, -1 not
        var mine = new bool[w * w];
        var queue = new Queue<int>();
        foreach (int i in members)
        {
            int j = (i / n + m) * w + i % n + m;
            mine[j] = true; at[j] = 1; queue.Enqueue(j);
        }
        while (queue.Count > 0)
        {
            int j = queue.Dequeue(), x = j % w, y = j / w;
            if (x > 0) Join(j - 1);
            if (x < w - 1) Join(j + 1);
            if (y > 0) Join(j - w);
            if (y < w - 1) Join(j + w);
        }
        // the biggest block of floor ending at each sample (the classic run of squares)
        var run = new int[w * w];
        for (int y = 0; y < w; y++)
            for (int x = 0; x < w; x++)
            {
                int j = y * w + x;
                if (!mine[j]) continue;
                run[j] = x == 0 || y == 0 ? 1 : 1 + Math.Min(run[j - 1], Math.Min(run[j - w], run[j - w - 1]));
                // a b-block ending here spans [x - b + 1, x] × [y - b + 1, y]: over the square ([m, m + n))?
                if (run[j] >= b && x >= m && x - b + 1 < m + n && y >= m && y - b + 1 < m + n) return true;
            }
        return false;

        void Join(int j)
        {
            if (mine[j]) return;
            if (at[j] == 0) at[j] = floor(x0 - m + j % w, y0 - m + j / w) ? (sbyte)1 : (sbyte)-1;
            if (at[j] == 1) { mine[j] = true; queue.Enqueue(j); }
        }
    }

    /// <summary>Most of what is drawn lies under the fog: the cursor does not go there ("Unexplored.").</summary>
    internal static bool Unexplored(Square s) => s.Drawn > 0 && s.Hidden * 2 > s.Drawn;

    /// <summary>Nothing drawn at all: past the map's edge.</summary>
    internal static bool Empty(Square s) => s.Drawn == 0;

    /// <summary>One piece of floor, not narrow: a room's floor (its room is worth naming).</summary>
    internal static bool RoomLike(Square s) => s.Parts.Count == 1 && !Narrow(s.Parts[0]);

    private static bool Narrow(Part p) => !p.Wide;

    private static readonly string[] SideNames = { "north", "east", "south", "west" };

    /// <summary>"Floor." / "Floor, wall north." / "Corridor, north to south." / "Corridor from the north, dead end." / "Floor
    /// west and east, a wall between." / "Floor along the east edge." / "Wall." / "Edge of the map." — the square's floor by
    /// where it leads; where it holds floor, the floor is said first (Haru, 2026-10-27: "I see a lot of walls").</summary>
    internal static string Words(Square s)
    {
        if (s.Parts.Count == 0) return Empty(s) ? ModWords.Get("nav.map.edge_of_the_map", "Edge of the map.") : ModWords.Get("nav.grid.wall", "Wall.");
        if (s.Parts.Count == 1 && !(s.Parts[0].Wide && s.Parts[0].Count < WallShare * s.N * s.N))
        {
            var p = s.Parts[0];
            bool[] sides = { p.North, p.East, p.South, p.West };
            if (!Narrow(p))
            {
                var closed = Enumerable.Range(0, 4).Where(k => !sides[k]).Select(k => Compass.Say(SideNames[k])).ToList();
                return closed.Count switch
                {
                    0 => ModWords.Get("nav.grid.floor", "Floor."),
                    1 => ModWords.Fill("nav.grid.floor_wall", "Floor, wall {s1}.", ("s1", closed[0])),
                    4 => ModWords.Get("nav.grid.walled_in", "Floor, walled in."),
                    _ => ModWords.Fill("nav.grid.floor_walls", "Floor, walls {s1}.", ("s1", And(closed))),
                };
            }
            var ways = Enumerable.Range(0, 4).Where(k => sides[k]).Select(k => Compass.Say(SideNames[k])).ToList();
            return ways.Count switch
            {
                0 => ModWords.Get("nav.grid.walled_in", "Floor, walled in."),
                1 => ModWords.Fill("nav.grid.corridor_from", "Corridor from the {s1}, dead end.", ("s1", ways[0])),
                2 => ModWords.Fill("nav.grid.corridor_to", "Corridor, {s1} to {s2}.", ("s1", ways[0]), ("s2", ways[1])),
                _ => ModWords.Fill("nav.grid.corridor_ways", "Corridor, {s1}.", ("s1", And(ways))),
            };
        }
        // a room's floor at the square's edge, the rest of it wall
        if (s.Parts.Count == 1)
        {
            var (w, corner) = Way(s, s.Parts[0]);
            return w == null ? ModWords.Get("nav.grid.floor_middle", "Floor in the middle, walls round it.")
                 : corner ? ModWords.Fill("nav.grid.floor_corner", "Floor in the {s1} corner.", ("s1", w))
                 : ModWords.Fill("nav.grid.floor_edge", "Floor along the {s1} edge.", ("s1", w));
        }
        // pieces of floor with a wall between them (a thin wall line must never read as one "Floor."): by kind, the biggest
        // first, each way once
        var named = new List<(bool Corridor, string Way)>();
        foreach (var p in s.Parts)
        {
            var e = (Narrow(p), Way(s, p).Wind ?? ModWords.Get("nav.grid.in_the_middle", "in the middle"));
            if (!named.Contains(e)) named.Add(e);
        }
        string text = string.Join(", ", named.GroupBy(e => e.Corridor).Select(g => g.Key
            ? ModWords.Fill("nav.grid.corridor_part", "corridor {s1}", ("s1", And(g.Select(e => e.Way).ToList())))
            : ModWords.Fill("nav.grid.floor_part", "floor {s1}", ("s1", And(g.Select(e => e.Way).ToList())))));
        string between = named.Count == 1 ? ModWords.Get("nav.grid.split", "split by a wall")
                       : s.Parts.Count == 2 ? ModWords.Get("nav.grid.wall_between", "a wall between") : ModWords.Get("nav.grid.walls_between", "walls between");
        return ModWords.Fill("nav.grid.pieces", "{s1}, {s2}.", ("s1", $"{char.ToUpperInvariant(text[0])}{text[1..]}"), ("s2", between));
    }

    /// <summary>Where a piece lies in its square: "north east" (Corner: a diagonal), or null "in the middle" within an eighth of the
    /// square of it.</summary>
    private static (string? Wind, bool Corner) Way(Square s, Part p)
    {
        float mid = s.N / 2f, dx = p.Cx - mid, dy = p.Cy - mid;
        if (dx * dx + dy * dy < s.N * s.N / 64f) return (null, false);
        float bearing = ((MathF.Atan2(dx, -dy) * 180f / MathF.PI) % 360f + 360f) % 360f;   // the drawing's y runs south
        return (Compass.Toward(dx, dy), (int)MathF.Round(bearing / 45f) % 8 % 2 == 1);
    }

    private static string And(List<string> words) => words.Count < 2 ? string.Join("", words)
        : $"{string.Join(", ", words.Take(words.Count - 1))}{ModWords.Get("nav.fn.and", " and ")}{words[^1]}";
}
