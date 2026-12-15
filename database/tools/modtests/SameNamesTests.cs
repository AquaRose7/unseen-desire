using p5r.accessibility.Components.Navigation;
using Xunit;
using Item = p5r.accessibility.Components.Navigation.SameNames.Item;

namespace modtests;

public class SameNamesTests
{
    [Fact]
    public void AnOnlyName_HasNoNumber()
    {
        var n = SameNames.Numbers(new[] { new Item("Door", 0, 0), new Item("Chest", 5, 5) });
        Assert.Equal(new[] { 0, 0 }, n);
    }

    [Fact]
    public void SameNames_NumberedNorthToSouth()
    {
        // north is −z: the door at z = -500 is the first, whatever order the list came in
        var n = SameNames.Numbers(new[] { new Item("Door", 0, 300), new Item("Door", 0, -500), new Item("Door", 0, 0) });
        Assert.Equal(new[] { 3, 1, 2 }, n);
    }

    [Fact]
    public void SameRow_WestFirst()
    {
        var n = SameNames.Numbers(new[] { new Item("Listen", 400, 0), new Item("Listen", -400, 0) });
        Assert.Equal(new[] { 2, 1 }, n);
    }

    [Fact]
    public void Shadows_BySlot_NotWhereTheyWalk()
    {
        var n = SameNames.Numbers(new[] { new Item("Shadow", 0, -900, Slot: 5), new Item("Shadow", 0, 900, Slot: 2) });
        Assert.Equal(new[] { 2, 1 }, n);
    }

    [Fact]
    public void EachName_CountsOnItsOwn()
    {
        var n = SameNames.Numbers(new[] { new Item("Door", 0, 0), new Item("Listen", 0, 0), new Item("Door", 0, 100), new Item("Chest", 0, 0) });
        Assert.Equal(new[] { 1, 0, 2, 0 }, n);
    }

    [Fact]
    public void ANumber_StaysWithItsThing_WhateverTheListOrder()
    {
        var a = new Item("Door", 100, 200);
        var b = new Item("Door", -300, 50);
        var c = new Item("Door", 0, -700);
        var first = SameNames.Numbers(new[] { a, b, c });
        var second = SameNames.Numbers(new[] { c, a, b });
        Assert.Equal((first[0], first[1], first[2]), (second[1], second[2], second[0]));
    }
}
