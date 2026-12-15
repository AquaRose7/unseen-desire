using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// The game's words drawn as PICTURES, in every language (Haru, 2026-12-10: "the menus that read in english only ... and the warning"):
// database\gamedata\screen_words.txt holds each language's words read off its own picture; English is the code's own copy.
public class ScreenWordsTests
{
    private const string File = "# comment\nnetwork.yes\tFR\tOui\nnetwork.yes\tJP\tはい\n\nboot.warning\tFR\tCe jeu contient des écrans.\n";

    [Fact]
    public void Parse_KeyLanguageWords()
    {
        var t = ScreenWords.Parse(File);
        Assert.Equal(3, t.Count);
        Assert.Equal("Oui", t[("network.yes", "FR")]);
        Assert.Equal("はい", t[("network.yes", "JP")]);
    }

    [Theory]
    [InlineData("FR", "Oui")]
    [InlineData("JP", "はい")]
    [InlineData("DE", "Yes")]    // no German words yet: the English copy
    [InlineData("EN", "Yes")]    // English is always the code's own
    public void Get_TheLanguagesWordsOrTheEnglish(string code, string said) =>
        Assert.Equal(said, ScreenWords.Get("network.yes", "Yes", code, ScreenWords.Parse(File)));

    [Fact]
    public void Get_UnknownKey_IsTheEnglish() => Assert.Equal("No", ScreenWords.Get("network.no", "No", "FR", ScreenWords.Parse(File)));

    // the shipped file: every line has a key, one of the eight languages and words; no key twice for a language
    [Fact]
    public void TheShippedFile_IsWellFormed()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "gamedata", "screen_words.txt");
        var seen = new HashSet<(string, string)>();
        foreach (string raw in System.IO.File.ReadAllLines(path))
        {
            if (raw.Length == 0 || raw.StartsWith("#")) continue;
            string[] p = raw.Split('\t');
            Assert.True(p.Length == 3, raw);
            Assert.Contains(p[1], new[] { "FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC" });
            Assert.False(string.IsNullOrWhiteSpace(p[2]), raw);
            Assert.True(seen.Add((p[0], p[1])), $"twice: {p[0]} {p[1]}");
        }
        Assert.True(seen.Count > 0);
    }
}
