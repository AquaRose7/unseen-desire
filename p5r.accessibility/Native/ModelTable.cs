using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The game's model handle table (RE_FINDINGS §82, §101c): 32 buckets at image + 0x29048C0, one per model KIND, each a chain
/// through + 0x2C8. A model's head qword packs kind (&gt;&gt; 58), resId ((&gt;&gt; 36) &amp; 0xFFF), model major ((&gt;&gt; 20) &amp; 0xFFF) and minor
/// (&amp; 0xFFFF); its handle is the int at + 0x08; a laid-out model's (kind 13) animation index is the int at + 0xA8; its position is
/// its transform node's + 0xA0, the node at the kind's slot (<see cref="Field.TransformSlot"/>). In Mementos: the Morgana car =
/// model 100 in bucket 2 (M100_4147); in bucket 13 the chests (M390_001 / 002), the items on the road (M091_200 in Qimranut),
/// the chained gates (M190_201) — an item taken and a gate opened play animation 2, untouched ones 0 (live, 2026-10-23).
/// The u32 at + 0x10 (<see cref="Placed.Flags"/>): 0x8000000 once the game has set a laid-out model up (a Mementos floor: after
/// its first battle); a weak wall that really blocks the road has 0x180000 from the floor's load on (RE_FINDINGS §101g, 2026-10-24).
/// Free reads, hop by hop; any thread.
/// </summary>
internal static unsafe class ModelTable
{
    /// <summary>The id field (bits 36 - 49): 14 bits, not 12 - the fourth Palace's 155_2 platform is 4820 live (a 12-bit read gave 724,
    /// and it was never found: "no walking route" to everything, Haru 2026-11-13). Bit 53 above it is a flag.</summary>
    internal const ulong IdMask = 0x3FFF;
    private const int Buckets = 0x29048C0, OffNext = 0x2C8, OffHandle = 0x08, OffFlags = 0x10, OffAnim = 0xA8, OffNodePosition = 0xA0, MaxChain = 400;

    internal readonly record struct Placed(int ResId, int Major, int Minor, int Handle, int Anim, float X, float Y, float Z, uint Flags = 0);

    /// <summary>The CHARACTER number (model major) of the character model nearest (x, z) within <paramref name="withinCm"/>, Joker
    /// (1) left out; -1 when none. Character models are kinds 2 and 5 - read live 2026-11-27 at Leblanc: Joker kind 2 major 1, Morgana
    /// kind 5 major 3, Sojiro kind 5 major 1003 (RE §142). A person the scanner lists by their TALK spot (Sojiro behind the counter:
    /// the live NPC array does not hold him) is told by the model standing at it.</summary>
    internal static int NearestCharacter(float x, float z, float withinCm) => NearestCharacter(x, z, withinCm, out _);

    /// <param name="outfit">The model number of the one found (<see cref="Field.OutfitOf"/>: its outfit); -1 with none.</param>
    internal static int NearestCharacter(float x, float z, float withinCm, out int outfit)
    {
        int best = -1;
        outfit = -1;
        float bestD = withinCm * withinCm;
        float* p = stackalloc float[3];   // once, outside the loops
        foreach (int bucket in CharacterBuckets)
        {
            nint m = 0;
            if (!TryReadRaw(BaseAddress + Buckets + bucket * 8, &m, 8)) continue;
            for (int n = 0; m != 0 && n < MaxChain; n++)
            {
                ulong head = 0; nint next = 0;
                if (!TryReadRaw(m, &head, 8) || !TryReadRaw(m + OffNext, &next, 8)) break;
                int major = (int)((head >> 20) & 0xFFF);
                nint node = major > 1 ? Field.TransformNode(m) : 0;
                if (node != 0 && TryReadRaw(node + OffNodePosition, p, 12) && float.IsFinite(p[0]) && float.IsFinite(p[2]))
                {
                    float d = (p[0] - x) * (p[0] - x) + (p[2] - z) * (p[2] - z);
                    if (d < bestD) { bestD = d; best = major; outfit = (int)(head & 0xFFFF); }
                }
                m = next;
            }
        }
        return best;
    }

    private static readonly int[] CharacterBuckets = { 2, 5 };

    /// <summary>Every model of <paramref name="bucket"/> (whose model major is <paramref name="major"/>, or any when -1), with
    /// its position; false when the table cannot be read.</summary>
    internal static bool TryFind(int bucket, int major, List<Placed> into)
    {
        into.Clear();
        nint m = 0;
        if (!TryReadRaw(BaseAddress + Buckets + bucket * 8, &m, 8)) return false;
        float* p = stackalloc float[3];
        for (int n = 0; m != 0 && n < MaxChain; n++)
        {
            ulong head = 0; nint next = 0, node = 0; int handle = 0, anim = -1; uint flags = 0;
            if (!TryReadRaw(m, &head, 8) || !TryReadRaw(m + OffNext, &next, 8)) return false;
            int slot = Field.TransformSlot((int)(head >> 58)), mj = (int)((head >> 20) & 0xFFF);
            if ((major < 0 || mj == major) && slot != 0 && TryReadRaw(m + OffHandle, &handle, 4) && TryReadRaw(m + OffAnim, &anim, 4)
                && TryReadRaw(m + OffFlags, &flags, 4)
                && TryReadRaw(m + slot, &node, 8) && node != 0 && TryReadRaw(node + OffNodePosition, p, 12)
                && float.IsFinite(p[0]) && float.IsFinite(p[1]) && float.IsFinite(p[2]))
                into.Add(new Placed((int)((head >> 36) & IdMask), mj, (int)(head & 0xFFFF), handle, anim, p[0], p[1], p[2], flags));
            m = next;
        }
        return true;
    }
}
