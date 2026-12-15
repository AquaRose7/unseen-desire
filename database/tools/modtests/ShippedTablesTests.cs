using p5r.accessibility.Components;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>The tables the build ships (navmesh\digit_rows.txt, door_locks.txt, kick_parts.txt), parsed as the mod parses them: a regenerated file
/// that drifts from the format would otherwise load as no rows at all and nothing would say so (the review, 2026-11-14). And every mural's words
/// cover every piece.</summary>
public class ShippedTablesTests
{
    private static IEnumerable<string> Lines(string name) => File.ReadLines(Path.Combine(TestPaths.Repo, "p5r.accessibility", "navmesh", name));

    [Fact]
    public void TheChamberOfGuiltsPedestalsAreAllThere()
    {
        var rows = DigitRows.Parse(Lines("digit_rows.txt"));
        Assert.Equal(12, rows.Count);
        Assert.Equal(6, rows.Count(r => r.Letter == 'B'));
        Assert.Equal(6, rows.Count(r => r.Letter == 'R'));
        Assert.All(rows, r => Assert.Equal("F155_003_00", r.Stem));
        Assert.Equal(2, rows.Count(r => r.Place == 0));   // each row's check, the coffin
    }

    [Fact]
    public void TheDoorLocksHoldTheChamberOfGuiltsDoorAndTheAlwaysShutOnes()
    {
        var locks = DoorLocks.Parse(Lines("door_locks.txt"));
        Assert.Equal(56, locks.Count);
        Assert.True(locks.TryGetValue(("F155_003", 1602), out var bits));
        Assert.Equal(new[] { new DoorLocks.Bit(7550, true), new DoorLocks.Bit(7613, false) }, bits);
        Assert.True(locks.TryGetValue(("F155_006", 7), out var always));
        Assert.Empty(always);
    }

    [Fact]
    public void TheTwoKickDownsAreThere()
    {
        var parts = KickParts.Parse(Lines("kick_parts.txt"));
        Assert.Equal(2, parts.Count);
        Assert.Contains(new KickParts.Part("F155_003_00", 24, 1605, 1, 7602), parts);
        Assert.Contains(new KickParts.Part("F155_006_00", 21, 54, 1, 10966), parts);
    }

    [Fact]
    public void EveryMuralDescribesEveryPiece()
    {
        foreach (var (id, m) in PicturePuzzleRules.Murals)
        {
            int n = m.Titles.Length;
            Assert.True(n >= 2, $"mural {id}");
            Assert.Equal(n, m.Shows.Length);
            Assert.Equal(n, m.LeftEdges.Length);
            Assert.Equal(n, m.RightEdges.Length);
            if (m.TopEdges != null) Assert.Equal(n, m.TopEdges.Length);
            if (m.BottomEdges != null) Assert.Equal(n, m.BottomEdges.Length);
            if (m.Columns > 0) Assert.Equal(0, n % m.Columns);
        }
    }
}
