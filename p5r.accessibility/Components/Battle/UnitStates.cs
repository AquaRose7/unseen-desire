namespace p5r.accessibility.Components.Battle;

/// <summary>
/// A battle unit's STATES — every buff, debuff, wall, break, Charge, Concentrate and karn — as the game keeps them in the
/// unit's datUnit (RE_FINDINGS §84). The game's own check (FUN_140D7CEB0) maps each skill's state bit (SKILL.TBL record
/// + 0x20: Tarukaja 0x1, Charge 0x100, Fire Wall 0x4000000 …) to one of 19 SLOTS or a FLAG:
///   a slot's VALUE is a nibble at + 0x2C + slot / 2 (the low nibble for an even slot): 1..7 raised, 8..15 lowered (the game
///   reads n − 15, so 0xE = −1), 0 none; its TURNS left are the nibble at the same place 10 bytes on (+ 0x36); setting or
///   clearing a slot writes both and bit `slot` of + 0x24 (FUN_140D7C570).
///   slots: 0 attack · 1 accuracy · 2 defense · 3 evasion · 4 critical rate (Rebellion) · 5 critical rate, greatly
///   (Revolution) · 6 ailment susceptibility (Foul Breath) · 7–12 Fire / Ice / Wind / Elec / Nuke / Psy Break · 13–18 Fire /
///   Ice / Elec / Wind / Nuke / Psy Wall.
///   FLAGS of + 0x24, no turns: 21 Tetrakarn, 22 Makarakarn, 23 Charge, 24 Concentrate, 27 Tetraja.
/// Measured live (2026-10-20): Tarukaja on Joker → + 0x24 = 1, + 0x2C = 1, + 0x36 = 3. Pure — BattleState reads the bytes.
/// </summary>
internal readonly record struct UnitStates(uint Flags, ulong Values, ushort ValuesHigh, ulong Turns, ushort TurnsHigh)
{
    internal const int Slots = 19;
    internal const int Tetrakarn = 21, Makarakarn = 22, Charge = 23, Concentrate = 24, Tetraja = 27;
    private const int Revolution = 5, LastStat = 6;

    private static string[] SlotNames => _slotNames.Value;
    private static readonly PerLanguage<string[]> _slotNames = new(() => ModWords.List("bat.slot",
        "attack", "accuracy", "defense", "evasion", "critical rate", "critical rate", "ailment susceptibility",
        "fire break", "ice break", "wind break", "electric break", "nuclear break", "psychic break",
        "fire wall", "ice wall", "electric wall", "wind wall", "nuclear wall", "psychic wall"));

    /// <summary>The flags as the game's own status lines name them ("charged up!", "is focused!", the karns by name).</summary>
    private static (int Bit, string Word)[] FlagWords => _flagWords.Value;
    private static readonly PerLanguage<(int Bit, string Word)[]> _flagWords = new(() => new[]
    {
        (Charge, ModWords.Get("bat.charged", "charged")), (Concentrate, ModWords.Get("bat.focused", "focused")),
        (Tetrakarn, ModWords.Get("bat.tetrakarn", "Tetrakarn")), (Makarakarn, ModWords.Get("bat.makarakarn", "Makarakarn")), (Tetraja, ModWords.Get("bat.tetraja", "Tetraja")),
    });

    /// <summary>From the datUnit's first 0x40 bytes.</summary>
    internal static UnitStates FromBytes(ReadOnlySpan<byte> dat) =>
        new(BitConverter.ToUInt32(dat[0x24..]), BitConverter.ToUInt64(dat[0x2C..]), BitConverter.ToUInt16(dat[0x34..]),
            BitConverter.ToUInt64(dat[0x36..]), BitConverter.ToUInt16(dat[0x3E..]));

    private static int Nibble(ulong low, ushort high, int slot) =>
        (int)(slot < 16 ? (low >> (slot * 4)) & 0xF : ((uint)high >> ((slot - 16) * 4)) & 0xF);

    /// <summary>The slot's level as the game reads it: positive raised, negative lowered, 0 none.</summary>
    internal int Value(int slot)
    {
        int n = Nibble(Values, ValuesHigh, slot);
        return n < 8 ? n : n - 15;
    }

    internal int TurnsLeft(int slot) => Nibble(Turns, TurnsHigh, slot);

    internal bool Has(int flag) => ((Flags >> flag) & 1) != 0;

    internal bool None => Items().Count == 0;

    /// <summary>"attack up", "critical rate greatly up", "fire wall" — a slot that holds something, else null.</summary>
    private static string? SlotWord(int slot, int value) => value == 0 ? null
        : slot == Revolution ? ModWords.Get("bat.crit_greatly_up", "critical rate greatly up")
        : slot <= LastStat ? (value > 0 ? ModWords.Fill("bat.up", "{s1} up", ("s1", SlotNames[slot])) : ModWords.Fill("bat.down_stat", "{s1} down", ("s1", SlotNames[slot])))
        : SlotNames[slot];

    /// <summary>Every state, one item each, in slot order then the flags — "attack up, 3 turns", "charged" (the IJKL row).</summary>
    internal List<string> Items()
    {
        var items = new List<string>();
        for (int s = 0; s < Slots; s++)
            if (SlotWord(s, Value(s)) is { } word)
                items.Add(TurnsLeft(s) is var t and > 0 ? ModWords.Fill("bat.with_turns", "{s1}, {s2}", ("s1", word), ("s2", ModWords.Plural("bat.turns", t, "{n} turn", "{n} turns").Replace("{n}", ModWords.Number(t)))) : word);   // lang: id (a slot)
        foreach (var (bit, word) in FlagWords)
            if (Has(bit)) items.Add(word);
        return items;
    }

    /// <summary>The short words for a whole line — raised and lowered stats grouped ("accuracy and evasion down"), then the
    /// rest, no turns.</summary>
    internal List<string> Words() => Changes(default, this);

    /// <summary>What changed from <paramref name="before"/> to <paramref name="now"/> — raised or lowered stats grouped
    /// ("attack up", "accuracy and evasion down", "defense back to normal"), walls and breaks put up ("fire wall") or gone
    /// ("fire wall gone"), flags GAINED ("charged"). A flag lost says nothing: Charge is spent by the attack it powers.
    /// <paramref name="gainsOnly"/>: only what was PUT on — no "back to normal", no "gone" (a state's turns running out).</summary>
    internal static List<string> Changes(UnitStates before, UnitStates now, bool gainsOnly = false)
    {
        var up = new List<string>();
        var down = new List<string>();
        var normal = new List<string>();
        var other = new List<string>();
        for (int s = 0; s < Slots; s++)
        {
            int a = before.Value(s), b = now.Value(s);
            if (a == b || (gainsOnly && b == 0)) continue;
            if (s == Revolution) { if (b != 0) other.Add(SlotWord(s, b)!); else normal.Add(SlotNames[s]); }
            else if (s <= LastStat) (b == 0 ? normal : b > 0 ? up : down).Add(SlotNames[s]);
            else other.Add(b != 0 ? SlotNames[s] : ModWords.Fill("bat.gone", "{s1} gone", ("s1", SlotNames[s])));
        }
        foreach (var (bit, word) in FlagWords)
            if (now.Has(bit) && !before.Has(bit)) other.Add(word);
        var words = new List<string>();
        if (up.Count > 0) words.Add(ModWords.Fill("bat.up", "{s1} up", ("s1", And(up))));
        if (down.Count > 0) words.Add(ModWords.Fill("bat.down_stat", "{s1} down", ("s1", And(down))));
        if (normal.Count > 0) words.Add(ModWords.Fill("bat.normal", "{s1} back to normal", ("s1", And(normal.Distinct().ToList()))));
        words.AddRange(other);
        return words;
    }

    private static string And(List<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + items[^1];

    /// <summary>One entry of the game's TECHNICAL table (count u32 0x1428DF380, entries of 0x28 at 0x14231A200; the check
    /// FUN_140D6F3C0): the target's ailment bits it applies to, its type (0 = the listed elements, 1 = any skill that deals
    /// HP damage), up to five elements (−1 unused), and a game flag it waits for (0 = always) — Royal's later combos (confuse
    /// with Gun or Wind, fear with Ice …) wait for flag 0x3000013D.</summary>
    internal readonly record struct TechnicalEntry(uint Ailments, int Type, int[] Elements, uint Flag);

    /// <summary>
    /// The game's TECHNICAL rule (FUN_140D6F3C0): a target with an ailment of an entry is technical for an attack of one of its
    /// elements — or, for type 1 (dizzy, sleep), any attack whose effect kind deals HP damage (<paramref name="damages"/>).
    /// <paramref name="flagSet"/> answers the entry's flag. Discovery is the caller's (the game marks it only once the element's
    /// affinity is known).
    /// </summary>
    internal static bool Technical(uint ailments, int element, bool damages, IEnumerable<TechnicalEntry> table, Func<uint, bool> flagSet)
    {
        foreach (var e in table)
        {
            if ((ailments & e.Ailments) == 0 || (e.Flag != 0 && !flagSet(e.Flag))) continue;
            if (e.Type == 0 && e.Elements.Contains(element) && element >= 0) return true;
            if (e.Type == 1 && damages) return true;
        }
        return false;
    }

    /// <summary>The skill's effect kind (SKILL.TBL record + 0x13) deals HP damage, as the type-1 entries count it: the game's
    /// FUN_140D6F600 (kinds 1, 4, 6, 8, 10, 12, 13, 14, 16) without FUN_140D6F250 (12, 13). Agi and Zio are 1, Dia 2, Tarukaja 0.</summary>
    internal static bool DamagingKind(int kind) => kind is 1 or 4 or 6 or 8 or 10 or 14 or 16;
}
