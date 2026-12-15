using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// Cutscene description scripts (overnight list 2026-10-18: "descriptions like Persona 4 Golden's new descriptions"): the P4G /
// FE3H format — "m:ss.t text" cues — plus "@fragment => text" (after that game line: said as the player moves on) and
// "^fragment => text" (before it) lines, [named|unnamed] variants and {player}.
public class SceneScriptTests
{
    private const string Sample = "# MOV040: the capture\n"
        + "0:03 A crowd fills the street.\n"
        + "\n"
        + "1:02.5 [{player}|The masked thief] leaps from a window.\n"
        + "@Cuff him! => Steel cuffs snap shut on [{player}|his] wrists.\n";

    [Fact]
    public void Cues_ParseTimesAndSkipComments()
    {
        var s = SceneScript.Parse(Sample);
        Assert.Equal(2, s.Timed.Count);
        Assert.Equal(3.0, s.Timed[0].Seconds, 3);
        Assert.Equal(62.5, s.Timed[1].Seconds, 3);
        Assert.Single(s.Anchored);
        Assert.Equal("Cuff him!", s.Anchored[0].Line);
        Assert.False(s.Anchored[0].Before);
    }

    // The Velvet Room's executions play with no event id: the scene is named by its file (2026-10-24, a live fusion).
    [Theory]
    [InlineData("event/e000/e090/e090_001.EVT", "E090_001")]
    [InlineData("event/e000/e092/e092_151.evt", "E092_151")]
    [InlineData("event/e000/e090/", null)]
    [InlineData("movie/mov040.usm", null)]
    [InlineData("", null)]
    public void EventPath_GivesTheSceneCode(string path, string? code) => Assert.Equal(code, SceneScript.CodeFromEventPath(path));

    [Fact]
    public void Named_UsesThePlayerName()
        => Assert.Equal("Ren leaps from a window.", SceneScript.Render(SceneScript.Parse(Sample).Timed[1].Text, "Ren"));

    [Fact]
    public void Unnamed_UsesTheDescription()
        => Assert.Equal("The masked thief leaps from a window.", SceneScript.Render(SceneScript.Parse(Sample).Timed[1].Text, null));

    [Fact]
    public void Anchored_RendersBothWays()
    {
        var a = SceneScript.Parse(Sample).Anchored[0];
        Assert.Equal("Steel cuffs snap shut on Ren wrists.", SceneScript.Render(a.Text, "Ren"));
        Assert.Equal("Steel cuffs snap shut on his wrists.", SceneScript.Render(a.Text, null));
    }

    // A scene the game plays on BOTH sides of her reveal (E840_221, the training hangout: its lines by rank, 1-5 Kasumi's, 6+
    // Sumire's) names her by {kasumi}: "Sumire" in a June hangout was a spoiler (Haru, 2026-11-12).
    [Fact]
    public void Kasumi_FollowsTheReveal()
    {
        const string cue = "A park at dusk: {kasumi} and [{player}|the boy] sit on a bench.";
        Assert.Equal("A park at dusk: Kasumi and Ren sit on a bench.", SceneScript.Render(cue, "Ren", sumire: false));
        Assert.Equal("A park at dusk: Sumire and Ren sit on a bench.", SceneScript.Render(cue, "Ren", sumire: true));
        Assert.Equal("A park at dusk: Kasumi and the boy sit on a bench.", SceneScript.Render(cue, null));
    }

    [Fact]
    public void Due_SkipsLinesMoreThanASecondLate_OnFirstSight()
    {
        var s = SceneScript.Parse(Sample);
        // Joining at 10 s: the 0:03 line is long gone (7 s late) and is skipped, nothing else is due yet.
        var (due, next) = SceneScript.Due(s.Timed, 0, 10.0, firstLook: true);
        Assert.Empty(due);
        Assert.Equal(1, next);
        (due, next) = SceneScript.Due(s.Timed, next, 62.6, firstLook: false);
        Assert.Single(due);
        Assert.Equal(2, next);
    }

    [Fact]
    public void BadLines_AreIgnored()
    {
        var s = SceneScript.Parse("hello\n9:xx nope\n0:01\n@ => nothing\n");
        Assert.Empty(s.Timed);
        Assert.Empty(s.Anchored);
    }

    // Haru, 2026-10-20: "if a thing happened before or with the dialog make it read then the dialog".
    private static List<SceneScript.Anchor> Interrogation() => SceneScript.Parse(
        "^Give it up => He is slapped.\n"
        + "@Sign here => He takes the pen.\n"
        + "^That is my name => He hesitates.\n"
        + "@That is my name => He signs.\n").Anchored;

    [Fact]
    public void Caret_IsBefore()
    {
        var a = Interrogation();
        Assert.True(a[0].Before);
        Assert.False(a[1].Before);
    }

    [Fact]
    public void Before_IsSaidAheadOfItsLine_After_WaitsForTheNextLine()
    {
        var a = Interrogation();
        var (ahead, after, next) = SceneScript.OnLine(a, 0, "Give it up already.", null);
        Assert.Equal(new[] { "He is slapped." }, ahead);
        Assert.Null(after);
        (ahead, after, next) = SceneScript.OnLine(a, next, "Sign here.", after);
        Assert.Empty(ahead);                       // nothing ahead of "Sign here": its own line comes first
        Assert.Equal("He takes the pen.", after);
        (ahead, after, next) = SceneScript.OnLine(a, next, "Hurry up.", after);
        Assert.Equal(new[] { "He takes the pen." }, ahead);   // the next line says it first
        Assert.Null(after);
        Assert.Equal(2, next);
    }

    [Fact]
    public void BeforeAndAfter_OnOneLine()
    {
        var a = Interrogation();
        var (ahead, after, next) = SceneScript.OnLine(a, 2, "That is my name.", "He takes the pen.");
        Assert.Equal(new[] { "He takes the pen.", "He hesitates." }, ahead);
        Assert.Equal("He signs.", after);
        Assert.Equal(4, next);
    }

    [Fact]
    public void ABranchNotTaken_IsSkipped()
    {
        var a = Interrogation();
        var (ahead, after, next) = SceneScript.OnLine(a, 0, "Sign here.", null);
        Assert.Empty(ahead);
        Assert.Equal("He takes the pen.", after);
        Assert.Equal(2, next);
        (ahead, _, next) = SceneScript.OnLine(a, next, "Give it up.", after);   // an anchor already passed never comes back
        Assert.Equal(new[] { "He takes the pen." }, ahead);
        Assert.Equal(2, next);
    }

    // A FIELD moment's "@" waits for the window to close (Haru, 2026-11-28: the Velvet door's description came on Caroline's second
    // page, "Hurry back to your prison!", before the animation): the next line does not take it ahead
    [Fact]
    public void Held_TheAfterWaitsPastTheNextPage()
    {
        var anchors = SceneScript.Parse("@playing around => Caroline leaps at him.").Anchored;
        var (ahead, after, next) = SceneScript.OnLineHeld(anchors, 0, "You don't have time to be playing around, Inmate!", null, windowReopened: false);
        Assert.Empty(ahead);
        Assert.Equal("Caroline leaps at him.", after);
        (ahead, after, next) = SceneScript.OnLineHeld(anchors, next, "Hurry back to your prison!", after, windowReopened: false);
        Assert.Empty(ahead);                                   // not said ahead of her second page
        Assert.Equal("Caroline leaps at him.", after);         // still waiting for the window to close
    }

    [Fact]
    public void Held_BeforeLinesAreSaidAsUsual()
    {
        var anchors = SceneScript.Parse("^What are you doing => He lies back.\n@What are you doing => The screen goes dark.").Anchored;
        var (ahead, after, _) = SceneScript.OnLineHeld(anchors, 0, "What are you doing, Inmate?", null, windowReopened: false);
        Assert.Equal(new[] { "He lies back." }, ahead);
        Assert.Equal("The screen goes dark.", after);
    }

    [Fact]
    public void Held_TwoAftersInOneWindowAreSaidTogether()
    {
        var anchors = SceneScript.Parse("@first page => One.\n@second page => Two.").Anchored;
        var (_, after, next) = SceneScript.OnLineHeld(anchors, 0, "the first page", null, windowReopened: false);
        (_, after, _) = SceneScript.OnLineHeld(anchors, next, "the second page", after, windowReopened: false);
        Assert.Equal("One. Two.", after);
    }

    // the bed (2026-11-28): Caroline's window closes, the screen goes dark, the voice's window opens in under half a second - the
    // held "@" goes AHEAD of the first line of a window that opened after it was kept
    [Fact]
    public void Held_AWindowOpenedSinceReleasesTheAfterAhead()
    {
        var anchors = SceneScript.Parse("@What are you doing => The screen goes dark.").Anchored;
        var (_, after, next) = SceneScript.OnLineHeld(anchors, 0, "What are you doing, Inmate?", null, windowReopened: false);
        var (ahead, after2, _) = SceneScript.OnLineHeld(anchors, next, "...hear...", after, windowReopened: true);
        Assert.Equal(new[] { "The screen goes dark." }, ahead);
        Assert.Null(after2);
    }

    // The attic workout (E760_401; Haru, 2026-11-15): each picture's line holds while its stage flag is on; "!" while one is off
    [Fact]
    public void Conditions_PickTheLineByTheGamesFlags()
    {
        bool? Flags(int f) => f switch { 3839 => true, 66 => true, 3836 => false, 3838 => false, _ => null };
        Assert.Equal("Shirtless, he hangs.", SceneScript.Conditioned("?3839 Shirtless, he hangs.", Flags));
        Assert.Null(SceneScript.Conditioned("?3836 He pulls himself up.", Flags));
        Assert.Equal("Morgana watches.", SceneScript.Conditioned("?66 !3838 Morgana watches.", Flags));
        Assert.Null(SceneScript.Conditioned("!66 He is alone.", Flags));
        Assert.Null(SceneScript.Conditioned("?4000 Unreadable.", Flags));        // a flag that cannot be read: silence
        Assert.Equal("The attic.", SceneScript.Conditioned("The attic.", Flags));
        Assert.Equal("?! not a flag", SceneScript.Conditioned("?! not a flag", Flags));   // "?" without a number is text
    }
}
