using p5r.accessibility.Components;
using Xunit;

namespace modtests;

public class DartsBoardTests
{
    // A wedge around the centre (100, 100): radii 10 to 20, from 0 degrees to 30 degrees (screen space, y down) — the game's
    // layout: edge A -> B on one side, C -> D on the other.
    private static float[] Wedge(float from, float to, float inner = 10f, float outer = 20f)
    {
        float a = from * MathF.PI / 180f, c = to * MathF.PI / 180f;
        return new[]
        {
            100 + inner * MathF.Cos(a), 100 + inner * MathF.Sin(a), 100 + outer * MathF.Cos(a), 100 + outer * MathF.Sin(a),
            100 + inner * MathF.Cos(c), 100 + inner * MathF.Sin(c), 100 + outer * MathF.Cos(c), 100 + outer * MathF.Sin(c),
        };
    }

    private static (float X, float Y) At(float degrees, float radius) =>
        (100 + radius * MathF.Cos(degrees * MathF.PI / 180f), 100 + radius * MathF.Sin(degrees * MathF.PI / 180f));

    [Fact]
    public void APointInsideTheWedge_IsInside()
    {
        var (x, y) = At(15, 15);
        Assert.True(DartsBoard.Contains(Wedge(0, 30), x, y));
    }

    [Theory]
    [InlineData(15, 9)]    // inside the inner radius
    [InlineData(15, 21)]   // past the outer radius
    [InlineData(40, 15)]   // past the wedge's far edge
    [InlineData(-10, 15)]  // before its near edge
    [InlineData(195, 15)]  // the opposite side of the centre
    public void APointOutsideTheWedge_IsOutside(float degrees, float radius)
    {
        var (x, y) = At(degrees, radius);
        Assert.False(DartsBoard.Contains(Wedge(0, 30), x, y));
    }

    [Fact]
    public void Find_GivesTheFirstRegionHoldingThePoint()
    {
        var regions = new float[DartsBoard.Regions * 8];
        for (int i = 0; i < DartsBoard.Regions; i++) Wedge(1000, 1001).CopyTo(regions, i * 8);   // degenerate filler
        Wedge(0, 30).CopyTo(regions, 25 * 8);
        var (x, y) = At(15, 15);
        Assert.Equal(25, DartsBoard.Find(regions, x, y));
        Assert.Equal(-1, DartsBoard.Find(regions, 300, 300));
    }

    // the game's byte table 0x141907530: four rings of the board's numbers, clockwise from the slice below 6
    private static readonly byte[] Points = BuildPoints();

    private static byte[] BuildPoints()
    {
        byte[] order = { 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5, 20, 1, 18, 4, 13, 6 };
        int[] times = { 1, 3, 1, 2 };
        var points = new byte[80];
        for (int i = 0; i < 80; i++) points[i] = (byte)(order[i % 20] * times[i / 20]);
        return points;
    }

    [Theory]
    [InlineData(14, "Single 20")]
    [InlineData(34, "Triple 20")]
    [InlineData(54, "Single 20")]
    [InlineData(74, "Double 20")]
    [InlineData(38, "Triple 13")]
    public void Name_ReadsTheRingAndTheNumber(int region, string name) => Assert.Equal(name, DartsBoard.Name(region, Points));

    [Theory]
    [InlineData(-1)]
    [InlineData(80)]
    public void Name_OfNoRegion_IsSilent(int region) => Assert.Null(DartsBoard.Name(region, Points));

    [Theory]
    [InlineData(90, 0, "along the ring")]     // an upright oval right of the centre: across the radius
    [InlineData(0, 0, "across the ring")]     // lying along the radius
    [InlineData(180, 0, "across the ring")]
    [InlineData(45, 0, "slanted")]
    [InlineData(90, -90, "across the ring")]  // an upright oval above the centre
    public void Orientation_ComparesTheAxisWithTheRadius(float axis, float radial, string words) =>
        Assert.Equal(words, DartsBoard.Orientation(axis, radial));

    // ── the target cursor ──

    [Fact]
    public void BoardOrder_GoesClockwiseFromTheTop()
    {
        // the real layout: slice k of the points table centred at (k + 1) x 18 degrees, screen space (6 at the right, 20 at the top)
        var regions = new float[DartsBoard.Regions * 8];
        for (int i = 0; i < DartsBoard.Regions; i++)
            Wedge((i % 20 + 1) * 18 - 9, (i % 20 + 1) * 18 + 9, 10 + i / 20 * 10, 20 + i / 20 * 10).CopyTo(regions, i * 8);
        Assert.Equal(new[] { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 }, DartsBoard.BoardOrder(regions, Points, 100, 100));
    }

    [Fact]
    public void BoardOrder_OfAnUnreadBoard_IsEmpty() => Assert.Empty(DartsBoard.BoardOrder(new float[8], Points, 100, 100));

    [Theory]
    [InlineData(1, 20, 34)]   // Triple 20
    [InlineData(3, 20, 74)]   // Double 20
    [InlineData(0, 6, 19)]
    [InlineData(4, 20, -1)]   // no such game ring
    public void RegionOf_FindsTheNumbersRegion(int gameRing, int number, int region) => Assert.Equal(region, DartsBoard.RegionOf(gameRing, number, Points));

    [Theory]
    [InlineData(-30, -30, "up and left")]
    [InlineData(10, -40, "up and a little right")]
    [InlineData(0, 50, "down")]
    [InlineData(2, -3, "here")]
    public void Direction_SaysWhichWayOnScreen(float dx, float dy, string words) => Assert.Equal(words, DartsBoard.Direction(dx, dy, 6, 25));

    [Theory]
    [InlineData(0, 20, "Inner bull, 50")]
    [InlineData(3, 20, "Triple 20, 60")]
    [InlineData(5, 19, "Double 19, 38")]
    [InlineData(4, 5, "Single 5, outer, 5")]
    public void TargetName_SaysThePoints(int ring, int number, string name) => Assert.Equal(name, DartsBoard.TargetName(ring, number));
}
