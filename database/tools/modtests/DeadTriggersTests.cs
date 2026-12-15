using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>Real-world triggers no arrival reaches (navmesh\dead_triggers.txt): the rows as tools\dead_triggers.py writes them, and the shipped table
/// holding Leblanc's fake "Inside" (Haru, 2026-11-15: "for the room we want to remove the fake exit").</summary>
public class DeadTriggersTests
{
    [Fact]
    public void RowsAreStemAndHitCommentsSkipped()
    {
        var set = DeadTriggers.Parse(new[] { "# header", "F003_002_01 1", "", "F001_001_00 8", "bad line" });
        Assert.Equal(2, set.Count);
        Assert.Contains(("F003_002_01", 1), set);
        Assert.DoesNotContain(("F003_002_01", 0), set);   // the stairs' own trigger, the way down
    }

    [Fact]
    public void TheShippedTableHoldsTheAtticsFakeExit()
    {
        var set = DeadTriggers.Parse(File.ReadLines(Path.Combine(TestPaths.Repo, "p5r.accessibility", "navmesh", "dead_triggers.txt")));
        Assert.Contains(("F003_002_01", 1), set);
        Assert.DoesNotContain(("F003_002_01", 0), set);
    }

    /// <summary>What a check in the game decided over the walk-map rule (Haru, 2026-11-15: "yes do it"): Yongen-Jaya's dead end past the street's
    /// edge is out; Shinjuku's host club board, checked in the game ("Examine, Sign"), stays listed.</summary>
    [Fact]
    public void TheShippedTableTakesTheChecksInTheGame()
    {
        var set = DeadTriggers.Parse(File.ReadLines(Path.Combine(TestPaths.Repo, "p5r.accessibility", "navmesh", "dead_triggers.txt")));
        Assert.Contains(("F009_002_00", 9), set);
        Assert.Contains(("F005_001_00", 76), set);   // Kichijoji's dead end, past its alley's end wall
        Assert.DoesNotContain(("F006_001_00", 23), set);
    }
}
