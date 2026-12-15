namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE THIRD EYE'S COLOUR of a Shadow (RE_FINDINGS §58a; measured from Haru's play, 2026-10-29, every boundary seen on both
/// sides): the encounter's HIGHEST enemy level against Joker's —
///   · GREEN = it can be insta-killed: Joker can (Ryuji's Insta-kill, or the field's item effect) and Joker's level less the
///     game's gap (fldPlayerParam + 0x50 = 10; 0 with the item effect) is at least its level (FUN_1410927B0) — a level-2 knight
///     against Joker 15 turned from blue to green when the battle tester gave Ryuji's rank 7;
///   · RED = above Joker, even by one (15 against 14 and against 11);
///   · YELLOW = Joker's level down to three below (15 against 15, 6 against 7, 4 against 7);
///   · BLUE = four or more below (7 against 11, 10 against 14, 2 against 15).
/// Null = cannot tell (silence beats a wrong colour): unknown whether Joker can insta-kill one that would be green.
/// Pure: <c>database\tools\modtests</c>.
/// </summary>
internal static class EyeColours
{
    internal const int YellowBelow = 3;

    /// <param name="canInstaKill">Joker can insta-kill (null = unknown).</param>
    /// <param name="excluded">The game never insta-kills this one (its record's kind or flags).</param>
    internal static string? Word(int joker, int maxLevel, bool? canInstaKill, int gap, bool excluded)
    {
        if (!excluded && joker - gap >= maxLevel)
        {
            if (canInstaKill == null) return null;
            if (canInstaKill == true) return "Green";
        }
        if (maxLevel > joker) return "Red";
        return maxLevel >= joker - YellowBelow ? "Yellow" : "Blue";
    }
}
