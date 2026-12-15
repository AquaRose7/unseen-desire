using System.Numerics;
using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// IS JOKER WHERE A GRAPPLING HOOK CAN BE USED NOW? The game's own test (RE_FINDINGS §112; FUN_141124F50, FUN_1410A8EB0): the hook flag 0x2000123B is set, and he stands in a zone of the
/// list at map slot 0x29F (u32 count, from + 0x10 records of 0x90 bytes: + 5 shape, + 8 s16 id, + 0x10 centre, + 0x30 radius, + 0x40 / 50 / 60 / 70 corners, height within 100 cm) whose
/// anchor in the list at map slot 0x2A0 (from + 0x10 rows of 0x50 bytes: + 0x10 the anchor (x, y, z), + 0x34 s16 the id, + 0x40 its model) is not switched off (model head &gt;&gt; 58 = 13 and
/// bit 31 of model + 0x2E8 clear). The game then still wants the anchor on screen before it offers the key (FUN_141126360). Free reads, TryReadRaw on every hop; polled by GrappleGuide.
/// </summary>
internal static unsafe class HookZones
{
    private const uint HookFlag = 0x2000123B;
    private const int OffMap = 0x2A0, KindMap = 0xB, KindModel = 13, ZoneSlot = 0x29F, AnchorSlot = 0x2A0, Header = 0x10, ZoneSize = 0x90, AnchorSize = 0x50, MaxRows = 64;
    private const float HeightCm = 100f;

    // one buffer per reading thread (GrappleGuide's, SpecialHooks'), made once: no allocation and no stackalloc per poll
    [ThreadStatic] private static byte[]? _record;

    /// <summary>The anchor of the zone he stands in; false when he stands in none, or hooks are not open yet.</summary>
    internal static bool TryInside(Vector3 at, out Vector3 anchor) => TryInside(at, out anchor, out _);

    /// <summary>The same, with the anchor's id (FBN block 25 + 0x28, 0xFAnn): two anchors can stand on one spot, the zone names its own
    /// (Madarame's treasure hall: special hook 202 there, 203 back; <see cref="Components.Describe.SpecialHooks"/>).</summary>
    internal static bool TryInside(Vector3 at, out Vector3 anchor, out ushort anchorId)
    {
        anchor = default;
        anchorId = 0;
        byte[] record = _record ??= new byte[ZoneSize];
        nint work = Field.Work(), map = 0, zones = 0, anchors = 0;
        ulong head = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map, &head, 8) || (int)(head >> 58) != KindMap) return false;
        if (!TryReadRaw(map + ZoneSlot * 8, &zones, 8) || zones == 0 || !TryReadRaw(map + AnchorSlot * 8, &anchors, 8) || anchors == 0) return false;
        uint zoneCount = 0, anchorCount = 0;
        if (!TryReadRaw(zones, &zoneCount, 4) || !TryReadRaw(anchors, &anchorCount, 4) || zoneCount == 0) return false;
        if (GameFlags.IsSet(HookFlag) != true) return false;
        fixed (byte* r = record)
        {
            for (int i = 0; i < Math.Min(zoneCount, MaxRows); i++)
            {
                if (!TryReadRaw(zones + Header + i * ZoneSize, r, ZoneSize)) return false;
                float cx = *(float*)(r + 0x10), cy = *(float*)(r + 0x14), cz = *(float*)(r + 0x18);
                if (!float.IsFinite(cx) || !float.IsFinite(cy) || !float.IsFinite(cz) || MathF.Abs(cy - at.Y) > HeightCm) continue;
                var zone = new PromptZone(r[5], 0, new(cx, cz), *(float*)(r + 0x30), Corner(r, 0x40), Corner(r, 0x50), Corner(r, 0x60), Corner(r, 0x70));
                if (!zone.Contains(at.X, at.Z)) continue;
                short id = *(short*)(r + 8);
                if (AnchorOf(anchors, anchorCount, id, out anchor)) { anchorId = unchecked((ushort)id); return true; }
            }
        }
        return false;
    }

    private static bool AnchorOf(nint anchors, uint count, short id, out Vector3 at)
    {
        at = default;
        for (int j = 0; j < Math.Min(count, MaxRows); j++)
        {
            nint row = anchors + Header + j * AnchorSize, model = 0;
            short rowId = 0;
            ulong head = 0;
            uint flags = 0;
            Vector3 p = default;
            if (!TryReadRaw(row + 0x34, &rowId, 2) || rowId != id) continue;
            if (!TryReadRaw(row + 0x10, &p, 12) || !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return false;
            if (!TryReadRaw(row + 0x40, &model, 8)) return false;
            if (model != 0 && (!TryReadRaw(model, &head, 8) || (int)(head >> 58) != KindModel || !TryReadRaw(model + 0x2E8, &flags, 4) || flags >> 31 != 0)) return false;
            at = p;
            return true;
        }
        return false;
    }

    private static Vector2 Corner(byte* record, int off) => new(*(float*)(record + off), *(float*)(record + off + 8));
}
