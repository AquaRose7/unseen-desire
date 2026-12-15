using p5r.accessibility.Native;
using Xunit;

namespace modtests;

/// <summary>The game's party talk (FUN_141136130, its pick FUN_1410FD3D0; party_talk_1215.out): when a friend walking with Joker can be
/// talked to - the list names only those (Haru, 2026-12-15: "we only list them if they have talk prompt").</summary>
public class PartyTalkTests
{
    private const ulong On = 1UL << 58;

    [Fact]
    public void TheRealWorldOffersPartyTalk() => Assert.True(PartyTalk.FieldOffers(12, 0x100100u, 0x4));

    [Theory]
    [InlineData(100)]
    [InlineData(151)]
    [InlineData(199)]
    public void TheMetaverseNever(int major) => Assert.False(PartyTalk.FieldOffers(major, 0, 0));

    [Theory]
    [InlineData(0x20u, 0UL)]       // the field's + 0x2C54 bit 5
    [InlineData(0x10000u, 0UL)]    // its bit 16
    [InlineData(0u, 0x8UL)]        // the global switch's bit 3
    public void ASwitchTurnsItOff(uint fieldFlags, ulong global) => Assert.False(PartyTalk.FieldOffers(12, fieldFlags, global));

    [Fact]
    public void ASlotSwitchedOnOffersItsMember() => Assert.True(PartyTalk.SlotOffers(hasModel: true, slotFlags: 0x4406000000001020UL, state: 1, hidden: false));

    [Fact]
    public void AnEmptySlotNever() => Assert.False(PartyTalk.SlotOffers(false, On, 1, false));

    [Fact]
    public void ASlotSwitchedOffNever() => Assert.False(PartyTalk.SlotOffers(true, 0x4006000000001020UL, 1, false));

    [Fact]
    public void StateEightNever() => Assert.False(PartyTalk.SlotOffers(true, On, 8, false));

    [Fact]
    public void AHiddenMemberNever() => Assert.False(PartyTalk.SlotOffers(true, On, 1, true));

    // the game's name table (DAT_1429009C8, live 2026-12-15): rows of (major, minor, condition, name id); a model matches on major and minor
    // (0 = any), the first match wins
    private static readonly (short Major, short Minor, int Condition, int NameId)[] Rows =
        { (2, 0, 0, 2), (3, 0, 0, 3), (5, 0, 0, 5), (1011, 0, 0, 12) };

    private static ulong Head(int kind, int major, int minor) => (ulong)kind << 58 | (ulong)major << 20 | (uint)minor;

    [Fact]
    public void YusukesModelIsNameFive() => Assert.Equal(5, PartyTalk.NameIdOf(Rows, Head(2, 5, 1)));

    [Fact]
    public void ANameOfAFolderModel() => Assert.Equal(12, PartyTalk.NameIdOf(Rows, Head(5, 1011, 0)));

    [Fact]
    public void NoRowNoName() => Assert.Equal(-1, PartyTalk.NameIdOf(Rows, Head(2, 4, 1)));

    [Fact]
    public void AMinorMustMatchWhenGiven()
    {
        var rows = new (short, short, int, int)[] { (2, 3, 0, 20), (2, 0, 0, 2) };
        Assert.Equal(2, PartyTalk.NameIdOf(rows, Head(2, 2, 1)));
        Assert.Equal(20, PartyTalk.NameIdOf(rows, Head(2, 2, 3)));
    }

    [Fact]
    public void AConditionTheModCannotAskIsNoName()
    {
        // the game asks FUN_140D65730 for such a row; the mod cannot: silence beats a wrong name
        var rows = new (short, short, int, int)[] { (2, 0, 77, 20), (2, 0, 0, 2) };
        Assert.Equal(-1, PartyTalk.NameIdOf(rows, Head(2, 2, 1)));
    }
}
