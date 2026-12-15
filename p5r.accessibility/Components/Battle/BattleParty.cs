using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The PARTY on demand (Haru, 2026-10-19: "the O key in battle only, and ; ' as well, only in battle and dungeons — they work like
/// P4"; P4G's PartyStatus):
///   O (battle) — whose turn it is, everything: "Joker, HP 161 of 171, SP 6 of 82, 6 ammo, asleep. Attack up, 3 turns."
///     (Haru's ruling: O is P4G's Shift + O; no all-party line.)
///   IN A BATTLE (Haru, 2026-12-06: "this will help us to read the details for the battle more fast"): 1 to 4 — the members in the party
///     panel's order (BattleState.PartyInPanelOrder; the pad: LT + d-pad right, down, left, up, PadKeys); 5 — Futaba's SP once she has joined
///     (the pad: LT + A; "only her sp is what's important"); ; / ' — the DETAIL those keys say, round four choices: everything (the O line),
///     HP only, SP only, buffs and debuffs only (with the ailments) (the pad: LT + X / B). The choice holds until changed, across battles; Full each time the game starts.
///   ; / ' OUTSIDE battle — the previous / next member of the line-up while Joker walks in the Metaverse (Party.LineUp) with HP, SP and any
///     ailment — no maximums there (the camp computes them through obfuscated code, CampStats: silence beats a wrong number) and no
///     bullets (Royal refills them after every battle).
/// </summary>
internal sealed class BattleParty
{
    private const int VkO = 0x4F, VkSemicolon = 0xBA, VkQuote = 0xDE, Vk1 = 0x31, Navigator = 8;
    internal static string[] DetailNames => ModWords.List("bat.party.detail", "Full", "HP only", "SP only", "Buffs and debuffs");
    private const int Full = 0, HpOnly = 1, SpOnly = 2, Effects = 3;
    private static int _detail;                     // the detail 1 to 4 say (a battle's)
    private static int _index = -1;                 // the member ; ' last read in the field's line-up

    internal BattleParty()
    {
        Hotkeys.Register("whose turn", VkO, Turn, battle: true);
        Hotkeys.Register("previous detail", VkSemicolon, () => Detail(-1), battle: true);
        Hotkeys.Register("next detail", VkQuote, () => Detail(+1), battle: true);
        for (int i = 0; i < 4; i++)
        {
            int slot = i;
            Hotkeys.Register($"member {i + 1}", Vk1 + i, () => Member(slot), battle: true);
        }
        Hotkeys.Register("navigator", Vk1 + 4, NavigatorLine, battle: true);
        Hotkeys.Register("previous member (field)", VkSemicolon, () => FieldMember(-1));
        Hotkeys.Register("next member (field)", VkQuote, () => FieldMember(+1));
    }

    private static void Turn()
    {
        try
        {
            long member = Volatile.Read(ref BattleText.TurnMember);
            if (member != 0 && BattleState.UnitOf((nint)member) is { IsEnemy: false } u) Speech.SayAsync(BattleText.Full(u));
            else Speech.SayAsync(ModWords.Get("bat.party.no_one_s_turn", "No one's turn yet."));
        }
        catch (Exception ex) { LogError($"[BattleParty] O failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    /// <summary>; / ': the next detail round the four, wrapping: "HP only."</summary>
    private static void Detail(int delta)
    {
        _detail = (_detail + delta + DetailNames.Length) % DetailNames.Length;
        Speech.SayAsync($"{DetailNames[_detail]}.");
    }

    /// <summary>1 to 4: the member in that place of the party panel, in the chosen detail.</summary>
    private static void Member(int slot)
    {
        try
        {
            nint package = BattleState.Package;
            var party = package == 0 ? new List<BattleState.Unit>() : BattleState.PartyInPanelOrder(package);
            Speech.SayAsync(slot < party.Count ? Line(party[slot], _detail) : ModWords.List("bat.party.no_member", "No first member.", "No second member.", "No third member.", "No fourth member.")[slot]);
        }
        catch (Exception ex) { LogError($"[BattleParty] {slot + 1} failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    /// <summary>"Joker, HP 161 of 171." · "Joker, SP 6 of 82." · "Joker, asleep. Attack up, 3 turns." · the O line for Full.</summary>
    internal static string Line(BattleState.Unit u, int detail)
    {
        if (detail == Full) return BattleText.Full(u);
        string name = BattleState.Name(u) ?? ModWords.Get("bat.party.unknown", "Unknown");
        var gauge = BattleState.Gauge(u.Dat);
        if (detail == HpOnly) return gauge is { } g ? $"{name}, {ScreenWords.Hp} {ModWords.Of(g.Hp, g.MaxHp)}." : $"{name}, {ScreenWords.Hp} {u.Hp}.";
        if (detail == SpOnly) return gauge is { } s ? $"{name}, {ScreenWords.Sp} {ModWords.Of(s.Sp, s.MaxSp)}." : $"{name}, {ScreenWords.Sp} {u.Sp}.";
        var status = BattleText.Status(u);
        var items = BattleText.StateItems(u);
        if (status.Count == 0 && items.Count == 0) return ModWords.Fill("bat.party.no_effects", "{s1}, no effects.", ("s1", name));
        return $"{string.Join(", ", new[] { name }.Concat(status))}." + string.Concat(items.Select(i => $" {BattleText.Capital(i)}."));
    }

    /// <summary>5: Futaba's SP, once she has joined (her unit's join flag) - "Oracle, SP 54." No maximum: the party panel holds only the
    /// four fighters', and the camp's is computed by obfuscated code (silence beats a wrong number).</summary>
    private static void NavigatorLine()
    {
        try
        {
            if (!Party.Joined(Navigator) || Party.Stats(Navigator) is not { } s || Party.BattleName(Navigator) is not { } name)
            {
                Speech.SayAsync(ModWords.Get("bat.party.no_one", "No one."));
                return;
            }
            Speech.SayAsync($"{name}, {ScreenWords.Sp} {s.Sp}.");
        }
        catch (Exception ex) { LogError($"[BattleParty] 5 failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    private static void FieldMember(int delta)
    {
        try
        {
            if (!Field.TryGetCurrent(out int major, out _, out _) || !Field.IsMetaverse(major) || !Field.JokerCanMove()) return;
            var lines = Party.LineUp().Select(FieldLine).OfType<string>().ToList();
            if (lines.Count == 0) return;
            // The first press: ' the first member, ; the last; then one step, wrapping.
            _index = _index < 0 || _index >= lines.Count ? (delta > 0 ? 0 : lines.Count - 1) : (_index + delta + lines.Count) % lines.Count;
            Speech.SayAsync(lines[_index]);
        }
        catch (Exception ex) { LogError($"[BattleParty] ; ' failed: {ex.GetType().Name}: {ex.Message}"); }
    }

    /// <summary>"Mona, HP 126, SP 20." (+ ", asleep") out of battle.</summary>
    private static string? FieldLine(int id)
    {
        if (Party.Stats(id) is not { } s || Party.BattleName(id) is not { } name) return null;
        var parts = new List<string> { name, $"{ScreenWords.Hp} {s.Hp}", $"{ScreenWords.Sp} {s.Sp}" };
        parts.AddRange(BattleText.AilmentWords(Party.Ailments(id)));
        return $"{string.Join(", ", parts)}.";
    }
}
