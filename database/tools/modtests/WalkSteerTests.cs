using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>The stick walk's steering on foot (plan `2026-11-12-stick-walk.md`, Task 3), from the measurements of 2026-11-12 (ledger): 45 – 70 %
/// of the stick walks at one steady ~3.2 m/s and under 40 % he does not move, so the walk never eases by tilt — it pushes 0.55 all the way and
/// stops pushing a coast's length before the end; running is the game's dash on top, dropped near the end and before a sharp turn.</summary>
public class WalkSteerTests
{
    private static readonly Vector2 Start = new(0, 0);
    private static readonly List<Vector2> Straight = new() { new(0, 1000) };

    [Fact]
    public void WalkPushesTheWalkingTiltAllTheWay()
    {
        Assert.Equal(0.55f, DriveSteer.Tilt(2000f, last: true, turnDeg: 0f, SteerProfile.Walk), 3);
        Assert.Equal(0.55f, DriveSteer.Tilt(60f, last: true, turnDeg: 0f, SteerProfile.Walk), 3);
        Assert.Equal(0.55f, DriveSteer.Tilt(100f, last: false, turnDeg: 120f, SteerProfile.Walk), 3);
    }

    [Fact]
    public void DashOnlyWhenTheRunIsHeldAndTheWayIsClear()
    {
        var w = SteerProfile.Walk;
        Assert.True(DriveSteer.Dash(1000f, last: true, turnDeg: 0f, w, run: true));     // far from the end
        Assert.False(DriveSteer.Dash(200f, last: true, turnDeg: 0f, w, run: true));     // the last two metres: walk in
        Assert.True(DriveSteer.Dash(200f, last: false, turnDeg: 30f, w, run: true));    // a gentle turn ahead
        Assert.False(DriveSteer.Dash(200f, last: false, turnDeg: 90f, w, run: true));   // a sharp one
        Assert.False(DriveSteer.Dash(1000f, last: true, turnDeg: 0f, w, run: false));   // not held: never
    }

    [Fact]
    public void ArrivesACoastBeforeTheEnd()
    {
        Assert.True(DriveSteer.Arrived(new(0, 980), Straight, Start, SteerProfile.Walk));    // 20 cm short: he coasts the rest
        Assert.False(DriveSteer.Arrived(new(0, 950), Straight, Start, SteerProfile.Walk));   // 50 cm short: keep walking
        Assert.True(DriveSteer.Arrived(new(0, 1020), Straight, Start, SteerProfile.Walk));   // 20 cm past it: on it, as near as a coast
    }

    // THE DRIFT (the night sweep's pilot, 2026-11-13, 151_2's Chest 1): aimed at a corner 17 m away he drifted 1.3 m off the clear leg and into a
    // wall the walk map has. The walk aims at a point ON the leg a short way ahead of where he is, so he is pulled back onto it at once.
    [Fact]
    public void TheCarrotStaysOnTheLeg()
    {
        var leg = new List<Vector2> { new(0, 2000) };
        var c = DriveSteer.Carrot(new(100, 500), leg, Start, 0, SteerProfile.Walk);   // a metre east of the leg x = 0
        Assert.Equal(0f, c.X, 1);                                                        // the carrot is on the leg
        Assert.Equal(500f + SteerProfile.Walk.LookaheadCm, c.Y, 1);                      // a lookahead past his projection
    }

    [Fact]
    public void TheCarrotNeverPassesTheCorner()
    {
        var leg = new List<Vector2> { new(0, 1000), new(1000, 1000) };
        var c = DriveSteer.Carrot(new(0, 950), leg, Start, 0, SteerProfile.Walk);
        Assert.Equal(new Vector2(0, 1000), c);                                           // no cutting the corner's wall edge
    }

    [Fact]
    public void TheCarAimsAtTheCornerAsBefore()
    {
        var leg = new List<Vector2> { new(0, 2000) };
        Assert.Equal(new Vector2(0, 2000), DriveSteer.Carrot(new(300, 500), leg, Start, 0, SteerProfile.Drive));
    }

    // A BODY'S WIDTH (151_6's Wooden Box 2, the night sweep): the route keeps one 20 cm cell off a blocked cell, his body reaches 40 - 45 cm;
    // the game held him beside it. The walk leans away from open ground ending closer than the profile's reach, in proportion.
    [Fact]
    public void LeansAwayFromAWallBeside()
    {
        // a wall 20 cm to the west (-X), open everywhere else
        var lean = DriveSteer.Repel(d => d.X < -0.9f ? 20f : 999f, SteerProfile.Walk.RepelCm);
        Assert.True(lean.X > 0.3f);                       // pushed east, away from it
        Assert.InRange(lean.Y, -0.05f, 0.05f);
    }

    [Fact]
    public void ACorridorsTwoWallsCancel()
    {
        var lean = DriveSteer.Repel(d => MathF.Abs(d.X) > 0.9f ? 30f : 999f, SteerProfile.Walk.RepelCm);
        Assert.InRange(lean.Length(), 0f, 0.01f);
    }

    [Fact]
    public void NoLeanInTheOpen() => Assert.Equal(Vector2.Zero, DriveSteer.Repel(_ => 999f, SteerProfile.Walk.RepelCm));

    [Fact]
    public void TheWalkDoesNotArrivePastItsStop()
    {
        // the car may coast past its end; on foot he turns back to it (151_6's Door to East Building Annex: 40 cm past, outside its trigger)
        Assert.False(DriveSteer.Arrived(new(0, 1040), Straight, Start, SteerProfile.Walk));
        Assert.True(DriveSteer.Arrived(new(0, 1020), Straight, Start, SteerProfile.Walk));
    }

    [Fact]
    public void AimsAtTheNextCornerCloseToIt()
    {
        var turn = new List<Vector2> { new(0, 1000), new(1000, 1000) };
        Assert.Equal(0, DriveSteer.Aim(new(0, 900), turn, Start, 0, SteerProfile.Walk));    // a metre short of the corner
        Assert.Equal(1, DriveSteer.Aim(new(0, 960), turn, Start, 0, SteerProfile.Walk));    // 40 cm: on to the next
    }
}
