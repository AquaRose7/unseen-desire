using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// A MEMENTOS floor's PICKUPS (RE_FINDINGS §101c, found live 2026-10-23 in slot 9, Qimranut Area 1): fieldWork + 0x14AB0 u32
/// count, then from + 0x14AC0 entries of 0x20 bytes, a vec3 position at + 0 — the floor's chests (where a chest model stands)
/// and the items lying on the road, picked up by driving through them ("Got Pearl." / "Got Devil Fruit." / "Got Life Stone."
/// each where the car passed an entry). The table does not change when one is taken: MementosTracker marks that itself, at
/// the game's own "Got …" panel. Free reads; any thread.
/// </summary>
internal static unsafe class FloorPickups
{
    private const int OffCount = 0x14AB0, OffFirst = 0x14AC0, Stride = 0x20, MaxCount = 64;

    /// <summary>The floor's pickup positions in table order; false when the table cannot be read (or holds nonsense).</summary>
    internal static bool TryGet(List<(float X, float Y, float Z)> into)
    {
        into.Clear();
        nint work = Field.Work();
        int count = 0;
        if (work == 0 || !TryReadRaw(work + OffCount, &count, 4) || count < 0 || count > MaxCount) return false;
        float* p = stackalloc float[3];
        for (int i = 0; i < count; i++)
        {
            if (!TryReadRaw(work + OffFirst + i * Stride, p, 12)) return false;
            if (!float.IsFinite(p[0]) || !float.IsFinite(p[1]) || !float.IsFinite(p[2])) return false;
            into.Add((p[0], p[1], p[2]));
        }
        return true;
    }
}
