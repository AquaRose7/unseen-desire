namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle's TACTICS lists (RE_FINDINGS §55i; <see cref="BattleOrder"/>): the member list and the options both sit in
/// MouseWork slot 0x40, each a list ELEMENT of its own, and they take turns — the first list of the step is the members',
/// confirming a row brings the options, choosing or backing out the members again (as a NEW element when a tactic changed:
/// it said nothing after Morgana's new tactic, Haru 2026-10-27). Pure (modtests): which of the two the slot holds now.
/// </summary>
internal static class TacticsLists
{
    internal const int OptionRows = 5;
    internal const long FirstListMs = 150, SettleMs = 80;

    /// <summary>
    /// Follows the list in slot 0x40 (<paramref name="current"/>, <paramref name="rows"/> rows) into <paramref name="element"/>,
    /// <paramref name="options"/> (else the member list) and <paramref name="since"/> (when it appeared). A new list is told by
    /// its rows where they differ (the options five, the member list one more than the teammates) and by the turn where a full
    /// party's member list has five too. True = read it now; false while the step's first list may still be the Order menu's
    /// (150 ms), while a new list settles (80 ms: the options open on row 1 and the game moves the cursor to the member's
    /// tactic a frame later — "Act Freely, 1 of 5." then "Direct Commands, 5 of 5."), or when the rows fit neither list
    /// (<paramref name="problem"/>, to log; silence).
    /// </summary>
    internal static bool Follow(nint current, int rows, int teammates, long now, long stepSince,
                                ref nint element, ref bool options, ref long since, out string? problem)
    {
        problem = null;
        bool memberRows = rows == teammates + 1, optionRows = rows == OptionRows;
        // a NEW list: another element — or the same address with the other list's rows (the rebuilt member list may land
        // on the freed options' address: review, 2026-10-27). A full party's two lists both have five: only the address tells.
        if (current != element || element != 0 && (options ? !optionRows : !memberRows))
        {
            if (element == 0)
            {
                // the first list of the step is the member list (the Order menu's own may still be there for a frame)
                if (now - stepSince < FirstListMs) return false;
                if (!memberRows) { problem = $"tactics members {rows} vs {teammates}"; return false; }
                options = false;
            }
            else if (memberRows && optionRows) options = !options;   // a full party: five rows either way — they take turns
            else if (memberRows || optionRows) options = optionRows;
            else { problem = $"tactics list {rows} rows, {teammates} teammates"; return false; }
            element = current;
            since = now;
        }
        return now - since >= SettleMs;
    }
}
