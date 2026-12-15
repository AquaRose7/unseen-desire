using System.Buffers.Binary;
using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A Palace field's COVERS — the hiding spots (Haru, 2026-10-18: "we also have the hide points and the way to jump between
/// them"; RE_FINDINGS §70). <c>FIELD\DATA\Fmmm_nnn_DD.FBN</c> block 10, 148-byte big-endian entries: +0 kind (141, 173 a wall
/// strip, 13, 4 a point …), +8 end a, +0x14 end b (zero for a POINT cover) = where JOKER stands, +0x20 the facing = the way he
/// looks once hidden (his back to the cover), +0x38 / +0x44 the cover's own edge 40 cm behind him (live 2026-10-18: the game's
/// teleport pushed Joker off that point — it lies in the barrel — onto a, where Enter hid him facing the barrel). The game
/// loads them into its runtime tables (fieldWork + 0x2A0; not in file order). Pure (modtests).
/// </summary>
internal static class CoverParse
{
    /// <param name="Stand">Where Joker stands to hide: a point cover's a, a strip's middle (its ends a / b also hide him —
    /// both live hides at West Building 1F's entry 24 were by its ends).</param>
    internal readonly record struct Cover(int Index, int Kind, Vector3 A, Vector3 B, Vector3 Facing, Vector3 Stand, bool Point);

    /// <summary>A POINT cover beside a door is no hiding spot from the floor: facing it, the game offers the door ("Open
    /// Door", live at West Building 1F's entry 62; entry 61 by the safe-room door never took a hide). 22 point covers in the
    /// Palaces stand 1.5 to 2 m from a door (18 of them 1.75 to 2 m) — the door's own flanking spots; the rest 4 m or more.</summary>
    internal static bool ByDoor(Cover c, IEnumerable<Vector3> doors)
        => c.Point && doors.Any(d => MathF.Abs(d.Y - c.A.Y) < 200f && (d.X - c.A.X) * (d.X - c.A.X) + (d.Z - c.A.Z) * (d.Z - c.A.Z) < DoorSideCm * DoorSideCm);
    private const float DoorSideCm = 250f;

    private const int Block = 10, Entry = 148;

    internal static List<Cover> Parse(byte[] fbn)
    {
        var covers = new List<Cover>();
        for (int o = 0; o + 16 <= fbn.Length;)
        {
            uint type = BinaryPrimitives.ReadUInt32BigEndian(fbn.AsSpan(o)), size = BinaryPrimitives.ReadUInt32BigEndian(fbn.AsSpan(o + 8));
            uint loaded = BinaryPrimitives.ReadUInt32BigEndian(fbn.AsSpan(o + 12));
            if (size < 16 || o + size > fbn.Length) break;
            if (type == Block && loaded != 0 && size >= 32)
            {
                var body = fbn.AsSpan(o + 16, (int)size - 16);
                int n = BinaryPrimitives.ReadInt32BigEndian(body);
                for (int i = 0; i < n && 16 + (i + 1) * Entry <= body.Length; i++)
                {
                    var e = body.Slice(16 + i * Entry, Entry);
                    Vector3 a = V(e, 8), b = V(e, 0x14);
                    bool point = b == Vector3.Zero;
                    covers.Add(new Cover(i, (int)BinaryPrimitives.ReadUInt32BigEndian(e), a, point ? a : b, V(e, 0x20), point ? a : (a + b) / 2f, point));
                }
            }
            o += (int)size;
        }
        return covers;
    }

    private static Vector3 V(ReadOnlySpan<byte> e, int at)
        => new(BinaryPrimitives.ReadSingleBigEndian(e[at..]), BinaryPrimitives.ReadSingleBigEndian(e[(at + 4)..]), BinaryPrimitives.ReadSingleBigEndian(e[(at + 8)..]));
}

/// <summary>What the game would jump Joker to from cover, in words: "Jump: cover, south west, 6 meters." / "Jump: ambush the
/// Shadow, north, 3 meters." / "No jump from here." (by compass, from Joker). Pure (modtests).</summary>
internal static class CoverWords
{
    internal enum Target { None, Cover, Shadow, Other }

    /// <summary>The way Joker faces to TAKE cover — toward it, against the data's facing ("west" for a cover he looks east
    /// from); null when the entry has no facing.</summary>
    internal static string? Face(Vector3 facing)
        => facing.X * facing.X + facing.Z * facing.Z < 0.01f ? null : Compass.Toward(-facing.X, -facing.Z);

    internal static string Jump(Target kind, float dx, float dz)
    {
        if (kind == Target.None) return ModWords.Get("nav.cover.no_jump", "No jump from here.");
        int m = Math.Max(1, (int)MathF.Round(MathF.Sqrt(dx * dx + dz * dz) / 100f));
        string what = kind switch
        {
            Target.Cover => ModWords.Get("nav.cover.cover", "cover"),
            Target.Shadow => ModWords.Get("nav.cover.ambush", "ambush the Shadow"),
            _ => ModWords.Get("nav.cover.a_target", "a target"),
        };
        return ModWords.Fill("nav.cover.jump", "Jump: {s1}, {s2}, {s3}.", ("s1", what), ("s2", Compass.Toward(dx, dz)), ("s3", ModWords.Meters(m, "0")));
    }

    /// <summary>Said when Joker is pushed while hidden: he walks nowhere there, and it felt like being stuck (a tester, 2026-11-01).</summary>
    internal static string Leave(string? cancelKey) => cancelKey is { Length: > 0 } k
        ? ModWords.Fill("nav.cover.leaves", "Hidden in cover. {s1} leaves it.", ("s1", k)) : ModWords.Get("nav.cover.hidden", "Hidden in cover.");

    /// <summary>The auto walk asked for while hidden: it would drag him in the game's hiding state.</summary>
    internal static string LeaveFirst(string? cancelKey)
        => cancelKey is { Length: > 0 } k ? ModWords.Fill("nav.cover.leaves_then", "Hidden in cover. {s1} leaves it, then auto walk.", ("s1", k))
                                           : ModWords.Get("nav.cover.leave_first", "Hidden in cover: leave it first, then auto walk.");
}
