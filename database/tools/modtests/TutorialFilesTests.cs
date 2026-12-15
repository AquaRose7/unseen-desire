using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// THE TUTORIALS OF THE GAME'S LANGUAGE (2026-12-10): CriFs ignores the folder name under P5REssentials\CPK, so EN.CPK\ files reached every
// language; the mod hands CriFs its own Tutorials\<CODE>\ set for the game's language, each file at R2\<its path>. A language with no set
// gets nothing (silence beats English pages drawn in another font).
public class TutorialFilesTests : IDisposable
{
    private readonly string _mod = Path.Combine(Path.GetTempPath(), "tut_test_" + Guid.NewGuid().ToString("N"));

    public TutorialFilesTests()
    {
        Directory.CreateDirectory(Path.Combine(_mod, "Tutorials", "FR", "TUTORIAL"));
        Directory.CreateDirectory(Path.Combine(_mod, "Tutorials", "FR", "INIT"));
        File.WriteAllBytes(Path.Combine(_mod, "Tutorials", "FR", "TUTORIAL", "SCRIPTTUTORIAL_DUNGEON_002.BF"), new byte[] { 1 });
        File.WriteAllBytes(Path.Combine(_mod, "Tutorials", "FR", "INIT", "TTRTABLE.BIN"), new byte[] { 2 });
    }

    public void Dispose() { try { Directory.Delete(_mod, recursive: true); } catch (IOException) { } }

    [Fact]
    public void Routes_EveryFileOfTheLanguage_UnderR2()
    {
        var routes = TutorialFiles.Routes(_mod, "FR").OrderBy(r => r.Route).ToList();
        Assert.Equal(new[] { @"R2\INIT\TTRTABLE.BIN", @"R2\TUTORIAL\SCRIPTTUTORIAL_DUNGEON_002.BF" }, routes.Select(r => r.Route));
        Assert.All(routes, r => Assert.True(File.Exists(r.Path)));
    }

    [Fact]
    public void Routes_ALanguageWithNoSet_IsEmpty() => Assert.Empty(TutorialFiles.Routes(_mod, "JP"));

    [Fact]
    public void PadPage_ThePlayersLanguage()
    {
        Assert.StartsWith("LT et RB", GameTutorialPages.For("FR", 3, 8, 3));                      // DUNGEON 8's first page of ours, French
        Assert.StartsWith("Press LT and RB", GameTutorialPages.For("EN", 3, 8, 3));
        Assert.StartsWith("To walk, use the left stick", GameTutorialPages.For("EN", 4, 15, 1));   // our own Navigation, page 1
        Assert.Contains("左摇杆", GameTutorialPages.For("SC", 4, 15, 1));
        Assert.Null(GameTutorialPages.For("FR", 4, 15, 4));                                          // a page with no key has none
        Assert.Null(GameTutorialPages.For("XX", 4, 15, 1));
    }
}
