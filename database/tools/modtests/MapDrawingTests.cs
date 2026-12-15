using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// The game's map drawing under the map-screen cursor (plan 2026-10-27 item 3): its colours, and the walk over it.
public class MapDrawingTests
{
    [Theory]
    [InlineData(0, 0, 0, 255, MapDrawing.Floor)]      // black: floor
    [InlineData(230, 230, 230, 255, MapDrawing.Line)] // white: a wall or a stair stripe
    [InlineData(230, 230, 0, 255, MapDrawing.Door)]   // yellow: a door
    [InlineData(0, 0, 0, 40, MapDrawing.Outside)]     // nothing drawn
    [InlineData(60, 60, 60, 255, MapDrawing.Floor)]   // a wall's dark anti-aliased edge stays floor
    [InlineData(160, 160, 160, 255, MapDrawing.Line)] // its light edge is the line
    public void Classify(int r, int g, int b, int a, byte want) => Assert.Equal(want, MapDrawing.Classify(r, g, b, a));

    // 20 x 10: floor, a wall at x = 10 with a door at y = 5 and 6
    private static MapDrawing Room()
    {
        var c = new byte[20 * 10];
        for (int y = 0; y < 10; y++)
            for (int x = 0; x < 20; x++)
                c[y * 20 + x] = x == 10 ? (y is 5 or 6 ? MapDrawing.Door : MapDrawing.Line) : MapDrawing.Floor;
        return MapDrawing.FromClasses(20, 10, c);
    }

    private static Func<int, int, bool> OpenOn(MapDrawing d) => (x, y) => d.At(x, y) is MapDrawing.Floor or MapDrawing.Door;

    [Fact]
    public void Walk_StopsBeforeTheWall()
    {
        var d = Room();
        var w = MapDrawing.Walk(5.5f, 2.5f, 1f, 0f, 8f, OpenOn(d), d);
        Assert.True(w.X < 10f && w.X > 9f, $"stopped at {w.X}");
        Assert.False(w.Door);
    }

    [Fact]
    public void Walk_ThroughTheDoor_SaysSo()
    {
        var d = Room();
        var w = MapDrawing.Walk(5.5f, 5.5f, 1f, 0f, 8f, OpenOn(d), d);
        Assert.Equal(13.5f, w.X, 2);
        Assert.True(w.Door);
    }

    [Fact]
    public void Walk_NoCornerSqueeze()
    {
        // a diagonal through the corner where two line pixels meet is shut
        var c = new byte[4 * 4];
        Array.Fill(c, MapDrawing.Floor);
        c[1 * 4 + 2] = MapDrawing.Line;   // (2, 1)
        c[2 * 4 + 1] = MapDrawing.Line;   // (1, 2)
        var d = MapDrawing.FromClasses(4, 4, c);
        var w = MapDrawing.Walk(1.5f, 1.5f, 0.7071f, 0.7071f, 2f, OpenOn(d), d);
        Assert.True(w.Moved < 1f, $"moved {w.Moved}");
    }

    [Fact]
    public void Walk_NeverEndsInAWallLine()
    {
        // floor x 0..9, a line x 10..13 the walk map calls ground (a door alcove's wall: live, the Castle Gate, 2026-10-27),
        // outside past it: a meter east from x 8 must stop on the floor, not inside the line
        var c = new byte[20 * 3];
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 20; x++)
                c[y * 20 + x] = x < 10 ? MapDrawing.Floor : x < 14 ? MapDrawing.Line : MapDrawing.Outside;
        var d = MapDrawing.FromClasses(20, 3, c);
        var w = MapDrawing.Walk(8.5f, 1.5f, 1f, 0f, 6.4f, (x, y) => d.At(x, y) != MapDrawing.Outside, d);
        Assert.True(w.X < 10f, $"ended at {w.X}");
    }

    [Fact]
    public void Walk_AcrossStairStripes()
    {
        // white stripes with black slots between (a flight of stairs): a meter's walk reaches the next slot
        var c = new byte[30 * 3];
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 30; x++)
                c[y * 30 + x] = x % 4 == 0 ? MapDrawing.Floor : MapDrawing.Line;
        var d = MapDrawing.FromClasses(30, 3, c);
        var w = MapDrawing.Walk(0.5f, 1.5f, 1f, 0f, 6.4f, (x, y) => true, d);
        Assert.Equal(MapDrawing.Floor, d.At((int)w.X, 1));
        Assert.True(w.Moved >= 3f, $"moved {w.Moved}");
    }

    [Fact]
    public void Walk_OffAStair_FromALine()
    {
        // starting ON a line (Joker on a stair): it may end on one
        var c = new byte[10 * 3];
        Array.Fill(c, MapDrawing.Line);
        var d = MapDrawing.FromClasses(10, 3, c);
        var w = MapDrawing.Walk(1.5f, 1.5f, 1f, 0f, 5f, (x, y) => true, d);
        Assert.True(w.Moved >= 4.9f);
    }

    [Fact]
    public void RoomAt_FindsTheRoomAndItsDoor_ThroughLandsInTheNext()
    {
        var d = Room();   // two rooms x 0..9 and 11..19, a wall at x 10 with a door at y 5
        Func<int, int, bool> floor = (x, y) => d.At(x, y) == MapDrawing.Floor;
        var room = d.RoomAt(3, 3, floor, 10000, out var pixels)!;
        Assert.Equal(100, room.Count);   // 10 x 10
        Assert.Equal(0, room.MinX); Assert.Equal(9, room.MaxX);
        var door = Assert.Single(room.Doors);
        Assert.True(door.OutX > 0.9f, $"way out {door.OutX}, {door.OutY}");   // east
        var to = d.Through(door, floor, pixels, 20f);
        Assert.NotNull(to);
        Assert.True(to!.Value.X > 10.5f && to.Value.X < 12f, $"landed at {to.Value.X}");
    }

    [Fact]
    public void DoorShorterThanItsGap_ClosesTheGap()
    {
        // a wall at y = 5 with a gap x 4..15; the door bar is x 7..12 only (the drawings leave floor beside the bar: 151_2,
        // 2026-10-27) — the room above must not leak into the room below beside the door
        var c = new byte[20 * 11];
        for (int y = 0; y < 11; y++)
            for (int x = 0; x < 20; x++)
                c[y * 20 + x] = y != 5 ? MapDrawing.Floor : x is >= 7 and <= 12 ? MapDrawing.Door : x is >= 4 and <= 15 ? MapDrawing.Floor : MapDrawing.Line;
        var d = MapDrawing.FromClasses(20, 11, c);
        d.CloseDoorways();
        Assert.Equal(MapDrawing.Door, d.At(4, 5));
        Assert.Equal(MapDrawing.Door, d.At(15, 5));
        var room = d.RoomAt(10, 2, (x, y) => d.At(x, y) == MapDrawing.Floor, 10000, out _)!;
        Assert.Equal(100, room.Count);   // rows 0..4 only
    }

    [Fact]
    public void DoorInOpenFloor_IsLeftAlone()
    {
        // a door bar with floor on and on beside it (no wall within reach): not stretched
        var c = new byte[40 * 3];
        Array.Fill(c, MapDrawing.Floor);
        for (int x = 18; x <= 21; x++) c[1 * 40 + x] = MapDrawing.Door;
        var d = MapDrawing.FromClasses(40, 3, c);
        d.CloseDoorways();
        Assert.Equal(MapDrawing.Floor, d.At(10, 1));
        Assert.Equal(MapDrawing.Floor, d.At(17, 1));
    }

    [Fact]
    public void RealSheet_CentralHall2F_RoomsEndAtTheirDoors()
    {
        // Kamoshida's Central Hall 2F (sheet 151_2 floor 1), where Joker stands outside the safe room (747, 650): the first build
        // flooded 43,000 px through the gaps beside the doors and found no door leading anywhere (live, 2026-10-27)
        string path = @"D:\P5R_Extracted\BASE\FIELD\PANEL\ROADMAP\RMAP_151_2_1.DDS";
        if (!File.Exists(path)) return;
        var d = MapDrawing.FromDds(File.ReadAllBytes(path))!;
        Func<int, int, bool> floor = (x, y) => d.At(x, y) == MapDrawing.Floor;
        var room = d.RoomAt(747, 650, floor, 400_000, out var pixels)!;
        Assert.True(room.Count < 30000, $"room {room.Count} px");
        Assert.Contains(room.Doors, w => d.Through(w, floor, pixels, 40f) != null);
    }

    [Fact]
    public void Decode_RealSheet_MatchesItsColours()
    {
        // the Castle Gate's drawing (1024 x 1024): PIL counts floor ~35,600 px, lines ~14,700 px, doors ~550 px (2026-10-27)
        string path = @"D:\P5R_Extracted\BASE\FIELD\PANEL\ROADMAP\RMAP_151_1_0.DDS";
        if (!File.Exists(path)) return;
        var d = MapDrawing.FromDds(File.ReadAllBytes(path))!;
        Assert.Equal(1024, d.Width);
        int floor = 0, line = 0, door = 0;
        for (int y = 0; y < d.Height; y++)
            for (int x = 0; x < d.Width; x++)
                switch (d.At(x, y)) { case MapDrawing.Floor: floor++; break; case MapDrawing.Line: line++; break; case MapDrawing.Door: door++; break; }
        Assert.InRange(floor, 30000, 42000);
        Assert.InRange(line, 11000, 19000);
        Assert.InRange(door, 300, 900);
    }
}
