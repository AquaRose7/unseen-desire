using p5r.accessibility.Components.Navigation;
using Xunit;

public class DrawbridgesTests
{
    [Theory]
    [InlineData(0, true)]    // up at rest (the switch script's start when its flag is off)
    [InlineData(3, true)]    // going up
    [InlineData(-1, false)]  // as laid out: down
    [InlineData(1, false)]   // going down
    [InlineData(2, false)]   // down at rest
    public void IsUp_by_the_switch_scripts_poses(int anim, bool up) => Assert.Equal(up, Drawbridges.IsUp(anim));

    [Fact]
    public void Raised_takes_only_drawbridges_that_are_up()
    {
        var models = new[] { (1611, 52, 3), (11, 52, 3), (1642, 51, 29), (1662, 52, 6) };
        var anims = new Dictionary<int, int> { [1611] = 0, [11] = -1, [1642] = 0, [1662] = 0 };
        Assert.Equal(new[] { 1611 }, Drawbridges.Raised(models, anims));
    }

    [Fact]
    public void Raised_skips_a_bridge_with_no_live_pose()
        => Assert.Empty(Drawbridges.Raised(new[] { (1607, 52, 3) }, new Dictionary<int, int>()));

    [Fact]
    public void Lowered_puts_the_raised_down_and_keeps_the_rest()
    {
        var anims = new Dictionary<int, int> { [1611] = 0, [11] = -1, [1642] = 2 };
        var down = Drawbridges.Lowered(anims, new[] { 1611 });
        Assert.Equal(Drawbridges.DownPose, down[1611]);
        Assert.Equal(-1, down[11]);
        Assert.Equal(2, down[1642]);
        Assert.Equal(0, anims[1611]);   // the live poses themselves untouched
    }
}
