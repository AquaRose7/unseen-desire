using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class WarpRowsTests
{
    private const string Sayuri = "F153_008 7 Warp -2702.0 1123.0 -2776.0 7091=1 -881.7 1100.0 -269.6 * 1663.2 523.1 -1618.4";
    private const string Gallery = "F153_007 5 Painting 1471.0 937.0 1097.0 7123=1&7124=0 266.6 1337.1 -2221.4 7123=1&7124=1 506.1 1959.3 718.3 * 266.6 1337.1 -2221.4";

    [Fact]
    public void ARow_ReadsWhole()
    {
        var r = WarpRows.Parse(Sayuri)!;
        Assert.Equal("F153_008", r.Field);
        Assert.Equal(7, r.Hit);
        Assert.Equal("Warp", r.Word);
        Assert.Equal(new Vector3(-2702f, 1123f, -2776f), r.Stand);
        Assert.Equal(2, r.Cases.Length);
        Assert.Equal(new[] { (7091u, true) }, r.Cases[0].When);
        Assert.Empty(r.Cases[1].When);
    }

    [Fact]
    public void TheFlagOn_LandsAtItsCase_ElseTheLast()
    {
        var r = WarpRows.Parse(Sayuri)!;
        Assert.Equal(new Vector3(-881.7f, 1100f, -269.6f), WarpRows.Landing(r, _ => true));
        Assert.Equal(new Vector3(1663.2f, 523.1f, -1618.4f), WarpRows.Landing(r, _ => false));
    }

    [Fact]
    public void EveryFlagOfACase_MustHold()
    {
        var r = WarpRows.Parse(Gallery)!;
        Assert.Equal(new Vector3(506.1f, 1959.3f, 718.3f), WarpRows.Landing(r, f => true));
        Assert.Equal(new Vector3(266.6f, 1337.1f, -2221.4f), WarpRows.Landing(r, f => f == 7123));
        Assert.Equal(new Vector3(266.6f, 1337.1f, -2221.4f), WarpRows.Landing(r, f => false));
        Assert.Equal(new[] { 7123u, 7124u }, WarpRows.Flags(r));
    }

    [Fact]
    public void AFlagNotRead_GivesNoLanding()
    {
        var r = WarpRows.Parse(Sayuri)!;
        Assert.Null(WarpRows.Landing(r, _ => null));
    }

    [Fact]
    public void ARowWrittenBack_ReadsTheSame()
    {
        Assert.Equal(Gallery, WarpRows.Format(WarpRows.Parse(Gallery)!));
        Assert.Equal(Sayuri, WarpRows.Format(WarpRows.Parse(Sayuri)!));
    }

    // a Sayuri warp's gate light turns gold when its stage's real painting is found (Haru, 2026-11-05): its lit name while its first case holds
    private const string Lit = "F153_008 7 Warp|Golden_warp -2702.0 1123.0 -2776.0 7091=1 -881.7 1100.0 -269.6 * 1663.2 523.1 -1618.4";

    [Fact]
    public void ALitWord_IsSaidWhileItsFirstCaseHolds()
    {
        var r = WarpRows.Parse(Lit)!;
        Assert.Equal("Warp", r.Word);
        Assert.Equal("Golden warp", r.Lit);
        Assert.Equal("Golden warp", WarpRows.NameNow(r, f => f == 7091));
        Assert.Equal("Warp", WarpRows.NameNow(r, _ => false));
        Assert.Equal("Warp", WarpRows.NameNow(r, _ => null));                 // unread: the word, as before
        Assert.Equal("Warp", WarpRows.NameNow(WarpRows.Parse(Sayuri)!, _ => true));   // no lit word: never another name
        Assert.Equal(Lit, WarpRows.Format(r));
    }

    // Okumura's 156_4 lift rides only from the station it waits at (a player's log, 2026-11-21): the west switch's row, the lift resId 7
    private const string LiftWest = "F156_004 1 @ 793.2 1500.0 2490.0 L7 8053.2 1500.0 2510.0";

    [Fact]
    public void ALiftRow_HoldsOnlyWhileItsLiftWaitsAtThisStation()
    {
        var r = WarpRows.Parse(LiftWest)!;
        Assert.Equal(7, r.Cases[0].Lift);
        Assert.Empty(r.Cases[0].When);
        var land = new Vector3(8053.2f, 1500f, 2510f);
        Assert.Equal(land, WarpRows.Landing(r, _ => true, id => id == 7 ? new Vector3(400, 1500, 2500) : null));   // waiting at the west station
        Assert.Null(WarpRows.Landing(r, _ => true, _ => new Vector3(7700, 1500, 2500)));                          // at the east one, 73 m off
        Assert.Null(WarpRows.Landing(r, _ => true, _ => null));                                                     // not found: no step
        Assert.Equal(land, WarpRows.Landing(r, _ => true));                                                         // offline: every lift waits
        Assert.Equal(LiftWest, WarpRows.Format(r));
    }

    [Fact]
    public void ALiftWithFlags_NeedsBoth()
    {
        var r = WarpRows.Parse("F156_004 1 @ 1 2 3 7123=1&L7 4 5 6")!;
        Assert.Equal(new[] { (7123u, true) }, r.Cases[0].When);
        Assert.Equal(7, r.Cases[0].Lift);
        Assert.Null(WarpRows.Landing(r, _ => false, _ => new Vector3(1, 2, 3)));
        Assert.Equal(new Vector3(4, 5, 6), WarpRows.Landing(r, _ => true, _ => new Vector3(1, 2, 3)));
        Assert.Equal("F156_004 1 @ 1.0 2.0 3.0 7123=1&L7 4.0 5.0 6.0", WarpRows.Format(r));
    }

    // Okumura's press crossings run only while the game's shift timer is shown and above 0 (156_9's also want BIT 8010)
    private const string Press = "F156_009 46 @ -2574.8 300.0 -8422.9 T&8010=1 -2432.9 300.0 -6225.3";

    [Fact]
    public void APressRow_HoldsOnlyWhileTheTimerRuns()
    {
        var r = WarpRows.Parse(Press)!;
        Assert.True(r.Cases[0].Timer);
        var land = new Vector3(-2432.9f, 300f, -6225.3f);
        Assert.Equal(land, WarpRows.Landing(r, _ => true, null, () => true));
        Assert.Null(WarpRows.Landing(r, _ => true, null, () => false));     // no shift running
        Assert.Null(WarpRows.Landing(r, _ => false, null, () => true));     // the story flag not set
        Assert.Equal(land, WarpRows.Landing(r, _ => true));                   // offline: every timer runs
        Assert.Equal(Press, WarpRows.Format(r));
    }

    [Theory]
    [InlineData("F156_009 46 @ 1 2 3 T&T 4 5 6")]
    [InlineData("F156_004 1 @ 1 2 3 L 4 5 6")]
    [InlineData("F156_004 1 @ 1 2 3 L0 4 5 6")]
    [InlineData("F156_004 1 @ 1 2 3 L7&L8 4 5 6")]
    [InlineData("F156_004 1 @ 1 2 3 Lx 4 5 6")]
    [InlineData("# a comment")]
    [InlineData("F153_006 7 Warp| 1 2 3 * 4 5 6")]
    [InlineData("F153_006 7 Warp|A|B 1 2 3 * 4 5 6")]
    [InlineData("F153_006 7 Warp 1 2 3")]
    [InlineData("F153_006 7 Warp 1 2 3 * 4 5")]
    [InlineData("F153_006 7 Warp 1 2 3 7091=2 4 5 6")]
    [InlineData("F153_006 x Warp 1 2 3 * 4 5 6")]
    public void ABrokenLine_IsNoRow(string line) => Assert.Null(WarpRows.Parse(line));
}
