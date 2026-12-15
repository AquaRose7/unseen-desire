using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>A guided story day's ways (navmesh\story_ways.txt, tools\story_ways.py): the rows, the event from the game's flag 96 and COUNT[16],
/// and the shipped table's first school morning in Shibuya's walkway (a player's report and Haru, 2026-11-27).</summary>
public class StoryWaysTests
{
    [Fact]
    public void RowsAreRefusedWaysAndMarks()
    {
        var ways = StoryWays.Parse(new[] { "# header", "refuse 1092 F001_002_00 14", "mark 1092 F001_002_00 0", "", "bad line", "mark x F001_002_00 1" });
        Assert.True(ways.Refused(1092, "F001_002_00", 14));
        Assert.False(ways.Refused(1092, "F001_002_00", 12));     // the Hikarie side's Go Outside: open that morning
        Assert.False(ways.Refused(1271, "F001_002_00", 14));     // another event
        Assert.False(ways.Refused(0, "F001_002_00", 14));        // no guided event now
        Assert.Equal(new[] { 0 }, ways.Marks(1092, "F001_002_00"));
        Assert.Empty(ways.Marks(1092, "F001_002_01"));
        Assert.Empty(ways.Marks(0, "F001_002_00"));
    }

    [Theory]
    [InlineData(true, 109205, 1092)]      // read in Haru's game on the first school morning, 2026-11-27
    [InlineData(false, 109205, 0)]        // flag 96 off: no guided day, whatever the counter holds
    [InlineData(null, 109205, 0)]
    [InlineData(true, null, 0)]
    [InlineData(true, 0, 0)]
    public void TheEventIsTheCounterOverAHundredWhileTheFlagIsOn(bool? guided, int? count, int expected)
        => Assert.Equal(expected, StoryWays.EventOf(guided, count));

    [Fact]
    public void TheShippedTableHasTheFirstSchoolMorning()
    {
        var ways = StoryWays.Parse(File.ReadLines(Path.Combine(TestPaths.Repo, "p5r.accessibility", "navmesh", "story_ways.txt")));
        Assert.Equal(new[] { 0 }, ways.Marks(1092, "F001_002_00"));   // the "Station Square" the morning's crowds leave open (hit 1: turned back)
        Assert.True(ways.Refused(1092, "F001_002_00", 14));      // Go Outside Ticket Gate, the Inogami side: "I'm on the wrong side"
        Assert.True(ways.Refused(1092, "F001_002_00", 11));      // Go Inside Ticket Gate, the Hikarie side
        Assert.False(ways.Refused(1092, "F001_002_00", 12));     // Go Outside Ticket Gate, the Hikarie side: no story check
        Assert.False(ways.Refused(1092, "F001_002_00", 0));
    }
}
