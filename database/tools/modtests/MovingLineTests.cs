using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>153_7's shutters (moving model 3273, navmesh\movable.bin): closed at the floor (pose 0, y -450 … 120), open 3 m up (poses 1 and 2,
/// y -150 … 420), x 5323 … 5878 at z 1020 … 1030. The tester's walk to Door 3 ran in one straight leg from (5617, -1957) to (5610, 1480) at
/// floor height -450 (2026-11-09).</summary>
public class MovingLineTests
{
    private static Vector3 P(float x, float z, float y = -450f) => new(x, y, z);
    private static readonly MovingLine.Box Closed = new(3273, 5323, 5878, -450, 120, 1020, 1030);
    private static readonly MovingLine.Box Raised = new(3273, 5323, 5878, -150, 420, 1020, 1030);

    [Fact]
    public void The_testers_walk_ends_a_meter_short_of_the_closed_shutters()
    {
        var hit = MovingLine.First(P(5617, -1957), new[] { P(5610, 1480) }, new[] { Closed, Raised });
        Assert.NotNull(hit);
        Assert.Equal(3273, hit!.Value.Res);
        // the box widened by 30 cm is met at z 990; the stop a meter before it
        Assert.InRange(hit.Value.Stop.Z, 885f, 895f);
        Assert.InRange(hit.Value.Along, 2940f, 2955f);
    }

    [Fact]
    public void Shutters_raised_over_his_head_do_not_stop_the_walk()
        => Assert.Null(MovingLine.First(P(5617, -1957), new[] { P(5610, 1480) }, new[] { Raised }));

    [Fact]
    public void A_walk_beside_them_is_not_stopped()
        => Assert.Null(MovingLine.First(P(5000, -1957), new[] { P(5000, 1480) }, new[] { Closed }));

    [Fact]
    public void A_walk_that_ends_before_them_is_not_stopped()
        => Assert.Null(MovingLine.First(P(5617, -1957), new[] { P(5610, 500) }, new[] { Closed }));

    [Fact]
    public void Met_on_a_later_leg_counts_the_legs_before_it()
    {
        var hit = MovingLine.First(P(4000, 0), new[] { P(5600, 0), P(5600, 2000) }, new[] { Closed });
        Assert.NotNull(hit);
        Assert.InRange(hit!.Value.Along, 1600f + 985f, 1600f + 995f);
        Assert.InRange(hit.Value.Stop.Z, 885f, 895f);
    }

    [Fact]
    public void Standing_right_at_them_the_stop_is_where_he_stands()
    {
        var hit = MovingLine.First(P(5600, 1000), new[] { P(5600, 1500) }, new[] { Closed });
        Assert.NotNull(hit);
        Assert.Equal(1000f, hit!.Value.Stop.Z, 1);
    }

    [Fact]
    public void Boxes_are_one_per_pose()
    {
        var poses = new[] { new[] { P(0, 0), P(10, 5, 100) }, new[] { P(-5, 2), P(3, 4) } };
        var boxes = MovingLine.Boxes(7, poses).ToList();
        Assert.Equal(2, boxes.Count);
        Assert.Equal(new MovingLine.Box(7, 0, 10, -450, 100, 0, 5), boxes[0]);
    }

    [Fact]
    public void Along_to_a_point_follows_the_legs()
        => Assert.Equal(1600f + 500f, MovingLine.AlongTo(P(4000, 0), new[] { P(5600, 0), P(5600, 2000) }, P(5650, 500)), 1);
}
