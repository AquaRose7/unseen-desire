namespace p5r.accessibility.Components;

/// <summary>
/// Untouchable's "What job it'll be?" rows (Customize, <see cref="ShopMenu"/>; RE_FINDINGS §45). Pure: modtests check it.
/// Byte + 6 of a row is how many you could buy - 99 at 400 yen, 1 on the free Remove row, 2 on a free part under On The House - and
/// never the row's kind: read as the kind it silenced every part at Iwai's rank 1 (a player's report; live, 2026-12-02). The game marks
/// the Remove row only by its PLACE: the first row, there only while the gun has a part fitted (its part field is 0, Long Barrel's own).
/// </summary>
internal static class CustomPartRules
{
    /// <summary>Is row <paramref name="index"/> "Remove Custom Part"? <paramref name="fittedPart"/>: the gun's fitted part, -1 none.</summary>
    internal static bool IsRemove(int index, int fittedPart) => index == 0 && fittedPart >= 0;
}
