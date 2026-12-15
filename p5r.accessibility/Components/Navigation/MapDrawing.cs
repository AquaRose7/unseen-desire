namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE GAME'S MAP DRAWING of one floor of a minimap sheet — <c>BASE\FIELD\PANEL\ROADMAP\RMAP_&lt;sheet&gt;_&lt;floor&gt;.DDS</c>
/// (DXT5, 256 – 2048 px; one pixel = 15.627 cm, north up: RE_FINDINGS §64a): black FLOOR, white LINES (the walls, and the
/// stripes a flight of stairs is drawn with), yellow DOORS, nothing outside. The map screen (M in a Palace) draws exactly this
/// (screenshot 2465 against the decoded sheet, 2026-10-27), so the map-screen cursor goes over it (<see cref="MapScreen"/>).
/// Pure: the decode and the per-pixel class only.
/// </summary>
internal sealed class MapDrawing
{
    internal const byte Outside = 0, Floor = 1, Line = 2, Door = 3;

    internal readonly int Width, Height;
    private readonly byte[] _class;

    private MapDrawing(int w, int h, byte[] cls) { (Width, Height, _class) = (w, h, cls); }

    /// <summary>The class of a pixel; outside the sheet = <see cref="Outside"/>.</summary>
    internal byte At(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height ? _class[y * Width + x] : Outside;

    /// <summary>The box round everything drawn (the map grid's square size comes from its longest side), or null.</summary>
    internal (int MinX, int MinY, int MaxX, int MaxY)? DrawnBounds()
    {
        int x0 = Width, y0 = Height, x1 = -1, y1 = -1;
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                if (_class[y * Width + x] != Outside) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        return x1 < 0 ? null : (x0, y0, x1, y1);
    }

    /// <summary>A drawing from its DDS file's bytes (DXT5 only — every RMAP drawing is), or null.</summary>
    internal static MapDrawing? FromDds(byte[] dds)
    {
        if (dds.Length < 128 || dds[0] != 'D' || dds[1] != 'D' || dds[2] != 'S' || dds[3] != ' ') return null;
        int h = BitConverter.ToInt32(dds, 12), w = BitConverter.ToInt32(dds, 16);
        if (dds[84] != 'D' || dds[85] != 'X' || dds[86] != 'T' || dds[87] != '5') return null;
        if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || (w & 3) != 0 || (h & 3) != 0) return null;
        int bw = w / 4, bh = h / 4;
        if (dds.Length < 128 + bw * bh * 16) return null;
        var cls = new byte[w * h];
        Span<byte> alpha = stackalloc byte[8];
        Span<int> r = stackalloc int[4], g = stackalloc int[4], b = stackalloc int[4];
        for (int by = 0; by < bh; by++)
            for (int bx = 0; bx < bw; bx++)
            {
                int o = 128 + (by * bw + bx) * 16;
                byte a0 = dds[o], a1 = dds[o + 1];
                alpha[0] = a0; alpha[1] = a1;
                if (a0 > a1) for (int k = 1; k < 7; k++) alpha[k + 1] = (byte)(((7 - k) * a0 + k * a1) / 7);
                else { for (int k = 1; k < 5; k++) alpha[k + 1] = (byte)(((5 - k) * a0 + k * a1) / 5); alpha[6] = 0; alpha[7] = 255; }
                ulong ai = 0;
                for (int k = 0; k < 6; k++) ai |= (ulong)dds[o + 2 + k] << (8 * k);
                ushort c0 = (ushort)(dds[o + 8] | dds[o + 9] << 8), c1 = (ushort)(dds[o + 10] | dds[o + 11] << 8);
                Rgb(c0, out r[0], out g[0], out b[0]);
                Rgb(c1, out r[1], out g[1], out b[1]);
                r[2] = (2 * r[0] + r[1]) / 3; g[2] = (2 * g[0] + g[1]) / 3; b[2] = (2 * b[0] + b[1]) / 3;
                r[3] = (r[0] + 2 * r[1]) / 3; g[3] = (g[0] + 2 * g[1]) / 3; b[3] = (b[0] + 2 * b[1]) / 3;
                uint ci = (uint)(dds[o + 12] | dds[o + 13] << 8 | dds[o + 14] << 16 | dds[o + 15] << 24);
                for (int p = 0; p < 16; p++)
                {
                    int a = alpha[(int)(ai >> (3 * p) & 7)], c = (int)(ci >> (2 * p) & 3);
                    cls[(by * 4 + p / 4) * w + bx * 4 + p % 4] = Classify(r[c], g[c], b[c], a);
                }
            }
        var drawing = new MapDrawing(w, h, cls);
        drawing.CloseDoorways();
        return drawing;
    }

    private static void Rgb(ushort c, out int r, out int g, out int b)
    {
        r = (c >> 11 & 31) * 255 / 31; g = (c >> 5 & 63) * 255 / 63; b = (c & 31) * 255 / 31;
    }

    /// <summary>A pixel's class: under 96 alpha nothing is drawn; yellow = a door; dark = floor; light = a line (the edges of
    /// the walls are anti-aliased: the middle grey splits them at a luminance of 110).</summary>
    internal static byte Classify(int r, int g, int b, int a)
    {
        if (a < 96) return Outside;
        if (r > 150 && g > 150 && b < 90) return Door;
        return (r * 3 + g * 6 + b) / 10 < 110 ? Floor : Line;
    }

    /// <param name="Moved">How far it went (pixels).</param>
    /// <param name="Door">A door pixel was crossed on the way.</param>
    internal readonly record struct WalkResult(float X, float Y, float Moved, bool Door);

    /// <summary>From (<paramref name="x"/>, <paramref name="y"/>) toward the unit way (<paramref name="dx"/>, <paramref name="dy"/>)
    /// up to <paramref name="len"/> pixels, half a pixel at a time, stopping before the first pixel <paramref name="passable"/>
    /// refuses (the start's own pixel is never asked: the cursor may stand on a line — a stair, Joker against a wall). It never
    /// ENDS inside a line it walked into: back to the last floor or door pixel — a door alcove's wall the walk map calls ground
    /// held the cursor inside the wall (the Castle Gate, 2026-10-27); a stair's stripes are crossed slot to slot.</summary>
    internal static WalkResult Walk(float x, float y, float dx, float dy, float len, Func<int, int, bool> passable, MapDrawing d)
    {
        float moved = 0f;
        bool door = false;
        int lastX = (int)MathF.Floor(x), lastY = (int)MathF.Floor(y);
        bool fromLine = d.At(lastX, lastY) == Line;
        (float X, float Y, float Moved, bool Door) good = (x, y, 0f, false);   // the last point off the lines
        while (moved < len)
        {
            float step = MathF.Min(0.5f, len - moved);
            float nx = x + dx * step, ny = y + dy * step;
            int ix = (int)MathF.Floor(nx), iy = (int)MathF.Floor(ny);
            if (ix != lastX || iy != lastY)
            {
                // a diagonal pixel step needs one of its two straight neighbours (no squeezing through a corner of a line)
                if (ix != lastX && iy != lastY && !passable(ix, lastY) && !passable(lastX, iy)) break;
                if (!passable(ix, iy)) break;
                if (d.At(ix, iy) == Door) door = true;
                (lastX, lastY) = (ix, iy);
            }
            (x, y) = (nx, ny);
            moved += step;
            if (d.At(lastX, lastY) != Line) good = (x, y, moved, door);
        }
        if (!fromLine && d.At(lastX, lastY) == Line) return new WalkResult(good.X, good.Y, good.Moved, good.Door);
        return new WalkResult(x, y, moved, door);
    }

    /// <summary>A ROOM of the drawing: the pixels <paramref name="inside"/> lets through, connected (4 ways) to the start — the
    /// drawing's walls and doors bound it — and the DOORS in its edge, each a cluster of door pixels with its middle and the way
    /// out through it (from the room into the door).</summary>
    internal sealed record Room(int Count, int MinX, int MinY, int MaxX, int MaxY, float CenterX, float CenterY, List<DoorWay> Doors, bool Capped);
    internal sealed record DoorWay(float X, float Y, float OutX, float OutY, int Pixels);

    private static readonly int[] Dx4 = { 1, -1, 0, 0 }, Dy4 = { 0, 0, 1, -1 };   // the four neighbours (no array a pixel)

    /// <summary>The room around (<paramref name="x"/>, <paramref name="y"/>), at most <paramref name="max"/> pixels (Capped past it),
    /// and the set of its pixels (index y × Width + x).</summary>
    internal Room? RoomAt(int x, int y, Func<int, int, bool> inside, int max, out HashSet<int> pixels)
    {
        pixels = new HashSet<int>();
        if (!inside(x, y)) return null;
        var queue = new Queue<int>();
        var doorPx = new Dictionary<int, (int sx, int sy)>();   // door pixel -> the room pixel beside it
        int start = y * Width + x;
        pixels.Add(start); queue.Enqueue(start);
        int minX = x, maxX = x, minY = y, maxY = y;
        long sx = 0, sy = 0;
        bool capped = false;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(), px = i % Width, py = i / Width;
            sx += px; sy += py;
            minX = Math.Min(minX, px); maxX = Math.Max(maxX, px); minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
            for (int k = 0; k < 4; k++)
            {
                int nx = px + Dx4[k], ny = py + Dy4[k];
                if ((uint)nx >= (uint)Width || (uint)ny >= (uint)Height) continue;
                int n = ny * Width + nx;
                if (pixels.Contains(n)) continue;
                if (At(nx, ny) == Door) { doorPx.TryAdd(n, (px, py)); continue; }
                if (!inside(nx, ny)) continue;
                if (pixels.Count >= max) { capped = true; continue; }
                pixels.Add(n); queue.Enqueue(n);
            }
        }
        // the door pixels in clusters (8 ways, through door pixels only); each cluster's way out = from its room-side neighbours in
        var doors = new List<DoorWay>();
        var seen = new HashSet<int>();
        foreach (int d0 in doorPx.Keys)
        {
            if (!seen.Add(d0)) continue;
            var stack = new Stack<int>(); stack.Push(d0);
            long cx = 0, cy = 0, ox = 0, oy = 0; int n = 0, edge = 0;
            while (stack.Count > 0)
            {
                int i = stack.Pop(), px = i % Width, py = i / Width;
                cx += px; cy += py; n++;
                if (doorPx.TryGetValue(i, out var s)) { ox += px - s.sx; oy += py - s.sy; edge++; }
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int qx = px + dx, qy = py + dy;
                        if ((dx == 0 && dy == 0) || (uint)qx >= (uint)Width || (uint)qy >= (uint)Height || At(qx, qy) != Door) continue;
                        int q = qy * Width + qx;
                        if (seen.Add(q)) stack.Push(q);
                    }
            }
            float len = MathF.Sqrt(ox * ox + oy * oy);
            if (len > 0 && n >= 2) doors.Add(new DoorWay(cx / (float)n + 0.5f, cy / (float)n + 0.5f, ox / len, oy / len, n));
        }
        int count = pixels.Count;
        return new Room(count, minX, minY, maxX, maxY, sx / (float)count + 0.5f, sy / (float)count + 0.5f, doors, capped);
    }

    /// <summary>Through a door: from its middle on along its way out until a pixel <paramref name="inside"/> lets through that the
    /// room left behind does not hold (at most <paramref name="reach"/> pixels), or null.</summary>
    internal (float X, float Y)? Through(DoorWay door, Func<int, int, bool> inside, HashSet<int> room, float reach)
    {
        for (float t = 0; t <= reach; t += 0.5f)
        {
            float x = door.X + door.OutX * t, y = door.Y + door.OutY * t;
            int ix = (int)MathF.Floor(x), iy = (int)MathF.Floor(y);
            if (At(ix, iy) != Door && inside(ix, iy) && !room.Contains(iy * Width + ix)) return (x, y);
        }
        return null;
    }

    private const int DoorReach = 10;   // pixels (1.6 m) a door bar is stretched along its wall gap

    /// <summary>The drawings leave floor BESIDE a door bar — the bar is shorter than the gap in the wall (Kamoshida's Central Hall
    /// 2F, 2026-10-27: the safe room's door, 4 – 5 px of floor each side), so every room leaked into the next round its door.
    /// Each bar is stretched along its long side over floor until it meets a wall on that side; a side that meets none within
    /// <see cref="DoorReach"/> is left as it was.</summary>
    internal void CloseDoorways()
    {
        _doorMiddles = null;
        var seen = new bool[Width * Height];
        var add = new List<int>();
        for (int i = 0; i < _class.Length; i++)
        {
            if (_class[i] != Door || seen[i]) continue;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            var stack = new Stack<int>(); stack.Push(i); seen[i] = true;
            while (stack.Count > 0)
            {
                int p = stack.Pop(), px = p % Width, py = p / Width;
                x0 = Math.Min(x0, px); x1 = Math.Max(x1, px); y0 = Math.Min(y0, py); y1 = Math.Max(y1, py);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int qx = px + dx, qy = py + dy;
                        if ((uint)qx >= (uint)Width || (uint)qy >= (uint)Height) continue;
                        int q = qy * Width + qx;
                        if (!seen[q] && _class[q] == Door) { seen[q] = true; stack.Push(q); }
                    }
            }
            bool across = x1 - x0 >= y1 - y0;   // the bar lies along x
            int from = across ? y0 : x0, to = across ? y1 : x1;
            foreach (int dir in new[] { -1, 1 })
            {
                add.Clear();
                bool wall = true;
                for (int k = from; k <= to && wall; k++)
                {
                    int run = 0;
                    for (int s = 1; ; s++)
                    {
                        int x = across ? (dir < 0 ? x0 : x1) + dir * s : k, y = across ? k : (dir < 0 ? y0 : y1) + dir * s;
                        byte c = At(x, y);
                        if (c is Line or Outside) break;   // met the wall's end (or the drawing's edge)
                        if (c == Door) break;
                        if (++run > DoorReach) { wall = false; break; }
                        add.Add(y * Width + x);
                    }
                }
                if (wall) foreach (int p in add) _class[p] = Door;
            }
        }
    }

    private List<(float X, float Y)>? _doorMiddles;

    /// <summary>The middle of every door the drawing draws (a cluster of door pixels, 8 ways; pixel centres): the map grid says
    /// a door in the one square holding its middle — the Castle Gate's three wide front doors read "Door." in nine squares
    /// running (live, 2026-10-27).</summary>
    internal IReadOnlyList<(float X, float Y)> DoorMiddles()
    {
        if (_doorMiddles != null) return _doorMiddles;
        var list = new List<(float X, float Y)>();
        var seen = new bool[Width * Height];
        var stack = new Stack<int>();
        for (int i = 0; i < _class.Length; i++)
        {
            if (_class[i] != Door || seen[i]) continue;
            long sx = 0, sy = 0; int n = 0;
            stack.Push(i); seen[i] = true;
            while (stack.Count > 0)
            {
                int p = stack.Pop(), px = p % Width, py = p / Width;
                sx += px; sy += py; n++;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int qx = px + dx, qy = py + dy;
                        if ((uint)qx >= (uint)Width || (uint)qy >= (uint)Height) continue;
                        int q = qy * Width + qx;
                        if (!seen[q] && _class[q] == Door) { seen[q] = true; stack.Push(q); }
                    }
            }
            list.Add((sx / (float)n + 0.5f, sy / (float)n + 0.5f));
        }
        return _doorMiddles = list;
    }

    /// <summary>A drawing from a class grid (tests).</summary>
    internal static MapDrawing FromClasses(int w, int h, byte[] cls) => new(w, h, cls);
}
