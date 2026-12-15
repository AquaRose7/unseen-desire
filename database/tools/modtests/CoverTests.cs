using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// The covers (hiding spots) of West Building 1F, F151_014_00.FBN block 10, measured live 2026-10-18: entry 23 = the strip Joker
// jumped to (-1144 … -894, -3312), entry 61 = the point cover by the safe-room door (-910, -4339).
public class CoverTests
{
    private static readonly string Fbn = @"D:\P5R_Extracted\BASE\FIELD\DATA\F151_014_00.FBN";

    private static List<CoverParse.Cover>? Covers() => File.Exists(Fbn) ? CoverParse.Parse(File.ReadAllBytes(Fbn)) : null;

    [Fact]
    public void WestBuilding1F_Has65Covers()
    {
        if (Covers() is not { } c) return;   // the extracted data is not on this machine
        Assert.Equal(65, c.Count);
    }

    // live 2026-10-18: the game's teleport pushed Joker OFF the +0x38 point (it lies in the barrel) onto the a point, and he hid
    // there — a / b are where Joker stands, +0x38 / +0x44 the object's own edge 40 cm behind him
    [Fact]
    public void Strip23_IsTheOneJokerJumpedTo_AndHeStandsOnItsLine()
    {
        if (Covers() is not { } c) return;
        var s = c[23];
        Assert.False(s.Point);
        Assert.InRange(s.A.X, -1145f, -1143f); Assert.InRange(s.A.Z, -3313f, -3310f);
        Assert.InRange(s.B.X, -896f, -893f);
        Assert.InRange(s.Stand.X, -1021f, -1017f); Assert.InRange(s.Stand.Z, -3313f, -3310f);   // the a-b middle
    }

    [Fact]
    public void Entry61_IsAPointCover()
    {
        if (Covers() is not { } c) return;
        var p = c[61];
        Assert.True(p.Point);
        Assert.InRange(p.A.X, -911f, -909f); Assert.InRange(p.A.Z, -4340f, -4338f);
        Assert.InRange(p.Stand.Z, -4340f, -4338f);   // its own point
    }

    // the barrel by the dining room's south-west door (entry 62): facing it, the game offers "Open Door"; 22 point covers in the
    // Palaces stand 1.5 to 2 m from a door (18 of them 1.75 to 2 m) and none took a hide from the floor (61, 62 tried live)
    [Fact]
    public void PointCoverByADoor_IsNotAHidingSpot()
    {
        if (Covers() is not { } c) return;
        var doors = new[] { new Vector3(450, 0, -4150), new Vector3(-1050, 0, -4450) };
        Assert.True(CoverParse.ByDoor(c[62], doors));
        Assert.True(CoverParse.ByDoor(c[61], doors));
        Assert.False(CoverParse.ByDoor(c[58], doors));   // the barrel Haru hid at, 4.8 m from a door
    }

    [Fact] public void AStripByADoor_StaysAHidingSpot()
        => Assert.False(CoverParse.ByDoor(new CoverParse.Cover(0, 141, new(0, 0, 0), new(100, 0, 0), new(0, 0, -1), new(50, 0, 0), false), new[] { new Vector3(50, 0, 150) }));

    // Joker hid at entry 58 facing the barrel (south) — the data's facing is the way he LOOKS once hidden (north), his back to it
    [Fact] public void FaceWord_PointsAtTheCover() => Assert.Equal("south", CoverWords.Face(new Vector3(0, 0, -1)));
    [Fact] public void FaceWord_East() => Assert.Equal("west", CoverWords.Face(new Vector3(1, 0, 0)));
    [Fact] public void FaceWord_NoFacing() => Assert.Null(CoverWords.Face(Vector3.Zero));

    [Fact] public void Empty_IsNoCovers() => Assert.Empty(CoverParse.Parse(new byte[64]));

    [Fact] public void LeaveCover_SaysTheKey() => Assert.Equal("Hidden in cover. C leaves it.", CoverWords.Leave("C"));
    [Fact] public void LeaveCover_NoKeyKnown() => Assert.Equal("Hidden in cover.", CoverWords.Leave(null));
    [Fact] public void LeaveFirst_SaysTheKey() => Assert.Equal("Hidden in cover. B leaves it, then auto walk.", CoverWords.LeaveFirst("B"));
    [Fact] public void JumpToCover() => Assert.Equal("Jump: cover, south west, 6 meters.", CoverWords.Jump(CoverWords.Target.Cover, -420, 430));
    [Fact] public void JumpOntoShadow() => Assert.Equal("Jump: ambush the Shadow, north, 3 meters.", CoverWords.Jump(CoverWords.Target.Shadow, 0, -300));
    [Fact] public void NoJump() => Assert.Equal("No jump from here.", CoverWords.Jump(CoverWords.Target.None, 0, 0));
    [Fact] public void CloseIsOneMeter() => Assert.Equal("Jump: cover, east, 1 meter.", CoverWords.Jump(CoverWords.Target.Cover, 40, 0));
}
