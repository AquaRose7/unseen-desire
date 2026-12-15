using p5r.accessibility.Components.Navigation;

// walktest <dir> --drawing [filter] [extracted root] : THE MAP SCREEN'S DRAWINGS (plan 2026-10-27 item 3; MapDrawing). Every
// Palace / Mementos sheet floor (BASE\FIELD\PANEL\ROADMAP\RMAP_15x_*.DDS): its ROOMS (floor bounded by walls and doors, as
// MapScreen's Shift reads them) and DOORS — how many doors lead into another room (Through lands), how many sit inside one
// room (the room leaks round them), how big the rooms are. WT_ROOMDUMP=<sheet_floor> prints that drawing's rooms.
internal static class DrawingMode
{
    internal static void Run(string filter, string root)
    {
        string dir = Path.Combine(root, "BASE", "FIELD", "PANEL", "ROADMAP");
        int sheets = 0, rooms = 0, doors = 0, through = 0, inside = 0, large = 0;
        string dump = Environment.GetEnvironmentVariable("WT_ROOMDUMP") ?? "";
        foreach (string file in Directory.GetFiles(dir, "RMAP_15*.DDS").OrderBy(f => f))
        {
            string name = Path.GetFileNameWithoutExtension(file)[5..];
            if (!name.Contains(filter)) continue;
            var d = MapDrawing.FromDds(File.ReadAllBytes(file));
            if (d == null) continue;
            sheets++;
            Func<int, int, bool> floor = (x, y) => d.At(x, y) == MapDrawing.Floor;
            var done = new HashSet<int>();
            int sRooms = 0, sDoors = 0, sThrough = 0, sInside = 0, sLarge = 0, biggest = 0;
            for (int y = 0; y < d.Height; y += 2)
                for (int x = 0; x < d.Width; x += 2)
                {
                    if (!floor(x, y) || done.Contains(y * d.Width + x)) continue;
                    var room = d.RoomAt(x, y, floor, 2_000_000, out var px);
                    if (room == null) continue;
                    done.UnionWith(px);
                    if (room.Count < 64) continue;   // a speck: a slot of a stair, anti-aliasing
                    sRooms++;
                    float m2 = room.Count * 0.15627f * 0.15627f;
                    if (m2 > 1500f) sLarge++;
                    biggest = Math.Max(biggest, room.Count);
                    foreach (var w in room.Doors)
                    {
                        sDoors++;
                        if (d.Through(w, floor, px, 40f) != null) sThrough++;
                        else if (w.Pixels > 0) sInside++;
                    }
                    if (name == dump)
                        Console.WriteLine($"  room at ({x}, {y}): {m2:F0} m2, box {room.MinX}..{room.MaxX} x {room.MinY}..{room.MaxY}, doors " +
                                          string.Join(" ", room.Doors.Select(w => $"({w.X:F0},{w.Y:F0} out {w.OutX:F1},{w.OutY:F1} {(d.Through(w, floor, px, 40f) != null ? "->" : "x")})")));
                }
            Console.WriteLine($"{name}: {d.Width}x{d.Height}, rooms {sRooms} (over 1500 m2: {sLarge}, biggest {biggest * 0.0244f:F0} m2), doors {sDoors}: lead on {sThrough}, dead {sDoors - sThrough}");
            rooms += sRooms; doors += sDoors; through += sThrough; inside += sInside; large += sLarge;
        }
        Console.WriteLine($"TOTAL sheet floors {sheets}, rooms {rooms} (over 1500 m2: {large}), doors {doors}: lead on {through} ({100.0 * through / Math.Max(doors, 1):F0} %), dead {doors - through}");
    }
}
