using p5r.accessibility.Components.Navigation;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// THE GAME'S OWN HIT RECORDS: what its prompt test walks (FUN_141137D50; RE_FINDINGS §112). The map manager = field work + 0x2A0 (kind 0xB
/// in the top 6 bits of its first qword) holds pointer pairs by qword slot: records, then their data: 0x29D / 0x29E, 0x294 / 0x295 (the
/// field's FBN + HTB: the same index as <see cref="FieldTargets"/>'), 0x296 / 0x297 (LOOT, which the game tests only while its gate is open),
/// 0x298 / 0x299; slot 0xEFC an object list (+ 0x04 stride, + 0x08 count, + 0x10 base; each + 0x60 records, + 0x68 data).
/// Records: u32 count, then from + 0x10, 0x90 bytes each: + 0 bit 0 enabled, + 4 link, + 5 shape, + 7 mode, + 0x10 centre (x, y, z), + 0x30
/// a circle's radius, + 0x40 / 0x50 / 0x60 / 0x70 the corners (x, y, z). Data: from + 0x10, 0x3C bytes each, like an HTB row: six flag slots
/// (u32), + 0x19 prompt, + 0x1A text id (s16), + 0x1E sub-type. A record's data row is its own index, unless its link is 1 - 5 or 14
/// (0xBFC1 clear): then link - 1.
/// Free reads, every hop through <see cref="TryReadRaw"/>; asked at a key press, not per frame.
/// </summary>
internal static unsafe class HitRecords
{
    internal readonly record struct Hit(PromptZone Zone, float Y, int Prompt, int Sub, int TextId, uint[] Flags);

    private const int OffMap = 0x2A0, KindMap = 0xB, RecordSize = 0x90, DataSize = 0x3C, Header = 0x10, MaxRecords = 512, MaxObjects = 256;
    private static readonly (int Records, int Data)[] Lists = { (0x29D, 0x29E), (0x294, 0x295), (0x296, 0x297), (0x298, 0x299) };
    private const int ObjectList = 0xEFC, FieldList = 1;
    private const uint NoFlag = 0xFFFFFFFF;

    internal static List<Hit> Read()
    {
        var hits = new List<Hit>();
        nint work = Field.Work(), map = 0;
        ulong head = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map, &head, 8) || (int)(head >> 58) != KindMap) return hits;
        foreach (var (records, data) in Lists)
        {
            nint r = 0, d = 0;
            if (TryReadRaw(map + records * 8, &r, 8) && TryReadRaw(map + data * 8, &d, 8)) ReadList(r, d, hits);
        }
        nint objects = 0;
        if (!TryReadRaw(map + ObjectList * 8, &objects, 8) || objects == 0) return hits;
        int stride = 0, count = 0;
        nint first = 0;
        if (!TryReadRaw(objects + 4, &stride, 4) || !TryReadRaw(objects + 8, &count, 4) || !TryReadRaw(objects + 0x10, &first, 8) || first == 0 || stride <= 0) return hits;
        for (int i = 0; i < Math.Min(count, MaxObjects); i++)
        {
            nint e = first + i * (nint)stride, r = 0, d = 0;
            if (TryReadRaw(e + 0x60, &r, 8) && TryReadRaw(e + 0x68, &d, 8)) ReadList(r, d, hits);
        }
        return hits;
    }

    /// <summary>The game's record at a field hit's own index (the list the FBN and HTB fill), when it is on and its six flag slots allow it (slots 0 - 2 only while ON, 3 - 5 only while OFF).</summary>
    internal static bool TryLive(int index, out PromptZone zone, out float y)
    {
        (zone, y) = (default, 0f);
        nint work = Field.Work(), map = 0, records = 0, data = 0;
        ulong head = 0;
        uint count = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map, &head, 8) || (int)(head >> 58) != KindMap) return false;
        var (recordSlot, dataSlot) = Lists[FieldList];
        if (!TryReadRaw(map + recordSlot * 8, &records, 8) || !TryReadRaw(map + dataSlot * 8, &data, 8) || records == 0 || data == 0 || !TryReadRaw(records, &count, 4) || index >= count) return false;
        var record = new byte[RecordSize];
        var row = new byte[DataSize];
        fixed (byte* rp = record, dp = row)
        {
            if (!TryReadRaw(records + Header + index * RecordSize, rp, RecordSize) || (rp[0] & 1) == 0 || !TryReadRaw(data + Header + index * DataSize, dp, DataSize)) return false;
            for (int s = 0; s < 6; s++)
            {
                uint flag = *(uint*)(dp + s * 4);
                if (flag == NoFlag) continue;
                if (GameFlags.IsSet(flag) is not { } set || set != s < 3) return false;
            }
            y = *(float*)(rp + 0x14);
            zone = new PromptZone(rp[5], rp[7], new(*(float*)(rp + 0x10), *(float*)(rp + 0x18)), *(float*)(rp + 0x30), Corner(rp, 0x40), Corner(rp, 0x50), Corner(rp, 0x60), Corner(rp, 0x70));
        }
        return true;
    }

    /// <summary>THE PROMPT THE GAME HAS SET on each field hit now, by its own index in the FBN / HTB list: the data row's + 0x20 u16 sub-type and + 0x22 s16
    /// text id, zero in the file and written by the game at run time — Leblanc's "Booth Seat" (check 13) offers (9, 24) "Study" in the evening, (9, 30)
    /// "Crossword Puzzle" once the puzzle is out, its "Coffee Siphon" (check 11) (9, 29) "Brew Coffee" (live 2026-11-04, slot 8; Haru: "these intraks that are
    /// inside something else are not reading right"). Hits off or with nothing set are left out. The map and both lists are found ONCE and each list read in
    /// one go: a read per hit cost ~9 reads and a task-registry walk each, hundreds a poll on the Flow worker (review, 2026-11-04). Empty when unreadable.</summary>
    internal static Dictionary<int, (int Sub, int TextId)> Prompts()
    {
        var prompts = new Dictionary<int, (int, int)>();
        nint work = Field.Work(), map = 0, records = 0, data = 0;
        ulong head = 0;
        uint count = 0;
        if (work == 0 || !TryReadRaw(work + OffMap, &map, 8) || map == 0 || !TryReadRaw(map, &head, 8) || (int)(head >> 58) != KindMap) return prompts;
        var (recordSlot, dataSlot) = Lists[FieldList];
        if (!TryReadRaw(map + recordSlot * 8, &records, 8) || !TryReadRaw(map + dataSlot * 8, &data, 8) || records == 0 || data == 0 || !TryReadRaw(records, &count, 4)) return prompts;
        int n = (int)Math.Min(count, (uint)MaxRecords);
        var recs = new byte[n * RecordSize];
        var rows = new byte[n * DataSize];
        fixed (byte* r = recs, d = rows)
        {
            if (n == 0 || !TryReadRaw(records + Header, r, recs.Length) || !TryReadRaw(data + Header, d, rows.Length)) return prompts;
            for (int i = 0; i < n; i++)
            {
                byte* rec = r + i * RecordSize;
                if ((rec[0] & 1) == 0) continue;
                int link = rec[4];
                int at = link < 0x10 && (0xBFC1 >> link & 1) == 0 ? link - 1 : i;
                if ((uint)at >= (uint)n) continue;
                short id = *(short*)(d + at * DataSize + 0x22);
                if (id > 0) prompts[i] = (*(ushort*)(d + at * DataSize + 0x20), id);
            }
        }
        return prompts;
    }

    private static void ReadList(nint records, nint data, List<Hit> hits)
    {
        if (records == 0 || data == 0) return;
        uint count = 0;
        if (!TryReadRaw(records, &count, 4)) return;
        var record = new byte[RecordSize];
        var row = new byte[DataSize];
        fixed (byte* rp = record, dp = row)
        {
            for (int i = 0; i < Math.Min(count, MaxRecords); i++)
            {
                if (!TryReadRaw(records + Header + i * RecordSize, rp, RecordSize) || (rp[0] & 1) == 0) continue;
                int link = rp[4];
                int at = link < 0x10 && (0xBFC1 >> link & 1) == 0 ? link - 1 : i;
                if (!TryReadRaw(data + Header + at * DataSize, dp, DataSize)) continue;
                float cx = *(float*)(rp + 0x10), cy = *(float*)(rp + 0x14), cz = *(float*)(rp + 0x18);
                if (!float.IsFinite(cx) || !float.IsFinite(cy) || !float.IsFinite(cz)) continue;
                var flags = new uint[6];
                for (int s = 0; s < 6; s++) flags[s] = *(uint*)(dp + s * 4);
                hits.Add(new Hit(new PromptZone(rp[5], rp[7], new(cx, cz), *(float*)(rp + 0x30), Corner(rp, 0x40), Corner(rp, 0x50), Corner(rp, 0x60), Corner(rp, 0x70)),
                    cy, dp[0x19], dp[0x1E], *(short*)(dp + 0x1A), flags));
            }
        }
    }

    private static System.Numerics.Vector2 Corner(byte* record, int off) => new(*(float*)(record + off), *(float*)(record + off + 8));
}
