using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// The map grid (plan 2026-10-27-map-grid, task 1): one square of the map read and worded — a square says everything in it
// (Haru: "the doors are small in the map and what about small corridors in a big map").
public class MapGridTests
{
    // '.' floor, '#' a line (a wall), ' ' nothing drawn, '~' floor under the fog, 'D' a door; past the square's edge the map
    // goes on as its edge row / column (the floor at a border runs on into the next square)
    private static MapGrid.Square Read(params string[] rows)
    {
        int n = rows.Length;
        char C(int x, int y) => rows[Math.Clamp(y, 0, n - 1)][Math.Clamp(x, 0, n - 1)];
        return MapGrid.Read(0, 0, n, (x, y) => C(x, y) is '.' or 'D', (x, y) => C(x, y) != ' ', (x, y) => C(x, y) == '~', (x, y) => C(x, y) == 'D');
    }

    private static string[] Fill(char c) => Enumerable.Repeat(new string(c, 10), 10).ToArray();

    private static string[] Rows(Func<int, int, char> at)
        => Enumerable.Range(0, 10).Select(y => new string(Enumerable.Range(0, 10).Select(x => at(x, y)).ToArray())).ToArray();

    [Theory]
    [InlineData(800f, 1)]
    [InlineData(10_000f, 5)]
    [InlineData(19_000f, 10)]
    [InlineData(30_000f, 10)]
    [InlineData(100f, 1)]
    public void SquareMeters(float cm, int want) => Assert.Equal(want, MapGrid.SquareMeters(cm));

    [Fact]
    public void AllFloor_IsFloor() => Assert.Equal("Floor.", MapGrid.Words(Read(Fill('.'))));

    [Fact]
    public void TopRowWall_IsWallNorth() => Assert.Equal("Floor, wall north.", MapGrid.Words(Read(Rows((x, y) => y == 0 ? '#' : '.'))));

    [Fact]
    public void CornerWalls() => Assert.Equal("Floor, walls north and west.", MapGrid.Words(Read(Rows((x, y) => y == 0 || x == 0 ? '#' : '.'))));

    [Fact]
    public void NarrowVertical_IsCorridorNorthToSouth()
        => Assert.Equal("Corridor, north to south.", MapGrid.Words(Read(Rows((x, y) => x is 4 or 5 ? '.' : '#'))));

    [Fact]
    public void Bend() => Assert.Equal("Corridor, north to east.",
        MapGrid.Words(Read(Rows((x, y) => x is 4 or 5 && y <= 5 || y is 4 or 5 && x >= 4 ? '.' : '#'))));

    [Fact]
    public void DeadEnd() => Assert.Equal("Corridor from the north, dead end.",
        MapGrid.Words(Read(Rows((x, y) => x is 4 or 5 && y <= 5 ? '.' : '#'))));

    [Fact]
    public void Junction() => Assert.Equal("Corridor, north, east and west.",
        MapGrid.Words(Read(Rows((x, y) => y is 4 or 5 || x is 4 or 5 && y <= 5 ? '.' : '#'))));

    // a room's east wall inside the square, the room going on west: a thin strip of floor here, but no corridor (live, the
    // Castle Gate: "Corridor, north, south and west." at a room's edge, 2026-10-27)
    [Fact]
    public void RoomEdgeStrip_IsFloorWithWall()
        => Assert.Equal("Floor, wall east.", MapGrid.Words(Read(Rows((x, y) => x <= 2 ? '.' : '#'))));

    // the square on a hall's west wall holds one column of the hall's floor (live, the Castle Gate: "Corridor, north, east and
    // south." four squares in a row, 2026-10-27) — said floor first (Haru, 2026-10-27: "I see a lot of walls")
    [Fact]
    public void MostlyWall_FloorSliver() => Assert.Equal("Floor along the east edge.", MapGrid.Words(Read(Rows((x, y) => x == 9 ? '.' : '#'))));

    [Fact]
    public void MostlyWall_FloorInACorner()
        => Assert.Equal("Floor in the north east corner.",
            MapGrid.Words(new MapGrid.Square(10, new[] { new MapGrid.Part(6, 9f, 1f, true, true, false, false, true) }, 100, 0, false)));

    [Fact]
    public void RoomCorner_IsFloorWithWalls()
        => Assert.Equal("Floor, walls north and east.", MapGrid.Words(Read(Rows((x, y) => x <= 3 && y >= 6 ? '.' : '#'))));

    // a wall line through the square: the floor first, the wall after ("Wall, floor west, floor east." read as a wall: Haru,
    // 2026-10-27)
    [Fact]
    public void WallLine_SplitsTheSquare()
        => Assert.Equal("Floor west and east, a wall between.", MapGrid.Words(Read(Rows((x, y) => x == 5 ? '#' : '.'))));

    // two pieces the same way are said once ("Wall, floor north east, floor south, floor north east.", live 2026-10-27)
    [Fact]
    public void SameWayTwice_SaidOnce()
        => Assert.Equal("Floor north east and south, walls between.", MapGrid.Words(new MapGrid.Square(10, new[]
        {
            new MapGrid.Part(30, 8f, 2f, true, true, false, false, true),
            new MapGrid.Part(25, 5f, 9f, false, true, true, true, true),
            new MapGrid.Part(20, 9f, 2.5f, true, true, false, false, true),
        }, 100, 0, false)));

    [Fact]
    public void FloorAndCorridor_ByKind()
        => Assert.Equal("Floor west, corridor east, a wall between.", MapGrid.Words(new MapGrid.Square(10, new[]
        {
            new MapGrid.Part(40, 2f, 5f, true, false, true, true, true),
            new MapGrid.Part(20, 9f, 5f, true, false, true, false, false),
        }, 100, 0, false)));

    [Fact]
    public void TwoPiecesOneWay_SplitByAWall()
        => Assert.Equal("Floor north, split by a wall.", MapGrid.Words(new MapGrid.Square(10, new[]
        {
            new MapGrid.Part(30, 4f, 1f, true, false, false, true, true),
            new MapGrid.Part(30, 6f, 1f, true, true, false, false, true),
        }, 100, 0, false)));

    [Fact]
    public void AllLines_IsWall() => Assert.Equal("Wall.", MapGrid.Words(Read(Fill('#'))));

    [Fact]
    public void Nothing_IsEdge()
    {
        var s = Read(Fill(' '));
        Assert.True(MapGrid.Empty(s));
        Assert.Equal("Edge of the map.", MapGrid.Words(s));
    }

    [Fact]
    public void MostlyFog_IsUnexplored() => Assert.True(MapGrid.Unexplored(Read(Rows((x, y) => y <= 6 ? '~' : '.'))));

    [Fact]
    public void HalfFog_WordsTheShownPart()
    {
        var s = Read(Rows((x, y) => y <= 3 ? '~' : '.'));
        Assert.False(MapGrid.Unexplored(s));
        Assert.Equal(60, s.Parts.Sum(p => p.Count));
    }

    [Fact]
    public void LinesAreWalls_WithoutGround()
    {
        // a stair's stripes in floor, on a page with no walk map: the lines are walls
        var s = Read(Rows((x, y) => y is 3 or 6 ? '#' : '.'));
        Assert.Equal(3, s.Parts.Count);
        Assert.Matches("^Floor north and south, corridor in the middle, walls between\\.$|^Floor south and north, corridor in the middle, walls between\\.$", MapGrid.Words(s));
    }

    [Fact]
    public void DoorInSquare_IsSeen()
    {
        var s = Read(Rows((x, y) => x == 5 ? (y == 4 ? 'D' : '#') : '.'));
        Assert.True(s.Door);
        Assert.Single(s.Parts);
        Assert.StartsWith("Floor", MapGrid.Words(s));
    }

    [Fact]
    public void Speck_IsDropped() => Assert.Equal("Wall.", MapGrid.Words(Read(Rows((x, y) => x == 4 && y == 4 ? '.' : '#'))));

    [Fact]
    public void DrawnBounds()
    {
        var c = new byte[20 * 10];
        for (int y = 2; y <= 4; y++)
            for (int x = 3; x <= 7; x++)
                c[y * 20 + x] = MapDrawing.Floor;
        Assert.Equal((3, 2, 7, 4), MapDrawing.FromClasses(20, 10, c).DrawnBounds());
        Assert.Null(MapDrawing.FromClasses(20, 10, new byte[200]).DrawnBounds());
    }

    // THE GRID IS THE MAP'S, not where Joker stood (Haru, 2026-10-27: "some places I heard them floor then walls later" — the
    // squares were laid from Joker each opening): two openings from points in one square land on the same square
    [Fact]
    public void Grid_SameSquareFromAnywhereInIt()
    {
        var (gx, gy) = MapGrid.Origin(100, 40, 20f);
        Assert.Equal((110f, 50f), (gx, gy));
        Assert.Equal(MapGrid.SnapTo(131f, 59f, gx, gy, 20f), MapGrid.SnapTo(139f, 51f, gx, gy, 20f));
        Assert.Equal((130f, 50f), MapGrid.SnapTo(131f, 59f, gx, gy, 20f));
        Assert.Equal((150f, 70f), MapGrid.SnapTo(141f, 61f, gx, gy, 20f));
    }

    // a wide door covers two or three squares: it is said in the one square holding its middle ("Floor. Door." nine squares
    // running along the Castle Gate's three front doors, live 2026-10-27)
    [Fact]
    public void DoorMiddles_OneADoor()
    {
        var c = new byte[30 * 10];
        for (int x = 2; x <= 13; x++) c[4 * 30 + x] = MapDrawing.Door;     // a bar 12 px long, middle x 8
        for (int x = 20; x <= 21; x++) c[7 * 30 + x] = MapDrawing.Door;    // a small one
        var mids = MapDrawing.FromClasses(30, 10, c).DoorMiddles();
        Assert.Equal(2, mids.Count);
        Assert.Contains(mids, m => m.X == 8f && m.Y == 4.5f);
        Assert.Contains(mids, m => m.X == 21f && m.Y == 7.5f);
    }

    // the map's room size by the map's own directions; a long narrow one is a corridor ("Room, about 19 by 2 meters.", live
    // 2026-10-27; and "39 by 50" against the room line's "49 by 37": the map said east-west first, the room line the long side)
    [Theory]
    [InlineData(39f, 50f, "Room, about 39 meters east to west and 50 north to south.")]
    [InlineData(19.2f, 2.1f, "Corridor, about 19 meters east to west.")]
    [InlineData(2.4f, 12f, "Corridor, about 12 meters north to south.")]
    [InlineData(4f, 3f, "Room, about 4 meters east to west and 3 north to south.")]
    [InlineData(0.4f, 0.6f, "Room, about 1 meter east to west and 1 north to south.")]
    public void SizeWords(float ew, float ns, string want) => Assert.Equal(want, MapGrid.SizeWords(ew, ns));

    // review 2026-10-27: squares of 6.4 px read round(6.4) = 6 px from floor(c - 3) — column 12 lay in no square, a 1 px wall
    // or a door's middle there never said
    [Theory]
    [InlineData(6.4f)]
    [InlineData(6.5f)]
    [InlineData(19.2f)]
    [InlineData(8f)]
    public void Squares_LeaveNoPixelOut(float sq)
    {
        var (gx, _) = MapGrid.Origin(0, 0, sq);
        var read = new bool[1000];
        for (int k = 0; k < 25; k++)
        {
            var (x0, n) = MapGrid.Span(gx + k * sq, sq);
            for (int x = Math.Max(0, x0); x < Math.Min(1000, x0 + n); x++) read[x] = true;
        }
        Assert.All(Enumerable.Range(0, (int)(24 * sq)), x => Assert.True(read[x], $"pixel {x} in no square"));
    }

    [Theory]
    [InlineData(6.4f)]
    [InlineData(6.5f)]
    [InlineData(19.2f)]
    public void DoorMiddle_InExactlyOneSquare(float sq)
    {
        var (gx, _) = MapGrid.Origin(0, 0, sq);
        for (float m = 0.5f; m < 20 * sq; m += 0.5f)
            Assert.Equal(1, Enumerable.Range(0, 25).Count(k => MapGrid.SquareOf(m, gx, sq) == MapGrid.SquareOf(gx + k * sq, gx, sq)));
        Assert.All(Enumerable.Range(0, 25), k => Assert.Equal(k, MapGrid.SquareOf(gx + k * sq, gx, sq)));
        Assert.Equal(1, MapGrid.SquareOf(sq * 1.49f, gx, sq));   // the square whose span holds it
    }
}
