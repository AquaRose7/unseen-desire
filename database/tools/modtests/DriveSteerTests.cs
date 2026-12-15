using System.Numerics;
using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Input;
using Xunit;

namespace modtests;

/// <summary>The auto drive's steering (DriveSteer) and its hands (StickFeed's keys): the plan of 2026-11-09.</summary>
public class DriveSteerTests
{
    // ── the push against the camera (game yaw: 0 = +Z, 90 = +X; the camera's right at yaw 0 is -X) ──

    [Fact]
    public void A_corner_straight_ahead_of_the_camera_is_a_full_push_up()
    {
        var (right, ahead) = DriveSteer.Push(0f, 1000f, 0f, 1f);
        Assert.Equal(0f, right, 3);
        Assert.Equal(1f, ahead, 3);
    }

    [Fact]
    public void A_corner_to_the_cameras_right_is_a_push_right()
    {
        // camera along +Z: its right is -X
        var (right, ahead) = DriveSteer.Push(-1000f, 0f, 0f, 1f);
        Assert.Equal(1f, right, 3);
        Assert.Equal(0f, ahead, 3);
    }

    [Fact]
    public void The_push_turns_with_the_camera()
    {
        // camera looking north (game yaw 180, -Z); the corner lies east (+X): to the camera's right
        var (right, ahead) = DriveSteer.Push(1000f, 0f, 180f, 1f);
        Assert.Equal(1f, right, 3);
        Assert.Equal(0f, ahead, 3);
        // the same corner with the camera looking east (90): straight ahead
        (right, ahead) = DriveSteer.Push(1000f, 0f, 90f, 1f);
        Assert.Equal(0f, right, 3);
        Assert.Equal(1f, ahead, 3);
    }

    [Fact]
    public void The_tilt_scales_the_push_and_a_corner_underneath_is_no_push()
    {
        var (right, ahead) = DriveSteer.Push(0f, 500f, 0f, 0.5f);
        Assert.Equal(0.5f, MathF.Sqrt(right * right + ahead * ahead), 3);
        Assert.Equal((0f, 0f), DriveSteer.Push(0.2f, 0.3f, 0f, 1f));
    }

    // ── which corner ──

    private static readonly Vector2 Start = new(0, 0);
    private static readonly List<Vector2> LTurn = new() { new(0, 2000), new(2000, 2000) };

    [Fact]
    public void Far_from_the_first_corner_it_is_still_the_aim()
        => Assert.Equal(0, DriveSteer.Aim(new(0, 1000), LTurn, Start, 0, SteerProfile.Drive));

    [Fact]
    public void Near_a_corner_the_aim_moves_to_the_next()
        => Assert.Equal(1, DriveSteer.Aim(new(0, 1800), LTurn, Start, 0, SteerProfile.Drive));

    [Fact]
    public void A_corner_passed_wide_moves_the_aim_on()
        // swung 4 m wide of the turn, beyond the corner's line: the next corner, not back to this one
        => Assert.Equal(1, DriveSteer.Aim(new(-400, 2100), LTurn, Start, 0, SteerProfile.Drive));

    [Fact]
    public void The_aim_never_goes_past_the_last_corner()
        => Assert.Equal(1, DriveSteer.Aim(new(2000, 2000), LTurn, Start, 1, SteerProfile.Drive));

    // ── the end ──

    [Fact]
    public void Arrived_near_the_end_or_just_past_it_but_not_beside_it_far_off()
    {
        Assert.True(DriveSteer.Arrived(new(1850, 2000), LTurn, Start, SteerProfile.Drive));
        Assert.True(DriveSteer.Arrived(new(2300, 2100), LTurn, Start, SteerProfile.Drive));    // coasted 3 m past it
        Assert.False(DriveSteer.Arrived(new(1500, 2000), LTurn, Start, SteerProfile.Drive));   // 5 m short
        Assert.False(DriveSteer.Arrived(new(2500, 2600), LTurn, Start, SteerProfile.Drive));   // past its line but 7.8 m off
    }

    // ── easing off ──

    [Fact]
    public void Full_push_on_the_way_easing_before_a_sharp_turn_and_the_end()
    {
        Assert.Equal(1f, DriveSteer.Tilt(300f, last: false, turnDeg: 30f, SteerProfile.Drive));
        Assert.Equal(0.5f, DriveSteer.Tilt(300f, last: false, turnDeg: 90f, SteerProfile.Drive), 3);
        Assert.Equal(SteerProfile.Drive.MinTilt, DriveSteer.Tilt(50f, last: true, turnDeg: 0f, SteerProfile.Drive));
        Assert.Equal(1f, DriveSteer.Tilt(2000f, last: true, turnDeg: 0f, SteerProfile.Drive));
    }

    [Fact]
    public void Turns_measured_between_legs()
    {
        Assert.Equal(90f, DriveSteer.TurnDeg(Start, LTurn[0], LTurn[1]), 1);
        Assert.Equal(0f, DriveSteer.TurnDeg(new(0, 0), new(0, 100), new(0, 300)), 1);
        Assert.Equal(180f, DriveSteer.TurnDeg(new(0, 0), new(0, 100), new(0, 0)), 1);
    }

    // ── the keyboard's eight ways ──

    [Theory]
    [InlineData(0f, 1f, true, false, false, false)]       // ahead: forward
    [InlineData(0.7f, 0.7f, true, false, false, true)]    // ahead right
    [InlineData(1f, 0f, false, false, false, true)]       // right
    [InlineData(0.7f, -0.7f, false, true, false, true)]   // behind right
    [InlineData(0f, -1f, false, true, false, false)]      // behind
    [InlineData(-1f, 0f, false, false, true, false)]      // left
    [InlineData(-0.7f, 0.7f, true, false, true, false)]   // ahead left
    [InlineData(0.3f, 0.95f, true, false, false, false)]  // 17 degrees right: still forward alone
    public void A_push_is_one_of_the_keyboards_eight_ways(float right, float ahead, bool f, bool b, bool l, bool r)
    {
        var k = StickFeed.Keys(right, ahead);
        Assert.Equal((f, b, l, r), (k.Forward, k.Back, k.Left, k.Right));
    }

    [Fact]
    public void A_small_push_is_no_key_and_a_half_push_presses_half_the_reads()
    {
        Assert.Equal(0f, StickFeed.Keys(0.1f, 0.1f).Duty);
        Assert.Equal(0.5f, StickFeed.Keys(0f, 0.5f).Duty, 3);
        Assert.Equal(1f, StickFeed.Keys(0f, 1f).Duty, 3);
    }

    [Fact]
    public void The_bound_keys_become_their_places_scancodes()
    {
        Assert.Equal(0x11, StickFeed.DikOfHid(0x1A));   // W
        Assert.Equal(0x1E, StickFeed.DikOfHid(0x04));   // A
        Assert.Equal(0x1F, StickFeed.DikOfHid(0x16));   // S
        Assert.Equal(0x20, StickFeed.DikOfHid(0x07));   // D
        Assert.Equal(0xC8, StickFeed.DikOfHid(0x52));   // up arrow
        Assert.Equal(0xCB, StickFeed.DikOfHid(0x50));   // left arrow
        Assert.Equal(0x2C, StickFeed.DikOfHid(0x1D));   // Z
        Assert.Equal(0, StickFeed.DikOfHid(0x3A));      // F1: not a movement key, not in the table
    }

    [Fact]
    public void The_held_stick_is_the_push_in_xinputs_shorts()
    {
        StickFeed.Set(1f, 0f);
        Assert.Equal(((short)32767, (short)0), StickFeed.Stick);
        StickFeed.Set(-2f, -2f);                          // clamped into the circle
        var (x, y) = StickFeed.Stick;
        Assert.InRange(x, (short)-23171, (short)-23169);
        Assert.InRange(y, (short)-23171, (short)-23169);
        StickFeed.Clear();
        Assert.False(StickFeed.On);
        Assert.Equal(((short)0, (short)0), StickFeed.Stick);
    }
}
