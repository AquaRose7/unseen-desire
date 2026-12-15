using System.Numerics;
using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// COVER — is Joker hidden, at which cover, and what the game would jump him to (RE_FINDINGS §70; decompiled
/// FUN_141119500 = the hidden state, FUN_141120250 = the target marker, FUN_14112D010 = the candidates;
/// C:\p5r_re\scripts\cover_state1.out, cover_select.out). All free reads off fieldWork:
///   + 0x2C50 short   1 = hidden (the cover state machine's state)
///   + 0x2CB8 short   its step: 3 / 4 taking cover, 5 hidden and settled, 1 / 2 jumping
///   + 0x2CB0 u32     the cover: low 16 = index in its table, bit 16 = the side, bits 17..24 = the table
///   + 0x31F0 u32     the SELECTED JUMP TARGET — the game's red circle and its "Space: ACTION! Hide" (Left / Right pick
///                    among several): top nibble 1 = a cover (the same id form), 2 = a SHADOW (low 28 bits = its symbol
///                    slot, position at fieldWork + 0x6D80 + slot * 0x700), 6 / 7 = other objects; 0 = none.
///   a cover id → fieldWork + 0x2A0 (object, kind 0xB) → [0x8D + table] (kind 0xC) → [99] = array: u32 count, entries of
///                0xF0 from + 0x10, each: + 0x10 end a, + 0x20 end b (zero = a point cover).
/// Live (West Building 1F): hidden at entry 24 → target = the point cover by the safe-room door; Space jumped Joker there.
/// </summary>
internal static unsafe class Cover
{
    private const int OffState = 0x2C50, OffCover = 0x2CB0, OffStep = 0x2CB8, OffTarget = 0x31F0, OffTables = 0x2A0;
    private const int TableSlot0 = 0x8D, ArraySlot = 99, EntrySize = 0xF0, ShadowAt = 0x6D80, ShadowStride = 0x700, ShadowSlots = 20;
    internal const int StepHidden = 5;

    internal readonly record struct State(bool Hidden, int Step, uint CoverId, Vector3? CoverAt, uint Target, CoverWords.Target Kind, Vector3? TargetAt);

    private struct Ends { public Vector3 A; public float Pad; public Vector3 B; }   // + 0x10 a, + 0x1C pad, + 0x20 b

    internal static bool TryGet(out State s)
    {
        s = default;
        nint w = Field.Work();
        if (w == 0) return false;
        short state = 0, step = 0;
        uint cover = 0, target = 0;
        if (!TryReadRaw(w + OffState, &state, 2) || !TryReadRaw(w + OffStep, &step, 2)
            || !TryReadRaw(w + OffCover, &cover, 4) || !TryReadRaw(w + OffTarget, &target, 4)) return false;
        bool hidden = state == 1;
        var kind = (target >> 28) switch { 0 => CoverWords.Target.None, 1 => CoverWords.Target.Cover, 2 => CoverWords.Target.Shadow, _ => CoverWords.Target.Other };
        Vector3? at = kind == CoverWords.Target.Cover ? CoverPoint(w, target) : kind == CoverWords.Target.Shadow ? ShadowPoint(w, target & 0xFFFFFFF) : null;
        s = new State(hidden, step, cover, hidden ? CoverPoint(w, cover) : null, target, kind, at);
        return true;
    }

    /// <summary>A cover's middle (a point cover: its point), through the game's runtime table; null when unreadable.</summary>
    private static Vector3? CoverPoint(nint w, uint id)
    {
        nint root = 0, table = 0, array = 0;
        ulong head = 0;
        int count = 0;
        if (!TryReadRaw(w + OffTables, &root, 8) || root == 0 || !TryReadRaw(root, &head, 8) || head >> 58 != 0xB) return null;
        int t = (int)((id >> 17) & 0xFF), i = (int)(id & 0xFFFF);
        if (!TryReadRaw(root + (TableSlot0 + t) * 8, &table, 8) || table == 0 || !TryReadRaw(table, &head, 8) || head >> 58 != 0xC) return null;
        if (!TryReadRaw(table + ArraySlot * 8, &array, 8) || array == 0 || !TryReadRaw(array, &count, 4) || i >= count) return null;
        Ends e;
        if (!TryReadRaw(array + 0x10 + i * EntrySize + 0x10, &e, sizeof(Ends))) return null;
        var p = e.B == Vector3.Zero ? e.A : (e.A + e.B) / 2f;
        return float.IsFinite(p.X) && float.IsFinite(p.Z) ? p : null;
    }

    private static Vector3? ShadowPoint(nint w, uint slot)
    {
        if (slot >= ShadowSlots) return null;
        Vector3 p;
        if (!TryReadRaw(w + ShadowAt + (nint)slot * ShadowStride, &p, 12) || !float.IsFinite(p.X) || !float.IsFinite(p.Z)) return null;
        return p;
    }
}
