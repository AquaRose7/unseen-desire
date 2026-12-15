using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// A field's DOOR MODELS and whether each is still shut, as the game's door prompt reads them (RE_FINDINGS §112; FUN_141137650, FUN_1410A60A0, FUN_154512B20): the list at map + 0x7788
/// (map = field work + 0x2A0; + 4 stride, + 8 count, + 0x10 base), each a laid-out model: head &gt;&gt; 58 = 13, + 0x300 its transform (its position at + 0xA0), + 0x371 which of the handles at
/// + 0x2F0 / + 0x2F8 is its model, model + 0x70 the animation: u16 + 100 &gt;&gt; (byte + 0x66 &amp; 0x1F) &amp; 1 says one plays, i32 + 0x20 is which. 0 or 10 = shut, the prompt can come; 2 once opened.
/// Live, the Annex: the door to the Will Seed 0, then 2 after opening. Free reads, TryReadRaw on every hop; asked at a key press.
/// </summary>
internal static unsafe class DoorModels
{
    /// <summary>The id field (bits 36 - 49): 14 bits, not 12 - the fourth Palace's 155_2 platform is 4820 live (a 12-bit read gave 724,
    /// and it was never found: "no walking route" to everything, Haru 2026-11-13). Bit 53 above it is a flag.</summary>
    internal const ulong IdMask = 0x3FFF;
    private const int OffMap = 0x2A0, OffList = 0x7788, OffTransform = 0x300, OffPosition = 0xA0, OffWhich = 0x371, OffModels = 0x2F0, OffAnim = 0x70;
    private const int LayoutKind = 13, MaxDoors = 256;

    internal readonly record struct Door(int ResId, Vector3 At, int State)
    {
        internal bool Shut => State is 0 or 10;
        /// <summary>Barred or locked for now: the Central Tower's iron bars (Morgana: "There's gotta be a contraption somewhere that can move the bars of this doorway"), Kamoshida's lock door.</summary>
        internal bool Barred => State == 10;
    }

    /// <summary>Every door model of the field now; empty when they cannot be read.</summary>
    internal static List<Door> Read()
    {
        var doors = new List<Door>();
        nint work = Field.Work(), map = 0, list = 0, rows = 0;
        int stride = 0, count = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map + OffList, &list, 8) || list == 0
            || !TryReadRaw(list + 4, &stride, 4) || !TryReadRaw(list + 8, &count, 4) || !TryReadRaw(list + 0x10, &rows, 8) || rows == 0) return doors;
        if (stride < 8 || count <= 0 || count > MaxDoors) return doors;
        for (int i = 0; i < count; i++)
        {
            nint door = 0, transform = 0;
            ulong head = 0;
            Vector3 at = default;
            if (!TryReadRaw(rows + i * stride, &door, 8) || door == 0 || !TryReadRaw(door, &head, 8) || (int)(head >> 58) != LayoutKind) continue;
            if (!TryReadRaw(door + OffTransform, &transform, 8) || transform == 0 || !TryReadRaw(transform + OffPosition, &at, 12)) continue;
            if (!float.IsFinite(at.X) || !float.IsFinite(at.Y) || !float.IsFinite(at.Z)) continue;
            if (!TryPlaying(door, out int state)) continue;
            doors.Add(new Door((int)((head >> 36) & IdMask), at, state));
        }
        return doors;
    }

    /// <summary>The animation a laid-out model is playing (FUN_154512B20); -1 when none plays. False when it cannot be read.</summary>
    internal static bool TryPlaying(nint layout, out int state)
    {
        state = -1;
        nint model = 0, anim = 0;
        byte which = 0, shift = 0;
        ushort bits = 0;
        int playing = -1;
        if (!TryReadRaw(layout + OffWhich, &which, 1) || !TryReadRaw(layout + OffModels + (which == 0 ? 0 : 8), &model, 8) || model == 0) return false;
        if (!TryReadRaw(model + OffAnim, &anim, 8) || anim == 0 || !TryReadRaw(anim + 100, &bits, 2) || !TryReadRaw(anim + 0x66, &shift, 1)) return false;
        if ((bits >> (shift & 0x1F) & 1) != 0 && !TryReadRaw(anim + 0x20, &playing, 4)) return false;
        state = playing;
        return true;
    }
}
