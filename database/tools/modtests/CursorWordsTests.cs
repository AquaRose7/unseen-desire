using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// The map cursor's words (Haru, 2026-10-18: the cursor says "the player" when it stops on Joker; comma = where it is from you).
public class CursorWordsTests
{
    [Fact] public void OnJoker_IsYou() => Assert.Equal("On you.", CursorWords.Where(30, 20, 0, 40));

    [Fact] public void Far_GivesDirectionDistanceAndWalk()
        => Assert.Equal("13 meters north east of you, 15 meters to walk.", CursorWords.Where(900, -900, 0, 1500));

    [Fact] public void OneLevelUp()
        => Assert.Equal("5 meters north of you, 7 meters to walk, one level up.", CursorWords.Where(0, -500, 450, 700));

    [Fact] public void TwoLevelsDown_NoRoute()
        => Assert.Equal("5 meters south of you, 2 levels down, no walking route.", CursorWords.Where(0, 500, -800, null));

    [Fact] public void CloseIsOneMeter() => Assert.Equal("1 meter east of you, 1 meter to walk.", CursorWords.Where(120, 0, 0, 130));

    [Fact] public void Turns_SaysTheNewCompassPoint() => Assert.Equal("Turns east.", CursorWords.Turns(new Vector2(1, 0)));


    // the top-down cursor's turns, against the PRESSED way (live, 156_4: a diagonal held along a jagged wall said four turns)
    private static readonly Vector2 N = new(0, -1), E = new(1, 0), W = new(-1, 0), SW = Vector2.Normalize(new(-1, 1));

    [Fact] public void TopDown_SlideAlongAWall_SaysNothing()
    {
        var said = SW;
        Assert.Null(CursorWords.TopDownTurn(SW, ref said, W));
        Assert.Null(CursorWords.TopDownTurn(SW, ref said, SW));
        Assert.Null(CursorWords.TopDownTurn(SW, ref said, W));
    }

    [Fact] public void TopDown_ABend_SaysItOnce_ThenTheWayBack()
    {
        var said = N;
        Assert.Equal("Turns east.", CursorWords.TopDownTurn(N, ref said, E));
        Assert.Null(CursorWords.TopDownTurn(N, ref said, E));
        Assert.Equal("Turns north.", CursorWords.TopDownTurn(N, ref said, N));
        Assert.Null(CursorWords.TopDownTurn(N, ref said, N));
    }

    [Fact] public void TopDown_OnAroundTheBend_SaysTheNextPoint()
    {
        var said = N;
        Assert.Equal("Turns east.", CursorWords.TopDownTurn(N, ref said, E));
        Assert.Equal("Turns south.", CursorWords.TopDownTurn(N, ref said, new(0, 1)));
    }
}
