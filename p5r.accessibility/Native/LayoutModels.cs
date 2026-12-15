using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The models a Palace room LAYS OUT (fldLayoutOfModel nodes: doors, torches, collision models — RE_FINDINGS §82), as the
/// game keeps them: kind-13 models in the model handle table (32 buckets at image + 0x29048C0, one per KIND — bucket 13 —
/// chained at + 0x2C8, handle + 8).
///   + 0x00  u64 head: kind = head &gt;&gt; 58 (13), resId = (head &gt;&gt; 36) &amp; 0xFFF, model major = (head &gt;&gt; 20) &amp; 0xFFF,
///           minor = head &amp; 0xFFFF   (the Castle Gate's atari: 0x34200520_09700002 = resId 82, model 151_002; a torch
///           0x342003B0_0340001E = resId 59, model 052_030)
///   + 0xA8  i32 the animation it plays (-1 none; MDL_ANIM's index), + 0xAC its speed. ⚠ -1 does not prove it stands as laid out: the Throne Room's portcullis stands lowered with -1
///   + 0x308 its nodes: + 0x50 + n × 0x130 = node n's place in the field (read live 2026-11-03, RE_FINDINGS §112: node 0 its layout's place, node 1 the part that moves)
/// Verified live 2026-10-19 (slot 4, Castle Gate): the atari 1 / 1.0 with its shortcut shut, a torch -1 / 0.
/// Free reads (TryReadRaw on every hop), safe to poll.
/// </summary>
internal static unsafe class LayoutModels
{
    /// <summary>The id field (bits 36 - 49): 14 bits, not 12 - the fourth Palace's 155_2 platform is 4820 live (a 12-bit read gave 724,
    /// and it was never found: "no walking route" to everything, Haru 2026-11-13). Bit 53 above it is a flag.</summary>
    internal const ulong IdMask = 0x3FFF;
    private const int Buckets = 0x29048C0, OffNext = 0x2C8, OffAnim = 0xA8, OffNodes = 0x308, NodePlace = 0x50, NodeStride = 0x130;
    private const int LayoutKind = 13, MaxChain = 400, OffFlags = 0x18;

    /// <param name="Flags">The model's flags (+ 0x18): bit 0x8 = hidden (the attic's pieces, AtticPieces).</param>
    internal readonly record struct Laid(int ResId, int Major, int Minor, int Anim, nint At, ulong Flags = 0);

    /// <summary>Every laid-out model loaded now; false when the table cannot be read.</summary>
    internal static bool TryGet(List<Laid> into)
    {
        into.Clear();
        nint m = 0;
        if (!TryReadRaw(BaseAddress + Buckets + LayoutKind * 8, &m, 8)) return false;
        for (int n = 0; m != 0 && n < MaxChain; n++)
        {
            ulong head = 0, flags = 0; int anim = -1; nint next = 0;
            if (!TryReadRaw(m, &head, 8) || !TryReadRaw(m + OffNext, &next, 8)) return false;
            if ((int)(head >> 58) == LayoutKind && TryReadRaw(m + OffAnim, &anim, 4) && TryReadRaw(m + OffFlags, &flags, 8))
                into.Add(new Laid((int)((head >> 36) & IdMask), (int)((head >> 20) & 0xFFF), (int)(head & 0xFFFF), anim, m, flags));
            m = next;
        }
        return true;
    }

    /// <summary>Which way a node FACES now: the yaw of its world X axis (degrees, atan2(z, x); the node's matrix row + 0x20 — the rows hold the
    /// basis vectors, + 0x50 the place), and its place. Kaneshiro's vault ring 2, closed: X axis (0.866, 0, -0.5) = -30; opened: (1, 0, 0) = 0
    /// (read live 2026-11-11, RE_FINDINGS §125). False when it cannot be read.</summary>
    internal static bool TryReadFacing(nint model, int node, out float yawDeg, out Vector3 place)
    {
        (yawDeg, place) = (0f, default);
        nint nodes = 0;
        if (!TryReadRaw(model + OffNodes, &nodes, 8) || nodes < 0x10000) return false;
        Vector3 x = default, p = default;
        if (!TryReadRaw(nodes + node * NodeStride + NodeX, &x, 12) || !TryReadRaw(nodes + node * NodeStride + NodePlace, &p, 12)) return false;
        if (float.IsNaN(x.X) || float.IsNaN(x.Z) || x.X * x.X + x.Z * x.Z < 0.25f) return false;   // tipped out of the floor plane: no yaw
        (yawDeg, place) = (MathF.Atan2(x.Z, x.X) * 180f / MathF.PI, p);
        return true;
    }
    private const int NodeX = 0x20;

    /// <summary>Is the model's COLLISION in the world: its collision object at + 0x4A8 built (FLD_OBJ_MODEL_COLLIS, fn 0x14117F040: on = FUN_1541b0360
    /// builds it, off = FUN_1541ae950 frees it and zeroes + 0x4A8 / + 0x4B0, for kind 13). Null when it cannot be read.</summary>
    internal static bool? CollisionBuilt(nint model)
    {
        nint obj = 0;
        if (!TryReadRaw(model + OffCollision, &obj, 8)) return null;
        return obj != 0;
    }
    private const int OffCollision = 0x4A8;

    /// <summary>Where the model's first nodes stand now; how many read.</summary>
    internal static int ReadNodes(nint model, Vector3[] into)
    {
        nint nodes = 0;
        if (!TryReadRaw(model + OffNodes, &nodes, 8) || nodes < 0x10000) return 0;
        for (int i = 0; i < into.Length; i++)
        {
            Vector3 p = default;
            if (!TryReadRaw(nodes + NodePlace + i * NodeStride, &p, 12)) return i;
            into[i] = p;
        }
        return into.Length;
    }
}
