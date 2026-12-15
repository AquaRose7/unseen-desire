using p5r.accessibility.Components;
using Xunit;

namespace modtests;

/// <summary>The Persona looks' data (plan plans\2026-11-05-persona-looks.md, Task 4): descriptions keyed by MODEL, a map from each
/// Persona id and enemy id to the model the game draws (UNIT.TBL, RE_FINDINGS §118).</summary>
public class PersonaLooksTests
{
    private const string Models = "# generated\npersona 6 PS0006\npersona 201 PS0201\nenemy 6 EM0006\nenemy 730 EM0006\nenemy 201 EM0201\n";
    private const string Looks = "# written from the sheets\r\nPS0201\tA tall, slender figure in crimson red. Two great wings hang from his back.\r\n"
                               + "EM0006\tA tiny fairy girl.\r\n";

    [Fact]
    public void ParsesModelAndText()
    {
        var looks = PersonaLooks.Parse(Looks, Models);
        Assert.Equal("A tall, slender figure in crimson red. Two great wings hang from his back.", looks.Persona(201));
        Assert.Equal(0, looks.Skipped);
    }

    [Fact]
    public void EnemiesFollowTheirModel_NotTheirName()
    {
        // enemy 730 "Pixie" draws EM0006, as enemy 6 "Beguiling Girl" does
        var looks = PersonaLooks.Parse(Looks, Models);
        Assert.Equal("A tiny fairy girl.", looks.Enemy(6));
        Assert.Equal("A tiny fairy girl.", looks.Enemy(730));
        Assert.Null(looks.Enemy(201));          // a model with no line yet
        Assert.Null(looks.Persona(6));          // Persona 6 and enemy 6 are different models
    }

    [Fact]
    public void NoTextNoRow()
    {
        var looks = PersonaLooks.Parse(Looks, Models);
        Assert.Null(looks.Persona(220));        // no model on disk: no line in the map
        Assert.Equal("Joker.", PersonaLooks.After("Joker.", null));
        Assert.Empty(PersonaLooks.Sentences(null));
        Assert.Empty(PersonaLooks.Sentences("  "));
    }

    [Fact]
    public void AfterPutsTheDescriptionLast()
    {
        Assert.Equal("Arsène, Fool, level 1, 1 of 3. Description. A tall figure.", PersonaLooks.After("Arsène, Fool, level 1, 1 of 3.", "A tall figure."));
        // the camp's list row ends "1 of 6" with no period: its sentence is ended first
        Assert.Equal("Arsène, Fool, level 1, 1 of 6. Description. A tall figure.", PersonaLooks.After("Arsène, Fool, level 1, 1 of 6", "A tall figure."));
        Assert.Equal("Which Persona? Description. A tall figure.", PersonaLooks.After("Which Persona? ", "A tall figure."));
        // a closing quote or bracket after its own full stop: no second one; a bracket with no stop before it still ends the sentence
        Assert.Equal("Background. \"I am thou.\" Description. A tall figure.", PersonaLooks.After("Background. \"I am thou.\"", "A tall figure."));
        Assert.Equal("Level 3 (new). Description. A tall figure.", PersonaLooks.After("Level 3 (new)", "A tall figure."));
    }

    [Fact]
    public void SentencesSplitForJAndL()
    {
        Assert.Equal(new[] { "A tall, slender figure in crimson red.", "Two great wings hang from his back." },
            PersonaLooks.Sentences("A tall, slender figure in crimson red. Two great wings hang from his back."));
        // a decimal or an initial does not split: only ". " before a capital
        Assert.Equal(new[] { "He holds a 1.5 meter staff.", "It glows." }, PersonaLooks.Sentences("He holds a 1.5 meter staff. It glows."));
    }

    [Fact]
    public void BadLinesSkipped()
    {
        var looks = PersonaLooks.Parse("PS0201\t\nno tab here\nPS0006\tA fairy.\n\n#comment\n",
                                       "persona 6 PS0006\nwizard 3 PS0003\npersona x PS0001\npersona 201\n");
        Assert.Equal("A fairy.", looks.Persona(6));
        Assert.Null(looks.Persona(201));
        Assert.Equal(5, looks.Skipped);         // an empty text, a line with no tab, an unknown kind, a bad id, a missing model
    }
}
