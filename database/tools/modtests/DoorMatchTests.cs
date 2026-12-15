using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>DoorMatch: which open pose a door of door_leaves.bin stands in, by the game's door list (plan 2026-11-13-door-leaves).</summary>
public class DoorMatchTests
{
    private static readonly int[] Open = { 2, 4 };   // 151_11's double door m051_106door: both leaves out, either way

    [Fact]
    public void An_opened_door_at_its_place_gives_its_open_pose()
        => Assert.Equal(4, DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 10f, 2030f, 4) }));

    [Fact]
    public void A_shut_door_adds_nothing()
    {
        Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 0f, 2020f, 0) }));
        Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 0f, 2020f, 10) }));   // barred
        Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 0f, 2020f, -1) }));  // nothing playing
    }

    [Fact]
    public void A_pose_the_data_left_out_adds_nothing()
        // pose 1: one leaf still across the doorway - door_leaves.py left it out, so the live door in it adds nothing
        => Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 0f, 2020f, 1) }));

    [Fact]
    public void The_same_id_elsewhere_is_not_this_door()
        => Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 900f, 2020f, 2) }));

    [Fact]
    public void Two_matches_are_never_guessed()
        => Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 0f, 2000f, 2), new DoorMatch.LiveDoor(5, 50f, 2040f, 2) }));

    [Fact]
    public void A_door_of_a_second_room_matches_by_its_bare_resId()
        // the data writes room key x 1600 + resId; MovingCollision's second try is the bare resId
        => Assert.Equal(2, DoorMatch.OpenPose(1605, 0f, 2020f, Open, new[] { new DoorMatch.LiveDoor(5, 0f, 2020f, 2) }));

    [Fact]
    public void Another_rooms_whole_id_is_not_this_door_even_at_its_place()
        // room key 3 (4820) against the data's room key 4 (6420): the data's keys are the game's (dungeon_map.read_map), a mismatch is another door
        => Assert.False(DoorMatch.Same(6420, 0f, 1200f, new DoorMatch.LiveDoor(4820, 20f, 1180f, 0)));

    [Fact]
    public void No_door_list_no_pose()
        => Assert.Null(DoorMatch.OpenPose(5, 0f, 2020f, Open, Array.Empty<DoorMatch.LiveDoor>()));

    // A shut door's body as a keep-off outline: a box 3.7 m wide (x) and 1.5 m deep (z) around (-4200, 1150), 3.5 m tall on a floor at 0 - 151_19's
    // door08 (model 51_100). The night's stop (-4119, 1076) lay inside it; where the game held Joker, (-4128, 1222), was 42 cm off its edge.
    private static System.Numerics.Vector3[] Box(float x0, float x1, float z0, float z1, float y0, float y1)
    {
        System.Numerics.Vector3 P(float x, float y, float z) => new(x, y, z);
        return new[]
        {
            P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0),   P(x0, y0, z0), P(x1, y1, z0), P(x0, y1, z0),   // the z0 face
            P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1),   P(x0, y0, z1), P(x1, y1, z1), P(x0, y1, z1),   // the z1 face
            P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1),   P(x1, y0, z0), P(x1, y0, z1), P(x1, y1, z1),   // the ends
        };
    }

    [Fact]
    public void A_stop_inside_or_against_the_shut_door_is_too_close()
    {
        var segs = DoorMatch.BodySegments(Box(-4384, -4016, 1075, 1225, 0, 350), 0f);
        Assert.True(DoorMatch.TooClose(segs, -4119, 1076, DoorMatch.BodyClearCm));    // the night's stop, on the body's far face
        Assert.True(DoorMatch.TooClose(segs, -4128, 1250, DoorMatch.BodyClearCm));    // 25 cm off its near face
        Assert.False(DoorMatch.TooClose(segs, -4128, 1290, DoorMatch.BodyClearCm));   // 65 cm off: a body stands there
    }

    /// <summary>153_7's door 1603 (door_leaves.py --field D153_007): its laid-out frame x -2480..-2420, z -2957..-2643, middle (-2450, -2800) where the
    /// scanner lists it; the game's model stands at its hinge, 157 cm off along the frame (Haru's walk into it shut, 2026-11-28).</summary>
    [Fact]
    public void A_live_door_is_placed_at_its_frames_middle()
    {
        var data = new[] { (1603, -2450f, -2800f), (1604, -2800f, 2150f), (1602, -50f, 2900f) };
        var hinge = new DoorMatch.LiveDoor(1603, -2450f, -2957f, 0);
        Assert.Equal((-2450f, -2800f), DoorMatch.Doorway(hinge, data));
        // no data for it, or two that fit: the model's own place
        var unknown = new DoorMatch.LiveDoor(1999, 100f, 100f, 0);
        Assert.Equal((100f, 100f), DoorMatch.Doorway(unknown, data));
        var twins = new[] { (1603, -2450f, -2800f), (1603, -2450f, -2900f) };
        Assert.Equal((-2450f, -2957f), DoorMatch.Doorway(hinge, twins));
        // with its half width: the frame's longer side, 314 cm
        var sized = new[] { (1603, -2450f, -2800f, 157f) };
        Assert.Equal((-2450f, -2800f, 157f), DoorMatch.Doorway(new DoorMatch.LiveDoor(1603, -2450f, -2800f, 0), sized));
        Assert.Equal(0f, DoorMatch.Doorway(unknown, sized).Half);
    }

    [Fact]
    public void A_door_body_out_of_the_body_band_keeps_nothing_off()
        // the same box hanging 2 m up (a lintel-like part): nothing a body meets
        => Assert.Empty(DoorMatch.BodySegments(Box(-4384, -4016, 1075, 1225, 200, 350), 0f));
}
