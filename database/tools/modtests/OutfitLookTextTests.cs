using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

public class OutfitLookTextTests
{
    private const int Outfit = 0x7000;

    [Theory]
    [InlineData(27, 151)]    // Ryuji's Summer Uniform
    [InlineData(67, 155)]    // a Tracksuit: model 155 draws the everyday tracksuit's texture (t61)
    [InlineData(77, 156)]    // a Swimsuit ("mizugi")
    [InlineData(86, 157)]    // Joker's Loungewear (only Joker and Futaba have 157)
    [InlineData(96, 158)]    // Gekkoukan High (the P3 Evoker)
    [InlineData(169, 165)]   // Ann's Christmas Outfit ("xmas")
    [InlineData(247, 173)]   // Ryuji's Featherman Suit (a whole helmet)
    [InlineData(257, 174)]   // Demonica Head
    [InlineData(267, 175)]   // Demonica Suit
    [InlineData(285, 176)]   // the last New Cinema Outfit
    [InlineData(16, OutfitLookTable.ThiefModel)]      // the Phantom Suit
    [InlineData(25, OutfitLookTable.ThiefModel)]      // the Black Leotard
    [InlineData(13, OutfitLookTable.DarkSuitModel)]   // the Dark Suit
    public void Model_ByItemIndex(int index, int model) => Assert.Equal(model, OutfitLookTable.Model(Outfit | index));

    [Theory]
    [InlineData(0x7000)]          // the starter clothes
    [InlineData(0x7000 | 286)]    // past the table
    [InlineData(0x1000 | 30)]     // armor, not an outfit
    public void Model_NotAnOutfit_Null(int item) => Assert.Null(OutfitLookTable.Model(item));

    [Theory]
    [InlineData(2, 2)]         // Ryuji
    [InlineData(10, 10)]       // Kasumi
    [InlineData(1003, 103)]    // Sojiro ("cafejiji")
    [InlineData(1013, 113)]    // the last Confidant folder with a portrait
    [InlineData(1014, -1)]
    [InlineData(2002, -1)]     // the 2000s do not follow the rule
    [InlineData(0, -1)]
    public void PortraitOf_ModelCharacter(int model, int portrait) => Assert.Equal(portrait, OutfitLookTable.PortraitOf(model));

    [Fact]
    public void Parse_ByMemberAndModel()
    {
        var t = OutfitLookTable.Parse("# a comment\r\nC0004_165\tA red coat.\r\nC0002_173\t\r\nC04_165\tbad\r\n");
        Assert.Equal(1, t.Count);
        Assert.Equal("A red coat.", t.Look(4, 165));
        Assert.Null(t.Look(2, 173));
        Assert.Null(t.Look(4, 166));
    }

    [Fact]
    public void Shipped_Parses()
    {
        var t = OutfitLookTable.Parse(File.ReadAllText(Path.Combine(TestPaths.Repo, "database", "gamedata", "outfit_looks.txt")));
        Assert.True(t.Count > 0);
    }
}
