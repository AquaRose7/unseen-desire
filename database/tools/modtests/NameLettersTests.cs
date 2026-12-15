using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// The name screen's controller picker for every language (Haru, 2026-12-10: "let's make a menu in the name field for the other languages
// keys so they can type freely as well"): the European languages add their accented letters, their own first.
public class NameLettersTests
{
    [Fact]
    public void English_TwoColumns_AsBefore()
    {
        var c = NameLetters.For("EN");
        Assert.Equal(2, c.Count);
        Assert.Equal(("small letters", "abcdefghijklmnopqrstuvwxyz"), (c[0].Name, c[0].Letters));
        Assert.Equal(("capitals", "ABCDEFGHIJKLMNOPQRSTUVWXYZ"), (c[1].Name, c[1].Letters));
    }

    [Theory]
    [InlineData("FR", "àâæçéèêëîïôœùûüÿ")]
    [InlineData("DE", "äöü")]
    [InlineData("ES", "áéíñóúü")]
    [InlineData("IT", "àèéìíîòóùú")]
    public void European_AccentedColumns_TheLanguagesOwnFirst(string code, string own)
    {
        var c = NameLetters.For(code);
        Assert.Equal(4, c.Count);
        Assert.Equal("accented letters", c[2].Name);
        Assert.StartsWith(own, c[2].Letters);
        Assert.EndsWith("ß", c[2].Letters);                                   // no capital: last, so the two columns line up
        Assert.Equal(c[2].Letters.Length, c[2].Letters.Distinct().Count());
        Assert.Equal("accented capitals", c[3].Name);
        Assert.Equal(c[2].Letters.TrimEnd('ß').ToUpperInvariant(), c[3].Letters);
        foreach (char ch in "àâäæçèéêëìíîïñòóôöœùúûüÿß") Assert.Contains(ch, c[2].Letters);   // every European language's letters, in each
    }

    [Fact]
    public void Japanese_KanaFirst()
    {
        var c = NameLetters.For("JP");
        Assert.Equal(new[] { "hiragana", "katakana", "small letters", "capitals" }, c.Select(x => x.Name));
        Assert.StartsWith("あいうえお", c[0].Letters);
        Assert.Contains("ん", c[0].Letters); Assert.Contains("が", c[0].Letters); Assert.Contains("ぱ", c[0].Letters); Assert.Contains("ゃ", c[0].Letters);
        Assert.StartsWith("アイウエオ", c[1].Letters);
        Assert.Equal(c[0].Letters.Length + 1, c[1].Letters.Length);             // the same rows: a kana and its katakana line up,
        Assert.EndsWith("ヴ", c[1].Letters);                                     // and ヴ last (the font has no ゔ)
    }

    [Fact]
    public void Korean_TheSyllableBuilderFirst()
    {
        var c = NameLetters.For("KR");
        Assert.Equal(new[] { "Korean", "small letters", "capitals" }, c.Select(x => x.Name));
        Assert.True(c[0].Hangul);
        Assert.False(c[1].Hangul);
    }

    [Theory]
    [InlineData("SC")] [InlineData("TC")]
    public void Chinese_LatinLetters(string code) => Assert.Equal(2, NameLetters.For(code).Count);

    // measured (RE §152): the Japanese box takes nothing typed; the Korean and Simplified Chinese boxes take a typed "x", and through the
    // input method the Chinese one dropped a character and misplaced its cursor - so only what needs it goes that way
    [Theory]
    [InlineData("JP", "あ", true)] [InlineData("JP", "a", true)] [InlineData("KR", "가", true)]
    [InlineData("KR", "a", false)] [InlineData("SC", "a", false)] [InlineData("TC", "A", false)]
    [InlineData("EN", "a", false)] [InlineData("FR", "é", false)] [InlineData("DE", "ß", false)]
    public void ThroughTheInputMethod_OnlyWhatNeedsIt(string code, string text, bool ime) => Assert.Equal(ime, NameLetters.ThroughInputMethod(code, text));

    // the Korean builder: the first sound, the vowel, the last sound - only syllables the game's font draws
    private static readonly HashSet<char> Few = new("가각간나다");

    [Fact]
    public void Hangul_BuildsASyllable()
    {
        var b = new HangulBuilder(_ => true);
        Assert.Equal("ㄱ", b.Said);
        Assert.Null(b.Pick());                   // ㄱ
        Assert.Equal("가", b.Said);               // the vowel stage says the open syllable
        b.Move(+1);
        Assert.Equal("개", b.Said);
        Assert.Null(b.Pick());                   // ㅐ
        Assert.Equal("개", b.Said);               // no last sound first
        b.Move(+1);
        Assert.Equal("객", b.Said);
        Assert.Equal('객', b.Pick());            // typed; back to the first sound
        Assert.Equal(0, b.Stage);
    }

    [Fact]
    public void Hangul_OnlyDrawnSyllables()
    {
        var b = new HangulBuilder(Few.Contains);
        Assert.Equal("ㄱ", b.Said);
        b.Move(+1); Assert.Equal("ㄴ", b.Said);   // ㄲ draws nothing: skipped
        b.Move(+1); Assert.Equal("ㄷ", b.Said);
        b.Move(+1); Assert.Equal("ㄱ", b.Said);   // wraps
        b.Pick();
        Assert.Equal("가", b.Said);
        b.Move(+1); Assert.Equal("가", b.Said);   // ㅏ is the only vowel after ㄱ here
        b.Pick();
        Assert.Equal("가", b.Said);
        b.Move(+1); Assert.Equal("각", b.Said);
        b.Move(+1); Assert.Equal("간", b.Said);
        b.Move(+1); Assert.Equal("가", b.Said);   // back to no last sound
    }

    [Fact]
    public void Hangul_BackGoesUpAStage()
    {
        var b = new HangulBuilder(_ => true);
        Assert.False(b.Back());                  // at the first sound: nothing to go back to (the picker deletes)
        b.Pick(); b.Pick();
        Assert.Equal(2, b.Stage);
        Assert.True(b.Back()); Assert.Equal(1, b.Stage); Assert.Equal("가", b.Said);
        Assert.True(b.Back()); Assert.Equal(0, b.Stage); Assert.Equal("ㄱ", b.Said);
    }

    [Theory]
    [InlineData('a', "a")]
    [InlineData('H', "cap H")]
    [InlineData('é', "e acute")]
    [InlineData('É', "cap E acute")]
    [InlineData('ß', "sharp s")]
    [InlineData('œ', "o e")]
    [InlineData('Ñ', "cap N tilde")]
    public void Say_NamesTheLetter(char c, string said) => Assert.Equal(said, NameLetters.Say(c));
}
