using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class DoorLineTests
{
    // The Annex's door to the Will Seed, facing along x.
    private static readonly DoorLine.Shut WillSeed = new(new(2800, 800, -4850), 1f, 0f);

    private static Vector3 P(float x, float z, float y = 800) => new(x, y, z);

    [Fact]
    public void A_walk_through_it_is_stopped()
        => Assert.Equal(0, DoorLine.FirstCrossed(P(4300, -4850), new[] { P(2700, -4780) }, new[] { WillSeed }));

    [Fact]
    public void A_walk_that_ends_before_it_is_not()
        => Assert.Equal(-1, DoorLine.FirstCrossed(P(4300, -4850), new[] { P(2950, -4850) }, new[] { WillSeed }));

    [Fact]
    public void A_walk_along_the_wall_past_it_is_not()
        => Assert.Equal(-1, DoorLine.FirstCrossed(P(2900, -5500), new[] { P(2900, -4200) }, new[] { WillSeed }));

    [Fact]
    public void Another_door_in_the_same_plane_far_along_is_not_this_one()
        => Assert.Equal(-1, DoorLine.FirstCrossed(P(4300, -3000), new[] { P(2000, -3000) }, new[] { WillSeed }));

    [Fact]
    public void A_door_on_another_floor_is_not_crossed()
        => Assert.Equal(-1, DoorLine.FirstCrossed(P(4300, -4850, 300), new[] { P(2700, -4850, 300) }, new[] { WillSeed }));

    [Fact]
    public void The_first_of_two_along_the_path_is_named()
    {
        var far = new DoorLine.Shut(new(1500, 800, -4850), 1f, 0f);
        Assert.Equal(1, DoorLine.FirstCrossed(P(4300, -4850), new[] { P(1000, -4850) }, new[] { far, WillSeed }));
    }

    [Fact]
    public void A_later_leg_counts()
        => Assert.Equal(0, DoorLine.FirstCrossed(P(4300, -6000), new[] { P(3000, -4850), P(2500, -4850) }, new[] { WillSeed }));

    [Fact]
    public void With_no_facing_a_leg_that_goes_on_past_its_middle_crosses()
    {
        var unknown = new DoorLine.Shut(new(2800, 800, -4850), 0f, 0f);
        Assert.Equal(0, DoorLine.FirstCrossed(P(4300, -4850), new[] { P(2000, -4860) }, new[] { unknown }));
        Assert.Equal(-1, DoorLine.FirstCrossed(P(4300, -4850), new[] { P(2820, -4850) }, new[] { unknown }));
        Assert.Equal(-1, DoorLine.FirstCrossed(P(4300, -4600), new[] { P(2000, -4600) }, new[] { unknown }));
    }

    /// <summary>153_7's door 1603: 314 cm wide (half 157 + 30), facing along x at (-2450, -2800). A path through its doorway 140 cm off the middle passed
    /// the fixed 120 (Haru's walk into it, 2026-11-28); its own width catches it, and one 2 m off still passes by.</summary>
    [Fact]
    public void A_wide_door_is_crossed_anywhere_in_its_own_width()
    {
        var wide = new DoorLine.Shut(new(-2450, 1400, -2800), 1f, 0f, 187f);
        var fixedWidth = wide with { HalfWidth = 0f };
        var through = new[] { P(-2000, -2940, 1400) };
        Assert.Equal(0, DoorLine.FirstCrossed(new(-2900, 1400, -2940), through, new[] { wide }));
        Assert.Equal(-1, DoorLine.FirstCrossed(new(-2900, 1400, -2940), through, new[] { fixedWidth }));
        Assert.Equal(-1, DoorLine.FirstCrossed(new(-2900, 1400, -3000), new[] { P(-2000, -3000, 1400) }, new[] { wide }));
    }

    [Fact]
    public void Standing_in_its_plane_nothing_is_crossed_yet()
        => Assert.Equal(-1, DoorLine.FirstCrossed(P(2800, -4850), new[] { P(2000, -4850) }, new[] { WillSeed }));
}
