using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// THE CITY'S CROWD (the night of 2026-11-15, RE_FINDINGS §132): the random passers-by the game stands in its streets are not the field's NPCs
/// (<see cref="Field.TryGetLiveNpcs"/>) and the walk map knows nothing of them; in Akihabara they stopped auto walks in open street, four stops
/// 45 - 57 cm past one of them. Their spots are FIELD\NPC\Fmmm_nnn.CLT's (0x68-byte entries, the position at + 0x5C), each filled or not anew every
/// visit. The task "field crowd CTRL(NEW)" (update FUN_14106C730) keeps them: its work + 0x5C the count of spots, + 0x4A8 an array of that many unit
/// pointers (0 = nobody on that spot this visit); a unit's + 0x18 points at a node whose + 0x10 points at the unit's position (three floats).
/// Read live in Akihabara: 18 units on 70 spots, each on its spot, standing (two reads 5 s apart). Free memory reads, TryReadRaw on every hop;
/// asked only when a walk is stuck.
/// </summary>
internal static unsafe class Crowd
{
    private const string TaskName = "field crowd CTRL(NEW)";
    private const int OffCount = 0x5C, OffUnits = 0x4A8, OffUnitNode = 0x18, OffNodePosition = 0x10;
    private const int MaxSpots = 512;

    /// <summary>The crowd's positions now, appended to <paramref name="into"/>; false when the task is not up or its work cannot be read.</summary>
    internal static bool TryGet(List<Vector3> into)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
        if (work == 0) return false;
        int count = 0;
        nint units = 0;
        if (!TryReadRaw(work + OffCount, &count, 4) || !TryReadRaw(work + OffUnits, &units, 8) || units == 0 || count <= 0 || count > MaxSpots)
            return false;
        for (int k = 0; k < count; k++)
        {
            nint unit = 0, node = 0, at = 0;
            if (!TryReadRaw(units + (nint)k * 8, &unit, 8) || unit == 0) continue;
            if (!TryReadRaw(unit + OffUnitNode, &node, 8) || node == 0) continue;
            if (!TryReadRaw(node + OffNodePosition, &at, 8) || at == 0) continue;
            Vector3 p;
            if (!TryReadRaw(at, &p, 12) || !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) continue;
            into.Add(p);
        }
        return true;
    }
}
