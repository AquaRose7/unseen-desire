using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The STATION MAP (the rail map: M twice in the city; a friend's hangout map) as its task `fld_lmap` keeps it (RE_FINDINGS §44b), read-only:
///   work + 0x20 u16   state, 4 = taking input
///   work + 0x1C u32   flags; bit 12: the selected station is + 0x5010, else + 0x4FFC
///   work + 0x2C u32   how many stations the player can go to now (at most 12), their ids u16 at + 0x30 - the list Move checks (any other
///                     station gives a message, FUN_141223E90's confirm) and the game draws grey. Own map, slot 1: 1 2 3 4 6 16 22 7; a
///                     friend's hangout map: 17 11 1 26 (live, 2026-12-05)
///   work + 0x48 + id * 8   the station's text record (name + 0x00)
///   work + 0x1B20 + id * 8 an 8-byte row: four signed bytes, the station above, right, below, left - the cursor follows them (FUN_1412253F0:
///                     > 0 moves) - then four more (not read)
/// The hangout map is the same task with no `fld_r1_menu` (FieldMap).
/// </summary>
internal static unsafe class RailMap
{
    private const ushort TakingInput = 4;
    private const int Stations = 36, MaxCanGo = 12;

    /// <summary>The station map is up and takes input, with no station's list open over it.</summary>
    internal static bool TryOpen(out nint map)
    {
        map = TaskRegistry.WorkOf(TaskRegistry.FindNode("fld_lmap"));
        ushort state = 0;
        if (map == 0 || !TryReadRaw(map + 0x20, &state, 2) || state != TakingInput || TaskRegistry.FindNode("ITF_MPW_SELECT_SIMPLE") != 0)
        {
            map = 0;
            return false;
        }
        return true;
    }

    /// <summary>The station the cursor is on; -1 unread.</summary>
    internal static int Selected(nint map)
    {
        uint flags = 0;
        int sel = -1;
        if (!TryReadRaw(map + 0x1C, &flags, 4) || !TryReadRaw(map + ((flags >> 12 & 1) == 0 ? 0x4FFC : 0x5010), &sel, 4)) return -1;
        return (uint)sel < Stations ? sel : -1;
    }

    /// <summary>The neighbour table into <paramref name="into"/> (144 bytes), 4 a station (up, right, down, left): the game keeps them in 8-byte
    /// rows (the four, then four more), one read.</summary>
    internal static bool Links(nint map, sbyte[] into)
    {
        if (into.Length < Stations * 4) return false;
        sbyte* rows = stackalloc sbyte[Stations * 8];
        if (!TryReadRaw(map + 0x1B20, rows, Stations * 8)) return false;
        for (int i = 0; i < Stations; i++)
            for (int d = 0; d < 4; d++) into[i * 4 + d] = rows[i * 8 + d];
        return true;
    }

    /// <summary>Which stations the player can go to now (the list Move checks), into <paramref name="into"/> (36).</summary>
    internal static bool CanGo(nint map, bool[] into)
    {
        uint count = 0;
        ushort* ids = stackalloc ushort[MaxCanGo];
        if (into.Length < Stations || !TryReadRaw(map + 0x2C, &count, 4) || count > MaxCanGo || !TryReadRaw(map + 0x30, ids, MaxCanGo * 2)) return false;
        Array.Clear(into);
        for (int i = 0; i < count; i++)
            if (ids[i] < Stations) into[ids[i]] = true;
        return true;
    }

    /// <summary>A friend's hangout map: the station map with no map script of the city's own.</summary>
    internal static bool Hangout() => TaskRegistry.FindNode("fld_r1_menu") == 0;

    /// <summary>The station's text record (its name at + 0x00); 0 unread.</summary>
    internal static nint Station(nint map, int id)
    {
        nint p = 0;
        return (uint)id < Stations && TryReadRaw(map + 0x48 + id * 8, &p, 8) && p > 0x10000 ? p : 0;
    }
}
