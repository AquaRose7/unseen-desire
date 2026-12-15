using p5r.accessibility.Components.Describe;
using Xunit;

namespace modtests;

public class ConfidantArtTests
{
    // camp\charaTex's 28 pictures (EN.CPK), c_chara_19 is an empty one in BASE
    private static readonly string[] Textures =
    {
        "02", "03", "04", "05", "06", "07", "08", "09", "09b", "10", "16", "17", "18", "20", "21", "22", "22b", "23", "24", "25",
        "26", "27", "28", "30", "31", "32", "32b", "33",
    };

    [Fact]
    public void EveryTexture_HasALook()
    {
        foreach (string key in Textures) Assert.False(string.IsNullOrWhiteSpace(ConfidantArt.Look(key)), key);
        Assert.Equal(Textures.Length, ConfidantArt.Keys.Count());
        Assert.Null(ConfidantArt.Look("19"));
    }

    [Fact]
    public void Key_PicksTheFlaggedVariants()
    {
        Assert.Equal("04", ConfidantArt.Key(4, _ => false));
        Assert.Equal("30", ConfidantArt.Key(30, _ => null));            // no flag asked
        Assert.Equal("09", ConfidantArt.Key(9, _ => false));
        Assert.Equal("09b", ConfidantArt.Key(9, f => f == ConfidantArt.AkechiFlag));
        Assert.Equal("32b", ConfidantArt.Key(32, _ => false));
        Assert.Equal("32", ConfidantArt.Key(32, f => f == ConfidantArt.SumireFlag));
        Assert.Null(ConfidantArt.Key(0, _ => true));
    }

    [Fact]
    public void Key_Becky_UntilAllFourFlags()
    {
        Assert.Equal("22", ConfidantArt.Key(22, _ => true));
        Assert.Equal("22b", ConfidantArt.Key(22, f => f != 0x100006A7));
        Assert.Null(ConfidantArt.Key(22, f => f == 0x100006A5 ? null : true));
        Assert.Null(ConfidantArt.Key(9, _ => null));                    // silence beats a wrong look
    }

    // cmmFormat rows (INIT\CMM.BIN): arcana, flags (bit 0 romance), romance rank
    private static readonly Dictionary<int, ConfidantArt.Bond> Rows = new()
    {
        [3] = new(3, 0x33, 9), [7] = new(7, 0x33, 9), [8] = new(8, 0x32, 0), [25] = new(7, 0x32, 0),
        [33] = new(29, 0x33, 9), [34] = new(29, 0x32, 0), [36] = new(31, 0x33, 9), [37] = new(31, 0x32, 0),
    };
    private static readonly (int, int)[] Aliases = { (33, 36), (34, 37) };

    private static bool Hearts(int arcana, Dictionary<int, int> ranks)
        => ConfidantArt.Hearts(arcana, id => Rows.TryGetValue(id, out var b) ? b : default, id => ranks.TryGetValue(id, out int r) ? r : 0, Aliases);

    [Fact]
    public void Hearts_AsHarusSaveShowed()
    {
        // August 14: Ann rank 10 hearts, Ryuji rank 10 and Makoto rank 4 stars, Kasumi rank 5 stars (the screen, 2026-11-27)
        var ranks = new Dictionary<int, int> { [7] = 10, [8] = 10, [3] = 4, [33] = 5 };
        Assert.True(Hearts(7, ranks));
        Assert.False(Hearts(8, ranks));
        Assert.False(Hearts(3, ranks));
        Assert.False(Hearts(29, ranks));
    }

    [Fact]
    public void Hearts_FriendsRoute_And_Threshold()
    {
        Assert.False(Hearts(7, new() { [25] = 10 }));                    // the friends' copy of Ann: no romance bit
        Assert.True(Hearts(3, new() { [3] = 9 }));
        Assert.False(Hearts(3, new() { [3] = 8 }));
        Assert.True(Hearts(29, new() { [33] = 9 }));
        Assert.False(Hearts(29, new() { [34] = 9 }));
        Assert.False(Hearts(12, new()));                                 // nobody of that arcana
    }

    [Fact]
    public void Rank_Words()
    {
        Assert.Equal("rank 2", ConfidantArt.Rank(2, false, false));
        Assert.Equal("rank 10 max, hearts", ConfidantArt.Rank(10, true, true));
        Assert.Equal("rank 5 max", ConfidantArt.Rank(5, true, false));
    }

    // each page says only what it shows (Haru, 2026-11-27): stars or hearts, a white plate or Kasumi's black one
    [Fact]
    public void Plate_AsThePageDrawsIt()
    {
        string igor = ConfidantArt.Plate("Fool", 2, false, false, 0, false);
        Assert.Equal("At the top right, under a white band with the name, a white plate holds the Fool tarot card, the arcana and the rank, "
                     + "a big 2; under it, ten stars, two of them black.", igor);
        string ann = ConfidantArt.Plate("Lovers", 10, true, true, 0, false);
        Assert.Contains("a white plate", ann);
        Assert.Contains("a big 10 with MAX beside it; under it, ten black hearts, one pulsing red.", ann);
        Assert.DoesNotContain("star", ann);
        string kasumi = ConfidantArt.Plate("Faith", 5, true, false, 5, false);
        Assert.Contains("a black plate with white letters", kasumi);
        Assert.EndsWith("under it, five white stars.", kasumi);
        Assert.DoesNotContain("white plate", kasumi);
        Assert.Contains("five stars, three of them white", ConfidantArt.Plate("Faith", 3, false, false, 5, false));
        Assert.Contains("ten stars, greyed out", ConfidantArt.Plate("Death", 4, false, false, 0, true));
        Assert.Contains("the tarot card", ConfidantArt.Plate(null, 1, false, false, 0, false));
    }
    // the alias pair counts both ways (FUN_140D3A000): Kasumi's id 33 at rank 9 shows hearts on Sumire's arcana too
    [Fact]
    public void Hearts_AliasCarriesAcross()
    {
        Assert.True(Hearts(31, new() { [33] = 9 }));
        Assert.True(Hearts(29, new() { [36] = 9 }));
        Assert.False(Hearts(31, new() { [34] = 9 }));       // the friends' copy: no romance bit
    }

    [Fact]
    public void Plate_HeartsOnATurnedPlate()
    {
        string p = ConfidantArt.Plate("Faith", 9, false, true, 10, false);
        Assert.Contains("a black plate with white letters", p);
        Assert.EndsWith("ten hearts, nine of them white, one pulsing red.", p);
    }

    // the tarot PICTURE (Haru, 2026-12-02: "when Sumire open to her rank 6 ... her confidence rank card changes"): c_card%02x by the card's
    // arcana from 0 - Kasumi's Faith is 0x1C (the skull-faced figure), Sumire's 0x1E (the veiled one), the Councillor 0x1D
    [Fact]
    public void Tarot_KasumisAndSumiresFaithDiffer()
    {
        Assert.Contains("skull", ConfidantArt.Tarot(0x1C));
        Assert.Contains("veiled", ConfidantArt.Tarot(0x1E));
        Assert.NotEqual(ConfidantArt.Tarot(0x1C), ConfidantArt.Tarot(0x1E));
    }

    [Fact]
    public void Tarot_EveryConfidantsCard_NoOther()
    {
        foreach (int card in Enumerable.Range(0, 0x15).Concat(new[] { 0x1C, 0x1D, 0x1E }))
            Assert.False(string.IsNullOrWhiteSpace(ConfidantArt.Tarot(card)), $"card {card:X2}");
        Assert.Null(ConfidantArt.Tarot(0x15));   // the World and the arcana no Confidant has: no picture written
        Assert.Null(ConfidantArt.Tarot(-1));
    }

    [Fact]
    public void Plate_WithItsCard_SaysThePicture()
    {
        string sumire = ConfidantArt.Plate("Faith", 6, false, false, 0, false, 0x1E);
        Assert.StartsWith(ConfidantArt.Plate("Faith", 6, false, false, 0, false), sumire);
        Assert.EndsWith($" The card shows {ConfidantArt.Tarot(0x1E)}", sumire);
        Assert.Equal(ConfidantArt.Plate("Fool", 2, false, false, 0, false), ConfidantArt.Plate("Fool", 2, false, false, 0, false, 0x15));
    }

    // the card's STATE picks its texture (FUN_140C00CF0, card_texture_kinds_1202.out): state 2 -> camp\cardTex\doubt (the picture in gray),
    // state 3 -> camp\cardTex\broken (upside down, red, burnt holes); never the plain picture then
    // the card's picture as a row of its own (Haru, 2026-12-02: "did you make it in a new row in the IJKL cursor?" - "yes do it")
    [Fact]
    public void CardPicture_AsDrawnInEachState()
    {
        Assert.Equal($"The card shows {ConfidantArt.Tarot(0x1E)}", ConfidantArt.CardPicture(0x1E, false, false));
        Assert.StartsWith("The card, all in gray, shows ", ConfidantArt.CardPicture(0x0D, false, true));
        Assert.StartsWith("The card hangs upside down", ConfidantArt.CardPicture(0x0D, true, false));
        Assert.Null(ConfidantArt.CardPicture(0x15, false, false));
    }

    [Fact]
    public void Plate_EndsWithItsCardPicture()
        => Assert.Equal(ConfidantArt.Plate("Faith", 6, false, false, 0, false) + " " + ConfidantArt.CardPicture(0x1E, false, false),
                        ConfidantArt.Plate("Faith", 6, false, false, 0, false, 0x1E));

    [Fact]
    public void Plate_DoubtCard_IsGray()
    {
        string p = ConfidantArt.Plate("Death", 4, false, false, 0, false, 0x0D, doubt: true);
        Assert.Contains("all in gray", p);
        Assert.EndsWith(ConfidantArt.Tarot(0x0D)!, p);
    }

    [Fact]
    public void Plate_BrokenCard_IsUpsideDownAndHoled()
    {
        string p = ConfidantArt.Plate("Death", 4, false, false, 0, true, 0x0D);
        Assert.Contains("upside down", p);
        Assert.Contains("burnt holes", p);
        Assert.DoesNotContain("The card shows", p);
    }
}
