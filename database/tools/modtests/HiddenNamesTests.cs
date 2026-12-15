using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// THE NAMES THE GAME HIDES, as its nine languages write them (FLDPLACENAME 250, 439, 441, 443, 479 ...): the test was StartsWith("???"), which
// the Spanish ("¿¿??", "Entrada ???") and Chinese ("？？？") tables never match - Maruki's October visit read its real name there (2026-12-14).
public class HiddenNamesTests
{
    [Theory]
    [InlineData("???")]
    [InlineData("??? Entryway")]
    [InlineData("??? Hall d'entrée")]
    [InlineData("Entrada ???")]             // ES 439: the mark at the end
    [InlineData("¿¿??")]                    // ES 250
    [InlineData("Salón de entrada ¿¿??")]
    [InlineData("???・入口")]
    [InlineData("???·입구")]
    [InlineData("？？？")]                   // SC / TC 250: full-width
    [InlineData("？？？・入口")]
    [InlineData("？？？.入口大廳")]
    public void Hidden(string name) => Assert.True(HiddenNames.IsHidden(name));

    [Theory]
    [InlineData("")]
    [InlineData("Main Floor")]
    [InlineData("Staff-Only Area")]
    [InlineData("Maruki's Palace")]
    [InlineData("メインフロア")]
    [InlineData("Why?")]
    public void Shown(string name) => Assert.False(HiddenNames.IsHidden(name));

    [Theory]
    [InlineData("", true)]
    [InlineData("NULL", true)]
    [InlineData("ＮＵＬＬ", true)]           // SC / TC row 0
    [InlineData("013", true)]
    [InlineData("０３２", true)]
    [InlineData("???", true)]
    [InlineData("¿¿??", true)]
    [InlineData("？？？", true)]
    [InlineData("??? Entryway", false)]     // a hidden name the game draws: kept
    [InlineData("Entrada ???", false)]
    [InlineData("Main Floor", false)]
    public void Blank(string name, bool blank) => Assert.Equal(blank, HiddenNames.IsBlank(name));
}
