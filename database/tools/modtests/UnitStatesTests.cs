using p5r.accessibility.Components.Battle;
using Xunit;

namespace modtests;

// A battle unit's states as the game keeps them (RE_FINDINGS §84): a value nibble per slot at + 0x2C, its turns 10 bytes on,
// flags in + 0x24. Haru, 2026-10-20: "we have the other buffs like charge, concentrate and few more like shields".
public class UnitStatesTests
{
    private static UnitStates From(Action<byte[]> set)
    {
        var dat = new byte[0x40];
        set(dat);
        return UnitStates.FromBytes(dat);
    }

    [Fact]
    public void Tarukaja_OnJoker_IsAttackUp_ForThreeTurns()
    {
        // measured live 2026-10-20: + 0x24 = 1, + 0x2C = 1, + 0x36 = 3
        var s = From(d => { d[0x24] = 1; d[0x2C] = 1; d[0x36] = 3; });
        Assert.Equal(1, s.Value(0));
        Assert.Equal(3, s.TurnsLeft(0));
        Assert.Equal(new[] { "attack up, 3 turns" }, s.Items());
        Assert.Equal(new[] { "attack up" }, s.Words());
    }

    [Fact]
    public void Sukunda_LowersAccuracyAndEvasion_Grouped()
    {
        // recorder 2026-09-27: + 0x2C 0x0000 → 0xE0E0 (slots 1 and 3 = 0xE, read as −1)
        var s = From(d => { d[0x2C] = 0xE0; d[0x2D] = 0xE0; d[0x36] = 0x30; d[0x37] = 0x30; });
        Assert.Equal(-1, s.Value(1));
        Assert.Equal(-1, s.Value(3));
        Assert.Equal(new[] { "accuracy and evasion down" }, s.Words());
        Assert.Equal(new[] { "accuracy down, 3 turns", "evasion down, 3 turns" }, s.Items());
    }

    [Fact]
    public void WindWall_IsSlot16_AtTheHighBytes()
    {
        // Wind Wall's state bit 0x20000000 → slot 16 (FUN_140D7CEB0): the low nibble of + 0x34, turns at + 0x3E
        var s = From(d => { d[0x26] = 0x01; d[0x34] = 1; d[0x3E] = 3; });
        Assert.Equal(new[] { "wind wall, 3 turns" }, s.Items());
    }

    [Fact]
    public void Flags_ChargeConcentrateAndTheKarns()
    {
        uint flags = (1u << UnitStates.Charge) | (1u << UnitStates.Concentrate) | (1u << UnitStates.Tetrakarn) | (1u << UnitStates.Tetraja);
        var s = From(d => BitConverter.GetBytes(flags).CopyTo(d, 0x24));
        Assert.Equal(new[] { "charged", "focused", "Tetrakarn", "Tetraja" }, s.Items());
    }

    [Fact]
    public void Revolution_IsCriticalRateGreatlyUp()
    {
        var s = From(d => { d[0x2E] = 0x10; d[0x38] = 0x20; });     // slot 5 = the high nibble of + 0x2E
        Assert.Equal(new[] { "critical rate greatly up, 2 turns" }, s.Items());
    }

    [Fact]
    public void Changes_SayWhatLanded_AndNotASpentCharge()
    {
        var charged = From(d => d[0x26] = 0x80);                     // bit 23 = Charge
        var after = From(d => { d[0x2C] = 0x01; d[0x32] = 0x10; });  // attack up, fire wall (slot 13 = high nibble of + 0x32)
        Assert.Equal(new[] { "attack up", "fire wall" }, UnitStates.Changes(charged, after));
        Assert.Empty(UnitStates.Changes(charged, default));
        Assert.Equal(new[] { "charged" }, UnitStates.Changes(default, charged));
    }

    [Fact]
    public void FireWall_IsTheHighNibbleOfByte0x32()
    {
        var s = From(d => d[0x32] = 0x10);
        Assert.Equal(new[] { "fire wall" }, s.Items());
    }

    [Fact]
    public void Changes_BackToNormal_AndAWallGone()
    {
        var was = From(d => { d[0x2C] = 0x01; d[0x32] = 0x10; });
        Assert.Equal(new[] { "attack back to normal", "fire wall gone" }, UnitStates.Changes(was, default));
    }

    [Fact]
    public void GainsOnly_SaysWhatWasPutOn_NotWhatRanOut()
    {
        var was = From(d => { d[0x2C] = 0x01; d[0x32] = 0x10; });   // attack up, fire wall
        var now = From(d => { d[0x2C] = 0x10; d[0x26] = 0x80; });   // attack gone, accuracy up, charged
        Assert.Equal(new[] { "accuracy up", "charged" }, UnitStates.Changes(was, now, gainsOnly: true));
        Assert.Empty(UnitStates.Changes(was, default, gainsOnly: true));
    }

    [Fact]
    public void None_WhenNothingHeld() => Assert.True(default(UnitStates).None);

    // The game's technical table as read live (2026-10-20, 17 entries; the first eleven and two conditional ones here).
    private static readonly UnitStates.TechnicalEntry[] Table =
    {
        new(0x1, 0, new[] { 5, 7, -1, -1, -1 }, 0),        // burn: Wind, Nuke
        new(0x2, 0, new[] { 0, 1, 7, -1, -1 }, 0),         // freeze: Phys, Gun, Nuke
        new(0x8, 1, new[] { -1, -1, -1, -1, -1 }, 0),      // dizzy: any damage
        new(0x10, 0, new[] { 6, -1, -1, -1, -1 }, 0),      // confuse: Psy
        new(0x100, 1, new[] { -1, -1, -1, -1, -1 }, 0),    // sleep: any damage
        new(0x10, 0, new[] { 1, 5, -1, -1, -1 }, 0x3000013D),   // confuse: Gun, Wind — once the flag is set
    };

    [Fact]
    public void Technical_BurnAndWind() => Assert.True(UnitStates.Technical(0x1, 5, true, Table, _ => false));

    [Fact]
    public void Technical_NotBurnAndFire() => Assert.False(UnitStates.Technical(0x1, 2, true, Table, _ => false));

    [Fact]
    public void Technical_Sleep_AnyDamage_ButNotTarukaja()
    {
        Assert.True(UnitStates.Technical(0x100, 4, damages: true, Table, _ => false));     // Zio on a sleeper (seen live)
        Assert.False(UnitStates.Technical(0x100, 20, damages: false, Table, _ => false));  // a support skill
    }

    [Fact]
    public void Technical_RoyalCombo_WaitsForItsFlag()
    {
        Assert.False(UnitStates.Technical(0x10, 1, true, Table, _ => false));
        Assert.True(UnitStates.Technical(0x10, 1, true, Table, f => f == 0x3000013D));
    }

    [Fact]
    public void DamagingKinds() => Assert.Equal(new[] { 1, 4, 6, 8, 10, 14, 16 }, Enumerable.Range(0, 20).Where(UnitStates.DamagingKind));
}
