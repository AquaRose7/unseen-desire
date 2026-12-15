using p5r.accessibility.Components;
using Xunit;

namespace modtests;

public class AffinityWordsTests
{
    // Physical, Gun, Fire, Ice, Electric, Wind, Psychic, Nuclear, Bless, Curse: the game's flag bytes
    private const int W = 0x08, R = 0x10, N = 0x01, Rp = 0x02, D = 0x04, O = 0;

    [Fact]
    public void ThePlayersExample_ReadsAsSentences()
    {
        var flags = new[] { W, W, R, R, O, R, O, O, N, N };
        Assert.Equal("Weak to physical and gun. Resistant to fire, ice, and wind. Null to bless and curse",
            AffinityWords.Sentences(AffinityWords.Groups(flags)));
    }

    [Fact]
    public void RepelAndDrain_AndOneEach()
    {
        var flags = new[] { O, O, D, W, O, O, O, Rp, O, O };
        Assert.Equal("Weak to ice. Repels nuclear. Drains fire", AffinityWords.Sentences(AffinityWords.Groups(flags)));
    }

    [Fact]
    public void AllNormal_IsNull() => Assert.Null(AffinityWords.Sentences(AffinityWords.Groups(new int[10])));

    [Fact]
    public void TheWords_PerElement()
    {
        Assert.Equal("weak", AffinityWords.Word(W));
        Assert.Equal("resistant", AffinityWords.Word(R));
        Assert.Equal("null", AffinityWords.Word(N));
        Assert.Equal("repels", AffinityWords.Word(Rp));
        Assert.Equal("drains", AffinityWords.Word(D));
        Assert.Equal("normal", AffinityWords.Word(O));
    }

    [Fact]
    public void Unknown_IsItsOwnSentence_Last()
    {
        var groups = new Dictionary<string, List<string>> { ["unknown"] = new() { "wind", "psychic" }, ["weak"] = new() { "fire" } };
        Assert.Equal("Weak to fire. Not known yet: wind and psychic", AffinityWords.Sentences(groups));
    }
}
