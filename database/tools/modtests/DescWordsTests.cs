using p5r.accessibility.Components;
using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

// THE DESCRIPTIONS IN THE GAME'S LANGUAGE (plan database\plans\2026-12-13-descriptions.md): a table a language, keyed by the
// fingerprint of the English line; the English when the table has no line for it (or it was written from an older English).
public class DescWordsTests
{
    private static readonly Dictionary<ulong, string> Jp = DescWords.Parse(string.Join("\n",
        "# a comment",
        $"{DescWords.Fingerprint("A quiet back street beside a brick building, near the school."):x16}\t学校のそば、レンガの建物に沿った静かな裏通り。",
        $"{DescWords.Fingerprint("[{player}|The boy] sits at the counter."):x16}\t[{{player}}|少年]がカウンターに座っている。",
        $"{DescWords.Fingerprint("{name} at Leblanc"):x16}\tルブランで{{name}}",
        "not a line",
        ""));

    [Fact]   // FNV-1a 64 over the text's UTF-16 units: "a" is the published FNV-1a 64 of the byte 0x61
    public void Fingerprint_IsFnv1a64() => Assert.Equal(0xaf63dc4c8601ec8cUL, DescWords.Fingerprint("a"));

    [Fact]   // the same vector as desc_lines.py's own check: accents, CJK, a surrogate pair
    public void Fingerprint_MatchesThePythonTool_NonAscii() => Assert.Equal(0xe0216f55a3528420UL, DescWords.Fingerprint("Café — 日本 😀 Señor"));

    [Fact]
    public void Say_Japanese_TakesTheTranslation()
        => Assert.Equal("学校のそば、レンガの建物に沿った静かな裏通り。", DescWords.Say("A quiet back street beside a brick building, near the school.", "JP", Jp));

    [Fact]   // tokens come through as the translation wrote them; the player's name is filled later (SceneScript.Render)
    public void Say_KeepsTheTokens()
        => Assert.Equal("[{player}|少年]がカウンターに座っている。", DescWords.Say("[{player}|The boy] sits at the counter.", "JP", Jp));

    [Fact]   // no line for it (or written from an older English): the English
    public void Say_NoLine_IsTheEnglish() => Assert.Equal("A new line.", DescWords.Say("A new line.", "JP", Jp));

    [Fact]
    public void Say_English_IsTheEnglish()
        => Assert.Equal("A quiet back street beside a brick building, near the school.",
                        DescWords.Say("A quiet back street beside a brick building, near the school.", "EN", Jp));

    [Fact]
    public void Parse_SkipsCommentsAndBrokenLines() => Assert.Equal(3, Jp.Count);

    [Fact]   // a template from the code: translated, then each slot filled once; English fills the English template
    public void Fill_TranslatesTheTemplateThenFillsItsSlots()
    {
        Assert.Equal("ルブランで{x}の竜司", DescWords.Fill("{name} at Leblanc", "JP", Jp, ("name", "{x}の竜司")));
        Assert.Equal("Ryuji at Leblanc", DescWords.Fill("{name} at Leblanc", "EN", Jp, ("name", "Ryuji")));
    }

    private static readonly Dictionary<ulong, string> Kr = DescWords.Parse(
        $"{DescWords.Fingerprint("{name} smiles."):x16}\t{{name}}이(가) 웃는다.");

    [Fact]   // Korean: the particle after a filled name is the one that name takes (렌 ends on a consonant, 아키라 on a vowel)
    public void Fill_Korean_PicksTheParticleForTheName()
    {
        Assert.Equal("렌이 웃는다.", DescWords.Fill("{name} smiles.", "KR", Kr, ("name", "렌")));
        Assert.Equal("아키라가 웃는다.", DescWords.Fill("{name} smiles.", "KR", Kr, ("name", "아키라")));
    }

    [Fact]   // a scene line: the particle follows the name SceneScript fills in, or the unnamed word
    public void SceneLine_Korean_PicksTheParticleAfterRendering()
    {
        const string line = "[{player}|소년]이(가) 문을 연다.";
        Assert.Equal("렌이 문을 연다.", DescWords.Korean(SceneScript.Render(line, "렌", false, "조커", "카스미", "스미레"), "KR"));
        Assert.Equal("소년이 문을 연다.", DescWords.Korean(SceneScript.Render(line, null, false, "조커", "카스미", "스미레"), "KR"));
        Assert.Equal("Ren opens the door.", DescWords.Korean("Ren opens the door.", "EN"));
    }
}
