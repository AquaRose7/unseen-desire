using p5r.accessibility.Components.Navigation;
using Xunit;
using static p5r.accessibility.Components.Navigation.RailRoute;

namespace modtests;

// The station map's routes (Haru, 2026-12-05: "a route will start that will tell you where to go like 2 up 1 right"): the game's own
// neighbour table (fld_lmap + 0x1B20, up / right / down / left), as read live on Haru's slot 1 (August 28).
public class RailRouteTests
{
    private static sbyte[] Slot1()
    {
        var t = new sbyte[Stations * 4];
        void S(int id, int up, int right, int down, int left) { t[id * 4] = (sbyte)up; t[id * 4 + 1] = (sbyte)right; t[id * 4 + 2] = (sbyte)down; t[id * 4 + 3] = (sbyte)left; }
        S(1, 11, 3, 2, 2); S(2, 33, 1, 26, -1); S(3, 16, 27, 34, 1); S(4, 15, 16, 11, 15); S(6, 21, 25, 19, 22); S(7, 15, 33, 17, -1);
        S(11, 4, 16, 1, 33); S(14, -1, 20, 21, 16); S(15, -1, 4, 7, 7); S(16, 15, 21, 11, 4); S(17, 7, 33, 2, 7); S(19, 6, 25, 26, 27);
        S(20, -1, -1, 6, 14); S(21, 14, 6, 22, 16); S(22, 21, 6, 27, 3); S(25, 6, -1, 26, 19); S(26, 19, 25, -1, 34); S(27, 22, 19, 34, 3);
        S(33, 4, 11, 2, 17); S(34, 3, 19, 26, 1);
        return t;
    }

    [Fact] public void OneUp() { var p = Path(Slot1(), 2, 33)!; Assert.Equal(new[] { Dir.Up }, p); Assert.Equal("1 up", Words(p)); }

    [Fact] public void Here() { var p = Path(Slot1(), 2, 2)!; Assert.Empty(p); Assert.Equal("here", Words(p)); }

    [Fact] public void OneRight() => Assert.Equal(new[] { Dir.Right }, Path(Slot1(), 2, 1));

    [Fact] public void TwoRight_CountedAsOneRun() { var p = Path(Slot1(), 2, 3)!; Assert.Equal(new[] { Dir.Right, Dir.Right }, p); Assert.Equal("2 right", Words(p)); }

    [Fact] public void Unlinked_IsUnreachable()
    {
        Assert.Null(Path(Slot1(), 2, 0));
        var presses = Presses(Slot1(), 2);
        Assert.Equal(-1, presses[0]);
        Assert.Equal(0, presses[2]);
        Assert.Equal(1, presses[33]);
    }

    [Fact] public void MixedRun_Words() => Assert.Equal("2 up, 1 right", Words(new[] { Dir.Up, Dir.Up, Dir.Right }));

    // a 3 x 2 grid: 0 1 2 on the bottom row, 3 4 5 above; from 0 to 5 every path costs 3 - the one with ONE turn wins
    [Fact] public void Tie_TakesTheStraighterPath()
    {
        var t = new sbyte[Stations * 4];
        void S(int id, int up, int right, int down, int left) { t[id * 4] = (sbyte)up; t[id * 4 + 1] = (sbyte)right; t[id * 4 + 2] = (sbyte)down; t[id * 4 + 3] = (sbyte)left; }
        // ids shifted by 10 (0 is no link)
        S(10, 13, 11, -1, -1); S(11, 14, 12, -1, 10); S(12, 15, -1, -1, 11);
        S(13, -1, 14, 10, -1); S(14, -1, 15, 11, 13); S(15, -1, -1, 12, 14);
        var p = Path(t, 10, 15)!;
        Assert.Equal(3, p.Count);
        int turns = 0;
        for (int i = 1; i < p.Count; i++) if (p[i] != p[i - 1]) turns++;
        Assert.Equal(1, turns);
    }

    [Fact] public void ZeroAndNegative_AreNoLink()
    {
        var t = new sbyte[Stations * 4];
        t[5 * 4 + 1] = 0;    // station 5, right: 0
        t[5 * 4 + 3] = -1;   // left: -1
        t[5 * 4] = 6;        // up: 6
        Assert.Equal(new[] { Dir.Up }, Path(t, 5, 6));
        Assert.Null(Path(t, 5, 4));
    }

    [Fact] public void Row_HangoutSpotDimmed()
        => Assert.Equal("Ueno, hangout spot, dimmed, 3 right, 1 up, 4 of 12", Row("Ueno", "hangout spot", true, "3 right, 1 up", 3, 12));

    [Fact] public void Row_AvailableHere() => Assert.Equal("Shibuya, available, here, 1 of 4", Row("Shibuya", "available", false, "here", 0, 4));

    [Fact] public void Target_BelongsToItsMap()
    {
        SetTarget(0x1000, Visit, 26);
        Assert.Equal(26, TargetFor(0x1000));
        Assert.Equal(-1, TargetFor(0x2000));
        ClearTarget();
        Assert.Equal(-1, TargetFor(0x1000));
    }

    // a target set with the visit that has just ended (the map closed in between) does not come back on the next visit at the same address
    [Fact] public void Target_BelongsToItsVisit()
    {
        int visit = Visit;
        MapClosed();
        SetTarget(0x1000, visit, 26);
        Assert.Equal(-1, TargetFor(0x1000));
        SetTarget(0x1000, Visit, 26);
        Assert.Equal(26, TargetFor(0x1000));
        MapClosed();
        Assert.Equal(-1, TargetFor(0x1000));
    }
}
