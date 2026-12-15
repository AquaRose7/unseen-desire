using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// THE LETTERS OF EACH LANGUAGE (2026-12-10): a byte of 0x80 or more starts a two-byte glyph of the language's own font table - EFIGS for the
// Western five, P5R_Japanese / P5R_CHS / P5R_CHT / P5R_Korean for the others, one index rule for all (measured on E124_001 in every language).
public class GameTextTests
{
    private static string[] Table(string stem)
        => GameText.LoadTable(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "charsets", stem + ".tsv"));

    // E124_001's first line in the JAPANESE game (JP.CPK, EVENT_DATA\MESSAGE\E100\E124_001.BMD, message 0, page 0, glyph bytes only)
    [Fact]
    public void Decode_Japanese_TheGamesOwnLine()
        => Assert.Equal("…来たな。", GameText.Decode(Convert.FromHexString("829D99B380FD81888289"), Table("P5R_Japanese")));

    [Fact]
    public void Glyph_Efigs_StillTheAccentedLetters() => Assert.Equal("é", GameText.Glyph(0x84, 0x9E, Table("P5R_EFIGS")));

    [Fact]
    public void Glyph_OutOfTable_IsEmpty() => Assert.Equal("", GameText.Glyph(0xEF, 0xFF, Table("P5R_Korean")));

    // 80 80 = index 0x20, which the tables write as the escape "\u0020": a SPACE between words (1,389 English texts, most in battle event
    // scripts; 13,943 Japanese) - dropped as an escape, it ran two words together (glyph_coverage.py, 2026-12-10)
    [Theory]
    [InlineData("P5R_EFIGS")]
    [InlineData("P5R_Japanese")]
    [InlineData("P5R_CHT")]
    public void Glyph_EightyEighty_IsASpace(string stem) => Assert.Equal(" ", GameText.Glyph(0x80, 0x80, Table(stem)));

    // P5R_CHS writes its EMPTY cells as "*" (rows 0 - 1, its space, 298 - 419, the last six): never spoken as a star
    [Fact]
    public void Glyph_ChsPlaceholder_IsEmpty()
    {
        var chs = Table("P5R_CHS");
        Assert.Equal(" ", GameText.Glyph(0x80, 0x80, chs));
        Assert.Equal("", GameText.Glyph(0x82, 0x8A, chs));     // index 298
        Assert.Equal("＊", GameText.Glyph(0x80, 0x8A, chs));   // index 42: the real full-width star stays
    }

    [Fact]
    public void Glyph_IdeographicSpaceEscape_IsASpace() => Assert.Equal(" ", GameText.Glyph(0x9A, 0xEA, Table("P5R_EFIGS")));   // index 3466, "　"

    // THE ROYAL'S KOREAN TABLE (database\tools\lang\kr_table.py): Persona 5's table read the Royal's 『 』 as 錨 鋲 (9,700 lines) and
    // lacked the five hanja of the shogi lesson (E730_001 "금(金)": 99 A9)
    [Fact]
    public void Korean_TheRoyalsBrackets()
    {
        var kr = Table("P5R_Korean");
        Assert.Equal("『", GameText.Glyph(0x96, 0x98, kr));   // index 2872
        Assert.Equal("』", GameText.Glyph(0x96, 0x99, kr));
        Assert.Equal("金", GameText.Glyph(0x99, 0xA9, kr));   // index 3273
        Assert.Equal("‘", GameText.Glyph(0x96, 0x86, kr));    // index 2854, read by eye: "말하는 ‘잠입로’라는 곳"
        Assert.Equal("", GameText.Glyph(0x96, 0xAA, kr));     // index 2890: 仮 in dev labels, three syllables in Korean lines - silent
    }

    // A LINE BREAK in Japanese and Chinese joins the lines with no space (they write no spaces between words: "その場所か[n]らアクション"
    // read "場所か らアクション", a pause inside a word); Korean spaces its words and the Western languages too: a space there.
    [Theory]
    [InlineData('か', "JP", false)]
    [InlineData('，', "SC", false)]
    [InlineData('動', "TC", false)]
    [InlineData('D', "JP", true)]     // after a Latin letter ("Space or Enter[n]を") a space still parts them
    [InlineData('다', "KR", true)]
    [InlineData('e', "FR", true)]
    [InlineData('é', "FR", true)]
    public void SpaceAtLineBreak_ByLanguage(char before, string code, bool space) => Assert.Equal(space, GameText.SpaceAtLineBreak(before, code));

    [Fact]
    public void Decode_AsciiPassesThrough() => Assert.Equal("Oui", GameText.Decode("Oui"u8, Table("P5R_CHS")));

    [Theory]
    [InlineData("P5R_Japanese")]
    [InlineData("P5R_CHS")]
    [InlineData("P5R_CHT")]
    [InlineData("P5R_Korean")]
    public void EveryTable_Loads(string stem) => Assert.True(Table(stem).Length > 3000);
}
