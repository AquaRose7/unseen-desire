using p5r.accessibility.Components;
using Xunit;

namespace modtests;

/// <summary>Untouchable's "What job it'll be?" rows (live, 2026-12-02, Iwai at rank 1): byte + 6 is how many you could buy (99 at
/// 400 yen, 1 on the free Remove row), never the row's kind - the parts went silent. The Remove row is the FIRST row, there only while
/// the gun has a part fitted (Long Barrel's part number is 0, the Remove row's part field 0 too).</summary>
public class CustomPartRulesTests
{
    [Fact]
    public void FirstRow_WithAPartFitted_IsRemove() => Assert.True(CustomPartRules.IsRemove(0, 0));

    [Fact]
    public void FirstRow_NothingFitted_IsAPart() => Assert.False(CustomPartRules.IsRemove(0, -1));

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 5)]
    public void LaterRows_AreParts(int index, int fitted) => Assert.False(CustomPartRules.IsRemove(index, fitted));
}
