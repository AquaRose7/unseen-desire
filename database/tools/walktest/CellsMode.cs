using p5r.accessibility.Components.Navigation;

// walktest <dir> --cells 151 4 x z radius : every walk-map cell within radius of (x, z) — its surfaces' heights, "o" open / "x" closed,
// and which neighbour layer a step from each reaches (east, south) — to see why two pieces of ground that touch stay apart.
internal static class CellsMode
{
    internal static void Run(string[] a)
    {
        var map = WalkMap.For(int.Parse(a[2]), int.Parse(a[3]))!;
        // with two more numbers (ylo yhi): a character grid instead, north up — o open, u open but at an edge, x closed, space none
        Console.WriteLine(a.Length > 8 ? map.CellGrid(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]), float.Parse(a[7]), float.Parse(a[8]))
                                       : map.CellDump(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6])));
    }
}

namespace p5r.accessibility.Components.Navigation
{
    internal sealed partial class WalkMap
    {
        internal string CellDump(float x, float z, float radius)
        {
            var sb = new System.Text.StringBuilder();
            int r = (int)(radius / _cell), ci = CellX(x), cj = CellZ(z);
            for (int j = cj - r; j <= cj + r; j++)
                for (int i = ci - r; i <= ci + r; i++)
                {
                    if (i < 0 || j < 0 || i >= _w || j >= _h || _heights[j * _w + i] is not { } hs) continue;
                    float cx = _x0 + (i + 0.5f) * _cell, cz = _z0 + (j + 0.5f) * _cell;
                    var parts = hs.Select((y, l) => $"{y:F0}{(_open[j * _w + i]![l] ? "o" : "x")}{(_safe[j * _w + i]![l] ? "" : "u")}"
                                                   + $"(E{Neighbour(i + 1, j, y)} S{Neighbour(i, j + 1, y)})");
                    sb.AppendLine($"({cx:F0}, {cz:F0}) {string.Join(" ", parts)}");
                }
            return sb.ToString();
        }

        internal string CellGrid(float x, float z, float radius, float ylo, float yhi)
        {
            var sb = new System.Text.StringBuilder();
            int r = (int)(radius / _cell), ci = CellX(x), cj = CellZ(z);
            sb.AppendLine($"x {_x0 + (ci - r + 0.5f) * _cell:F0} .. {_x0 + (ci + r + 0.5f) * _cell:F0} (west to east), z {_z0 + (cj - r + 0.5f) * _cell:F0} (top) .. {_z0 + (cj + r + 0.5f) * _cell:F0}");
            for (int j = cj - r; j <= cj + r; j++)
            {
                for (int i = ci - r; i <= ci + r; i++)
                {
                    char c = ' ';
                    if (i >= 0 && j >= 0 && i < _w && j < _h && _heights[j * _w + i] is { } hs)
                        for (int l = 0; l < hs.Length; l++)
                            if (hs[l] >= ylo && hs[l] < yhi) { c = !_open[j * _w + i]![l] ? 'x' : _safe[j * _w + i]![l] ? 'o' : 'u'; break; }
                    sb.Append(c);
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
