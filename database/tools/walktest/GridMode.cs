using p5r.accessibility.Components.Navigation;

// walktest <dir> --grid <sheet_floor> [x y] [extracted root] : THE MAP GRID over one drawing (plan 2026-10-27-map-grid; MapGrid)
// — every square as one character, so the words can be checked against the drawing without the game:
//   .  "Floor."            +  "Floor, wall(s) …"     o  "Floor, walled in."
//   |  corridor north to south    -  east to west    L  a bend    T  three ways    X  four    e  a dead end
//   w  "Floor west and east, a wall between." (pieces of floor with walls between)   s  "Floor along the east edge." (a
//      room's floor at the square's edge, the rest wall)     #  "Wall."     (space) "Edge of the map."
//   D  a drawn door's middle in the square (over the letter: MapDrawing.DoorMiddles, one square a door)
// Squares as MapScreen cuts them (MapGrid.SquareMeters over the drawn extent), from the point (x, y) in pixels (the drawn
// box's corner when not given, MapGrid.Origin: the game's grid); the lines are walls (no walk map: the stairs read as walls). WT_GRIDWORDS=1 also prints
// each square's words.
internal static class GridMode
{
    internal static void Run(string sheet, float? ox, float? oy, string root)
    {
        string file = Path.Combine(root, "BASE", "FIELD", "PANEL", "ROADMAP", $"RMAP_{sheet}.DDS");
        var d = MapDrawing.FromDds(File.ReadAllBytes(file));
        if (d == null || d.DrawnBounds() is not { } bb) { Console.WriteLine("no drawing"); return; }
        const float cm = 15.627f;
        int meters = MapGrid.SquareMeters((Math.Max(bb.MaxX - bb.MinX, bb.MaxY - bb.MinY) + 1) * cm);
        float sq = meters * 100f / cm;
        var (gx, gy) = MapGrid.Origin(bb.MinX, bb.MinY, sq);
        (gx, gy) = (ox ?? gx, oy ?? gy);
        int i0 = (int)MathF.Floor((bb.MinX - gx) / sq), i1 = (int)MathF.Ceiling((bb.MaxX - gx) / sq);
        int j0 = (int)MathF.Floor((bb.MinY - gy) / sq), j1 = (int)MathF.Ceiling((bb.MaxY - gy) / sq);
        Console.WriteLine($"{sheet}: {d.Width}x{d.Height}, drawn {bb.MinX}..{bb.MaxX} x {bb.MinY}..{bb.MaxY}, squares of {meters} m ({sq:F1} px), " +
                          $"{i1 - i0 + 1} x {j1 - j0 + 1}, origin ({gx:F0}, {gy:F0})");
        bool words = Environment.GetEnvironmentVariable("WT_GRIDWORDS") == "1";
        Func<int, int, bool> floor = (x, y) => d.At(x, y) is MapDrawing.Floor or MapDrawing.Door;
        var lines = new List<string>();
        for (int j = j0; j <= j1; j++)
        {
            var row = new System.Text.StringBuilder();
            for (int i = i0; i <= i1; i++)
            {
                float cx = gx + i * sq, cy = gy + j * sq;
                var (x0, n) = MapGrid.Span(cx, sq);   // as MapScreen.ReadSquare / DoorsIn
                int y0 = MapGrid.Span(cy, sq).X0;
                var s = MapGrid.Read(x0, y0, n, floor, (x, y) => d.At(x, y) != MapDrawing.Outside, (x, y) => false, (x, y) => false);
                s = s with { Door = d.DoorMiddles().Any(m => MapGrid.SquareOf(m.X, gx, sq) == i && MapGrid.SquareOf(m.Y, gy, sq) == j) };
                string w = MapGrid.Words(s);
                row.Append(s.Door ? 'D' : Code(w));
                if (words && !MapGrid.Empty(s)) lines.Add($"  ({i - i0},{j - j0}) at ({cx:F0},{cy:F0}): {w}{(s.Door ? " Door." : "")}");
            }
            Console.WriteLine($"{j - j0,3} {row}");
        }
        foreach (var l in lines) Console.WriteLine(l);
    }

    private static char Code(string w) => w switch
    {
        "Floor." => '.',
        "Floor, walled in." => 'o',
        "Wall." => '#',
        "Edge of the map." => ' ',
        _ when w.StartsWith("Floor, wall") => '+',
        _ when w.EndsWith("between.") || w.EndsWith("split by a wall.") => 'w',
        _ when w.StartsWith("Floor along") || w.StartsWith("Floor in the") => 's',
        _ when w.Contains("dead end") => 'e',
        _ when w.StartsWith("Corridor, north to south") => '|',
        _ when w.StartsWith("Corridor, east to west") => '-',
        _ when w.StartsWith("Corridor, ") && w.Contains(" to ") => 'L',
        _ when w.StartsWith("Corridor, ") && w.Split(',').Length >= 4 || w.Contains("north, east, south and west") => 'X',
        _ when w.StartsWith("Corridor, ") => 'T',
        _ => '?',
    };
}
