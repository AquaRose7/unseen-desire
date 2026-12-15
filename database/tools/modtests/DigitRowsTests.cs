using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>The Chamber of Guilt's pedestal rows (155_3): the rows as navmesh\digit_rows.txt writes them, the words for the list and for a light changing.</summary>
public class DigitRowsTests
{
    private static readonly List<DigitRows.Row> Rows = DigitRows.Parse(new[]
    {
        "# comment",
        "F155_003_00 17 B 1 160 10000 3258", "F155_003_00 18 B 2 160 1000 3256", "F155_003_00 19 B 3 160 100 3254", "F155_003_00 20 B 4 160 10 3252",
        "F155_003_00 21 B 5 160 1 3250", "F155_003_00 16 B 0 160 0 3260",
        "F155_003_00 14 R 1 164 10000 3259", "F155_003_00 10 R 5 164 1 3251", "F155_003_00 15 R 0 164 0",
    });

    [Fact]
    public void ParsesEveryRowItsModelAndSkipsComments()
    {
        Assert.Equal(9, Rows.Count);
        Assert.Equal(3258, Rows[0].Model);
        Assert.Equal(-1, Rows[8].Model);   // no model column: none
    }

    [Fact]
    public void TheLightIsTheModelsAnimation()
    {
        Assert.True(DigitRows.Lit(2));
        Assert.True(DigitRows.Lit(1));    // lighting
        Assert.False(DigitRows.Lit(0));
        Assert.False(DigitRows.Lit(3));   // going dark
        Assert.Null(DigitRows.Lit(-1));
    }

    [Fact]
    public void APedestalSaysItsLightOnceTheRowIsDealt()
    {
        Assert.Equal("Blue 2, on", DigitRows.Label(Rows[1], dealt: true, lit: true, null, "Shining Pedestal"));
        Assert.Equal("Blue 1, off", DigitRows.Label(Rows[0], dealt: true, lit: false, null, "Shining Pedestal"));
        Assert.Equal("Red 1", DigitRows.Label(Rows[6], dealt: false, lit: false, null, "Shining Pedestal"));   // the red row before the game deals it
        Assert.Equal("Blue 3", DigitRows.Label(Rows[2], dealt: true, lit: null, null, "Shining Pedestal"));    // light not read
        Assert.True(DigitRows.IsDealt(101010));
        Assert.False(DigitRows.IsDealt(0));
    }

    [Fact]
    public void TheCheckSaysTheRowAsItsLightsRead()
    {
        // Haru's game at B01010: 3256 and 3252 lit, the others dark
        string? code = DigitRows.Code(new bool?[] { false, true, false, true, false });
        Assert.Equal("0 1 0 1 0", code);
        Assert.Equal("Blue Shining Coffin, row reads 0 1 0 1 0", DigitRows.Label(Rows[5], dealt: true, lit: null, code, "Blue Shining Coffin"));
        Assert.Null(DigitRows.Code(new bool?[] { false, null, false, true, false }));
        Assert.Equal("Red Shining Coffin", DigitRows.Label(Rows[8], dealt: false, lit: null, null, "Red Shining Coffin"));
    }

    [Fact]
    public void TheListGoesRowByRowInTheCodesOrderCheckLast()
    {
        var order = Rows.OrderBy(DigitRows.Order).Select(r => r.Hit).ToArray();
        Assert.Equal(new[] { 17, 18, 19, 20, 21, 16, 14, 10, 15 }, order);
    }

    [Fact]
    public void ALightChangingSaysThePedestalAndTheRow()
    {
        Assert.Equal("Blue 2, off. Blue row: 1 0 1 1 1.", DigitRows.Change(Rows[1], lit: false, "1 0 1 1 1"));
        Assert.Equal("Blue 5, on.", DigitRows.Change(Rows[4], lit: true, null));
    }
}
