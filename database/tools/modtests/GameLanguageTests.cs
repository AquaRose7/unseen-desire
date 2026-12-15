using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// The game's text language (Haru, 2026-12-09: "make the game playable with all its langs"): the game asks Steam and maps the name
// through its own table at 0x1417E76C0 (english 0 ... koreana 10; anything else = 0, English); the mod's code is the language CPK's name.
public class GameLanguageTests
{
    [Theory]
    [InlineData("english", "EN")]
    [InlineData("french", "FR")]
    [InlineData("italian", "IT")]
    [InlineData("german", "DE")]
    [InlineData("spanish", "ES")]
    [InlineData("japanese", "JP")]
    [InlineData("koreana", "KR")]
    [InlineData("schinese", "SC")]
    [InlineData("tchinese", "TC")]
    public void FromSteamName_MapsTheGamesNine(string steam, string code) => Assert.Equal(code, GameLanguage.FromSteamName(steam));

    [Theory]
    [InlineData("russian")]      // in the game's table (6) but no Steam depot ships it: not a language of the PC game
    [InlineData("brazilian")]
    [InlineData("polish")]
    [InlineData("")]
    [InlineData(null)]
    public void FromSteamName_AnythingElse_IsEnglish(string? steam) => Assert.Equal("EN", GameLanguage.FromSteamName(steam));

    [Theory]
    [InlineData("en", "EN")]
    [InlineData("fr", "FR")]
    [InlineData("it", "IT")]
    [InlineData("de", "DE")]
    [InlineData("es", "ES")]
    [InlineData("ja", "JP")]
    [InlineData("ko", "KR")]
    [InlineData("zh-Hans", "SC")]
    [InlineData("zh-Hant", "TC")]
    public void FromFrameworkId_MapsTheNine(string id, string code) => Assert.Equal(code, GameLanguage.FromFrameworkId(id));

    [Theory]
    [InlineData("pt")]
    [InlineData("ru")]
    [InlineData(null)]
    public void FromFrameworkId_Unknown_IsNull(string? id) => Assert.Null(GameLanguage.FromFrameworkId(id));

    [Fact]
    public void Resolve_TheFrameworkWins() => Assert.Equal("DE", GameLanguage.Resolve("de", new[] { "BASE", "EN" }));

    [Fact]
    public void Resolve_FallsBack_ToTheOnlyCpk() => Assert.Equal("FR", GameLanguage.Resolve(null, new[] { "BASE", "FR", "MOVIE_JE", "SOUND_E" }));

    [Fact]
    public void Resolve_DefaultsToEnglish()
    {
        Assert.Equal("EN", GameLanguage.Resolve(null, new[] { "BASE", "EN", "FR" }));   // two languages, no Steam answer: cannot tell
        Assert.Equal("EN", GameLanguage.Resolve(null, new[] { "BASE" }));
        Assert.Equal("EN", GameLanguage.Resolve("pt", new[] { "BASE" }));
    }

    // Steam's own answer, read from the app's manifest, when the framework gives none (review, 2026-12-11: two language CPKs and no
    // framework answer were English, and a Japanese game's text was decoded with the Western table)
    [Fact]
    public void Resolve_NoFramework_TwoCpks_TakesSteamsLanguage()
        => Assert.Equal("JP", GameLanguage.Resolve(null, new[] { "BASE", "EN", "JP" }, "japanese"));

    [Fact]
    public void Resolve_TheFrameworkBeatsSteamsManifest() => Assert.Equal("DE", GameLanguage.Resolve("de", new[] { "BASE" }, "french"));

    [Fact]   // the game maps a Steam language outside its nine to English (FUN_148007F80), whatever CPK lies beside it
    public void Resolve_AnotherSteamLanguage_IsEnglish_AsTheGameMapsIt()
        => Assert.Equal("EN", GameLanguage.Resolve(null, new[] { "BASE", "FR" }, "brazilian"));

    [Fact]
    public void Resolve_NoManifestLanguage_FallsBackToTheCpk() => Assert.Equal("FR", GameLanguage.Resolve(null, new[] { "BASE", "FR" }, null));

    [Fact]
    public void ManifestLanguage_TheMountedLanguage_BeforeTheChosenOne()
    {
        const string acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"1687950\"\n\t\"UserConfig\"\n\t{\n\t\t\"language\"\t\t\"french\"\n\t}\n" +
                           "\t\"MountedConfig\"\n\t{\n\t\t\"language\"\t\t\"japanese\"\n\t}\n}\n";
        Assert.Equal("japanese", GameLanguage.ManifestLanguage(acf));
    }

    [Fact]
    public void ManifestLanguage_OnlyTheChosenOne() =>
        Assert.Equal("koreana", GameLanguage.ManifestLanguage("\"UserConfig\"\n{\n\t\"language\"\t\t\"koreana\"\n}\n"));

    [Fact]
    public void ManifestLanguage_None_IsNull() => Assert.Null(GameLanguage.ManifestLanguage("\"AppState\"\n{\n}\n"));

    [Theory]
    [InlineData("EN", "P5R_EFIGS")]
    [InlineData("IT", "P5R_EFIGS")]
    [InlineData("ES", "P5R_EFIGS")]
    [InlineData("JP", "P5R_Japanese")]
    [InlineData("SC", "P5R_CHS")]
    [InlineData("TC", "P5R_CHT")]
    [InlineData("KR", "P5R_Korean")]
    public void FontTableOf_TheLanguagesTable(string code, string table) => Assert.Equal(table, GameLanguage.FontTableOf(code));

    [Theory]
    [InlineData("FR", "french")]
    [InlineData("SC", "schinese")]
    [InlineData("KR", "koreana")]
    public void SteamNameOf_IsTheReverse(string code, string steam) => Assert.Equal(steam, GameLanguage.SteamNameOf(code));
}
