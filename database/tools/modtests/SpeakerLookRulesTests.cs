using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

/// <summary>Haru, 2026-12-02: "if a scene comes with the portrait description let only the full description read" - a scene line that
/// names the speaker, said ahead of the same line as their portrait's first look, covers it.</summary>
public class SpeakerLookRulesTests
{
    [Fact]
    public void SceneLineNamingTheSpeaker_Covers()
        => Assert.True(SpeakerLookRules.CoveredByScene("Sumire", new[] { "The school rooftop by its fence: Sumire, her long red hair down now, in glasses, bows deeply before Ren." }));

    [Fact]
    public void ATitleIsNoName_TheSurnameCovers()
        => Assert.True(SpeakerLookRules.CoveredByScene("Ms. Kawakami", new[] { "The classroom: Kawakami writes on the board." }));

    [Fact]
    public void SomeoneElseNamed_DoesNotCover()
        => Assert.False(SpeakerLookRules.CoveredByScene("Ryuji", new[] { "Ann waves from the gate." }));

    [Fact]
    public void ANameInsideAWord_DoesNotCover()
        => Assert.False(SpeakerLookRules.CoveredByScene("Ann", new[] { "A banner announces the sale." }));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("???")]
    public void NoName_NeverCovers(string? speaker)
        => Assert.False(SpeakerLookRules.CoveredByScene(speaker, new[] { "Someone stands in the dark." }));

    [Fact]
    public void NoSceneLine_NeverCovers() => Assert.False(SpeakerLookRules.CoveredByScene("Sumire", Array.Empty<string>()));

    // The review (2026-12-02, Important 1): a GENERIC word of the label is no name - "A Shadow lunges" never covers Shadow Kamoshida's look
    [Theory]
    [InlineData("Shadow Kamoshida", "A Shadow lunges at them.")]
    [InlineData("Student", "A student bows at the gate.")]
    [InlineData("Old Man", "An old man shuffles past.")]
    [InlineData("Female Student", "A girl and a female teacher pass.")]
    public void AGenericWordOfTheLabel_DoesNotCover(string speaker, string scene)
        => Assert.False(SpeakerLookRules.CoveredByScene(speaker, new[] { scene }));

    // A name is a proper noun: written in small letters in a scene line it is an ordinary word ("brown hair", "a suit")
    [Theory]
    [InlineData("Brown-Haired Student", "A girl with brown hair waves.")]
    [InlineData("Man in a Suit", "A man in a suit steps out.")]
    public void ALabelWordInSmallLetters_DoesNotCover(string speaker, string scene)
        => Assert.False(SpeakerLookRules.CoveredByScene(speaker, new[] { scene }));

    [Fact]
    public void AShadowsOwnName_StillCovers()
        => Assert.True(SpeakerLookRules.CoveredByScene("Shadow Kamoshida", new[] { "Kamoshida's Shadow sneers from the throne." }));
}
