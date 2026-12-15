using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>The beams measured live in 153_2 (RE §115): the first Slide across its corridor, 3 m wide, 1.4 m deep, its middle at (-2402, 47); a turned one; a wall.</summary>
public class BeamLineTests
{
    private static Vector3 P(float x, float z, float y = 0f) => new(x, y, z);
    private static readonly BeamLine.Beam Corridor = new(new(-2552, -23), new(-2252, -23), new(-2552, 117), new(-2252, 117), 0f, BeamLine.Slide);
    private static readonly BeamLine.Beam Turned = new(new(-277, -973), new(21, -940), new(-292, -834), new(6, -801), 0f, BeamLine.Jump);

    [Fact]
    public void A_walk_up_the_corridor_stops_a_meter_short_turned_across()
    {
        var c = BeamLine.First(P(-2383, 394), new[] { P(-2412, -234) }, new[] { Corridor });
        Assert.NotNull(c);
        Assert.Equal(0, c!.Value.Index);
        Assert.InRange(c.Value.Stop.Z, 216f, 218f);
        Assert.Equal(-1f, c.Value.Way.Y, 3);
    }

    [Fact]
    public void Walking_the_other_way_turns_him_the_other_way()
        => Assert.Equal(1f, BeamLine.First(P(-2400, -200), new[] { P(-2400, 300) }, new[] { Corridor })!.Value.Way.Y, 3);

    [Fact]
    public void A_walk_that_ends_before_it_is_not_stopped()
        => Assert.Null(BeamLine.First(P(-2383, 394), new[] { P(-2383, 200) }, new[] { Corridor }));

    [Fact]
    public void A_walk_beside_it_is_not_stopped()
        => Assert.Null(BeamLine.First(P(-2100, 394), new[] { P(-2100, -300) }, new[] { Corridor }));

    [Fact]
    public void A_floor_above_it_is_not_stopped()
        => Assert.Null(BeamLine.First(P(-2383, 394, 400), new[] { P(-2412, -234, 400) }, new[] { Corridor }));

    [Fact]
    public void A_wall_is_the_walk_maps_not_a_stop()
        => Assert.Null(BeamLine.First(P(-2383, 394), new[] { P(-2412, -234) }, new[] { Corridor with { State = BeamLine.Wall } }));

    [Fact]
    public void A_beam_that_is_off_is_nothing()
        => Assert.Null(BeamLine.First(P(-2383, 394), new[] { P(-2412, -234) }, new[] { Corridor with { State = 0 } }));

    [Fact]
    public void The_stop_is_straight_back_across_after_a_corner()
    {
        var c = BeamLine.First(P(-2600, 167), new[] { P(-2400, 167), P(-2400, -100) }, new[] { Corridor })!.Value;
        Assert.Equal(1, c.WholeLegs);
        Assert.Equal(P(-2400, 217), c.Stop);
    }

    [Fact]
    public void A_route_that_clips_its_end_stops_within_its_width()
    {
        // from north of the beam, 10 cm past its east end, turning in over the end (a test run: "Slide, here." with no prompt)
        var c = BeamLine.First(P(-2242, -64), new[] { P(-2262, 40), P(-2262, 300) }, new[] { Corridor })!.Value;
        Assert.Equal(1f, c.Way.Y, 3);
        Assert.Equal(-123f, c.Stop.Z, 1);
        Assert.InRange(c.Stop.X, -2402f - BeamLine.MiddleCm, -2402f + BeamLine.MiddleCm);
    }

    [Fact]
    public void Coming_in_at_its_end_he_stops_near_its_middle()
    {
        // 153_2's turned beam, 5 m along z: a walk east at z -134 met it 36 cm from its end, where a painting's prompt covered the Slide
        var turned = new BeamLine.Beam(new(-1150, -602), new(-1134, -102), new(-1290, -597), new(-1274, -98), 0f, BeamLine.Slide);
        var c = BeamLine.First(P(-1500, -134), new[] { P(-800, -134) }, new[] { turned })!.Value;
        Assert.InRange(c.Stop.Z, -350f - BeamLine.MiddleCm - 10f, -350f + BeamLine.MiddleCm + 10f);   // the beam leans 16 cm over its 5 m
        Assert.True(c.Way.X > 0.9f, $"{c.Way}");
    }

    [Fact]
    public void Close_to_it_but_past_its_end_he_still_moves_within_its_width()
        => Assert.NotEqual(P(-2242, -64), BeamLine.First(P(-2242, -64), new[] { P(-2262, 40) }, new[] { Corridor })!.Value.Stop);

    [Fact]
    public void Right_in_front_of_it_he_stays_where_he_is()
        => Assert.Equal(P(-2400, 150), BeamLine.First(P(-2400, 150), new[] { P(-2400, -200) }, new[] { Corridor })!.Value.Stop);

    [Fact]
    public void A_turned_beam_is_met_on_its_own_slant()
    {
        var c = BeamLine.First(P(-130, -400), new[] { P(-130, -1300) }, new[] { Turned })!.Value;
        Assert.Equal(BeamLine.JumpName, Turned.NameId);
        Assert.True(c.Way.Y < -0.9f && c.Way.X > 0f, $"{c.Way}");
    }

    [Fact]
    public void A_lasers_sound_comes_from_the_nearest_point_of_its_line()
    {
        // the corridor's beam runs east to west at z 47: beside its east end, the sound comes from that end
        var p = BeamLine.NearestOnCentre(Corridor, new(-2000, 300));
        Assert.Equal(-2252f, p.X, 1);
        Assert.Equal(47f, p.Y, 1);
        Assert.Equal(-2400f, BeamLine.NearestOnCentre(Corridor, new(-2400, 400)).X, 1);
    }

    [Fact]
    public void A_short_laser_is_listed_by_its_middle_a_long_one_along_its_line()
    {
        Assert.Single(BeamLine.CentreSpots(Corridor, 0f));
        Assert.Equal(new System.Numerics.Vector2(-2402, 47), BeamLine.CentreSpots(Corridor, 0f)[0]);
        var spots = BeamLine.CentreSpots(Corridor, 150f);
        Assert.Equal(3, spots.Count);
        Assert.Equal(-2552f, spots[0].X, 1);
        Assert.Equal(-2252f, spots[^1].X, 1);
    }

    [Fact]
    public void The_nearer_of_two_comes_first()
    {
        var far = Corridor with { A = new(-2552, -423), B = new(-2252, -423), C = new(-2552, -283), D = new(-2252, -283) };
        Assert.Equal(1, BeamLine.First(P(-2400, 394), new[] { P(-2400, -600) }, new[] { far, Corridor })!.Value.Index);
    }

    [Fact]
    public void A_way_through_is_a_step_each_way_from_a_meter_back_to_past_the_other_side()
    {
        // the corridor's beam: A B along z -23, C D along z 117, so across = +z
        var ways = BeamLine.Crossings(Corridor);
        Assert.Equal(2, ways.Length);
        Assert.Equal(P(-2402, -23 - BeamLine.StopBackCm), ways[0].From);
        Assert.Equal(P(-2402, 117 + BeamLine.LandCm), ways[0].To);
        Assert.Equal(P(-2402, 117 + BeamLine.StopBackCm), ways[1].From);
        Assert.Equal(P(-2402, -23 - BeamLine.LandCm), ways[1].To);
    }

    [Fact]
    public void A_turned_beam_steps_across_its_own_depth()
    {
        var (from, to) = BeamLine.Crossings(Turned)[0];
        var across = Vector2.Normalize(Turned.C - Turned.A);
        var step = Vector2.Normalize(new Vector2(to.X - from.X, to.Z - from.Z));
        Assert.True(Vector2.Dot(across, step) > 0.999f);
    }

    [Fact]
    public void A_wall_has_no_way_through()
        => Assert.Empty(BeamLine.Crossings(Corridor with { State = BeamLine.Wall }));

    // the top-down map cursor across a Slide or Jump laser (Haru, 2026-11-25): from either side within reach, pushing across it, anywhere along it
    [Fact]
    public void The_cursor_crosses_from_the_far_side_to_a_meter_past_the_near_side()
    {
        var past = BeamLine.Across(Corridor, new(-2400, 250), new(0, -1), 150f);
        Assert.NotNull(past);
        Assert.Equal(-2400f, past!.Value.X, 1);
        Assert.Equal(-123f, past.Value.Y, 1);
    }

    [Fact]
    public void The_cursor_crosses_the_other_way_too()
        => Assert.Equal(217f, BeamLine.Across(Corridor, new(-2300, -100), new(0, 1), 150f)!.Value.Y, 1);

    [Fact] public void Too_far_from_it_no_crossing() => Assert.Null(BeamLine.Across(Corridor, new(-2400, 300), new(0, -1), 150f));
    [Fact] public void Pushing_along_it_no_crossing() => Assert.Null(BeamLine.Across(Corridor, new(-2400, 200), new(1, 0), 150f));
    [Fact] public void Off_its_end_no_crossing() => Assert.Null(BeamLine.Across(Corridor, new(-2150, 200), new(0, -1), 150f));
    [Fact] public void A_wall_is_never_crossed()
        => Assert.Null(BeamLine.Across(Corridor with { State = BeamLine.Wall }, new(-2400, 200), new(0, -1), 150f));
    [Fact] public void Diagonally_across_still_crosses() => Assert.NotNull(BeamLine.Across(Corridor, new(-2400, 200), new(0.7071f, -0.7071f), 150f));

    [Fact] public void Distance_to_the_rectangle() => Assert.Equal(133f, BeamLine.RectDistance(Corridor, new(-2400, 250)), 1);
    [Fact] public void Distance_inside_is_zero() => Assert.Equal(0f, BeamLine.RectDistance(Corridor, new(-2400, 50)), 1);

    [Fact] public void A_step_into_its_margin_enters() => Assert.True(BeamLine.Enters(Corridor, new(-2400, 250), new(-2400, 150), 50f));
    [Fact] public void A_step_beside_its_end_does_not() => Assert.False(BeamLine.Enters(Corridor, new(-2150, 250), new(-2150, 150), 50f));
    [Fact] public void A_step_away_from_it_does_not() => Assert.False(BeamLine.Enters(Corridor, new(-2400, 160), new(-2400, 260), 50f));
}
