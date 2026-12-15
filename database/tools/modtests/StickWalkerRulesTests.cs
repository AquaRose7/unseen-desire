using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;
using End = p5r.accessibility.Components.Navigation.StickWalkerRules.End;

namespace modtests;

/// <summary>How a stick walk ends (plan `2026-11-12-stick-walk.md`, Task 4): the player's own move first (Haru: it stops the walk), then the
/// target's own prompt (the rail's rule, with its trigger exception), then the route's end, then no progress (stuck).</summary>
public class StickWalkerRulesTests
{
    private static (End End, bool PromptAtStart) Decide(bool promptUp = false, bool promptAtStart = false, bool inItsTrigger = false,
        bool arrived = false, long sinceMovedMs = 0, bool playerMoved = false)
        => StickWalkerRules.Decide(promptUp, promptAtStart, inItsTrigger, arrived, sinceMovedMs, playerMoved);

    [Fact]
    public void PromptEnds() => Assert.Equal(End.Prompt, Decide(promptUp: true).End);

    [Fact]
    public void PromptAtStartWaitsUntilGone()
    {
        var up = Decide(promptUp: true, promptAtStart: true);
        Assert.Equal(End.None, up.End);
        Assert.True(up.PromptAtStart);                       // still the one he set off from
        var gone = Decide(promptUp: false, promptAtStart: true);
        Assert.Equal(End.None, gone.End);
        Assert.False(gone.PromptAtStart);                    // gone: the next one is this walk's end
        Assert.Equal(End.Prompt, Decide(promptUp: true, promptAtStart: gone.PromptAtStart).End);
    }

    // Haru, 2026-11-09: set off inside one "Sweets Shop" trigger into the shop's other, the prompt up all the way; the rail ran on through the counter
    [Fact]
    public void InItsOwnTriggerEndsAtOnce() => Assert.Equal(End.Prompt, Decide(promptUp: true, promptAtStart: true, inItsTrigger: true).End);

    [Fact]
    public void RouteEndWithoutPrompt() => Assert.Equal(End.RouteEnd, Decide(arrived: true).End);

    [Fact]
    public void StuckAfterNoProgress()
    {
        Assert.Equal(End.None, Decide(sinceMovedMs: StickWalkerRules.StuckMs - 1).End);
        Assert.Equal(End.Stuck, Decide(sinceMovedMs: StickWalkerRules.StuckMs + 1).End);
    }

    [Fact]
    public void PlayerMovedEndsFirst() => Assert.Equal(End.PlayerMoved, Decide(promptUp: true, arrived: true, sinceMovedMs: 99999, playerMoved: true).End);

    // the night sweep, 2026-11-14: 155_9's Dog Face Vase 3, the stick's end 22 cm short of the stop and outside the vase's circle, no prompt
    [Fact]
    public void RouteEndOutsideItsTriggerCarriesOn()
    {
        Assert.True(StickWalkerRules.IntoTrigger(arrived: true, stopInTrigger: true, inTrigger: false, carriedOnMs: 0));
        Assert.True(StickWalkerRules.IntoTrigger(true, true, false, StickWalkerRules.IntoTriggerMs - 1));
    }

    [Fact]
    public void IntoTriggerEnds()
    {
        Assert.False(StickWalkerRules.IntoTrigger(arrived: true, stopInTrigger: true, inTrigger: true, carriedOnMs: 0));   // in it: the end
        Assert.False(StickWalkerRules.IntoTrigger(true, true, false, StickWalkerRules.IntoTriggerMs));                      // the time is up
        Assert.False(StickWalkerRules.IntoTrigger(true, stopInTrigger: false, inTrigger: false, carriedOnMs: 0));          // a stop outside it: as it was
        Assert.False(StickWalkerRules.IntoTrigger(arrived: false, true, false, 0));                                         // not at the end yet
    }

    // 155_5's Jump Down 2 (live, 2026-11-14): the stick's end 22 cm short of the ledge stop, 56 cm off the lip; the game offers it from 45 cm
    [Fact]
    public void RouteEndShortOfALedgeCarriesOn()
    {
        Assert.True(StickWalkerRules.OntoLedge(arrived: true, ledge: true, pastStopCm: -22f, stillMs: 0, carriedOnMs: 0));
        Assert.True(StickWalkerRules.OntoLedge(true, true, StickWalkerRules.LedgePastCm - 1f, StickWalkerRules.PressedMs - 1, 0));
    }

    [Fact]
    public void OntoLedgeEnds()
    {
        Assert.False(StickWalkerRules.OntoLedge(arrived: true, ledge: true, pastStopCm: -8f, stillMs: StickWalkerRules.PressedMs, carriedOnMs: 400));  // pressed
        Assert.False(StickWalkerRules.OntoLedge(true, true, StickWalkerRules.LedgePastCm, 0, 0));                                                     // far enough past
        Assert.False(StickWalkerRules.OntoLedge(true, true, -22f, 0, StickWalkerRules.IntoTriggerMs));                                               // the time is up
        Assert.False(StickWalkerRules.OntoLedge(true, ledge: false, -22f, 0, 0));                                                                    // no ledge: as it was
        Assert.False(StickWalkerRules.OntoLedge(arrived: false, true, -22f, 0, 0));                                                                  // not at the end yet
    }

    // Haru's city test, 2026-11-15: in the rain Joker stops to close his umbrella under a roof, about a second; the real world waits it out, a Palace does not
    [Fact]
    public void TheRealWorldRidesOutAShortHold()
    {
        Assert.False(StickWalkerRules.HoldEnds(1200, realWorld: true, battle: false, rideOuts: 0));
        Assert.False(StickWalkerRules.HoldEnds(StickWalkerRules.RideOutMs - 1, true, false, StickWalkerRules.MaxRideOuts - 1));
        Assert.True(StickWalkerRules.HoldEnds(StickWalkerRules.RideOutMs, true, false, 0));   // longer: a scene, as before
    }

    [Fact]
    public void APalaceHoldEndsAfterTheGrace()
    {
        Assert.False(StickWalkerRules.HoldEnds(StickWalkerRules.HeldGraceMs - 1, realWorld: false, battle: false, rideOuts: 0));
        Assert.True(StickWalkerRules.HoldEnds(StickWalkerRules.HeldGraceMs, false, false, 0));
    }

    [Fact]
    public void ATalkWindowEndsTheWalkAtOnce()
    {
        Assert.True(StickWalkerRules.HoldEnds(0, realWorld: true, battle: false, rideOuts: 0, talk: true));
        Assert.False(StickWalkerRules.HoldEnds(1000, realWorld: true, battle: false, rideOuts: 0, talk: false));   // the umbrella: no window
    }

    [Fact]
    public void ABattleEndsTheWalkAtOnceAndRideOutsRunOut()
    {
        Assert.True(StickWalkerRules.HoldEnds(0, realWorld: true, battle: true, rideOuts: 0));
        Assert.True(StickWalkerRules.HoldEnds(StickWalkerRules.HeldGraceMs, true, false, StickWalkerRules.MaxRideOuts));   // a fourth: as a Palace's
    }

    // a long rainy walk passes many roof edges: only holds in a row with no progress between them run out
    [Fact]
    public void RideOutsCountOnlyHoldsInARow()
    {
        Assert.Equal(0, StickWalkerRules.RideOutsInARow(StickWalkerRules.MaxRideOuts, StickWalkerRules.RideOutProgressCm));   // walked on: a new roof
        Assert.Equal(2, StickWalkerRules.RideOutsInARow(2, 40f));                                                          // near the last one
        Assert.True(StickWalkerRules.MovedByGame(360f));     // a ticket gate's push (Shibuya's walkway: 3.6 m)
        Assert.False(StickWalkerRules.MovedByGame(20f));     // the umbrella: he stands where the hold found him
        Assert.False(StickWalkerRules.HoldEnds(1000, true, false, StickWalkerRules.RideOutsInARow(StickWalkerRules.MaxRideOuts, 500f)));
    }

    // a Slide's stop faces its beam: no carrying on near a laser that is on
    [Fact]
    public void ABeamNearTheStopIsFound()
    {
        var beam = new BeamLine.Beam(new(0f, 0f), new(400f, 0f), new(0f, 20f), new(400f, 20f), 0f, BeamLine.Slide);
        Assert.True(StickWalkerRules.NearBeam(new System.Numerics.Vector2(200f, -100f), new[] { beam }, StickWalkerRules.BeamClearCm));   // a meter short of it
        Assert.True(StickWalkerRules.NearBeam(new System.Numerics.Vector2(200f, 10f), new[] { beam }, StickWalkerRules.BeamClearCm));     // in it
        Assert.False(StickWalkerRules.NearBeam(new System.Numerics.Vector2(200f, -300f), new[] { beam }, StickWalkerRules.BeamClearCm));
        Assert.False(StickWalkerRules.NearBeam(new System.Numerics.Vector2(200f, -100f), System.Array.Empty<BeamLine.Beam>(), StickWalkerRules.BeamClearCm));
    }

    // THE PROMPT A WALK ARRIVES AT, in every language (2026-12-10): a door row the scanner lists as "Door" (the mod's word) is raised by the
    // game as the action "Open Door" (FLDACTIONNAME row 16: "Ouvrir la porte", "扉を開ける"), a chest ("Chest", "Locked Chest": the mod's
    // words, ChestSpots) as "Open Chest" (rows 9, 62) - known by the prompt's kind (2 - 4, the action table) and row, never its English words
    [Theory]
    [InlineData("Ouvrir la porte", 2, 16, "Door", true)]
    [InlineData("扉を開ける", 3, 16, "Door", true)]
    [InlineData("Ouvrir le coffre", 2, 9, "Chest", true)]
    [InlineData("Ouvrir le coffre", 2, 62, "Locked Chest", true)]
    [InlineData("Ouvrir le coffre", 2, 46, "Chest", false)]            // row 46 is the VAULT ("Open Vault"), not a chest
    [InlineData("Ouvrir la porte", 1, 16, "Door", false)]              // kind 1 is the check table: its row 16 is something else
    [InlineData("Porte", 1, 229, "Porte", true)]                        // the prompt's own name is the row's: any language
    [InlineData("Salle des trophées", 6, 40, "Door to Salle des trophées", true)]   // a door into another field: its place's name
    [InlineData("Open Door", 2, 16, "Door", true)]                      // English as before
    [InlineData("Open Door", 2, 17, "Door", false)]
    public void PromptMeans_ByTheGamesRow(string prompt, int kind, int id, string name, bool means)
        => Assert.Equal(means, StickWalkerRules.PromptMeans(prompt, kind, id, name));

    // A PERSON'S "Talk" needs them ON SCREEN (FUN_141062A00: their head against the camera's six planes; RE §112) - Haru's walk to Chihaya,
    // 2026-12-14: the camera looked north, he walked south-east toward it, she stayed behind it and no prompt came. Yaw 0 = +Z, 90 = +X.
    [Theory]
    [InlineData(180f, 0f, 0f, 0f, 250f, true)]      // camera north (-Z), the person 2.5 m south: behind the view - turn
    [InlineData(0f, 0f, 0f, 0f, 250f, false)]       // camera south (+Z), the person south: ahead - nothing
    [InlineData(0f, 0f, 0f, 120f, 200f, false)]     // 31 degrees off ahead - in view (half-angle 35)
    [InlineData(0f, 0f, 0f, 200f, 200f, true)]      // 45 degrees off - turn
    [InlineData(180f, 0f, 0f, 0f, 450f, false)]     // behind, but 4.5 m away: not yet (the walk is still on its way)
    [InlineData(90f, 100f, 100f, 100f, 100f, false)] // standing on them: no direction to turn to
    public void LookAtPerson_WhenNearAndOffScreen(float camYaw, float x, float z, float px, float pz, bool turn)
        => Assert.Equal(turn, StickWalkerRules.LookAtPerson(new Vector2(x, z), new Vector2(px, pz), camYaw));

    [Theory]
    [InlineData(0f, 0f, 0f, 0f, 100f, 0f)]
    [InlineData(0f, 0f, 0f, 100f, 0f, 90f)]
    [InlineData(0f, 0f, 0f, 0f, -100f, 180f)]
    [InlineData(0f, 0f, 0f, -100f, 0f, 270f)]
    [InlineData(0f, 1246f, -1580f, 1350f, -1494f, 50.4f)]   // Joker stuck by Chihaya: she lies south-east (yaw 50)
    public void YawToward_ThePerson(float unused, float x, float z, float px, float pz, float yaw)
        => Assert.Equal(yaw, StickWalkerRules.YawToward(new Vector2(x, z), new Vector2(px, pz)), 1);

    // the turn the camera took, -180 .. 180: Hawaii's beach refused it (146 -> 146) and the walk still said "Camera north east." (2026-12-15)
    [Theory]
    [InlineData(146f, 146f, 0f)]
    [InlineData(146f, 151f, 5f)]
    [InlineData(170f, -170f, 20f)]
    [InlineData(-170f, 170f, -20f)]
    [InlineData(150f, -141f, 69f)]   // the walk's turn in Yongen-Jaya: 150 -> -141 is 69 degrees on
    public void YawDelta_TheShortWayRound(float from, float to, float delta)
        => Assert.Equal(delta, StickWalkerRules.YawDelta(from, to), 2);
}
