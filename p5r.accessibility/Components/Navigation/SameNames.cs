namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// NUMBERS for the things of one name in a scanner list (Haru, 2026-10-28: "if more than one thing have same name in the
/// pathfinder like listen door etc put numbers for them so a player can know between them like listen 1 2 etc, it's more helpful
/// with doors"). The order is FIXED by where each thing is — north to south, then west to east (compass north is −z, east +x) —
/// or by a Shadow's slot (a Shadow walks): never by distance, so "Door 3" stays the same door as Joker walks. Pure: the caller
/// numbers the whole category, before the fog hides any of it, so a number does not move as the map clears.
/// </summary>
internal static class SameNames
{
    /// <summary>One thing: its name, where it stands (or stood, by the file), and its Shadow slot (-1 = not a Shadow).</summary>
    internal readonly record struct Item(string Name, float X, float Z, int Slot = -1);

    /// <summary>Each item's number among the items of its name, 1 up — 0 for a name only one item has.</summary>
    internal static int[] Numbers(IReadOnlyList<Item> items)
    {
        var numbers = new int[items.Count];
        foreach (var name in Enumerable.Range(0, items.Count).GroupBy(i => items[i].Name, StringComparer.Ordinal))
        {
            if (name.Count() < 2) continue;
            int n = 0;
            foreach (int i in name.OrderBy(i => items[i].Slot).ThenBy(i => items[i].Z).ThenBy(i => items[i].X).ThenBy(i => i))
                numbers[i] = ++n;
        }
        return numbers;
    }
}
