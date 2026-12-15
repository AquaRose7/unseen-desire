using System.Numerics;
using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// A field's INFRARED LASERS, as the game itself tests them (RE_FINDINGS §115; FUN_1410ADCF0): the list at map qword 0x2D9 (map = field work + 0x2A0, kind 0xB), u32 count, from + 0x10 rows of
/// 0xD0 bytes: + 0x10 the position, + 0x30 the kind (1 a beam; 3 a pitfall), + 0x48 its laid-out model, + 0x50 / 60 / 70 / 80 the rectangle that hits (x, y, z each; order A, B, C, D, so
/// A B D C goes round it), + 0x90 ... the wider one, 3 m further each way, that offers the action while he faces it. The model's animation says what it is: 1 Slide, 2 Jump, 3 no way through.
/// From FBN block 21 (F153, F154, F156): a story flag sets them (153_2's are all 0, off, on the first visit). Free reads, TryReadRaw on every hop; asked at a key press and at the rate of the barred doors.
/// </summary>
internal static unsafe class Beams
{
    private const int OffMap = 0x2A0, KindMap = 0xB, ListSlot = 0x2D9, Header = 0x10, RowSize = 0xD0, MaxRows = 64;
    private const int OffKind = 0x30, OffModel = 0x48, OffHit = 0x50, CornerStride = 0x10, KindBeam = 1, LayoutKind = 13;

    /// <summary>The state machine's "hit by a beam": FUN_141113F50, entered through FUN_141125660 (+ 0x2C50 of the field work; 0 is free, 1 hidden in cover).</summary>
    private const int OffPcState = 0x2C50, PcHit = 8;

    /// <summary>Every beam of the field now; empty when there are none or they cannot be read.</summary>
    internal static List<BeamLine.Beam> Read()
    {
        var beams = new List<BeamLine.Beam>();
        nint work = Field.Work(), map = 0, list = 0;
        ulong head = 0;
        uint count = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map, &head, 8) || (int)(head >> 58) != KindMap) return beams;
        if (!TryReadRaw(map + ListSlot * 8, &list, 8) || list == 0 || !TryReadRaw(list, &count, 4)) return beams;
        var row = new byte[RowSize];
        fixed (byte* r = row)
        {
            for (int i = 0; i < Math.Min(count, MaxRows); i++)
            {
                if (!TryReadRaw(list + Header + i * RowSize, r, RowSize)) return beams;
                if (r[OffKind] != KindBeam) continue;
                nint model = *(nint*)(r + OffModel);
                ulong modelHead = 0;
                if (model == 0 || !TryReadRaw(model, &modelHead, 8) || (int)(modelHead >> 58) != LayoutKind || !DoorModels.TryPlaying(model, out int state)) continue;
                var a = Corner(r, 0);
                float y = *(float*)(r + OffHit + 4);
                if (!float.IsFinite(a.X) || !float.IsFinite(a.Y) || !float.IsFinite(y)) continue;
                beams.Add(new BeamLine.Beam(a, Corner(r, 1), Corner(r, 2), Corner(r, 3), y, state));
            }
        }
        return beams;
    }

    /// <summary>THE WALLS OF LASERS of this field now: the beams that offer no way through and the laser lines of its hit script (navmesh\laser_strips.txt, tools\laser_strips.py): a strip
    /// whose procedure calls FLD_GIMMICK_RAY_HIT pushes him back and raises the security, no prompt (153_2's D153_02_LASER_BACK01 / 02: the walk into it, again and again, took the security to
    /// 100 %). The game's own record says if it is on.</summary>
    internal static List<BeamLine.Beam> Walls(int major, int minor) => Live(major, minor).Where(l => l.Beam.State == BeamLine.Wall).Select(l => l.Beam).ToList();

    /// <summary>Every laser on now, each with a key of its own: a beam its row (0 - 63), a laser line <see cref="StripKey"/> + its hit's index.</summary>
    internal static List<(int Key, BeamLine.Beam Beam)> Live(int major, int minor)
    {
        var live = Read().Select((b, i) => (i, b)).Where(t => t.b.State is BeamLine.Slide or BeamLine.Jump or BeamLine.Wall).Select(t => (t.i, t.b)).ToList();
        if (Strips.TryGetValue((major, minor), out var strips))
            foreach (int hit in strips)
                if (HitRecords.TryLive(hit, out var zone, out float y) && zone.HasArea) live.Add((StripKey + hit, new BeamLine.Beam(zone.C0, zone.C1, zone.C2, zone.C3, y, BeamLine.Wall)));
        return live;
    }
    internal const int StripKey = 1000;

    /// <summary>THE GAME HAS SHOWN THEM: its own tutorial on infrared lasers has played (`Laser_Gimmick_Tutorial_EV`, FHIT_153_002: its flag 0x200000A7).
    /// Until then the Hazards list and their sound say nothing (the spoiler rule); the walk still keeps out of them.</summary>
    internal static bool Shown => GameFlags.IsSet(LaserTutorialFlag) == true;
    private const uint LaserTutorialFlag = 0x200000A7;

    private static readonly Dictionary<(int, int), int[]> Strips = LoadStrips();

    private static Dictionary<(int, int), int[]> LoadStrips()
    {
        var table = new Dictionary<(int, int), int[]>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "laser_strips.txt");
            if (!File.Exists(path)) return table;
            foreach (string line in File.ReadLines(path))
            {
                string[] p = line.Split(' ');
                if (p.Length < 2 || p[0].Length != 8 || p[0][0] != 'F') continue;
                table[(int.Parse(p[0].AsSpan(1, 3)), int.Parse(p[0].AsSpan(5, 3)))] = p.Skip(1).Select(int.Parse).ToArray();
            }
        }
        catch (Exception ex) { LogError($"[Beams] laser_strips.txt: {ex.Message}"); }
        return table;
    }

    /// <summary>Is the game playing a beam's hit on Joker now? He is pushed back and his motion must end by itself: a motion started over it left him frozen for good.</summary>
    internal static bool JokerHit()
    {
        nint work = Field.Work();
        short state = 0;
        return work != 0 && TryReadRaw(work + OffPcState, &state, 2) && state == PcHit;
    }

    private static Vector2 Corner(byte* row, int n) => new(*(float*)(row + OffHit + n * CornerStride), *(float*)(row + OffHit + n * CornerStride + 8));
}
