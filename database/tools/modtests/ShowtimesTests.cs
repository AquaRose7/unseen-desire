using p5r.accessibility.Components.Battle;
using Xunit;

namespace modtests;

public class ShowtimesTests
{
    // party ids: 1 Joker, 2 Skull, 3 Mona, 4 Panther, 5 Fox, 6 Queen, 7 Noir, 9 Crow, 10 Violet
    private static Func<int, bool> Unlocked(params int[] skills) => s => skills.Contains(s);

    [Fact]
    public void MonaAndSkull_IsNotAShowtime() => Assert.Null(Showtimes.Identify(3, new[] { 1, 3, 2 }, _ => true));

    [Fact]
    public void TheOnlyUnlockedPartnerInTheLineUp_IsThePair()
    {
        var pair = Showtimes.Identify(3, new[] { 1, 3, 2, 4 }, Unlocked(781));
        Assert.Equal(781, pair?.Skill);
        Assert.Equal("Mona and Panther", pair?.Names);
    }

    [Fact]
    public void TwoUnlockedPartnersInTheLineUp_IsNotGuessed() =>
        Assert.Null(Showtimes.Identify(3, new[] { 1, 3, 7, 4 }, Unlocked(781, 782)));

    [Fact]
    public void APartnerOutsideTheLineUp_DoesNotCount()
    {
        var pair = Showtimes.Identify(3, new[] { 1, 3, 4, 5 }, Unlocked(781, 782));
        Assert.Equal(781, pair?.Skill);
    }

    [Fact]
    public void EitherMemberMayOffer() => Assert.Equal(781, Showtimes.Identify(4, new[] { 1, 3, 4 }, Unlocked(781))?.Skill);

    [Fact]
    public void NothingUnlocked_IsNull() => Assert.Null(Showtimes.Identify(3, new[] { 1, 3, 4 }, Unlocked()));

    [Fact]
    public void TheUnlockFlag_IsTheGamesTable()
    {
        Assert.Equal(11525, Showtimes.UnlockFlag(781));   // BTL_0342's BIT_ON(11525): Mona and Panther
        Assert.Equal(11527, Showtimes.UnlockFlag(783));   // "Ann and Yusuke's Showtime has been unlocked" after BIT_CHK(11527)
        Assert.Equal(11531, Showtimes.UnlockFlag(787));   // "Makoto and Haru's Showtime" after BIT_CHK(11531)
        Assert.Equal(11542, Showtimes.UnlockFlag(789));   // Joker and Violet: 0x30000116 in FUN_140D7B440, not 11524 + 9
    }

    [Fact]
    public void TheUnlockBit_IsTheGamesEncoding()
    {
        Assert.Equal(0x30000105u, Showtimes.UnlockBit(781));   // FUN_140D7B440's first entry
        Assert.Equal(0x3000010Bu, Showtimes.UnlockBit(787));
        Assert.Equal(0x30000116u, Showtimes.UnlockBit(789));
    }

    [Fact]
    public void TheLineSaysTheCodenames_ThenTheDescriptionWhenThereIsOne()
    {
        var pair = Showtimes.Identify(3, new[] { 1, 3, 4 }, Unlocked(781))!;
        Assert.StartsWith("Showtime: Mona and Panther. ", Showtimes.Line(pair, pair.Names));
        var fox = Showtimes.Identify(4, new[] { 1, 4, 5 }, Unlocked(783))!;
        Assert.StartsWith("Showtime: Panther and Fox. A wipe", Showtimes.Line(fox, fox.Names));
        // the description is a LOOK: once heard, only the names
        Assert.Equal("Showtime: Panther and Fox.", Showtimes.Line(fox, fox.Names, describe: false));
    }
}
