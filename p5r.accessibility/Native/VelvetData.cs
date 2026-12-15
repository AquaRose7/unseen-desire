using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Shared Velvet Room data (RE_FINDINGS §51) — Igor's speech bubble, the PC port's list element,
/// Persona lines and affinities.
///
/// The fusion screens keep one ROOT task, <c>fclCmbRoot</c>, whose work holds the bubble and the
/// preview tab:
///   root + 0x38 byte  bubble flags: bit 0 shown, bit 1 hidden (the status preview hides it)
///   root + 0x40 int   bubble id → line 2*id+1 (speaker 2*id) of the loaded table *(0x1428FFD98)
///                     (0x40-byte text rows; +0x30 rows with flag 0x4000009B = Lavenza, +0x60 during a
///                     fusion alarm = flag 0x5000004B — FUN_140E71720, called by FUN_140EC9AD0 with
///                     r9d = root + 0x40)
///   root + 0x5EA short preview TAB: 0 the 1st Persona, 1 the 2nd, 2 the Result
///
/// The PC port draws its lists with its own element class (vtable 0x14199D560): task node + 0x50 = the
/// screen's MouseWork, whose pointer slots hold the elements; element + 0x20 int = rows, + 0x5C int =
/// the highlighted row (+ 0x60 a copy). Which slot holds THE list is per screen (measured).
/// </summary>
internal static unsafe class VelvetData
{
    private static readonly nint BubbleTable = unchecked((nint)0x1428FFD98L);
    private const long ListVtable = 0x14199D560L;

    /// <summary>"Igor: What will it be today?" — the bubble as drawn now, or null when hidden.</summary>
    internal static string? Bubble(nint root)
    {
        byte flags = 0;
        int id = 0;
        if (root == 0 || !TryReadRaw(root + 0x38, &flags, 1) || !TryReadRaw(root + 0x40, &id, 4)) return null;
        if ((flags & 1) == 0 || (flags & 2) != 0 || id is < 0 or > 60) return null;
        int row = id * 2;
        if (GameFlags.IsSet(0x4000009B) == true) row += 0x30;
        if (GameFlags.IsSet(0x5000004B) == true) row += 0x60;
        string? who = FtdTable.Text(BubbleTable, (uint)row, 0x40), what = FtdTable.Text(BubbleTable, (uint)row + 1, 0x40);
        if (what is null) return null;
        return who is null ? what : $"{who}: {what}";
    }

    internal static int BubbleId(nint root)
    {
        int id = -1;
        return root != 0 && TryReadRaw(root + 0x40, &id, 4) ? id : -1;
    }

    internal static short Tab(nint root)
    {
        short tab = -1;
        return root != 0 && TryReadRaw(root + 0x5EA, &tab, 2) ? tab : (short)-1;
    }

    /// <summary>(rows, highlighted row) of the list element in MouseWork slot <paramref name="slot"/>.</summary>
    internal static (int Count, int Cursor)? MouseList(nint node, int slot)
    {
        nint mw = 0, element = 0;
        long vtable = 0;
        int count = 0, cursor = 0;
        if (node == 0 || !TryReadRaw(node + 0x50, &mw, 8) || mw < 0x10000) return null;
        if (!TryReadRaw(mw + slot, &element, 8) || element < 0x10000) return null;
        if (!TryReadRaw(element, &vtable, 8) || vtable != ListVtable) return null;
        if (!TryReadRaw(element + 0x20, &count, 4) || !TryReadRaw(element + 0x5C, &cursor, 4)) return null;
        if (count is <= 0 or > 1000 || (uint)cursor >= (uint)count) return null;
        return (count, cursor);
    }

    /// <summary>The address of the list element in MouseWork slot <paramref name="slot"/> — which list it IS, where two lists
    /// share a slot in turn (the battle's Tactics: the member list, then the options); null when no list element is there.</summary>
    internal static nint? MouseListElement(nint node, int slot)
    {
        nint mw = 0, element = 0;
        long vtable = 0;
        if (node == 0 || !TryReadRaw(node + 0x50, &mw, 8) || mw < 0x10000) return null;
        if (!TryReadRaw(mw + slot, &element, 8) || element < 0x10000) return null;
        return TryReadRaw(element, &vtable, 8) && vtable == ListVtable ? element : null;
    }

    /// <summary>
    /// The message-window slot (0..63) whose loaded file has a message <paramref name="index"/> named
    /// <paramref name="name"/> — how a screen's own text file is found wherever it was loaded
    /// ("msg_cbs_mode_help_001" = the Challenge descriptions, "myth_000" = the Persona backgrounds).
    /// <paramref name="cached"/> is re-checked first; -1 when no slot holds it.
    /// </summary>
    internal static int FindMessageSlot(string name, int index, int cached)
    {
        if (cached >= 0 && MessageName(cached, index) == name) return cached;
        for (int s = 0; s < 64; s++) if (MessageName(s, index) == name) return s;
        return -1;
    }

    private static string? MessageName(int slot, int index)
    {
        nint ctx = 0, bmd = 0;
        uint offset = 0;
        if (!TryReadRaw(BaseAddress + 0x2952E78 + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return null;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return null;
        nint entry = bmd + 0x20 + (nint)index * 8;
        if (!TryReadRaw(entry + 4, &offset, 4) || offset == 0 || offset > 0x400000) return null;
        return ItemText.Decode(entry + 4 + (nint)offset, 24);
    }

    /// <summary>"Cait Sith, Magician, level 6".</summary>
    internal static string Persona(PersonaData.Entry e)
        => e.Arcana is { } arcana ? $"{e.Name}, {arcana}, {Components.ScreenWords.Level} {e.Level}" : $"{e.Name}, {Components.ScreenWords.Level} {e.Level}";

    /// <summary>A row of the panel from its items: I / K read them joined, J / L one by one.</summary>
    internal static Components.Battle.PanelCursor.Row Row(params string?[] items)
    {
        var list = items.Where(i => !string.IsNullOrEmpty(i)).Select(i => i!).ToList();
        return new(string.Join(", ", list) + ".", list);
    }

    private const int Money = 0x28551FC;                    // u32 yen (the camp menu's, CampMenu.MoneyAddress)

    /// <summary>The player's tag every Velvet screen draws top right ("LV 11 Haru", the compendium also "¥ 113,960"):
    /// "Haru, level 11, 113,960 yen" — Haru, 2026-10-21: "this row can be added in all the velvet room panels".</summary>
    internal static Components.Battle.PanelCursor.Row PlayerRow()
        => Row(Party.Name(1), Party.Stats(1) is { } me ? $"{Components.ScreenWords.Level} {me.Level}" : null, MoneyText());

    /// <summary>The player's money, "113,960 yen", or null when unreadable.</summary>
    internal static string? MoneyText()
    {
        uint money = 0;
        return TryReadRaw(BaseAddress + Money, &money, 4) && money <= 99_999_999
            ? $"{Components.ModWords.Number(money)} {Components.ScreenWords.Yen}" : null;
    }

    private static readonly nint PersonaTable = unchecked((nint)0x142361AB0L), Registry = unchecked((nint)0x142855E40L);

    /// <summary>
    /// The compendium's "Completed N%" — the game's own CMB_GET_PBOOK_REGIST_RATE (0x140EC8A50 → FUN_14D98E890,
    /// C:\p5r_re\scripts\cpd_rate.out): over Persona ids 0 – 0x1CF whose PERSONA.TBL flags (u16, + id × 0xE) have none of 0x200,
    /// 0x400, 0x28 (the 0x200 decoded from its obfuscated constant), those REGISTERED (registry byte + id × 0x30, bit 0) over all
    /// of them × 100, truncated, at most 100. Slot 15: 18 of 207 = 8, as drawn (2026-10-21).
    /// </summary>
    internal static int? CompendiumRate()
    {
        const int Ids = 0x1D0;
        var table = new byte[Ids * 0xE];
        var registry = new byte[Ids * 0x30];
        fixed (byte* t = table) fixed (byte* r = registry)
            if (!TryReadRaw(PersonaTable, t, table.Length) || !TryReadRaw(Registry, r, registry.Length)) return null;
        int total = 0, registered = 0;
        for (int id = 0; id < Ids; id++)
        {
            ushort flags = BitConverter.ToUInt16(table, id * 0xE);
            if ((flags & (0x200 | 0x400 | 0x28)) != 0) continue;
            total++;
            if ((registry[id * 0x30] & 1) != 0) registered++;
        }
        return total > 0 ? Math.Min(100, (int)((float)registered / total * 100f)) : null;
    }

    /// <summary>
    /// Ten affinity words (Physical … Curse): low 16 bits the damage %, high byte the kind —
    /// 0x08 Weak (125), 0x10 Strong (50), 0x01 Null, 0x04 Drain; 0x02 Repel by elimination (unseen).
    /// Checked on Berith (Null Gun, Strong Fire, Weak Ice) and Ame-no-Uzume (Drain Fire, Weak Psychic).
    /// Said in sentences (Components.AffinityWords; a player, 2026-11-24): "Weak to ice. Resistant to fire. Null to gun" - no last full stop.
    /// </summary>
    internal static string? Affinities(nint at)
    {
        uint* a = stackalloc uint[10];
        if (!TryReadRaw(at, a, 40)) return null;
        var flags = new int[10];
        for (int i = 0; i < 10; i++) flags[i] = (int)(a[i] >> 24) & 0x1F;
        return Components.AffinityWords.Sentences(Components.AffinityWords.Groups(flags));
    }
}
