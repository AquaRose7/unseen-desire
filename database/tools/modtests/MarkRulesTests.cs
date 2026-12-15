using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// The Sealed Door mark (minimap type 12) over the escape's Iron Bars (152_2): ONE thing it seals — the nearest interactable
// within the reach — never a Shadow, an NPC or a chest that happens to stand near (review, 2026-10-27).
public class MarkRulesTests
{
    [Fact] public void NearestEligibleOwnsTheMark()
        => Assert.Equal(1, MarkRules.Owner((0, 0), new[] { (250f, 0f, true), (100f, 0f, true) }, 300f));

    [Fact] public void IneligibleNearerThingsAreSkipped()   // a chest 0.5 m from the bars' mark, the bars 1 m
        => Assert.Equal(1, MarkRules.Owner((0, 0), new[] { (50f, 0f, false), (0f, 100f, true) }, 300f));

    [Fact] public void NothingEligibleNear_NoOwner()
        => Assert.Equal(-1, MarkRules.Owner((0, 0), new[] { (50f, 0f, false), (400f, 0f, true) }, 300f));

    [Fact] public void Empty_NoOwner()
        => Assert.Equal(-1, MarkRules.Owner((0, 0), Array.Empty<(float, float, bool)>(), 300f));

    // the prison's bars are two hits ("Iron Bars, north, 16 meters" twice, live 2026-10-27): both sealed, the cell beside not
    [Fact] public void SameNamedThingsWithinReachShareTheMark()
        => Assert.Equal(new[] { true, true, false, false },
                        MarkRules.Sealed((0, 0), new[] { (100f, 0f, true, "Iron Bars"), (-120f, 0f, true, "Iron Bars"),
                                                         (0f, 200f, true, "Prison Cell"), (900f, 0f, true, "Iron Bars") }, 300f));

    [Fact] public void Sealed_IneligibleNeverSealed()
        => Assert.Equal(new[] { false, true }, MarkRules.Sealed((0, 0), new[] { (50f, 0f, false, "Iron Bars"), (100f, 0f, true, "Iron Bars") }, 300f));
}
