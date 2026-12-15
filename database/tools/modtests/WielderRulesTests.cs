using p5r.accessibility.Native;
using Xunit;

namespace modtests;

public class WielderRulesTests
{
    [Theory]
    [InlineData(0x100000u, 2)]   // Blood Red Capote, armor
    [InlineData(0x200000u, 3)]   // Graceful Harp, accessory
    [InlineData(0x10000u, 1)]    // Pawzooka, a ranged weapon
    [InlineData(0x4u, 0)]        // a melee weapon
    [InlineData(0x0u, 5)]        // no kind bits, bit 25 clear
    [InlineData(0x2000000u, 4)]  // bit 25 set
    public void Category_follows_the_flags(uint flags, int expected) => Assert.Equal(expected, WielderRules.Category(flags));

    [Theory]
    [InlineData(0x226u, 1, 1)]          // Men-only
    [InlineData(0x5D0u, 4, 0)]          // Women-only
    [InlineData(0x6FEu, 1, 2)]          // Everyone
    [InlineData(0xFFFFFFFFu, 1, 2)]     // Everyone
    [InlineData(0x7F6u, 1, 4)]          // M/F
    [InlineData(0x4u, 2, -1)]           // Ryuji's own: his name
    [InlineData(0x80u, 0, 3)]           // nobody who has joined: Unknown
    [InlineData(0x226u, 0, 3)]          // no wielder wins over the mask
    public void StampIndex_by_mask_and_wielder(uint mask, int wielder, int expected)
        => Assert.Equal(expected, WielderRules.StampIndex(mask, wielder));
}
