using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The Mementos DUNGEON TABLE (RE_FINDINGS §101, §101c): *0x1429008C0 → per dungeon a u32 offset at + 0x10 + no × 4, then
/// 0x1E-byte rows per level from + 0x10 — exactly as the game's own row accessor FUN_1410BE8E0 builds the address (with its
/// twist: while flag 0x200013EC is set, dungeon 8 reads row set 0xB and any above 10 reads set 0). Row + 2 = the level's PLACE
/// NAME in FLDPLACENAME ("Qimranut: Area 1" = 481 for dungeon 1 level 1, 482 level 2; "Aiyatsbus: Area 1" = 484; "Chemdah:
/// Area 1" = 491 — read live 2026-10-23). The dungeon and level the player is on: fieldWork + 0x1FE / + 0x200 (FLD_GET_DNG_NO
/// / FLD_GET_DNG_LEVEL). Free reads; any thread.
/// </summary>
internal static unsafe class DungeonTable
{
    private const int Table = 0x29008C0, OffDungeon = 0x1FE, OffLevel = 0x200, RowSize = 0x1E, OffPlace = 2;
    private const uint SwapFlag = 0x200013EC;
    private const int StampTable = 0x29009C0;

    /// <summary>The place name id of the level the player is on; false outside a Mementos level or when unreadable.</summary>
    internal static bool TryPlaceHere(out int placeId)
    {
        placeId = 0;
        nint work = Field.Work();
        ushort dng = 0, level = 0;
        if (work == 0 || !TryReadRaw(work + OffDungeon, &dng, 2) || !TryReadRaw(work + OffLevel, &level, 2)) return false;
        return TryPlace(dng, level, out placeId);
    }

    /// <summary>FUN_140FDF430: the stamps a PATH (a dungeon) holds — its stamp-table row's byte + 0, plus one per level that is
    /// a generated floor (the level row's byte + 0x0E without bit 4). Aiyatsbus: 8, as its stamp screen's "1/8".</summary>
    internal static int StampsIn(int dng)
    {
        nint stamps = 0, table = 0;
        uint data = 0, off = 0, levels = 0;
        byte extra = 0;
        if (dng is <= 0 or > 16 || !TryReadRaw(BaseAddress + StampTable, &stamps, 8) || stamps < 0x10000
            || !TryReadRaw(stamps + 0x10, &data, 4) || data > 0x1000 || !TryReadRaw(stamps + (nint)data + 0x10 + dng * 0x10, &extra, 1)) return 0;
        int set = dng;
        if (GameFlags.IsSet(SwapFlag) == true) set = dng == 8 ? 0xB : dng > 10 ? 0 : dng;
        if (!TryReadRaw(BaseAddress + Table, &table, 8) || table == 0 || !TryReadRaw(table + 0x10 + set * 4, &off, 4) || off == 0
            || !TryReadRaw(table + (nint)off + 8, &levels, 4) || levels > 64) return 0;
        int count = extra;
        for (int level = 1; level < levels; level++)
        {
            byte flags = 0;
            if (TryReadRaw(table + (nint)off + 0x10 + level * RowSize + 0x0E, &flags, 1) && (flags & 0x10) == 0) count++;
        }
        return count;
    }

    /// <summary>The place name id of a dungeon's level (the Mementos overview's destinations).</summary>
    internal static bool TryPlace(int dng, int level, out int placeId)
    {
        placeId = 0;
        ushort place = 0;
        nint row = Row(dng, level);
        if (row == 0 || !TryReadRaw(row + OffPlace, &place, 2) || place == 0) return false;
        placeId = place;
        return true;
    }

    // The request whose TARGET waits on a level, and its state (RE §101h): the floor script's own test (FINI_19N_001.BF,
    // ENTER_MSG: FLD_GET_DNG_QUEST_NO(dng, level) != 0 and MISSION_GET_STATE(it) == 3 = "Our target's up ahead"). The quest no =
    // the level row's byte + 0x18, 0 while flag 0x200013EC is set on a row whose + 0x0E has both 0x24 (FUN_1410B8800); the state
    // = the request record's byte 0x142865578 + id × 8 + 3, read as 6 ("Unknown") after flag 0x40000102 unless 0 or 5
    // (FUN_140C8E410). The target hall's tile stays on the floor after the target is beaten (state 5): Haru, 2026-11-08.
    private const int OffQuest = 0x18, Identified = 3;
    private const uint LateFlag = 0x40000102;
    private static readonly nint Requests = unchecked((nint)0x142865578L);

    /// <summary>True while the level the player is on holds a request target still to beat; false when it holds none, it is
    /// beaten, or a read fails.</summary>
    internal static bool TargetWaitsHere()
    {
        nint work = Field.Work();
        ushort dng = 0, level = 0;
        if (work == 0 || !TryReadRaw(work + OffDungeon, &dng, 2) || !TryReadRaw(work + OffLevel, &level, 2)) return false;
        nint row = Row(dng, level);
        byte flags = 0, quest = 0, state = 0;
        if (row == 0 || !TryReadRaw(row + 0x0E, &flags, 1) || !TryReadRaw(row + OffQuest, &quest, 1) || quest is 0 or >= 100) return false;
        if ((flags & 0x24) == 0x24 && GameFlags.IsSet(SwapFlag) != false) return false;
        if (!TryReadRaw(Requests + quest * 8 + 3, &state, 1) || state != Identified) return false;
        return GameFlags.IsSet(LateFlag) == false;
    }

    /// <summary>The level's row, as FUN_1410BE8E0 finds it (with its dungeon-8 swap), or 0.</summary>
    private static nint Row(int dng, int level)
    {
        nint table = 0;
        uint off = 0;
        if (dng is <= 0 or > 16 || level is < 0 or > 64) return 0;
        int set = dng;
        if (GameFlags.IsSet(SwapFlag) == true) set = dng == 8 ? 0xB : dng > 10 ? 0 : dng;
        if (!TryReadRaw(BaseAddress + Table, &table, 8) || table == 0 || !TryReadRaw(table + 0x10 + set * 4, &off, 4) || off == 0) return 0;
        return table + (nint)off + 0x10 + level * RowSize;
    }

    // The card's tag over a fixed floor ("REST AREA 4", "END AREA 2"): the row's byte + 0x0E — 0x49 on every rest area, 0x25 on
    // every path's last area, 0 on a generated floor (Qimranut 2, Aiyatsbus 4 / 7, Chemdah 5 / 8 read live; REST on Aiyatsbus 4
    // and END on Qimranut 2 seen on the overview, 2026-10-26). Any other value: no tag.
    private const byte RestFloor = 0x49, EndFloor = 0x25;

    /// <summary>"Rest" / "End" as the card draws it over the level, or null.</summary>
    internal static string? Tag(int dng, int level)
    {
        nint row = Row(dng, level);
        byte kind = 0;
        if (row == 0 || !TryReadRaw(row + 0x0E, &kind, 1)) return null;
        return kind switch { RestFloor => "Rest", EndFloor => "End", _ => null };
    }

    /// <summary>"Aiyatsbus: Rest Area 4" — the level's place name with the card's tag before its area; null when unreadable.</summary>
    internal static string? LevelName(int dng, int level)
        => TryPlace(dng, level, out int place) && Components.Navigation.FieldNames.PlaceName(place) is { } name
            ? WithTag(name, Tag(dng, level)) : null;

    /// <summary>"Aiyatsbus: Area 4" + "Rest" → "Aiyatsbus: Rest Area 4" (after the colon, as the card's "REST AREA 4").</summary>
    internal static string WithTag(string name, string? tag)
    {
        if (tag == null) return name;
        int at = name.IndexOf(": ", StringComparison.Ordinal);
        return at > 0 ? $"{name[..(at + 2)]}{tag} {name[(at + 2)..]}" : $"{tag} {name}";
    }
}
