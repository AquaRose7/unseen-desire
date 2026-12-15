using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

public class FieldMomentTextTests
{
    private const string Velvet =
        "# F010_003 - the Velvet Room\n" +
        "^stray line => never part of a moment\n" +
        "== MAIN_02_BET\n" +
        "^You don't have time to be lying around => Joker sits on the bunk and lies back.\n" +
        "@hear => He sits up.\n" +
        "\n" +
        "== MAIN_01_TOILET\r\n" +
        "^Lost in thought => Joker sits on the steel toilet, elbows on his knees.\r\n";

    [Fact]
    public void Parse_SplitsMomentsByHeader()
    {
        var ms = FieldMomentText.Parse(Velvet);
        Assert.Equal(2, ms.Count);
        Assert.Equal("MAIN_02_BET", ms[0].Proc);
        Assert.Equal(2, ms[0].Anchors.Count);
        Assert.True(ms[0].Anchors[0].Before);
        Assert.Equal("You don't have time to be lying around", ms[0].Anchors[0].Line);
        Assert.False(ms[0].Anchors[1].Before);
        Assert.Equal("MAIN_01_TOILET", ms[1].Proc);
        Assert.Equal("Joker sits on the steel toilet, elbows on his knees.", ms[1].Anchors[0].Text);
    }

    [Fact]
    public void Parse_IgnoresAnchorsBeforeFirstHeader()
    {
        var ms = FieldMomentText.Parse(Velvet);
        Assert.DoesNotContain(ms, m => m.Anchors.Exists(a => a.Line == "stray line"));
    }

    [Fact]
    public void Parse_DropsAMomentWithNoAnchor()
    {
        var ms = FieldMomentText.Parse("== EMPTY\n# nothing yet\n== MAIN_X\n^a line => a picture\n");
        Assert.Single(ms);
        Assert.Equal("MAIN_X", ms[0].Proc);
    }

    [Fact]
    public void Parse_ReadsEndLines()
    {
        var ms = FieldMomentText.Parse("== MAIN_01_TOILET\n^Lost in thought => He sits.\nend => He stands up.\nend => ?11931 Lavenza watches.\n");
        Assert.Single(ms);
        Assert.Equal(new[] { "He stands up.", "?11931 Lavenza watches." }, ms[0].End);
        Assert.Single(ms[0].Anchors);
    }

    [Fact]
    public void Parse_KeepsAMomentWithOnlyAnEndLine()
    {
        var ms = FieldMomentText.Parse("== MAIN_X\nend => It closes.\n");
        Assert.Single(ms);
        Assert.Empty(ms[0].Anchors);
    }

    [Fact]
    public void Find_MatchesAnyAnchorOfAMoment()
    {
        var ms = FieldMomentText.Parse(Velvet);
        Assert.Equal("MAIN_02_BET", FieldMomentText.Find(ms, "What are you doing, Inmate? You don't have time to be lying around!")?.Proc);
        Assert.Equal("MAIN_02_BET", FieldMomentText.Find(ms, "...hear...")?.Proc);
        Assert.Equal("MAIN_01_TOILET", FieldMomentText.Find(ms, "...LOST IN THOUGHT? If anything is unclear")?.Proc);
    }

    [Fact]
    public void Watch_FinishesOnceJokerWasHeldThenFree()
    {
        var w = new FieldMomentText.Watch();
        w.Start();
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: false, nowMs: 0));
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: true, nowMs: 100));
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: true, nowMs: 400));
        Assert.Equal(FieldMomentText.Verdict.Finish, w.Step(free: true, nowMs: 500));
    }

    [Fact]
    public void Watch_DropsAMomentThatNeverHeldJoker()
    {
        // a reload mid-moment, or a line shown while he walks: no "end" line for a moment the script never played
        var w = new FieldMomentText.Watch();
        w.Start();
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: true, nowMs: 0));
        Assert.Equal(FieldMomentText.Verdict.Drop, w.Step(free: true, nowMs: 400));
    }

    [Fact]
    public void Watch_AShortFreeBlipKeepsItRunning()
    {
        var w = new FieldMomentText.Watch();
        w.Start();
        w.Step(free: false, nowMs: 0);
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: true, nowMs: 100));
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: false, nowMs: 300));
        Assert.Equal(FieldMomentText.Verdict.Wait, w.Step(free: true, nowMs: 600));
        Assert.Equal(FieldMomentText.Verdict.Finish, w.Step(free: true, nowMs: 1000));
    }

    [Fact]
    public void Keeps_TheRunningMomentWhenTheNewListHoldsIt()
    {
        // a field event starting or ending mid-moment loads a new list from the same cached files: the moment goes on
        var ms = FieldMomentText.Parse(Velvet);
        var more = new List<FieldMomentText.Moment>(ms);
        Assert.True(FieldMomentText.Keeps(more, ms[0]));
        Assert.False(FieldMomentText.Keeps(FieldMomentText.Parse(Velvet), ms[0]));   // another field's (a fresh parse) does not
    }

    [Fact]
    public void Find_NullWhenNoAnchorMatches()
    {
        var ms = FieldMomentText.Parse(Velvet);
        Assert.Null(FieldMomentText.Find(ms, "Welcome to my Velvet Room..."));
        Assert.Null(FieldMomentText.Find(new List<FieldMomentText.Moment>(), "anything"));
    }

    // A START RULE (Haru, 2026-12-14): a moment whose picture comes before any line starts when the game's own state CHANGES to what
    // the script sets as the scene begins - "as the field loads" was the loading screen, ~5 s before Yongen-Jaya's walk (Haru: "played
    // after the animation"). Yongen-Jaya: COUNT[16] 104101 -> 104102 (the scene's first act); Kichijoji: script flag 111 on (its card, 1 s
    // into the sweep), only while COUNT[16] = 650101 (its first visit).
    private const string Starts =
        "== MAIN_10410200_GotoCafe_Play\n" +
        "start count 16 -> 104102 => He walks into the lanes.\n" +
        "== SUB_Kichijoji_Open_Play\n" +
        "start flag 111 -> 1 if count 16 = 650101 => The view sweeps over a shopping street.\n" +
        "== MAIN_OTHER\n" +
        "^a line => something else\n";

    private static readonly FieldMomentText.Source Count16 = new(false, 16), Flag111 = new(true, 111);

    [Fact]
    public void Parse_ReadsStartRules()
    {
        var ms = FieldMomentText.Parse(Starts);
        Assert.Equal(3, ms.Count);
        Assert.Empty(ms[0].Anchors);
        Assert.Equal(new FieldMomentText.StartRule(Count16, 104102, null, "He walks into the lanes."), ms[0].Start);
        Assert.Equal(new FieldMomentText.StartRule(Flag111, 1, new FieldMomentText.Guard(Count16, 650101), "The view sweeps over a shopping street."), ms[1].Start);
        Assert.Null(ms[2].Start);
    }

    [Theory]
    [InlineData(104101, 104102, 0, 0, "MAIN_10410200_GotoCafe_Play")]   // the walk begins: the count changes as the scene starts
    [InlineData(104102, 104102, 0, 0, null)]                            // already so at the load: not this scene starting
    [InlineData(null, 104102, 0, 0, null)]                              // unreadable at the load: no change can be told
    [InlineData(650101, 650101, 0, 1, "SUB_Kichijoji_Open_Play")]       // the card: flag 111 on, the first visit's count
    [InlineData(650104, 650104, 0, 1, null)]                            // flag 111 on by another scene, a later visit: silence
    [InlineData(650101, 650101, 1, 1, null)]                            // the flag was on already
    public void Started_OnTheChange(int? countAtLoad, int? countNow, int flagAtLoad, int flagNow, string? proc)
    {
        var ms = FieldMomentText.Parse(Starts);
        int? At(FieldMomentText.Source s, int? count, int flag) => s.Flag ? flag : count;
        Assert.Equal(proc, FieldMomentText.Started(ms, s => At(s, countAtLoad, flagAtLoad), s => At(s, countNow, flagNow))?.Proc);
    }

    [Theory]
    [InlineData("start count 16 -> 650101 =>")]                 // nothing to say
    [InlineData("start count x -> 650101 => text")]             // not a number
    [InlineData("start 16 -> 650101 => text")]                  // no kind
    [InlineData("start count 16 = 650101 => text")]             // "=" alone is a guard, never a start: it held at the loading screen
    [InlineData("start flag 111 -> 1 if count 16 => text")]     // a guard with no value
    public void Parse_IgnoresABrokenStartRule(string line)
        => Assert.Empty(FieldMomentText.Parse("== P\n" + line + "\n"));

    // THE POLL'S WATCH (review, 2026-12-14): the change is told from ONE poll to the next, so a value left over from the field before
    // (Kichijoji's flag 111 still on at the load, cleared, then set by the sweep) still fires, and a change while an event plays is used up.
    private static FieldMomentText.Moment? Poll(FieldMomentText.StartWatch w, List<FieldMomentText.Moment> ms, int? count, int? flag, bool hold = false)
        => w.Step(ms, s => s.Flag ? flag : count, hold);

    [Fact]
    public void StartWatch_FiresOnceOnTheChange()
    {
        var ms = FieldMomentText.Parse(Starts);
        var w = new FieldMomentText.StartWatch();
        Assert.Null(Poll(w, ms, 104101, 0));                                  // the load: the first reading is no change
        Assert.Equal("MAIN_10410200_GotoCafe_Play", Poll(w, ms, 104102, 0)?.Proc);
        Assert.Null(Poll(w, ms, 104102, 0));                                  // still so: said once
    }

    [Fact]
    public void StartWatch_AStaleFlagThenClearedThenSetFires()
    {
        var ms = FieldMomentText.Parse(Starts);
        var w = new FieldMomentText.StartWatch();
        Assert.Null(Poll(w, ms, 650101, 1));    // left on by the field before
        Assert.Null(Poll(w, ms, 650101, 0));    // the place-name step clears it
        Assert.Equal("SUB_Kichijoji_Open_Play", Poll(w, ms, 650101, 1)?.Proc);
    }

    [Fact]
    public void StartWatch_AlreadyAtTheValueOrUnreadableNeverFires()
    {
        var ms = FieldMomentText.Parse(Starts);
        var w = new FieldMomentText.StartWatch();
        Assert.Null(Poll(w, ms, 104102, 0));
        Assert.Null(Poll(w, ms, 104102, 0));
        var u = new FieldMomentText.StartWatch();
        Assert.Null(Poll(u, ms, null, 0));      // unreadable: no reading to change from
        Assert.Null(Poll(u, ms, 104102, 0));
    }

    [Fact]
    public void StartWatch_AChangeWhileHeldIsUsedUp()
    {
        var ms = FieldMomentText.Parse(Starts);
        var w = new FieldMomentText.StartWatch();
        Assert.Null(Poll(w, ms, 104101, 0));
        Assert.Null(Poll(w, ms, 104102, 0, hold: true));   // an event plays: not said
        Assert.Null(Poll(w, ms, 104102, 0));               // and never said late
    }

    [Fact]
    public void StartWatch_ResetForgetsTheReadings()
    {
        var ms = FieldMomentText.Parse(Starts);
        var w = new FieldMomentText.StartWatch();
        Assert.Null(Poll(w, ms, 104101, 0));
        w.Reset();
        Assert.Null(Poll(w, ms, 104102, 0));    // a new load: the first reading again
    }

    // POSE RULES (Haru, 2026-12-15: "describe the bridge when it moves up and down"): a part of the field the game ANIMATES, said EACH time
    // its live pose turns to the value. The prison's Pull Jaw moves ~1.2 s before its bridge: the rule takes the jaw while the bridge
    // rests (a story scene sets both at once - the Hold Up lesson raises the bridge with no pull).
    private const string Bridges =
        "== General_0152_001_020\n" +
        "pose 1662 -> 1 if pose 1611 = 0 => The drawbridge comes down.\n" +
        "pose 1662 -> 3 if pose 1611 = 2 => The drawbridge goes up.\n" +
        "== General_0152_001_010\n" +
        "pose 63 -> 1 => The west bridge comes down.\n";

    [Fact]
    public void Parse_ReadsPoseRules()
    {
        var ms = FieldMomentText.Parse(Bridges);
        Assert.Equal(2, ms.Count);
        Assert.Equal(new[] { new FieldMomentText.PoseRule(1662, 1, 1611, 0, "The drawbridge comes down."),
                             new FieldMomentText.PoseRule(1662, 3, 1611, 2, "The drawbridge goes up.") }, ms[0].Poses!);
        Assert.Equal(new FieldMomentText.PoseRule(63, 1, null, 0, "The west bridge comes down."), Assert.Single(ms[1].Poses!));
    }

    [Theory]
    [InlineData("pose 1662 -> 1 =>")]                         // nothing to say
    [InlineData("pose x -> 1 => text")]                       // not a number
    [InlineData("pose 1662 = 1 => text")]                     // "=" is a guard, never the change
    [InlineData("pose 1662 -> 1 if pose 1611 => text")]       // a guard with no value
    public void Parse_IgnoresABrokenPoseRule(string line)
        => Assert.Empty(FieldMomentText.Parse("== P\n" + line + "\n"));

    private static List<string> PosePoll(FieldMomentText.PoseWatch w, List<FieldMomentText.Moment> ms, int? jaw, int? bridge, bool hold = false)
        => w.Step(ms, res => res == 1662 ? jaw : res == 1611 ? bridge : null, hold).Select(r => r.Say).ToList();

    [Fact]
    public void PoseWatch_SaysEveryPull()
    {
        var ms = FieldMomentText.Parse(Bridges);
        var w = new FieldMomentText.PoseWatch();
        Assert.Empty(PosePoll(w, ms, 0, 0));                                             // the load: the first reading is no change
        Assert.Equal(new[] { "The drawbridge comes down." }, PosePoll(w, ms, 1, 0));    // the jaw moves, the bridge still up
        Assert.Empty(PosePoll(w, ms, 1, 1));                                             // the bridge follows: said once
        Assert.Empty(PosePoll(w, ms, 2, 2));
        Assert.Equal(new[] { "The drawbridge goes up." }, PosePoll(w, ms, 3, 2));       // the next pull
        Assert.Empty(PosePoll(w, ms, 0, 0));
        Assert.Equal(new[] { "The drawbridge comes down." }, PosePoll(w, ms, 1, 0));    // and again: every time, no window
    }

    [Fact]
    public void PoseWatch_TheBridgeMovingWithTheJawIsNoPull()
    {
        var ms = FieldMomentText.Parse(Bridges);
        var w = new FieldMomentText.PoseWatch();
        Assert.Empty(PosePoll(w, ms, 0, 0));
        Assert.Empty(PosePoll(w, ms, 1, 3));    // the Hold Up lesson: the jaw and the rising bridge set together
    }

    [Fact]
    public void PoseWatch_AChangeWhileHeldIsUsedUp()
    {
        var ms = FieldMomentText.Parse(Bridges);
        var w = new FieldMomentText.PoseWatch();
        Assert.Empty(PosePoll(w, ms, 0, 0));
        Assert.Empty(PosePoll(w, ms, 1, 0, hold: true));   // an event plays: not said
        Assert.Empty(PosePoll(w, ms, 1, 0));               // and never said late
    }

    [Fact]
    public void PoseWatch_UnreadableKeepsItsLastReadingAndResetForgets()
    {
        var ms = FieldMomentText.Parse(Bridges);
        var w = new FieldMomentText.PoseWatch();
        Assert.Empty(PosePoll(w, ms, 0, 0));
        Assert.Empty(PosePoll(w, ms, null, 0));                                          // the part not found this poll
        Assert.Equal(new[] { "The drawbridge comes down." }, PosePoll(w, ms, 1, 0));
        w.Reset();
        Assert.Empty(PosePoll(w, ms, 3, 2));                                             // a new field: the first reading again
    }
}
