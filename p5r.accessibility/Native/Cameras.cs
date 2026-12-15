using System.Numerics;
using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// KANESHIRO'S SECURITY CAMERAS (the night of 2026-11-11, RE_FINDINGS §119; Haru: "they are like the lasers in the previous palace"). The same game list as
/// the lasers (<see cref="Beams"/>: map qword 0x2D9, rows of 0xD0), rows of KIND 2, from FBN block 21 (F154_003, 007, 008, 009, 011: 61 cameras). Each
/// throws a SPOT of light on the floor, the game's own test (FUN_1410A52F0): a circle of radius (+ 0x31 byte × 10 cm) whose centre lies (+ 0x32 u16 × 10 cm)
/// along the camera model's facing — the laid-out model's node (*(model + 0x300)) + 0x40 / 44 / 48 — from the row's position (+ 0x10), its height
/// (+ 0x3C int × 10 cm) below it; Joker within 200 cm of that height. The model's playing animation (FUN_140195320, <see cref="DoorModels.TryPlaying"/>)
/// says its state: 1 ON, 0 OFF, -1 not switched on yet by the story (Haru's save before the lesson: all -1 or 0; after COUNT[147] = 35250, 1). Read live,
/// none faced a new way in 14 s: the spots stand still. Three kinds (Haru), by the camera's own model: M154_105 / 106 turn OFF AND ON (their rows carry
/// two timings, 3.0 / 2.0 s …), M154_112 is the TRAP that shuts the way (FSCR0154_003_150: "The way is blocked!" … "As long as those security cameras
/// remain active, we will have no luck in traversing this room"), the rest raise the security. Free reads, TryReadRaw on every hop.
/// </summary>
internal static unsafe class Cameras
{
    private const int OffMap = 0x2A0, KindMap = 0xB, ListSlot = 0x2D9, Header = 0x10, RowSize = 0x50, RowStride = 0xD0, MaxRows = 64;
    private const int OffPos = 0x10, OffKind = 0x30, OffRadius = 0x31, OffDistance = 0x32, OffMinor = 0x36, OffDrop = 0x3C, OffModel = 0x48;
    private const int KindCamera = 2, LayoutKind = 13, OffNode = 0x300, OffFacing = 0x40;
    private const float Decimetre = 10f;
    internal const float FloorCm = 200f;               // the game's height tolerance (DAT_14199FE2C)
    internal const int Key = 2000;                     // a camera's sound / Hazards key: Key + its row (the lasers use 0 - 63 and 1000 +)

    internal enum Kind { Plain, Blink, Trap }

    /// <summary>A camera a SCRIPT has switched off (a breaker box broken: FSCR0154_003_143's FLD_GIMMICK_CAMERA_SET(camera, 0)). That builtin
    /// (FUN_141168CE0) finds the camera's laid-out model, needs bit 17 of its u32 at + 0x2E8 (a gimmick camera) and sets bit 31 there for OFF
    /// (clears it for on), then plays the off animation - a blinking camera only changes its animation. A player's report, 2026-11-27: the walk
    /// still stopped "Camera ahead" after the boxes were broken (its state read 0, the same as a blink's off).</summary>
    internal const int SwitchedOff = -2;
    private const int OffGimmickFlags = 0x5D * 8;
    private const uint GimmickBit = 1u << 17, ForcedOffBit = 0x80000000u;

    /// <param name="Row">Its row in the game's list.</param>
    /// <param name="Spot">The centre of its spot on the floor (x, z); <paramref name="Y"/> its height.</param>
    /// <param name="State">1 on, 0 off, -1 not switched on yet, <see cref="SwitchedOff"/> switched off for good by a script.</param>
    internal readonly record struct Camera(int Row, Vector2 Spot, float Y, float Radius, Kind Kind, int State)
    {
        internal bool On => State == 1;
        /// <summary>Part of the Palace's security now: on, or off between its blinks - not one a breaker box has switched off for good.</summary>
        internal bool Live => State is 0 or 1;
    }

    /// <summary>Every camera of the field now; empty when there are none or they cannot be read.</summary>
    internal static List<Camera> Read()
    {
        var cameras = new List<Camera>();
        nint work = Field.Work(), map = 0, list = 0;
        ulong head = 0;
        uint count = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map, &head, 8) || (int)(head >> 58) != KindMap) return cameras;
        if (!TryReadRaw(map + ListSlot * 8, &list, 8) || list == 0 || !TryReadRaw(list, &count, 4)) return cameras;
        byte* r = stackalloc byte[RowSize];
        for (int i = 0; i < Math.Min(count, (uint)MaxRows); i++)
        {
            if (!TryReadRaw(list + Header + i * RowStride, r, RowSize)) return cameras;
            if (r[OffKind] != KindCamera) continue;
            nint model = *(nint*)(r + OffModel), node = 0;
            ulong modelHead = 0;
            if (model == 0 || !TryReadRaw(model, &modelHead, 8) || (int)(modelHead >> 58) != LayoutKind || !DoorModels.TryPlaying(model, out int state)) continue;
            uint gimmick = 0;
            if (TryReadRaw(model + OffGimmickFlags, &gimmick, 4) && (gimmick & GimmickBit) != 0 && (gimmick & ForcedOffBit) != 0) state = SwitchedOff;
            Vector3 facing;
            if (!TryReadRaw(model + OffNode, &node, 8) || node == 0 || !TryReadRaw(node + OffFacing, &facing, 12)) continue;
            if (facing.LengthSquared() < 1e-6f || !float.IsFinite(facing.X)) continue;
            facing = Vector3.Normalize(facing);
            var at = *(Vector3*)(r + OffPos);
            float distance = *(ushort*)(r + OffDistance) * Decimetre, radius = r[OffRadius] * Decimetre, drop = *(int*)(r + OffDrop) * Decimetre;
            var spot = at + facing * distance;
            cameras.Add(new Camera(i, new Vector2(spot.X, spot.Z), spot.Y - drop, radius, KindOf(*(ushort*)(r + OffMinor)), state));
        }
        return cameras;
    }

    /// <summary>The kind by the camera's model (F154's FBN rows: 105 / 106 carry an on and an off time, 112 the trap events' cameras).</summary>
    internal static Kind KindOf(int modelMinor) => modelMinor switch { 105 or 106 => Kind.Blink, 112 => Kind.Trap, _ => Kind.Plain };

    /// <summary>THE GAME HAS SHOWN THEM: its scene in 154_3 (FSCR0154_003_100's D03_SAFE_DOOR_CHECK, played on entering while COUNT[147] is 35250:
    /// Makoto "A security camera... They'll probably tighten their guard if we show up on there...", Morgana "Joker, can't you use your observation skills to
    /// see the camera's range?"). Before it the Hazards list and their sound say nothing (the spoiler rule); the walk still keeps out of their light.</summary>
    internal static bool Shown => GameFlags.Count(StoryCount) is int c && c >= LessonValue;
    private const int StoryCount = 147, LessonValue = 35250;

    /// <summary>The square round a spot, as the walk map closes a laser wall (A B D C goes round it; its own floor height).</summary>
    internal static BeamLine.Beam Square(Camera c)
        => new(c.Spot + new Vector2(-c.Radius, -c.Radius), c.Spot + new Vector2(c.Radius, -c.Radius),
               c.Spot + new Vector2(-c.Radius, c.Radius), c.Spot + new Vector2(c.Radius, c.Radius), c.Y, BeamLine.Wall);

    /// <summary>The spot as a box a walk keeps out of (<see cref="MovingLine"/>): its square, from its floor up past a body.</summary>
    internal static MovingLine.Box Box(Camera c)
        => new(Key + c.Row, c.Spot.X - c.Radius, c.Spot.X + c.Radius, c.Y - 20f, c.Y + FloorCm, c.Spot.Y - c.Radius, c.Spot.Y + c.Radius);

    /// <summary>The nearest point of the spot to (x, z): its edge, or where he stands when he is in it.</summary>
    internal static Vector2 Nearest(Camera c, Vector2 p)
    {
        var d = p - c.Spot;
        float len = d.Length();
        return len <= c.Radius ? p : c.Spot + d / len * c.Radius;
    }
}
