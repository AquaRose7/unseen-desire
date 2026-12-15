using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Is a CONFIDANT ABILITY active (Makoto's Shadow Factorization, Hifumi's Togo System …)? A read-only port of the game's own
/// check FUN_140D21760 (RE_FINDINGS §102) — checked against the live game with ranks set by the battle tester (Makoto 7:
/// abilities 21, 22, 30 on, 29 off; Ryuji 7: 80 on, 79 off; Hifumi and Shinya 10: all on, 2026-10-24):
///   · the ability's ENTRY in cmmFunctionTable (loaded: *(0x1428C43D8) + 0x10 → offset; rows of 0x78 from + 0x10 + offset, row 0
///     unused, the count at offset + 8; ten entries of 12 bytes: + 0 flags byte, + 2 rank (a negative one ends the row), + 4 the
///     ability, + 8 a game flag it also needs) — its row is the Confidant;
///   · the Confidant's STATE slot (*(0x1428C4248), 24 slots of 0x10: + 4 flags — 1 reversed, 2 broken —, + 6 its id, + 8 its rank),
///     found through the game's two id swaps when the row's own id has none (FUN_140D39950, FUN_140D23F80, FUN_140D24760);
///   · reversed or broken refuses an entry with flags bit 2; an override table (*(0x1428C43E8)) turns an ability on by a flag, a
///     block table (*(0x1428C43E0), an int flag per ability) turns it off;
///   · on when the entry's rank ≤ the Confidant's rank and the entry's flag (if any) is set. An entry with flags bit 4 has one more
///     condition the port does not follow: null (unknown) — silence beats a wrong answer.
/// Free reads, any thread.
/// </summary>
internal static unsafe class ConfidantAbility
{
    internal const int ShadowCalculus = 21, ShadowFactorization = 30, InstaKill = 80, KomaSabaki = 171, TogoSystem = 180;

    private static readonly nint FunctionTable = unchecked((nint)0x1428C43D8L), States = unchecked((nint)0x1428C4248L),
        Blocks = unchecked((nint)0x1428C43E0L), Overrides = unchecked((nint)0x1428C43E8L), Swaps = unchecked((nint)0x142407570L);

    /// <summary>True when the ability is on, false when not, null when unreadable (or a condition the port does not cover).</summary>
    internal static bool? Active(int ability)
    {
        if (!Table(FunctionTable, out nint table, out int rows) || rows is < 1 or > 100) return null;
        for (int row = 1; row < rows; row++)
        {
            nint rec = table + (nint)row * 0x78;
            for (int i = 0; i < 10; i++)
            {
                short rank = 0, id = 0;
                if (!TryReadRaw(rec + i * 12 + 2, &rank, 2) || !TryReadRaw(rec + i * 12 + 4, &id, 2)) return null;
                if (rank < 0) break;
                if (id != ability) continue;
                return Check(ability, table, row, i);
            }
        }
        return false;                                               // not a Confidant ability at all
    }

    private static bool? Check(int ability, nint table, int row, int i)
    {
        int cid = ConfidantId(row);
        if (cid == 0) return false;
        nint slot = Slot(cid);
        if (slot == 0)
        {
            int other = Swap1(cid);
            if (other == 0 || (slot = Slot(other)) == 0) return false;      // not met
        }
        nint entry = table + (nint)cid * 0x78 + i * 12;                    // the game reads the entry from the id's own row
        byte eflags = 0;
        short erank = 0;
        int eflag = 0;
        ushort sflags = 0, srank = 0;
        if (!TryReadRaw(entry, &eflags, 1) || !TryReadRaw(entry + 2, &erank, 2) || !TryReadRaw(entry + 8, &eflag, 4)
            || !TryReadRaw(slot + 8, &srank, 2)) return null;
        // reversed / broken: the game looks for the id's OWN slot here (a slot found through a swap has none of these checks)
        nint own = Slot(cid);
        if (own != 0)
        {
            if (!TryReadRaw(own + 4, &sflags, 2)) return null;
            if ((sflags & 1) != 0) { if ((eflags & 2) != 0) return false; }  // reversed
            else if ((sflags & 2) != 0 && (eflags & 2) != 0) return false;   // broken
        }

        if (!Table(Overrides, out nint ov, out int overrides)) return null;
        for (int k = 0; k < overrides && k < 512; k++)
        {
            short who = 0;
            uint flag = 0;
            if (!TryReadRaw(ov + k * 8, &who, 2) || !TryReadRaw(ov + k * 8 + 4, &flag, 4)) return null;
            if (who == ability && GameFlags.IsSet(flag) == true) return true;
        }
        if (!Table(Blocks, out nint blocks, out _)) return null;
        int block = 0;
        if (!TryReadRaw(blocks + 4 + (nint)ability * 8, &block, 4)) return null;
        if (block != 0 && GameFlags.IsSet((uint)block) == true) return false;

        if (erank > srank) return false;
        if (eflag != 0 && GameFlags.IsSet((uint)eflag) != true) return false;
        return (eflags & 4) != 0 ? null : true;
    }

    /// <summary>A loaded table: its data start (pointer + 0x10 + the offset at + 0x10 — rows begin there) and the count at the
    /// offset + 8.</summary>
    private static bool Table(nint at, out nint data, out int count)
    {
        data = 0; count = 0;
        nint b = 0;
        uint off = 0;
        int n = 0;
        if (!TryReadRaw(at, &b, 8) || b < 0x10000 || !TryReadRaw(b + 0x10, &off, 4) || !TryReadRaw(b + (nint)off + 8, &n, 4)) return false;
        data = b + 0x10 + (nint)off;
        count = n;
        return true;
    }

    /// <summary>The Confidant's state slot (0 = none: not met).</summary>
    private static nint Slot(int cid)
    {
        if (cid == 0) return 0;
        nint st = 0;
        if (!TryReadRaw(States, &st, 8) || st < 0x10000) return 0;
        for (int k = 0; k < 24; k++)
        {
            ushort id = 0;
            if (!TryReadRaw(st + k * 16 + 6, &id, 2)) return 0;
            if (id == cid) return st + k * 16;
        }
        return 0;
    }

    /// <summary>FUN_140D39950: the row's Confidant id — itself when it has a slot, else one of its swaps that has one.</summary>
    private static int ConfidantId(int row)
    {
        if (Slot(row) != 0) return row;
        int u2 = Swap2(row);
        if (u2 != row)
        {
            if (u2 != 0 && Slot(u2) != 0) return u2;
            int u6 = Swap1(u2);
            if (u6 != u2 && u6 != 0 && Slot(u6) != 0) return u6;
        }
        u2 = Swap1(row);
        if (u2 != row)
        {
            if (u2 != 0 && Slot(u2) != 0) return u2;
            int u4 = Swap2(u2);
            if (u4 != u2)
            {
                if (u4 != 0 && Slot(u4) != 0) return u4;
                int u6 = Swap1(u4);
                if (u6 != u4 && u6 != 0 && Slot(u6) != 0) return u6;
            }
        }
        return row;
    }

    /// <summary>FUN_140D23F80: the game's fixed id pairs (3 ↔ 0x17, 4 ↔ 0x18 …).</summary>
    internal static int Swap1(int id) => id switch
    {
        3 => 0x17, 4 => 0x18, 7 => 0x19, 10 => 0x1A, 0xB => 0x1B, 0xE => 0x1C, 0xF => 0x1D, 0x10 => 0x1E, 0x12 => 0x1F, 0x15 => 0x20,
        0x17 => 3, 0x18 => 4, 0x19 => 7, 0x1A => 10, 0x1B => 0xB, 0x1C => 0xE, 0x1D => 0xF, 0x1E => 0x10, 0x1F => 0x12, 0x20 => 0x15,
        0x21 => 0x22, 0x22 => 0x21, 0x24 => 0x25, 0x25 => 0x24, _ => id,
    };

    /// <summary>FUN_140D24760: two pairs {u16 a, u16 b, u32 flag} at 0x142407570 — a → b while the flag is set, b → a while not.</summary>
    private static int Swap2(int id)
    {
        for (int k = 0; k < 2; k++)
        {
            ushort a = 0, b = 0;
            uint flag = 0;
            if (!TryReadRaw(Swaps + k * 8, &a, 2) || !TryReadRaw(Swaps + k * 8 + 2, &b, 2) || !TryReadRaw(Swaps + k * 8 + 4, &flag, 4)) return id;
            if (a == id && GameFlags.IsSet(flag) == true) return b;
            if (b == id && GameFlags.IsSet(flag) == false) return a;
        }
        return id;
    }
}
