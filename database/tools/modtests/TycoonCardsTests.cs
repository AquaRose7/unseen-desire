using p5r.accessibility.Components;
using Xunit;

public class TycoonCardsTests
{
    [Fact]
    public void CardsByRankAndSuit()
    {
        Assert.Equal("3 of Hearts", TycoonCards.Card(1, 3));
        Assert.Equal("8 of Diamonds", TycoonCards.Card(6, 2));
        Assert.Equal("King of Spades", TycoonCards.Card(11, 4));
        Assert.Equal("Ace of Clubs", TycoonCards.Card(12, 1));
        Assert.Equal("2 of Hearts", TycoonCards.Card(13, 3));
        Assert.Equal("Joker", TycoonCards.Card(14, 0));
        Assert.Equal("a card", TycoonCards.Card(0, 1));
    }

    [Fact]
    public void Plays()
    {
        Assert.Equal("the 8 of Diamonds", TycoonCards.Play(new[] { (6, 2) }));
        Assert.Equal("a Joker", TycoonCards.Play(new[] { (14, 0) }));
        Assert.Equal("a pair of 4s", TycoonCards.Play(new[] { (2, 1), (2, 3) }));
        Assert.Equal("three 9s", TycoonCards.Play(new[] { (7, 1), (7, 2), (7, 4) }));
        Assert.Equal("four Kings", TycoonCards.Play(new[] { (11, 1), (11, 2), (11, 3), (11, 4) }));
        Assert.Equal("three 4s, one of them a Joker", TycoonCards.Play(new[] { (2, 1), (2, 3), (14, 0) }));
        Assert.Equal("a pair of 4s, one of them a Joker", TycoonCards.Play(new[] { (2, 1), (14, 0) }));
        Assert.Equal("a sequence of Hearts: 5, 6, 7", TycoonCards.Play(new[] { (5, 3), (3, 3), (4, 3) }));
        Assert.Equal("two Jokers", TycoonCards.Play(new[] { (14, 0), (14, 0) }));
        Assert.Equal("the 3 of Clubs", TycoonCards.Play(new[] { (1, 1), (99, 7) }));   // garbage is skipped, never thrown on
        Assert.Equal("nothing", TycoonCards.Play(new[] { (0, 0) }));
    }

    [Fact]
    public void HandGrouped()
    {
        var hand = new[] { (5, 2), (7, 1), (8, 3), (9, 1), (9, 2), (9, 4), (10, 1), (12, 1), (12, 3), (13, 1), (13, 2), (14, 0), (14, 0) };
        Assert.Equal("7, 9, 10, three Jacks, Queen, two Aces, two 2s, two Jokers", TycoonCards.Hand(hand));
        Assert.Equal("no cards", TycoonCards.Hand(Array.Empty<(int, int)>()));
    }

    [Fact]
    public void ExchangeLists()
    {
        Assert.Equal("the 3 of Hearts and the 4 of Clubs", TycoonCards.List(new[] { (2, 1), (1, 3) }));
        Assert.Equal("the Ace of Spades", TycoonCards.List(new[] { (12, 4) }));
        Assert.Equal("the 5 of Clubs, the Ace of Spades and a Joker", TycoonCards.List(new[] { (14, 0), (12, 4), (3, 1) }));
    }

    [Fact]
    public void TitlesAndPlaces()
    {
        Assert.Equal("Beggar", TycoonCards.Title(0));
        Assert.Equal("Commoner", TycoonCards.Title(2));
        Assert.Equal("Tycoon", TycoonCards.Title(4));
        Assert.Null(TycoonCards.Title(5));
        Assert.Equal("1st", TycoonCards.Ordinal(1));
        Assert.Equal("2nd", TycoonCards.Ordinal(2));
        Assert.Equal("3rd", TycoonCards.Ordinal(3));
        Assert.Equal("4th", TycoonCards.Ordinal(4));
    }

    [Fact]
    public void ResultsAsDrawn()
    {
        // round 2 of the logged game (2026-10-22): the screen drew 1st You 60, 2nd Ann 40, 3rd Morgana 10, 3rd Ryuji 10
        var players = new[] { ("You", 4, 60), ("Ann", 3, 40), ("Morgana", 0, 10), ("Ryuji", 1, 10) };
        Assert.Equal("1st, You, Tycoon, 60 points. 2nd, Ann, Rich, 40 points. 3rd, Morgana, Beggar, 10 points. 3rd, Ryuji, Poor, 10 points.",
            TycoonCards.Results(players));
        var final = new[] { ("You", 0, 60), ("Ann", 4, 70), ("Morgana", 3, 30), ("Ryuji", 1, 20) };
        Assert.StartsWith("1st, Ann, Tycoon, 70 points. 2nd, You, Beggar, 60 points.", TycoonCards.Results(final));
    }
}
