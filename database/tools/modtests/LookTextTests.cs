using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

public class LookTextTests
{
    // DATCHARAORDER's page: func_4_6(0, 2, 102, 65535, 0), stored + 1 a byte (research note 2026-11-27)
    private static readonly byte[] RyujiPage =
    {
        0xF2, 0x05, 0xFF, 0xFF,                                                      // func_0_5(65278)
        0xF1, 0x41,                                                                  // func_2_1()
        0xF6, 0x86, 0x01, 0x01, 0x03, 0x01, 0x67, 0x01, 0x00, 0x00, 0x01, 0x01,      // func_4_6(0, 2, 102, 65535, 0)
        (byte)'Y', (byte)'o', 0x0A, 0xF1, 0x21, 0x00,
    };

    [Theory]
    [InlineData(150, true)]    // the prologue's "Boy's Voice" ([bup 0 9 150 0 0])
    [InlineData(154, true)]    // Futaba's third silhouette
    [InlineData(159, true)]
    [InlineData(100, false)]   // the same thief portrait once named
    [InlineData(160, false)]
    [InlineData(50, false)]
    public void Portrait_Silhouette_150To159(int expression, bool silhouette)
        => Assert.Equal(silhouette, new Portrait(9, expression, 0).Silhouette);

    [Fact]
    public void Portrait_Found_ArgsDecoded()
    {
        var p = Portrait.Find(RyujiPage);
        Assert.NotNull(p);
        Assert.Equal(2, p!.Value.Character);
        Assert.Equal(102, p.Value.Expression);
        Assert.Equal(1, p.Value.Group);
        Assert.Equal(Portrait.ByDate, p.Value.Outfit);
    }

    [Fact]
    public void Portrait_AfterPageEnd_NotFound()
    {
        byte[] page = { (byte)'H', (byte)'i', 0xF1, 0x21, 0xF6, 0x86, 1, 1, 3, 1, 0x67, 1, 0, 0, 1, 1 };
        Assert.Null(Portrait.Find(page));
    }

    [Fact]
    public void Portrait_GlyphBytes_Skipped()
    {
        // a two-byte glyph whose second byte looks like a token start must not be read as one
        byte[] page = { 0x81, 0xF6, (byte)'a', 0xF6, 0x86, 1, 1, 5, 1, 1, 1, 2, 1, 1, 1 };
        var p = Portrait.Find(page);
        Assert.NotNull(p);
        Assert.Equal(4, p!.Value.Character);
        Assert.Equal(0, p.Value.Expression);
        Assert.Equal(1, p.Value.Outfit);
    }

    [Fact]
    public void Portrait_NoToken_Null() => Assert.Null(Portrait.Find(new byte[] { (byte)'a', 0x0A, 0x00 }));

    [Fact]
    public void LookTable_PlaceFallsBackToTheField()
    {
        var t = LookTable.Parse("# a comment\n003_002\tThe café.\n003_002_1\tThe attic.\r\n\nbad line\n");
        Assert.Equal(2, t.Count);
        Assert.Equal("The attic.", t.Place(3, 2, 1));
        Assert.Equal("The café.", t.Place(3, 2, 0));
        Assert.Null(t.Place(9, 2, 0));
        Assert.Equal("003_002_1", t.PlaceKey(3, 2, 1));
        Assert.Equal("003_002", t.PlaceKey(3, 2, 2));   // a division with no line of its own shares the field's
    }

    [Fact]
    public void LookTable_MementosDepthByMajor()
    {
        var t = LookTable.Parse("191\tRed tunnels.\n191_011\tA rest stop.\n003\tNot a place.\n");
        Assert.Equal("Red tunnels.", t.Place(191, 37, 0));      // a generated floor
        Assert.Equal("A rest stop.", t.Place(191, 11, 0));      // a fixed floor keeps its own
        Assert.Equal("191", t.PlaceKey(191, 37, 0));
        Assert.Null(t.Place(3, 2, 0));                          // a 3-digit key only answers in Mementos
    }

    [Fact]
    public void LookTable_RoomAnchors()
    {
        var t = LookTable.Parse("151_001\tThe castle gate.\n151_001@-430,0,-2169\tA cobbled yard.\n151_001@550,0,-1289.5\tBarrels.\n151_001@bad\tx\n");
        Assert.Equal("The castle gate.", t.Place(151, 1, 0));
        var a = t.Anchors(151, 1);
        Assert.Equal(2, a.Count);
        Assert.Equal(-430f, a[0].X);
        Assert.Equal(-1289.5f, a[1].Z);
        Assert.Equal("Barrels.", a[1].Text);
        Assert.Empty(t.Anchors(151, 2));
        Assert.Equal(1, t.Count);   // anchors are not area lines
    }

    [Theory]
    [InlineData("rain", 2, "Rain is falling.")]
    [InlineData("snow", 1, "Snow is falling.")]
    [InlineData("rain", 5, "It is evening, and rain is falling.")]
    [InlineData("sunny", 6, "It is evening.")]
    public void DayWords_Said(string weather, int slot, string line) => Assert.Equal(line, DayWords.Line(weather, slot));

    [Theory]
    [InlineData("sunny", 2)] [InlineData("cloudy", 4)] [InlineData(null, 0)]
    public void DayWords_DryDaytime_Silent(string? weather, int slot) => Assert.Null(DayWords.Line(weather, slot));

    [Fact]
    public void LookTable_LookAndFace()
    {
        var t = LookTable.Parse("004\tBlonde twin tails.\n004_5_00\tA cat-ear headband.\n");
        Assert.Equal("A cat-ear headband.", t.Look(4, 5, 0));
        Assert.Null(t.Look(4, 0, 1));
        Assert.Equal("Blonde twin tails.", t.Face(4));
    }
    // FUN_140B6FE50's bounds, in day numbers since April 1: Jun 12 = 72, Sep 22 = 174, Nov 30 = 243
    [Theory]
    [InlineData(0, "spring")]
    [InlineData(72, "spring")]
    [InlineData(73, "summer")]
    [InlineData(174, "summer")]
    [InlineData(175, "autumn")]
    [InlineData(243, "autumn")]
    [InlineData(244, "winter")]
    [InlineData(364, "winter")]
    [InlineData(365, "spring")]
    public void Seasons_AsTheLayoutTakesThem(int day, string season) => Assert.Equal(season, Seasons.Of(day));

    [Fact]
    public void LookTable_SeasonLines()
    {
        var t = LookTable.Parse("012_012\tA hall.\n012_012~autumn\tPampas grass.\n");
        Assert.Equal("A hall.", t.Place(12, 12, 0));
        Assert.Equal("012_012", t.PlaceKey(12, 12, 0));
        Assert.Equal("Pampas grass.", t.SeasonLine("012_012", "autumn"));
        Assert.Null(t.SeasonLine("012_012", "winter"));
        Assert.Null(t.SeasonLine("012_012", null));
    }
}
