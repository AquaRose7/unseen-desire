using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>Kaneshiro's vault fence (154_9, RE §122): the inner north panel, taken away with 10913 (D03_09_ELEC_OFF_01 / 02's second power
/// box), the game's id 0x200012A1 — the fence's own check hits carry 0x200012A0 (10912) in their flags.</summary>
public class FencesTests
{
    private const string Line = "F154_009 10913 501 -7556 1041 -7556 501 -7515 1041 -7515 -200";

    [Fact]
    public void The_line_reads()
    {
        var p = Fences.Parse(Line)!.Value;
        Assert.Equal((154, 9, 10913), (p.Major, p.Minor, p.Flag));
        Assert.Equal((501f, -7556f), (p.A.X, p.A.Y));
        Assert.Equal((1041f, -7515f), (p.D.X, p.D.Y));
        Assert.Equal(-200f, p.Y);
    }

    [Fact]
    public void A_comment_or_a_short_line_is_none()
    {
        Assert.Null(Fences.Parse("# fences.py --write"));
        Assert.Null(Fences.Parse("F154_009 10913 501 -7556"));
    }

    [Fact]
    public void A_panel_stands_until_its_flag_is_set_and_when_it_cannot_be_read()
    {
        var panels = new[] { Fences.Parse(Line)!.Value };
        Assert.Empty(Fences.Standing(panels, id => id == 0x200012A1u ? true : false));
        Assert.Single(Fences.Standing(panels, _ => false));
        Assert.Single(Fences.Standing(panels, _ => null));
        Assert.Equal(BeamLine.Wall, Fences.Standing(panels, _ => false)[0].State);
    }

    // 154_3's guard-room panel: raised with 7260 by its trap event, taken away with 7266 (and its twin row with 7265)
    private const string Raised = "F154_003 7266 283 -2692 423 -3214 322 -2682 462 -3204 0 7260";

    [Fact]
    public void A_raised_panel_stands_only_once_its_raising_flag_is_set()
    {
        var p = Fences.Parse(Raised)!.Value;
        Assert.Equal((7266, 7260), (p.Flag, p.Up));
        var panels = new[] { p };
        uint up = MementosGates.FullId(7260), down = MementosGates.FullId(7266);
        Assert.Empty(Fences.Standing(panels, _ => false));                                  // never raised: open, as walked live
        Assert.Single(Fences.Standing(panels, id => id == up));                             // raised, not yet taken away
        Assert.Empty(Fences.Standing(panels, id => id == up || id == down));                // taken away
        Assert.Single(Fences.Standing(panels, id => id == up ? null : false));              // its raising flag unread: kept up
    }

    // 155_7's trap trigger (D04_155_007_GIM01): a wall while BIT 10947 is clear, and gone once BIT 7544 (its hit's presence slot 3) is set
    [Fact]
    public void ATurnBackLineGoesWithItsHitsOwnFlagToo()
    {
        var trap = Fences.Parse("F155_007 10947 593 -8008 813 -8008 593 -8128 813 -8128 900 0 7544")!.Value;
        Assert.Equal(7544, trap.Gone);
        Assert.Equal(0, trap.Up);
        Assert.Single(Fences.Standing(new[] { trap }, id => false));                                           // both clear: a wall
        Assert.Empty(Fences.Standing(new[] { trap }, id => id == p5r.accessibility.Components.Navigation.MementosGates.FullId(7544) ? true : false));
        Assert.Empty(Fences.Standing(new[] { trap }, id => id == p5r.accessibility.Components.Navigation.MementosGates.FullId(10947) ? true : false));
    }
}
