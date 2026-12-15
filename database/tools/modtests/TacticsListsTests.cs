using p5r.accessibility.Components.Battle;
using Xunit;

namespace modtests;

public class TacticsListsTests
{
    // one run of Follow over the slot's state; the clock starts with the step at 0
    private sealed class Run
    {
        public nint Element;
        public bool Options;
        public long Since;
        public string? Problem;

        public bool See(nint current, int rows, int teammates, long now) =>
            TacticsLists.Follow(current, rows, teammates, now, 0, ref Element, ref Options, ref Since, out Problem);
    }

    [Fact]
    public void FirstList_WaitsForTheOrderMenusToGo_ThenIsTheMembers()
    {
        var r = new Run();
        Assert.False(r.See(0x100, 4, 3, 100));              // the Order menu's list may linger
        Assert.False(r.See(0x100, 4, 3, 160));              // the members, settling
        Assert.True(r.See(0x100, 4, 3, 240));
        Assert.False(r.Options);
    }

    [Fact]
    public void SmallParty_TheListIsToldByItsRows()
    {
        var r = new Run();
        r.See(0x100, 3, 2, 200); r.See(0x100, 3, 2, 300);
        Assert.False(r.See(0x200, 5, 2, 400));              // the options, settling
        Assert.True(r.See(0x200, 5, 2, 500));
        Assert.True(r.Options);
        Assert.False(r.See(0x300, 3, 2, 600));              // a tactic chosen: the member list again, a new element
        Assert.True(r.See(0x300, 3, 2, 700));
        Assert.False(r.Options);
    }

    [Fact]
    public void SameAddress_WithTheOtherListsRows_IsTheOtherList()
    {
        // review 2026-10-27: the rebuilt member list may land on the freed options' address
        var r = new Run();
        r.See(0x100, 4, 3, 200); r.See(0x100, 4, 3, 300);   // members
        r.See(0x200, 5, 3, 400); r.See(0x200, 5, 3, 500);   // options
        Assert.True(r.Options);
        r.See(0x200, 4, 3, 600);
        Assert.True(r.See(0x200, 4, 3, 700));
        Assert.False(r.Options);                            // not "Direct Commands, 2 of 4"
    }

    [Fact]
    public void FullParty_TheListsTakeTurns()
    {
        var r = new Run();
        r.See(0x100, 5, 4, 200); r.See(0x100, 5, 4, 300);
        Assert.False(r.Options);
        r.See(0x200, 5, 4, 400); r.See(0x200, 5, 4, 500);
        Assert.True(r.Options);
        r.See(0x100, 5, 4, 600); r.See(0x100, 5, 4, 700);
        Assert.False(r.Options);
    }

    [Fact]
    public void RowsThatFitNeitherList_AreSilent()
    {
        var r = new Run();
        r.See(0x100, 4, 3, 200); r.See(0x100, 4, 3, 300);
        Assert.False(r.See(0x200, 2, 3, 400));
        Assert.NotNull(r.Problem);
    }
}
