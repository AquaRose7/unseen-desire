namespace p5r.accessibility.Components.Battle;

/// <summary>
/// Whether the All-Out's pose flag is its FINISH (RE_FINDINGS §73a; <see cref="BattleHoldUp"/>). Every foe's btl::Unit + 0xA0
/// turns 1 at the white flash that opens the leader's pose — and also when a foe the All-Out left standing gets back up (the
/// Guard Captain at 10 percent, "Ann's finish." said and the fight went on, 2026-10-28 noon). The game's own tell (§55j): a
/// fatal All-Out draws no damage and never lowers the foes' HP — five finishes in Haru's Palace run (2026-10-28 afternoon)
/// kept the HP of the choice at the flag and through the results, so "every foe dead" never came and every finish went
/// silent; a non-fatal one draws its damage first ("Guard Captain took 147 damage." a second before the flag). Pure (modtests).
/// </summary>
internal static class AllOutFinish
{
    /// <summary>The foes' HP at the choice (<paramref name="before"/>) against at the flag (<paramref name="now"/>: 0 dead, -1 a
    /// unit that no longer reads, same order). True = the finish: no foe is still standing with less HP than at the choice.</summary>
    internal static bool IsFinish(IReadOnlyList<int> before, IReadOnlyList<int> now)
    {
        for (int i = 0; i < now.Count && i < before.Count; i++)
            if (now[i] > 0 && now[i] < before[i]) return false;
        return true;
    }
}
