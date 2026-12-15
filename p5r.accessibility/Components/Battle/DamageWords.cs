namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The damage NUMBERS of one action on one unit, as the game draws them (Haru, 2026-10-20: "sometimes the damage is said twice
/// on the hit, others compiled — we want it like the game"). Pure (modtests).
///   · A SKILL's hits each draw their own number: "441 and 869" (Kamoshida, 100 → 41 percent = 441 + 869 + the All-Out's 466;
///     the Volleyball Assault's 9 and 16 on Panther, HP 154 → 129).
///   · A GUN's bullets draw a RUNNING TOTAL: 27, 52, 78, 104 while the Pyromaniac's HP fell 27, 25, 26, 22 (battle recordings,
///     every burst alike) — its number is the last one ("104"), not their sum (the mod said 261).
/// </summary>
internal static class DamageWords
{
    internal static string Numbers(IReadOnlyList<int> amounts, bool runningTotal)
    {
        if (amounts.Count == 0) return "0";
        if (runningTotal || amounts.Count == 1) return amounts[^1].ToString();
        return string.Join(", ", amounts.Take(amounts.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + amounts[^1];
    }

    /// <summary>
    /// What one unit TOOK from one action: the numbers drawn ("9 and 16 damage") — or, when its HP fell by MORE than they add up to,
    /// the HP it lost and in how many hits ("126 damage in 7 hits"). A multi-hit skill's repeats on one unit can draw the SAME number,
    /// which the feed cannot tell from the one before (it knows a popup by its number): Kaneshiro's Make it Rain hit Joker 7 × 18, HP
    /// 225 → 99, and the mod said "Joker took 18 damage" (Haru, 2026-11-11: "not all the damage we took"). The hits only when they
    /// are exact — every number drawn the same and the HP lost divides by it; the HP falls counted (<paramref name="hpDrops"/>, one a
    /// poll) are a lower bound (two hits in one poll fall once), so otherwise the HP lost alone (review, 2026-11-11). A unit that DIED
    /// lost only what it had left: its numbers stand.
    /// </summary>
    internal static string Taken(IReadOnlyList<int> amounts, bool runningTotal, int hpLost, int hpDrops, bool died)
    {
        int heard = amounts.Count == 0 ? 0 : runningTotal ? amounts[^1] : amounts.Sum();
        if (died || hpLost <= heard) return ModWords.Fill("bat.damage", "{s1} damage", ("s1", Numbers(amounts, runningTotal)));
        int hits = 0;
        if (!runningTotal && amounts.Count > 0 && amounts[0] > 0 && amounts.All(a => a == amounts[0]) && hpLost % amounts[0] == 0)
            hits = hpLost / amounts[0];
        return hits > 1 && hits >= hpDrops ? ModWords.Fill("bat.damage_hits", "{s1} damage in {s2} hits", ("s1", hpLost.ToString()), ("s2", hits))
                                           : ModWords.Fill("bat.damage", "{s1} damage", ("s1", hpLost.ToString()));
    }
}
