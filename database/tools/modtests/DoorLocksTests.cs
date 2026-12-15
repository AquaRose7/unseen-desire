using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>Doors a script keeps shut (navmesh\door_locks.txt): when the door's own procedure refuses, and what the game's door list calls open.</summary>
public class DoorLocksTests
{
    private static readonly Dictionary<(string Field, int Door), DoorLocks.Bit[]> Table = DoorLocks.Parse(new[]
    {
        "# comment",
        "F155_003 1602 7550=1 7613=0",   // 155_3's special door: shut while 7550 is on and 7613 off
        "F155_006 7",                    // refuses always
        "F155_007 9 7550=2",             // not a bit value: left out
    });

    [Fact]
    public void ParsesTheConditionsAndSkipsBadRows()
    {
        Assert.Equal(2, Table.Count);
        Assert.Equal(new[] { new DoorLocks.Bit(7550, true), new DoorLocks.Bit(7613, false) }, Table[("F155_003", 1602)]);
        Assert.Empty(Table[("F155_006", 7)]);
    }

    [Fact]
    public void RefusesOnlyWhileEveryBitIsAsWritten()
    {
        var bits = Table[("F155_003", 1602)];
        Assert.True(DoorLocks.Refuses(bits, n => n == 7550));          // 7550 on, 7613 off: Haru's game, 2026-11-14
        Assert.False(DoorLocks.Refuses(bits, n => true));              // 7613 on: the puzzle solved
        Assert.False(DoorLocks.Refuses(bits, n => false));             // 7550 off
        Assert.Null(DoorLocks.Refuses(bits, n => n == 7550 ? true : null));   // a bit not readable: not known
        Assert.True(DoorLocks.Refuses(Table[("F155_006", 7)], n => null));     // always
    }

    [Fact]
    public void OpenInTheGameIsAnyAnimationButShutOrNone()
    {
        Assert.True(DoorLocks.OpenInGame(2));
        Assert.True(DoorLocks.OpenInGame(4));
        Assert.False(DoorLocks.OpenInGame(0));
        Assert.False(DoorLocks.OpenInGame(10));
        Assert.False(DoorLocks.OpenInGame(-1));
    }
}
