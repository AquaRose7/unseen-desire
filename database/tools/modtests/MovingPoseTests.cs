using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class MovingPoseTests
{
    // The Throne Room's portcullis M051_034: its poses' boxes, as movable.bin has them
    private static Vector3[] Box(float x0, float y0, float z0, float x1, float y1, float z1) => new[] { new Vector3(x0, y0, z0), new Vector3(x1, y1, z1) };

    private static readonly Dictionary<int, Vector3[]> Fence = new()
    {
        [-1] = Box(933, 1071, 826, 1265, 1646, 880),
        [0] = Box(933, 1071, 826, 1265, 1646, 880),
        [1] = Box(933, 721, 826, 1265, 1296, 880),
        [2] = Box(933, 721, 826, 1265, 1296, 880),
        [3] = Box(933, 1071, 826, 1265, 1646, 880),
    };

    private static Vector3 Node(float y) => new(1099.2f, y, 852.9f);

    [Fact]
    public void Lowered_ByItsNodes_IsTheLoweredPose() // live: res 46, the animation number -1, nodes at 699.5, 721.4, 949.5
        => Assert.Equal(1, MovingPose.FromNodes(Fence, new[] { Node(699.5f), Node(721.4f), Node(949.5f) }));

    [Fact]
    public void Raised_StaysLaidOut() // live: res 26, nodes at 699.5, 1071.4, 1299.5: in both boxes at 1071, only the raised one holds 1299
        => Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(Fence, new[] { Node(699.5f), Node(1071.4f), Node(1299.5f) }));

    [Fact]
    public void ATie_StaysLaidOut() // live: res 47, nodes at 699.5, 1071.4 and a third elsewhere
        => Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(Fence, new[] { Node(699.5f), Node(1071.4f), new Vector3(-900, 0, -800) }));

    [Fact]
    public void NodesInNoPose_StaysLaidOut()
        => Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(Fence, new[] { new Vector3(0, 0, 0), new Vector3(5000, 5000, 5000) }));

    [Fact]
    public void NoNodes_StaysLaidOut() => Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(Fence, ReadOnlySpan<Vector3>.Empty));

    // the fourth Palace's 155_2 platform (155_021): laid out x -789..811, y -700..-600, z 427..2027; a node at its place stands laid out, one moved
    // 14 m down (its pose 1) or 20 m aside does not
    private static readonly Dictionary<int, Vector3[]> Platform = new()
    {
        [MovingPose.LaidOut] = Box(-789, -700, 427, 811, -600, 2027),
        [1] = Box(-789, -2100, 427, 811, -2000, 2027),
    };

    [Fact]
    public void A_node_at_its_laid_out_place_stands_laid_out()
        => Assert.True(MovingPose.StandsLaidOut(Platform, new[] { new Vector3(11, -600, 1227) }));

    [Fact]
    public void A_node_moved_away_does_not()
    {
        Assert.False(MovingPose.StandsLaidOut(Platform, new[] { new Vector3(11, -2050, 1227) }));
        Assert.False(MovingPose.StandsLaidOut(Platform, new[] { new Vector3(2011, -650, 1227) }));
        Assert.False(MovingPose.StandsLaidOut(Platform, ReadOnlySpan<Vector3>.Empty));
    }

    // Madarame's 153_3 shutter M153_004 (moving_nodes.txt), live 2026-11-24: its opening done, the game says -1, atari_grill 310.5 up - every node in both boxes
    private static readonly Dictionary<int, Vector3[]> ShutterBoxes = new()
    {
        [MovingPose.LaidOut] = Box(-3900, 900, -3988, -3300, 1300, -3912),
        [1] = Box(-3900, 900, -3988, -3300, 1524, -3912),
        [2] = Box(-3900, 900, -3988, -3300, 1524, -3912),
    };
    private static Vector3 At(float y) => new(-3600f, y, -3950f);
    private static readonly Dictionary<int, Vector3[]> ShutterPlaces = new()
    {
        [MovingPose.LaidOut] = new[] { At(900), At(900), At(900) },
        [0] = new[] { At(900), At(900), At(900) },
        [1] = new[] { At(900), At(1210.5f), At(900) },
        [2] = new[] { At(900), At(1210.5f), At(900) },
    };

    [Fact]
    public void AnOpenedShutter_ByItsNodePlaces_IsOpen()
    {
        var live = new[] { At(900), At(1210.499f), At(900) };
        Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(ShutterBoxes, live));               // the boxes: a tie (the bug)
        Assert.Equal(1, MovingPose.FromNodes(ShutterBoxes, live, ShutterPlaces));                 // the places: open
        Assert.False(MovingPose.StandsLaidOut(ShutterBoxes, live, ShutterPlaces));               // not a wall
        Assert.True(MovingPose.StandsLaidOut(ShutterBoxes, new[] { At(900), At(900), At(900) }, ShutterPlaces));   // shut: laid out
    }

    // A player's log, 2026-12-13 (Haru: "the game can't just close your way before you enter a save room"): after a reload the open shutter read laid out for
    // eight minutes, every unexplored area behind it "no walking route"; the next reload read it open. The grill node need not be among the first three listed.
    [Fact]
    public void AnOpenedShutter_WhoseGrillIsListedLater_IsOpen()
    {
        var live = new[] { At(900), At(900), At(900), At(1210.5f), At(900) };
        Assert.Equal(1, MovingPose.ByPlaces(ShutterPlaces, live));
        Assert.Equal(1, MovingPose.FromNodes(ShutterBoxes, live, ShutterPlaces));
        Assert.False(MovingPose.StandsLaidOut(ShutterBoxes, live, ShutterPlaces));
    }

    [Fact]
    public void AShutShutter_ManyNodesAtItsBase_StaysLaidOut()
    {
        var live = new[] { At(900), At(900), At(900), At(900), At(900), At(900) };
        Assert.Equal(MovingPose.LaidOut, MovingPose.ByPlaces(ShutterPlaces, live));
        Assert.True(MovingPose.StandsLaidOut(ShutterBoxes, live, ShutterPlaces));
    }

    [Fact]
    public void Plausible_StopsAtTheFirstNodeThatIsNoPlaceNearTheModel()
    {
        Assert.Equal(3, MovingPose.Plausible(new[] { At(900), At(1210.5f), At(900), new Vector3(90000f, 0, 0), At(900) }));   // past the array: elsewhere
        Assert.Equal(2, MovingPose.Plausible(new[] { At(900), At(900), new Vector3(float.NaN, 0, 0) }));
        Assert.Equal(0, MovingPose.Plausible(ReadOnlySpan<Vector3>.Empty));
    }

    [Fact]
    public void TheBoxes_StillCountOnlyTheFirstThree()
    {
        // a part in motion (no pose's places held): the boxes decide by the first three nodes, as they did when only three were read
        var live = new[] { At(1000), At(1000), At(1000), At(1400), At(1400), At(1400) };
        Assert.Null(MovingPose.ByPlaces(ShutterPlaces, live));
        Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(ShutterBoxes, live, ShutterPlaces));
    }

    [Fact]
    public void NodePlaces_MatchInAnyOrder_AndOnlyAsManyAsTheModelHas()
    {
        // 153_3's wall gim 3217 lives with its nodes 1 and 2 swapped; the portcullis has two collision nodes and a third node that is not one
        var gim = new Dictionary<int, Vector3[]>
        {
            [MovingPose.LaidOut] = new[] { new Vector3(140.5f, 600, 1587.8f), new Vector3(140.5f, 600, 1586.1f), new Vector3(140.5f, 600, 1590f) },
            [2] = new[] { new Vector3(140.5f, 600, 1587.8f), new Vector3(140.5f, -50, 1586.1f), new Vector3(140.5f, 600, 1590f) },
        };
        Assert.Equal(2, MovingPose.ByPlaces(gim, new[] { new Vector3(140.5f, 600, 1587.8f), new Vector3(140.5f, 600, 1590f), new Vector3(140.5f, -50, 1586.1f) }));
        var portcullis = new Dictionary<int, Vector3[]>
        {
            [MovingPose.LaidOut] = new[] { Node(699.5f), Node(1071.4f) },
            [1] = new[] { Node(699.5f), Node(721.4f) },
        };
        Assert.Equal(1, MovingPose.FromNodes(Fence, new[] { Node(699.5f), Node(721.4f), Node(949.5f) }, portcullis));
        Assert.Equal(MovingPose.LaidOut, MovingPose.FromNodes(Fence, new[] { Node(699.5f), Node(1071.4f), Node(1299.5f) }, portcullis));
        Assert.Null(MovingPose.ByPlaces(portcullis, new[] { Node(699.5f), Node(900f) }));         // in motion: the boxes decide
    }

    [Fact]
    public void AModelMovedWhole_GivesItsOffset()
    {
        // 156_11's elevator car, pose 3 (moving_nodes.txt), and its nodes read live with the car twelve meters up (2026-11-26)
        var pose3 = new[] { new Vector3(300, 1601, -2400), new Vector3(300, 1601, -2400), new Vector3(560, -18399, -2400), new Vector3(40, 1481, -2400) };
        var up = new[] { new Vector3(300, 2801, -2400), new Vector3(300, 2801, -2400), new Vector3(560, -17199, -2400) };
        Assert.Equal(new Vector3(0, 1200, 0), MovingPose.Shift(pose3, up));
        Assert.Null(MovingPose.Shift(pose3, new[] { new Vector3(300, 1601, -2400), new Vector3(300, 1601, -2400), new Vector3(560, -18399, -2400) }));   // where the file lays it
        Assert.Null(MovingPose.Shift(pose3, new[] { new Vector3(300, 2801, -2400), new Vector3(300, 1601, -2400), new Vector3(560, -18399, -2400) }));   // not all alike: in motion
    }

    [Fact]
    public void APlacesLine_ReadsWhole()
    {
        var p = MovingPose.ParsePlaces("F153_003 11 2 -3600.0 900.0 -3950.0 -3600.0 1210.5 -3950.0")!.Value;
        Assert.Equal((153, 3, 11, 2), (p.Major, p.Minor, p.ResId, p.Pose));
        Assert.Equal(new[] { At(900), At(1210.5f) }, p.Places);
        Assert.Null(MovingPose.ParsePlaces("# comment"));
        Assert.Null(MovingPose.ParsePlaces("F153_003 11 2 1 2"));
    }

    [Fact]
    public void NoLaidOutPose_ThePoseThatHoldsThemWins()
    {
        var poses = new Dictionary<int, Vector3[]> { [0] = Box(0, 0, 0, 10, 10, 10), [1] = Box(100, 0, 0, 110, 10, 10) };
        Assert.Equal(1, MovingPose.FromNodes(poses, new[] { new Vector3(105, 5, 5) }));
    }
}
