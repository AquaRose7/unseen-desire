using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

/// <summary>A line gets its sentence ended before a description follows it (the review's live check, 2026-12-11: the French camp said
/// "Utiliser compétence The scene behind ..."): a full stop after a letter or digit, "。" after Japanese or Chinese, nothing after its
/// own end (also behind a closing quote).</summary>
public class SentencesTests
{
    [Theory]
    [InlineData("Skill, 1 of 10. Use skill", "Skill, 1 of 10. Use skill.")]
    [InlineData("Utiliser compétence", "Utiliser compétence.")]
    [InlineData("Leader, takeo, level 44, 1 of 8", "Leader, takeo, level 44, 1 of 8.")]
    [InlineData("Already ended.", "Already ended.")]
    [InlineData("A question?", "A question?")]
    [InlineData("Wait…", "Wait…")]
    [InlineData("He said \"I am thou.\"", "He said \"I am thou.\"")]
    [InlineData("どのアイテムを使用する？", "どのアイテムを使用する？")]
    [InlineData("スキルを使用", "スキルを使用。")]
    [InlineData("查看剧情摘要", "查看剧情摘要。")]
    [InlineData("스킬 사용", "스킬 사용.")]
    [InlineData("Text  ", "Text.")]
    [InlineData("", "")]
    public void Ended_EndsTheSentenceOnce(string line, string expected) => Assert.Equal(expected, Sentences.Ended(line));
}
