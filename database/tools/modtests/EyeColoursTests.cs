using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

public class EyeColoursTests
{
    // the pictures of 2026-10-29 (RE_FINDINGS §58a): Joker's level, the Shadow's highest enemy level, the colour drawn
    [Theory]
    [InlineData(11, 15, "Red")]       // Madarame's 1st Exhibition Room, 4 above
    [InlineData(14, 15, "Red")]       // 1 above
    [InlineData(15, 15, "Yellow")]    // the same level (after Joker's level-up)
    [InlineData(7, 6, "Yellow")]      // 1 below
    [InlineData(7, 4, "Yellow")]      // 3 below
    [InlineData(11, 7, "Blue")]       // 4 below
    [InlineData(14, 10, "Blue")]      // Mementos, 4 below
    [InlineData(14, 8, "Blue")]       // 6 below
    [InlineData(15, 2, "Blue")]       // 13 below, no Insta-kill
    public void LevelColours(int joker, int level, string colour)
        => Assert.Equal(colour, EyeColours.Word(joker, level, canInstaKill: false, gap: 10, excluded: false));

    [Fact]
    public void InstaKillTurnsFarWeakerGreen()
    {
        Assert.Equal("Green", EyeColours.Word(15, 2, canInstaKill: true, gap: 10, excluded: false));   // the knight, Ryuji rank 7
        Assert.Equal("Green", EyeColours.Word(15, 5, true, 10, false));                                // exactly 10 below
        Assert.Equal("Blue", EyeColours.Word(15, 6, true, 10, false));                                 // 9 below
        Assert.Equal("Blue", EyeColours.Word(15, 2, true, 10, excluded: true));                        // the game never insta-kills it
    }

    [Fact]
    public void UnknownInstaKillIsSilentOnlyWhereItMatters()
    {
        Assert.Null(EyeColours.Word(15, 2, canInstaKill: null, gap: 10, excluded: false));
        Assert.Equal("Yellow", EyeColours.Word(15, 14, null, 10, false));
        Assert.Equal("Blue", EyeColours.Word(15, 2, null, 10, excluded: true));
    }

    [Fact]
    public void ItemEffectHasNoGap()
        => Assert.Equal("Green", EyeColours.Word(15, 15, canInstaKill: true, gap: 0, excluded: false));
}
