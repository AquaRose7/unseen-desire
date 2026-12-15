using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// A MEMENTOS floor's track pieces as the game placed them (RE_FINDINGS §101b, read live 2026-10-23 in Qimranut Area 1):
///   fieldWork + 0x2A0 = the parts manager (kind 0xB) → qword [0x8D + cell] = the part in grid cell cx * 16 + cy (16 × 16)
///   part + 0x00   u64 head: kind = head &gt;&gt; 58 (0xC), model major = (head &gt;&gt; 20) &amp; 0xFFF, minor = head &amp; 0xFFFF
///                 (F091_203 …: the same packing as the model table, <see cref="LayoutModels"/>)
///   part + 0x378  u8 quarter turns (the node's quaternion = a yaw of turns × 90°)
///   part + 0x400  its transform node → + 0xA0 the position (y too: a floor climbs and falls, 1800–2700 on the first)
/// Proven by every part's own node names matching exactly one tile model, and by the floor assembled from them carrying the
/// car's positions and drawing the game's own map. Free reads, hop by hop; any thread.
/// </summary>
internal static unsafe class FloorParts
{
    private const int OffManager = 0x2A0, FirstCell = 0x8D, Cells = 256, OffTurns = 0x378, OffNode = 0x400, OffPosition = 0xA0;
    private const int ManagerKind = 0xB, PartKind = 0xC;

    /// <summary>The placed parts of the current field, in cell order; false when the table cannot be read.</summary>
    internal static bool TryGet(List<WalkMap.FloorPart> into)
    {
        into.Clear();
        nint work = Field.Work(), manager = 0;
        ulong head = 0;
        if (work == 0 || !TryReadRaw(work + OffManager, &manager, 8) || manager == 0) return false;
        if (!TryReadRaw(manager, &head, 8) || (int)(head >> 58) != ManagerKind) return false;
        float x = 0, y = 0, z = 0;
        for (int cell = 0; cell < Cells; cell++)
        {
            nint part = 0, node = 0;
            byte turns = 0;
            if (!TryReadRaw(manager + (FirstCell + cell) * 8, &part, 8)) return false;
            if (part == 0) continue;
            if (!TryReadRaw(part, &head, 8) || (int)(head >> 58) != PartKind) continue;
            if (!TryReadRaw(part + OffTurns, &turns, 1) || !TryReadRaw(part + OffNode, &node, 8) || node == 0) continue;
            if (!TryReadRaw(node + OffPosition, &x, 4) || !TryReadRaw(node + OffPosition + 4, &y, 4)
                || !TryReadRaw(node + OffPosition + 8, &z, 4)) continue;
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) continue;
            into.Add(new WalkMap.FloorPart((int)((head >> 20) & 0xFFF), (int)(head & 0xFFFF), turns & 3, x, y, z));
        }
        return true;
    }
}
