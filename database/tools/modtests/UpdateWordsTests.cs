using p5r.accessibility.Components;
using Xunit;

namespace modtests;

// The mod menu's "Check for updates" (Haru, 2026-12-05): what it says from the installed version and the site's Stable / Testing lists.
public class UpdateWordsTests
{
    [Fact] public void Compare_ByNumbers() { Assert.True(UpdateWords.Compare("0.1.9", "0.1.10") < 0); Assert.Equal(0, UpdateWords.Compare("0.2.0", "0.2")); Assert.True(UpdateWords.Compare("1.0", "0.9.9") > 0); }

    [Fact] public void Unreachable() => Assert.Equal("Couldn't reach the site.", UpdateWords.Line("0.1.9", null, null));

    [Fact] public void NewStable()
        => Assert.Equal("A new version is out: 0.2.0. You have 0.1.9. Open the installer to update.", UpdateWords.Line("0.1.9", "0.2.0", null));

    [Fact] public void NewestStable_NoTesting() => Assert.Equal("You have 0.1.8, the newest version.", UpdateWords.Line("0.1.8", "0.1.8", null));

    [Fact] public void NewestStable_TestingOut()
        => Assert.Equal("You have 0.1.8, the newest Stable version. A Testing version is out: 0.1.9.", UpdateWords.Line("0.1.8", "0.1.8", "0.1.9"));

    [Fact] public void NewestTesting()
        => Assert.Equal("You have 0.1.9, the newest Testing version. Stable is 0.1.8.", UpdateWords.Line("0.1.9", "0.1.8", "0.1.9"));

    [Fact] public void OlderTesting()
        => Assert.Equal("You have 0.1.9. A newer Testing version is out: 0.1.10. Stable is 0.1.8.", UpdateWords.Line("0.1.9", "0.1.8", "0.1.10"));

    [Fact] public void AheadOfTheSite()
        => Assert.Equal("You have 0.2.0, newer than the site's: Stable 0.1.8, Testing 0.1.9.", UpdateWords.Line("0.2.0", "0.1.8", "0.1.9"));

    // a Testing list left older than Stable (after a promote) is no Testing version
    [Fact] public void StaleTesting_Ignored() => Assert.Equal("You have 0.1.9, the newest version.", UpdateWords.Line("0.1.9", "0.1.9", "0.1.8"));

    // the Testing list UNREAD (an error, not "no Testing version"): not "the newest version" when that cannot be known (Haru, 2026-12-05)
    [Fact] public void TestingUnread_OnStable()
        => Assert.Equal("You have 0.1.8, the newest Stable version. The Testing version couldn't be read.", UpdateWords.Line("0.1.8", "0.1.8", null, testingUnread: true));
    [Fact] public void TestingUnread_AheadOfStable()
        => Assert.Equal("You have 0.1.9, newer than the site's Stable 0.1.8. The Testing version couldn't be read.", UpdateWords.Line("0.1.9", "0.1.8", null, testingUnread: true));
    [Fact] public void TestingUnread_NewStableStillSaid()
        => Assert.Equal("A new version is out: 0.2.0. You have 0.1.9. Open the installer to update.", UpdateWords.Line("0.1.9", "0.2.0", null, testingUnread: true));

    // THE NOTICE at the title (Haru: "a notification sound plays if a new version came"): something newer on the player's own track only
    [Fact] public void IsNew_StableNewer() => Assert.True(UpdateWords.IsNew("0.1.8", "0.1.9", null));
    [Fact] public void IsNew_NotForATestingOnlyRelease_OnStable() => Assert.False(UpdateWords.IsNew("0.1.8", "0.1.8", "0.1.9"));
    [Fact] public void IsNew_NewerTesting_OnTesting() => Assert.True(UpdateWords.IsNew("0.1.9", "0.1.8", "0.1.10"));
    [Fact] public void IsNew_Newest() => Assert.False(UpdateWords.IsNew("0.1.9", "0.1.8", "0.1.9"));
    [Fact] public void IsNew_Unreachable() => Assert.False(UpdateWords.IsNew("0.1.9", null, null));
    // the mod's own ModConfig.json unread: no notice on every launch (review, 2026-12-05)
    [Fact] public void IsNew_UnknownInstalled() => Assert.False(UpdateWords.IsNew("unknown", "0.2.0", null));

    // the version from the FIRST BYTES of a list (a range request: the lists are ~600 KB, the version is their first key)
    [Fact] public void VersionFromStart() => Assert.Equal("0.1.8", UpdateWords.VersionIn("{\n  \"version\": \"0.1.8\",\n  \"notes\": \"The map cur"));
    [Fact] public void VersionFromStart_None() => Assert.Null(UpdateWords.VersionIn("<html>not found</html>"));
}
