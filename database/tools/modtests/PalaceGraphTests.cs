using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class PalaceGraphTests
{
    private static PalaceGraph.Door D(int from, int to, float x = 0) => new(151, from, x, 0, 0, 151, to);

    private static List<PalaceGraph.Way> Ways(PalaceGraph.Door[] start, PalaceGraph.Door[] all, Func<PalaceGraph.Door, PalaceGraph.Door, bool>? reach = null, Func<int, int, bool>? known = null)
        => PalaceGraph.From(151, 1, start, all, reach ?? ((_, _) => true), known ?? ((_, _) => true));

    [Fact]
    public void FewestDoors_AndTheDoorHereThatStartsIt()
    {
        PalaceGraph.Door a = D(1, 2, x: 10), b = D(1, 3, x: 20);
        var doors = new[] { a, D(2, 3), D(3, 4), b, D(3, 1), D(2, 1) };
        var ways = Ways(new[] { a, b }, doors);
        Assert.Equal(1, ways.Single(w => w.Minor == 3).Hops);
        Assert.Equal(20, ways.Single(w => w.Minor == 3).First.X);
        var four = ways.Single(w => w.Minor == 4);
        Assert.Equal(2, four.Hops);
        Assert.Equal(20, four.First.X);
    }

    [Fact]
    public void NoNameLearnedThroughAFieldNotSeen()
    {
        var first = D(1, 2);
        var ways = Ways(new[] { first }, new[] { first, D(2, 3) }, known: (_, minor) => minor != 2);
        Assert.Contains(ways, w => w.Minor == 2);          // the door here names it anyway
        Assert.DoesNotContain(ways, w => w.Minor == 3);    // beyond it: not until he has seen it
    }

    [Fact]
    public void TheCallersOrderPicksBetweenTwoDoors()
    {
        PalaceGraph.Door near = D(1, 2, x: 5), far = D(1, 2, x: 9);
        Assert.Equal(5, Ways(new[] { near, far }, new[] { near, far }).Single().First.X);
    }

    [Fact]
    public void LeadsToSafeRoom_OnlyThatDoorOfThisField()
    {
        PalaceGraph.Door safe = new(151, 2, 2050, 800, 1650, 151, 51), other = new(151, 2, 3150, 800, 2750, 151, 15), elsewhere = new(151, 4, 500, 0, 500, 151, 51);
        var doors = new[] { safe, other, elsewhere };
        Assert.True(PalaceGraph.LeadsToSafeRoom(doors, 151, 2, 2050, 1650, 51));
        Assert.False(PalaceGraph.LeadsToSafeRoom(doors, 151, 2, 3150, 2750, 51));   // a door to another field
        Assert.False(PalaceGraph.LeadsToSafeRoom(doors, 151, 2, 500, 500, 51));     // another field's safe room, at the same numbers
    }

    [Fact]
    public void NoDoorsFromHere_NoWays() => Assert.Empty(Ways(Array.Empty<PalaceGraph.Door>(), new[] { D(1, 2) }));

    [Fact]
    public void A_DoorOnAnotherFloorOfTheFieldIsNotReached()
    {
        // through 1 -> 2 he arrives at 2's door back; 2's door to 3 is on a floor that door does not reach, 2's door to 4 on its own
        PalaceGraph.Door go = D(1, 2), back = D(2, 1, x: 1), upstairs = D(2, 3, x: 2), along = D(2, 4, x: 3);
        var ways = Ways(new[] { go }, new[] { go, back, upstairs, along }, reach: (a, b) => a == back && b == along);
        Assert.Contains(ways, w => w.Minor == 4);
        Assert.DoesNotContain(ways, w => w.Minor == 3);
    }

    [Fact]
    public void NoDoorBack_AllOfTheFarFieldsDoors()
    {
        PalaceGraph.Door go = D(1, 2), on = D(2, 3);
        Assert.Contains(Ways(new[] { go }, new[] { go, on }, reach: (_, _) => false), w => w.Minor == 3);
    }

    [Fact]
    public void BothSidesOfADoorToAKnownField_NothingNewBehind()
    {
        var door = new PalaceGraph.Door(151, 2, 3150, 800, 2750, 151, 15);
        Assert.True(PalaceGraph.NothingNewBehind(new[] { door }, 151, 2, 3150, 2750, (_, _) => true, 51));
        Assert.False(PalaceGraph.NothingNewBehind(new[] { door }, 151, 2, 3150, 2750, (_, _) => false, 51));   // never seen: a door to try
    }

    [Fact]
    public void ASafeRoom_NothingNewBehind_ADoorNotInTheData_NotKnown()
    {
        var safe = new PalaceGraph.Door(151, 2, 2050, 800, 1650, 151, 51);
        Assert.True(PalaceGraph.NothingNewBehind(new[] { safe }, 151, 2, 2050, 1650, (_, _) => false, 51));
        Assert.False(PalaceGraph.NothingNewBehind(new[] { safe }, 151, 2, 9000, 9000, (_, _) => true, 51));
    }

    [Theory]
    [InlineData(null, "Way out")]
    [InlineData("", "Way out")]
    [InlineData("wide open", "Wide way out")]
    [InlineData("wide open, on the upper level", "Wide way out, on the upper level")]
    [InlineData("on the lower level", "Way out, on the lower level")]
    [InlineData("door to West Building 1F", "Door to West Building 1F")]
    [InlineData("door", "Door")]
    [InlineData("stairs up", "Stairs up")]
    public void WayNames(string? what, string name) => Assert.Equal(name, PalaceGraph.WayName(what));
}
