using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// THE SHADOWS walking a Metaverse area — a FREE memory read of the game's own symbol table, the one
/// FLD_SEARCH_CLOSEST_ENEMY walks (FUN_141174EC0; FLD_GET_ENEMY_RESHND's lookup FUN_14118B800 walks the same):
///   20 entries at fieldWork + 0x69C0, 0x700 apart
///   +0x000 model pointer (0 = none)            +0x298 qword flags, bit 58 = ACTIVE (every builtin tests it)
///   +0x3C0 position vec3 (the builtin's own)
///   +0x638 u16 STATE of the game's state machine (FUN_14109D000: table *(+0x640), 0x20 a state = enter / update / exit /
///          next): 1 walking the patrol, 3 stopped at a turn, 2 seen too; 8 = GONE — its enter makes the model fully
///          transparent (FUN_14119BCB0 alpha 0) and swaps its draw; it leaves 8 for 9, which puts the Shadow on a new spot
///          and fades it in. Seen live: a patrolling knight went 1 -> 8 when Joker came out of the safe room and was NOT
///          on the minimap — so state 8 is not listed.
///   +0x698 the symbol's record: +0 u32 ENCOUNTER id (what FLD_GET_SYMBOL_ENCOUNTID returns; it CHANGES — right after a load
///          every knight in West Building 1F held 50, in Haru's longer run they held 97 / 50 / 49 / 41), +6 u16 type, +8 u16
///          kind (FLD_CHECK_FIND_SOMETHING → the party's "I sense…" lines tells 3 from 2 / 5 from the rest: the rare
///          Treasure Demon and the "dangerous" ones? UNCONFIRMED, logged), +0xA u16 symbol model (510 = Kamoshida's knights)
/// Measured live 2026-09-28 in West Building 1F (RE_FINDINGS §58): 6 active, the 2 Haru had beaten inactive with their model
/// and record cleared; FLD_GET_ENEMY_NUM (fieldWork + 0x141C4) said 6; positions move several times a second while the
/// game has focus; the minimap drew exactly the active ones within ~34 m.
/// A TREASURE DEMON is told by what is INSIDE it: its encounter (ENCOUNT.TBL = *(0x1428DF290) + id * 0x2C, u16 enemies[5]
/// at +8) holds one of the nine Treasure Demons, enemies 106–114 of NAME.TBL (Regent … Orichalcum; the encounters 805–812
/// and 937 are one each). Not seen live yet — the first sighting is logged.
/// </summary>
internal static unsafe class Shadows
{
    /// <param name="FacingX">Which way it looks (unit x, z; 0, 0 = unknown) — its model's rotation (Field.TryGetModelForward).</param>
    /// <param name="Kind">Record + 8: 2 = a SAVAGE Shadow (the game's tutorial: "Savage Enemies have red auras as they roam
    /// around Palaces"; seen in Kamoshida's and Madarame's Palaces, 2026-10-29).</param>
    /// <param name="MaxLevel">Record + 0x10: the encounter's HIGHEST enemy level — what the Third Eye's colour compares with
    /// Joker's (RE_FINDINGS §58a).</param>
    /// <param name="NoInstaKill">The game never lets this one be insta-killed (FUN_1410927B0 / FUN_141016FA0: record kind 3, 5
    /// or 6, record + 4 bits 0x18, record + 0x24 = 3, or the symbol's + 0x5FC bit 9 - not when StillHidden set that bit: it goes as he moves
    /// to strike, review 24).</param>
    /// <param name="ScriptKind">Record + 0x20 and <paramref name="ScriptId"/> record + 0x30: what the enemy builtins find it by (FUN_14118B800 compares
    /// both; FLD_SET_ENEMY_IGNORE's first argument indexes DAT_1419994DC, 0 → 1, 1 → 2). Used by the hidden test switch <c>shadows_ignore</c>.</param>
    /// <param name="Model">Record + 0x0A: the guard model it is drawn as, <c>model\character\enemy\symbol\SYM&lt;n&gt;.GMD</c> (510 Kamoshida's
    /// knight, 200 the Reaper, 100 a Mementos Treasure Demon's gem; the logs, 2026-11-27) - its name and look (Describe\ShadowLooks).</param>
    /// <param name="Blind">Entry + 0x5FC bit 9, FLD_SET_ENEMY_ORNAMENT's: the sight tests never see Joker and no contact starts a battle (RE §138).</param>
    internal readonly record struct Symbol(int Slot, float X, float Y, float Z, bool TreasureDemon, int State, float FacingX = 0, float FacingZ = 0,
                                           int Kind = 0, int MaxLevel = 0, bool NoInstaKill = true, int ScriptKind = 0, int ScriptId = -1, int Model = -1,
                                           bool Blind = false);

    internal const int KindSavage = 2;

    // StillHidden's ornament bits (FLD_SET_ENEMY_ORNAMENT), by the builtin's (kind, id): the insta-kill test leaves them out
    private static readonly HashSet<(int Kind, int Id)> _modBlind = new();
    internal static bool IsModBlind((int Kind, int Id) key) { lock (_modBlind) return _modBlind.Contains(key); }
    internal static void SetModBlind((int Kind, int Id) key, bool on) { lock (_modBlind) { if (on) _modBlind.Add(key); else _modBlind.Remove(key); } }
    internal static void ClearModBlind() { lock (_modBlind) _modBlind.Clear(); }
    internal static List<(int Kind, int Id)> ModBlindKeys() { lock (_modBlind) return _modBlind.ToList(); }

    /// <summary>The game's IGNORE countdown on this slot's Shadow, in seconds (symbol + 0x668 → + 0x50, FLD_SET_ENEMY_IGNORE; RE §138); 0 when
    /// unreadable. Two reads - asked only before StillHidden gives an ignore of its own.</summary>
    internal static float IgnoreSecondsLeft(int slot)
    {
        nint work = Field.Work(), block = 0;
        float left = 0;
        if (work == 0 || slot < 0 || slot >= Slots || !TryReadRaw(work + TableAt + slot * Stride + OffIgnoreBlock, &block, 8) || block == 0
            || !TryReadRaw(block + 0x50, &left, 4) || !float.IsFinite(left)) return 0;
        return left;
    }
    private const int OffIgnoreBlock = 0x668;

    private const int TableAt = 0x69C0, Stride = 0x700, Slots = 20;
    private const int OffFlags = 0x298, OffPosition = 0x3C0, OffState = 0x638, OffRecord = 0x698;
    private const int StateGone = 8;
    private const ulong ActiveBit = 1UL << 58;
    private const long EncounterTable = 0x1428DF290;
    private const int EncounterSize = 0x2C, EncounterUnits = 8;

    [ThreadStatic] private static byte[]? _entry;
    [ThreadStatic] private static byte[]? _record;
    private const int RecordBytes = 0x28;
    private static readonly HashSet<(int, int, int, int)> _logged = new();   // (field, slot, encounter, kind) already logged

    /// <summary>Every active Shadow of the current area; false outside the Metaverse or with no field.</summary>
    internal static bool TryGet(List<Symbol> into)
    {
        into.Clear();
        if (!Field.TryGetCurrent(out int major, out int minor, out _) || !Field.IsMetaverse(major)) return false;
        nint work = Field.Work();
        if (work == 0) return false;
        var buffer = _entry ??= new byte[OffRecord + 8];
        fixed (byte* e = buffer)
        {
            for (int i = 0; i < Slots; i++)
            {
                if (!TryReadRaw(work + TableAt + i * Stride, e, buffer.Length)) return false;
                nint model = *(nint*)e, record = *(nint*)(e + OffRecord);
                int state = *(ushort*)(e + OffState);
                if (model == 0 || record == 0 || (*(ulong*)(e + OffFlags) & ActiveBit) == 0 || state == StateGone) continue;
                float x = *(float*)(e + OffPosition), y = *(float*)(e + OffPosition + 4), z = *(float*)(e + OffPosition + 8);
                if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) || (x == 0 && z == 0)) continue;
                var rbuf = _record ??= new byte[RecordBytes];
                int encounter, maxLevel, scriptKind, scriptId;
                ushort kind, symbolModel;
                bool noInstaKill;
                fixed (byte* r = rbuf)
                {
                    if (!TryReadRaw(record, r, RecordBytes)) continue;
                    encounter = *(int*)r;
                    scriptKind = *(int*)(r + 0x20);
                    // its own read: a failed tail must not drop the Shadow from every list (the merge review, 2026-11-04)
                    if (!TryReadRaw(record + 0x30, &scriptId, 4)) scriptId = -1;
                    kind = *(ushort*)(r + 8);
                    symbolModel = *(ushort*)(r + 0xA);
                    maxLevel = r[0x10];
                    noInstaKill = kind is 3 or 5 or 6 || (r[4] & 0x18) != 0 || *(int*)(r + 0x24) == 3
                                  || ((*(ushort*)(e + 0x5FC) & 0x200) != 0 && !IsModBlind((scriptKind - 1, scriptId)));
                }
                bool treasure = HoldsTreasureDemon(encounter);
                // TEMPORARY until a Treasure Demon (and a kind other than 0) has been seen in the log — only those are logged
                // (397 ordinary Shadows across 281 logs were all kind 0, none a Treasure Demon: RE_FINDINGS's Open item).
                bool first = false;
                if (treasure || kind != 0)
                    lock (_logged) first = _logged.Add((major * 1000 + minor, i, encounter, kind));   // the scanner and the sounds both read
                if (first)
                {
                    ushort type = 0;
                    TryReadRaw(record + 6, &type, 2);
                    LogDebug($"[Shadows] field {major}_{minor} slot {i}: encounter {encounter}, type {type}, kind {kind}, model {symbolModel}{(treasure ? ", TREASURE DEMON" : "")}");
                }
                Field.TryGetModelForward(model, out float fx, out float fz);
                into.Add(new Symbol(i, x, y, z, treasure, state, fx, fz, kind, maxLevel, noInstaKill, scriptKind, scriptId, symbolModel,
                                    Blind: (*(ushort*)(e + 0x5FC) & 0x200) != 0));
            }
        }
        return true;
    }

    /// <summary>
    /// What the THIRD EYE's colours are measured against (RE_FINDINGS §58a), or null when a read fails:
    ///   · Joker's level — the protagonist's, as FUN_1410163B0 / FUN_1410927B0 read it (FUN_140D7ECF0 over 0x142851D30): the
    ///     unit's level (+ 0x18) when its + 4 / + 8 say it is his (+ 4 = 1 with + 8 = 1, or + 4 = 2); the game's other branch
    ///     (a Persona's level) is not ported — null, no colour;
    ///   · CAN INSTA-KILL: Ryuji's Insta-kill (Confidant ability 80, Chariot rank 7) or the field's + 0x2C54 bit 26 — null when the
    ///     ability check cannot tell;
    ///   · the insta-kill GAP: 0 with bit 26, else fldPlayerParam's (FTD index 13, 0x1429008D8) record + 0x50 = 10.
    /// </summary>
    internal static (int Joker, bool? CanInstaKill, int Gap)? EyeContext()
    {
        const long Unit = 0x142851D30, PlayerParam = 0x1429008D8;
        short owner = 0;
        ushort id = 0, level = 0;
        if (!TryReadRaw(unchecked((nint)(Unit + 4)), &owner, 2) || !TryReadRaw(unchecked((nint)(Unit + 8)), &id, 2)) return null;
        if (!(owner == 1 ? id == 1 : owner == 2)) return null;
        if (!TryReadRaw(unchecked((nint)(Unit + 0x18)), &level, 2) || level is < 1 or > 99) return null;
        nint work = Field.Work();
        uint flags = 0;
        if (work == 0 || !TryReadRaw(work + 0x2C54, &flags, 4)) return null;
        bool item = (flags & (1u << 26)) != 0;
        if (item) return (level, true, 0);
        nint table = 0;
        uint off = 0;
        byte gap = 0;
        if (!TryReadRaw(unchecked((nint)PlayerParam), &table, 8) || table < 0x10000 || !TryReadRaw(table + 0x10, &off, 4)
            || off > 0x1000 || !TryReadRaw(table + (nint)off + 0x50, &gap, 1)) return null;
        return (level, ConfidantAbility.Active(ConfidantAbility.InstaKill), gap);
    }

    private static bool HoldsTreasureDemon(int encounter)
    {
        if (encounter <= 0 || encounter > 4000) return false;
        nint table = 0;
        if (!TryReadRaw(unchecked((nint)EncounterTable), &table, 8) || table == 0) return false;
        for (int u = 0; u < 5; u++)
        {
            ushort enemy = 0;
            if (TryReadRaw(table + encounter * EncounterSize + EncounterUnits + u * 2, &enemy, 2) && enemy is >= 106 and <= 114) return true;
        }
        return false;
    }
}
