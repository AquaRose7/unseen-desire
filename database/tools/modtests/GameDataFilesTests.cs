using System.Text.Json;
using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// THE DATA STEP PER LANGUAGE (Haru, 2026-12-09: a game in another language had no data - the step asked for EN.CPK). BASE.CPK and EVERY
// language CPK beside the game are extracted; the stamp names each, so a language added later (Steam's language changed) or an old
// English-only stamp is extracted again.
public class GameDataFilesTests : IDisposable
{
    private readonly string _game = Path.Combine(Path.GetTempPath(), "gdf_test_" + Guid.NewGuid().ToString("N"));

    public GameDataFilesTests() => Directory.CreateDirectory(Path.Combine(_game, "CPK"));

    public void Dispose() { try { Directory.Delete(_game, recursive: true); } catch (IOException) { } }

    private void Cpk(string name) => File.WriteAllBytes(Path.Combine(_game, "CPK", name + ".CPK"), new byte[] { 1 });

    [Fact]
    public void LanguageCpksIn_OnlyTheLanguagesPresent()
    {
        Cpk("BASE"); Cpk("FR"); Cpk("MOVIE_JE"); Cpk("SOUND_E");
        Assert.Equal(new[] { "FR" }, GameDataFiles.LanguageCpksIn(_game));
    }

    [Fact]
    public void StampOf_Changes_WhenALanguageCpkAppears()
    {
        Cpk("BASE"); Cpk("EN");
        string before = GameDataFiles.StampOf(_game);
        Cpk("FR");
        Assert.NotEqual(before, GameDataFiles.StampOf(_game));
        Assert.Contains("FR.CPK", GameDataFiles.StampOf(_game));
    }

    // The installers players already have compute version 2's stamp ("v2|BASE.CPK:...|EN.CPK:..."); an English-only game, whose files
    // these rules extract exactly as version 2's did, keeps that form - or each update would extract it twice (review, 2026-12-11).
    [Fact]
    public void StampOf_AnEnglishOnlyGame_KeepsVersion2sForm()
    {
        Cpk("BASE"); Cpk("EN");
        string stamp = GameDataFiles.StampOf(_game);
        Assert.StartsWith("v2|BASE.CPK:", stamp);
        Assert.Equal(3, stamp.Split('|').Length);
        Assert.Contains("|EN.CPK:", stamp);
    }

    [Fact]
    public void StampOf_AnotherLanguage_IsVersion3()
    {
        Cpk("BASE"); Cpk("FR");
        Assert.StartsWith($"v{GameDataFiles.RulesVersion}|", GameDataFiles.StampOf(_game));
        Cpk("EN");
        Assert.StartsWith($"v{GameDataFiles.RulesVersion}|", GameDataFiles.StampOf(_game));
    }

    [Fact]
    public void Ready_IsFalse_ForAnOldStamp()
    {
        Cpk("BASE"); Cpk("FR");
        string mod = Path.Combine(_game, "mod"), data = Path.Combine(mod, GameDataFiles.Folder);
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, GameDataFiles.StampFile), JsonSerializer.Serialize(new { stamp = "v2|BASE.CPK:1:0|EN.CPK:missing", files = 2809 }));
        Assert.False(GameDataFiles.Ready(mod, _game));
        File.WriteAllText(Path.Combine(data, GameDataFiles.StampFile), JsonSerializer.Serialize(new { stamp = GameDataFiles.StampOf(_game), files = 9 }));
        Assert.True(GameDataFiles.Ready(mod, _game));
    }

    [Theory]
    [InlineData("FR", "FIELD/FTD", "FLDPLACENAME.FTD", true)]
    [InlineData("JP", "FIELD/PANEL/ROADMAP", "ROADMAP.TBL", true)]
    [InlineData("KR", "INIT", "MYPTABLE.BIN", true)]
    [InlineData("FR", "EVENT_DATA/MESSAGE", "E100_000.BMD", false)]
    [InlineData("BASE", "FIELD/DATA", "F001_001_00.FBN", true)]
    [InlineData("BASE", "INIT", "MYPTABLE.BIN", false)]
    [InlineData("SOUND_E", "FIELD/FTD", "FLDPLACENAME.FTD", false)]
    public void Wanted_TheRulesForEveryLanguage(string cpk, string dir, string name, bool wanted)
        => Assert.Equal(wanted, GameDataFiles.Wanted(cpk, dir, name));

    [Fact]
    public void LanguageFolder_TheGamesLanguage_ElseTheFirstPresent()
    {
        string root = Path.Combine(_game, "data");
        Directory.CreateDirectory(Path.Combine(root, "FR"));
        Assert.Equal(Path.Combine(root, "FR"), GameDataFiles.LanguageFolder(root, "EN"));   // an English game's data never extracted: the one there
        Directory.CreateDirectory(Path.Combine(root, "EN"));
        Assert.Equal(Path.Combine(root, "EN"), GameDataFiles.LanguageFolder(root, "EN"));
        Assert.Equal(Path.Combine(root, "FR"), GameDataFiles.LanguageFolder(root, "FR"));
        Assert.Equal(Path.Combine(root, "EN"), GameDataFiles.LanguageFolder(root, "JP"));   // JP missing: English first
    }

    [Fact]
    public void Extract_RefusesAGameWithNoLanguageCpk()
    {
        Cpk("BASE");
        var ex = Assert.Throws<FileNotFoundException>(() => GameDataFiles.Extract(Path.Combine(_game, "mod"), _game, null, null, CancellationToken.None));
        Assert.Contains("language", ex.Message);
    }
}
