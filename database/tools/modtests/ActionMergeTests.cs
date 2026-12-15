using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>Two action spots of one name are one entry only when they face the same way (155_2's Jump Downs one floor apart, 2026-11-14).</summary>
public class ActionMergeTests
{
    [Fact]
    public void OneFloorApartFacingOtherWaysStayApart()
        => Assert.False(ActionMerge.SameWay((1f, 0f), (-0.17f, -0.98f)));        // 155_2 rows 2 and 11: east, north

    [Fact]
    public void TheEndsOfATwoWayJumpStayApart() => Assert.False(ActionMerge.SameWay((1f, 0f), (-1f, 0f)));

    [Fact]
    public void StackedLedgesOfOneWallMerge() => Assert.True(ActionMerge.SameWay((0f, -1f), (0.1f, -0.99f)));

    [Fact]
    public void WithoutAWay()
    {
        Assert.True(ActionMerge.SameWay(null, null));
        Assert.False(ActionMerge.SameWay(null, (1f, 0f)));
    }
}
