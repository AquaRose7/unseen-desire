using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>The game's own prompt test (FUN_1410A7370, FUN_1410A6730), on records read live on 2026-11-01.</summary>
public class PromptZoneTests
{
    [Fact]
    public void A_hooks_anchor_asks_for_the_camera_too_and_faces_like_a_point()
    {
        var hook = PromptZone.Anchor(100f, 1216f, 0f);
        Assert.True(hook.IsHook);
        Assert.False(hook.HasArea);
        Assert.False(PromptZone.Toward(100f, 0f).IsHook);
        Assert.Equal(PromptZone.Toward(100f, 0f).FaceFrom(0f, 0f), hook.FaceFrom(0f, 0f));
    }

    [Fact]
    public void A_hook_is_high_when_it_is_too_steep_for_a_level_camera()
    {
        // the East Building's: 12 m up, 6 m away
        Assert.True(PromptZone.Anchor(2259f, 1216f, -7485f).AnchorHigh(2165f, 0f, -6857f));
        // the Annex's: 6.5 m up, 14 m away
        Assert.False(PromptZone.Anchor(4416f, 1446f, -4844f).AnchorHigh(5791f, 800f, -4854f));
        // no height known, or not a hook: never
        Assert.False(PromptZone.Toward(0f, 0f).AnchorHigh(0f, 0f, 100f));
    }

    // The Castle Gate's Velvet Room door, 151_1 list B record 1: quad, mode 3. Joker's "Examine, Velvet Room" came walking east.
    private static readonly PromptZone VelvetDoor = new(PromptZone.Quad, 3, new(370, -692), 122f, new(409, -558), new(504, -653), new(236, -731), new(331, -825));
    // West Building 2F, a lever's quad (151_3 B 7): mode 3, the quad's C1 C3 edge is its west.
    private static readonly PromptZone Lever = new(PromptZone.Quad, 3, new(2270, -2243), 70f, new(2344, -2313), new(2196, -2313), new(2344, -2173), new(2196, -2173));
    // West Building 2F, Shelf 1: quad, mode 5; the object stands at (2620, -3683), outside it.
    private static readonly PromptZone Shelf = new(PromptZone.Quad, 5, new(2544, -3689), 104f, new(2597, -3793), new(2491, -3793), new(2597, -3585), new(2491, -3585));
    // A loot circle (151_3 C 2): radius 119.6, mode 1.
    private static readonly PromptZone Loot = new(PromptZone.Circle, 1, new(-1685, -6450), 119.6f, new(-1565, -6450), new(-1565, -6450), new(-1805, -6450), new(-1805, -6450));

    [Fact]
    public void QuadHoldsItsCentreAndNotWhereJokerStoodOutsideIt()
    {
        Assert.True(VelvetDoor.Contains(370, -692));
        Assert.False(VelvetDoor.Contains(265, -590));
    }

    [Fact]
    public void TheThingItselfCanStandOutsideItsTrigger() => Assert.False(Shelf.Contains(2620, -3683));

    [Fact]
    public void AnEdgeModeWantsTheEdgesWayFromAnywhereInTheZone()
    {
        // the way from the centre to the middle of C1 C3: north east
        Assert.True(VelvetDoor.FacingOk(340, -660, 0.7071f, -0.7071f));
        Assert.True(VelvetDoor.FacingOk(400, -720, 0.7071f, -0.7071f));
        Assert.True(VelvetDoor.FacingOk(370, -692, 1f, 0f));       // east: 45 degrees off
        Assert.False(VelvetDoor.FacingOk(370, -692, 0f, 1f));      // south
        Assert.False(VelvetDoor.FacingOk(370, -692, -1f, 0f));     // west
    }

    [Fact]
    public void FacingTheCentreIsNotEnoughForAnEdgeMode()
    {
        // standing north east of the centre, toward the centre is south west: the old turn. The game says no.
        Assert.True(VelvetDoor.Contains(400, -720));
        var towardCentre = Vector2.Normalize(new Vector2(370 - 400, -692 + 720));
        Assert.False(VelvetDoor.FacingOk(400, -720, towardCentre.X, towardCentre.Y));
    }

    [Fact]
    public void FaceFromGivesAWayTheGameTakes()
    {
        foreach (var zone in new[] { VelvetDoor, Lever, Shelf })
        {
            var way = zone.FaceFrom(zone.Centre.X + 3, zone.Centre.Y + 3);
            Assert.NotNull(way);
            Assert.True(zone.FacingOk(zone.Centre.X + 3, zone.Centre.Y + 3, way!.Value.X, way.Value.Y));
            Assert.Equal(1f, way.Value.Length(), 3);
        }
    }

    [Fact]
    public void ModeZeroTakesAnyFacingAndNamesNone()
    {
        var any = VelvetDoor with { Mode = 0 };
        Assert.Null(any.FaceFrom(370, -692));
        Assert.True(any.FacingOk(370, -692, 0f, 1f));
        Assert.True(any.FacingOk(370, -692, -1f, 0f));
    }

    [Fact]
    public void ModeOneOfAQuadWantsTheCentreWithinSixty()
    {
        var z = VelvetDoor with { Mode = 1 };
        var way = z.FaceFrom(400, -720)!.Value;
        Assert.True(z.FacingOk(400, -720, way.X, way.Y));
        Assert.False(z.FacingOk(400, -720, -way.X, -way.Y));
    }

    [Fact]
    public void ACircleWantsItsCentreWithinNinety()
    {
        Assert.True(Loot.Contains(-1685, -6400));
        Assert.False(Loot.Contains(-1685, -6300));
        Assert.True(Loot.FacingOk(-1685, -6400, 0f, -1f));
        Assert.True(Loot.FacingOk(-1685, -6400, 0.9f, -0.1f));     // just under 90 degrees
        Assert.False(Loot.FacingOk(-1685, -6400, 0f, 1f));
        Assert.Equal(new Vector2(0, -1), Loot.FaceFrom(-1685, -6400));
    }

    [Fact]
    public void ACircleOfAnyOtherModeTakesAnyFacing()
    {
        var any = Loot with { Mode = 0 };
        Assert.Null(any.FaceFrom(-1685, -6400));
        Assert.True(any.FacingOk(-1685, -6400, 0f, 1f));
    }

    [Fact]
    public void ANegatedModeTakesEveryEdgeButThatOne()
    {
        // 133 = 0x85: not edge 5 (C2 C0)
        var z = Lever with { Mode = 133 };
        var refused = z with { Mode = 5 }; var way = refused.FaceFrom(2270, -2243)!.Value;
        Assert.False(z.FacingOk(2270, -2243, way.X, way.Y));
        Assert.True(z.FacingOk(2270, -2243, -way.X, -way.Y));
    }

    [Fact]
    public void AGrappleHasNoAreaOnlyAWay()
    {
        var z = PromptZone.Toward(960, 1879);
        Assert.False(z.HasArea);
        Assert.True(z.Contains(1312, 1872));
        Assert.True(z.FacingOk(1312, 1872, -1f, 0f));
        Assert.False(z.FacingOk(1312, 1872, 1f, 0f));              // the walk's old turn: on along its last leg, east
        Assert.True(z.FaceFrom(1312, 1872)!.Value.X < -0.99f);
    }

    [Fact]
    public void APersonIsTalkedToFromARingBeforeThem()
    {
        var z = PromptZone.Around(100, 100);
        Assert.True(z.HasArea);
        Assert.False(z.Contains(100, 100));               // on them: no distance, no facing
        Assert.False(z.Contains(100, 150));               // inside their body's reach
        Assert.True(z.Contains(100, 200));
        Assert.False(z.Contains(100, 300));
        Assert.True(z.Reaches(100, 150));                 // still near enough for the game
        Assert.False(z.Reaches(100, 300));
    }

    [Fact]
    public void AWideTalkRadiusWidensTheRing()
    {
        var z = PromptZone.Around(100, 100, 170f);
        Assert.True(z.Contains(100, 260));
        Assert.False(z.Contains(100, 280));
        Assert.True(z.Reaches(100, 150));
        var small = PromptZone.Around(100, 100, 50f);     // too small to trust: the plain ring
        Assert.True(small.Contains(100, 200));
    }

    [Fact]
    public void APersonWantsToBeWithinSeventyDegrees()
    {
        var z = PromptZone.Around(100, 100);
        var way = z.FaceFrom(100, 200)!.Value;
        Assert.Equal(new Vector2(0, -1), way);
        Assert.True(z.FacingOk(100, 200, 0f, -1f));
        Assert.True(z.FacingOk(100, 200, 0.9f, -0.4359f));     // 64 degrees off
        Assert.False(z.FacingOk(100, 200, 0.97f, -0.243f));    // 76 degrees off
        Assert.False(z.FacingOk(100, 200, 0f, 1f));
    }

    /// <summary>A person who must FACE Joker (RE §143): Iwai in the airsoft shop, read live 2026-11-28 - at (-178, 62), talk radius 200, view 90
    /// degrees, facing (0.857, 0.515). Haru's two walks stopped at (-42, -47) and (-41, -48): 1.7 m off, 57 degrees off his facing, no prompt. The
    /// third, at (-34, 164), had "Talk, Iwai".</summary>
    [Fact]
    public void APersonWhoMustFaceHimIsTalkedToOnlyFromTheirViewCone()
    {
        var iwai = PromptZone.Around(-178, 62, 200f, new Vector2(0.857f, 0.515f), 90f, 0f);
        Assert.False(iwai.Contains(-42, -47));              // Haru's stop: in reach, out of his view
        Assert.False(iwai.Reaches(-42, -47));
        Assert.True(iwai.Contains(-34, 164));               // the stop that had the prompt
        Assert.True(iwai.Reaches(-34, 164));
        // the walk aims into the cone when it comes from beside its edge ...
        var aim = iwai.AimFrom(-33, -9);
        Assert.True(iwai.InView(aim.X, aim.Y));
        Assert.True(iwai.Contains(aim.X, aim.Y));
        // ... and from right behind them, onto the nearer edge
        var behind = iwai.AimFrom(-300, -100);
        Assert.True(iwai.InView(behind.X, behind.Y));
        Assert.True(iwai.Contains(behind.X, behind.Y));
        // a wide view (270): behind them stays out, beside them is in
        var wide = PromptZone.Around(0, 0, 200f, new Vector2(0f, 1f), 270f, 0f);
        Assert.False(wide.Contains(0, -150));
        Assert.True(wide.Contains(150, 0));
        var round = wide.AimFrom(0, -500);
        Assert.True(wide.InView(round.X, round.Y));
        // any side: no view limit, or inside the inner radius
        var anySide = PromptZone.Around(-178, 62, 200f, new Vector2(0.857f, 0.515f), 360f, 0f);
        Assert.True(anySide.Contains(-42, -47));
        var near = PromptZone.Around(-178, 62, 200f, new Vector2(0.857f, 0.515f), 90f, 180f);
        Assert.True(near.Contains(-42, -47));               // 167 cm, inside an inner radius of 180
        var noFacing = PromptZone.Around(-178, 62, 200f, null, 90f, 0f);
        Assert.True(noFacing.Contains(-42, -47));           // facing unread: the ring as before
    }

    [Fact]
    public void TheWalkAimsAtTheRingOnItsOwnSide()
    {
        var z = PromptZone.Around(100, 100);
        var aim = z.AimFrom(100, 1000);
        Assert.Equal(100f, aim.X, 2);
        Assert.Equal(200f, aim.Y, 2);
        Assert.Equal(new Vector2(0, 0), VelvetDoor.AimFrom(0, 0) - VelvetDoor.Centre);
    }

    [Fact]
    public void AChestIsOpenedFromItsNearRadiusFacingIt()
    {
        var z = PromptZone.AChest(0, 0);
        Assert.True(z.Contains(0, 100));
        Assert.False(z.Contains(0, 130));
        Assert.Equal(new Vector2(0, -1), z.FaceFrom(0, 100));
    }

    [Fact]
    public void AnUnknownShapeHoldsNothing()
    {
        var z = VelvetDoor with { Shape = 7 };
        Assert.False(z.HasArea);
        Assert.False(z.Contains(370, -692));
    }

    [Fact]
    public void WellInsideKeepsOffTheEdge()
    {
        Assert.True(Lever.ContainsWell(2270, -2243, 10f));
        Assert.True(Lever.Contains(2340, -2243));
        Assert.False(Lever.ContainsWell(2340, -2243, 10f));
    }

    // 155_5's action zones (navmesh/action_zones.txt rows 61 and 33), their ways toward the pairs' spots (palace_actions.txt)
    private static PromptZone ZoneOf(float x0, float z0, float x1, float z1)
        => new(PromptZone.Quad, 0, new((x0 + x1) / 2, (z0 + z1) / 2), 0f, new(x0, z0), new(x1, z0), new(x0, z1), new(x1, z1));

    [Fact]
    public void A_slant_way_across_a_ledge_turns_square_to_it()
    {
        var jumpDown12 = ZoneOf(-1534.5f, 2043.9f, -1434.5f, 2293.9f);
        var sq = jumpDown12.SquareTo(new Vector2(-0.755f, -0.656f), 20f);
        Assert.NotNull(sq);
        Assert.Equal(-1f, sq!.Value.X, 3);
        Assert.Equal(0f, sq.Value.Y, 3);
    }

    [Fact]
    public void A_square_way_stays_as_it_is()
    {
        var jumpDown2 = ZoneOf(2074.6f, -1233.5f, 2194.1f, -1153.5f);
        Assert.Null(jumpDown2.SquareTo(new Vector2(0f, -1f), 20f));
        Assert.Null(jumpDown2.SquareTo(new Vector2(0.3f, -0.95f), 20f));          // 18 degrees off: kept
        Assert.Null(PromptZone.AChest(0, 0).SquareTo(new Vector2(1f, 0f), 20f));   // not a quad
    }

    // Jump Down 12's square way from its zone's centre crosses its pair's quad (Climb 7, action_zones.txt row 60); a ray away from it does not
    [Fact]
    public void The_square_way_still_crosses_the_pairs_quad()
    {
        var climb7 = ZoneOf(-1648.5f, 1958.1f, -1518.7f, 2208.1f);
        Assert.True(climb7.CrossedBy(new Vector2(-1484.5f, 2168.9f), new Vector2(-1f, 0f), 2000f));
        Assert.False(climb7.CrossedBy(new Vector2(-1484.5f, 2168.9f), new Vector2(1f, 0f), 2000f));
        Assert.False(climb7.CrossedBy(new Vector2(-1484.5f, 2400f), new Vector2(-1f, 0f), 2000f));    // beside it
    }
}
