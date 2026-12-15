using p5r.accessibility.Components.Battle;
using Xunit;

namespace modtests;

public class DamageWordsTests
{
    [Fact]
    public void OneHit_IsItsNumber() => Assert.Equal("95", DamageWords.Numbers(new[] { 95 }, runningTotal: false));

    [Fact]
    public void SkillHits_EachTheirOwnNumber()
    {
        Assert.Equal("441 and 869", DamageWords.Numbers(new[] { 441, 869 }, runningTotal: false));
        Assert.Equal("40, 58 and 36", DamageWords.Numbers(new[] { 40, 58, 36 }, runningTotal: false));
    }

    [Fact]
    public void GunBurst_IsItsLastRunningTotal() => Assert.Equal("104", DamageWords.Numbers(new[] { 27, 52, 78, 104 }, runningTotal: true));

    // Kaneshiro's Make it Rain (2026-11-11): one number seen per member, the HP fell by every hit
    [Fact]
    public void RepeatsWithTheSameNumber_AreTheHpLost_AndTheirCount()
    {
        Assert.Equal("126 damage in 7 hits", DamageWords.Taken(new[] { 18 }, false, 126, 7, false));
        Assert.Equal("184 damage in 8 hits", DamageWords.Taken(new[] { 23 }, false, 184, 3, false));   // the number divides: 8, not the 3 falls seen
    }

    [Fact]
    public void NumbersThatAddUp_StayTheNumbers()
    {
        Assert.Equal("9 and 16 damage", DamageWords.Taken(new[] { 9, 16 }, false, 25, 2, false));
        Assert.Equal("95 damage", DamageWords.Taken(new[] { 95 }, false, 95, 1, false));
        Assert.Equal("104 damage", DamageWords.Taken(new[] { 27, 52, 78, 104 }, true, 104, 4, false));
    }

    [Fact]
    public void ADeath_KeepsItsNumbers() => Assert.Equal("631 damage", DamageWords.Taken(new[] { 631 }, false, 40, 1, true));

    [Fact]
    public void UnevenUnseenHits_SayOnlyTheHpLost() => Assert.Equal("80 damage", DamageWords.Taken(new[] { 20, 30 }, false, 80, 3, false));

    [Fact]
    public void AnEvenSplitBelowTheFallsSeen_IsNoCount() => Assert.Equal("40 damage", DamageWords.Taken(new[] { 20 }, false, 40, 3, false));
}
