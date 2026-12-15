using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// A tutorial's button glyph F2 2A n: n - 1 -> the Key Configuration action (FUN_14163E160, RE_FINDINGS §48a). The four
// samples are the Assist tutorial's (SCRIPTTUTORIAL_DAILY_092.BF), matched live against KeyBindings on 2026-09-27.
public class ButtonGlyphsTests
{
    [Theory]
    [InlineData(24, 39)]   // "Status"     -> Assist: Social Stats (Space)
    [InlineData(29, 40)]   // "Confidants" -> Assist: Confidants (Tab)
    [InlineData(37, 41)]   // "Hideout"    -> Assist: Hideout (N)
    [InlineData(42, 38)]   // "Network"    -> Assist: Everyone's Activity Log (G)
    [InlineData(9, 0)]     // Confirm
    [InlineData(10, 1)]    // Cancel
    public void KnownGlyphs(int glyph, int action) => Assert.Equal(action, ButtonGlyphs.ActionOf(glyph));

    [Theory]
    [InlineData(-1)]
    [InlineData(0x53)]
    [InlineData(1000)]
    public void Unknown_IsMinusOne(int glyph) => Assert.Equal(-1, ButtonGlyphs.ActionOf(glyph));

    // The stick glyphs have no key of their own: the camera tutorial's glyph (0x2D, SCRIPTTUTORIAL_DAILY_100) is the camera
    // (0x1B) = I J K L; the move glyph (0x13) is action 4 = W A S D (Haru, 2026-10-22: "If you use  you will be able to rotate").
    [Fact]
    public void TheCameraGlyph_StandsForTheFourCameraKeys()
        => Assert.Equal(new[] { 0x1C, 0x1E, 0x1D, 0x1F }, ButtonGlyphs.PartsOf(ButtonGlyphs.ActionOf(0x2D)));

    [Fact]
    public void TheMoveGlyph_StandsForTheFourMoveKeys()
        => Assert.Equal(new[] { 5, 7, 6, 8 }, ButtonGlyphs.PartsOf(ButtonGlyphs.ActionOf(0x13)));

    [Fact]
    public void AnOrdinaryAction_StandsForNothingElse() => Assert.Empty(ButtonGlyphs.PartsOf(0));

    // The keyboard tutorials of the minigames draw one axis: the bat's angle (DAILY_032, glyph 0x51) = forward / back,
    // the bobber and the darts direction (DAILY_081 / 034, glyph 0x52) = left / right.
    [Fact]
    public void TheBatGlyph_IsForwardAndBack() => Assert.Equal(new[] { 5, 6 }, ButtonGlyphs.PartsOf(ButtonGlyphs.ActionOf(0x51)));

    [Fact]
    public void TheBobberGlyph_IsLeftAndRight() => Assert.Equal(new[] { 7, 8 }, ButtonGlyphs.PartsOf(ButtonGlyphs.ActionOf(0x52)));

    [Fact]
    public void TheTargetGlyph_IsTargetLeftAndRight() => Assert.Equal(new[] { 0x3F, 0x40 }, ButtonGlyphs.PartsOf(ButtonGlyphs.ActionOf(0x29)));
}
