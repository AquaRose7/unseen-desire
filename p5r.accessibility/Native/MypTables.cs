using System.Buffers.Binary;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The THIEVES DEN's tables — <c>EN\INIT\MYPTABLE.BIN</c> (shipped with the mod as gamedata): a pack of "wTD0" tables, each behind
/// its name ("mypVideoNameTable.mtd", "mypVideoSortTable_OP.mtd" …). A table: the name, then "wTD0"; at + 0x20 the data size
/// and at + 0x24 the entry count (big-endian), the data from + 0x2C (RE_FINDINGS §100). Name tables: 0x40 bytes a name, the
/// game's encoding (<see cref="GameText"/>). Sort tables: u16 ids, big-endian, in the order a list draws them.
/// ⚠ The music NAME table holds developer placeholders for Royal's tracks ("New Opening Track"): the screen draws sprites
/// there, so the music player names its tracks from den_music_titles.txt instead. The movie titles are the screen's.
/// </summary>
internal static class MypTables
{
    private static byte[]? _pack;
    private static readonly Dictionary<string, string[]> _names = new();
    private static readonly Dictionary<string, ushort[]> _sorts = new();
    private static readonly Dictionary<string, byte[][]> _rows = new();

    /// <summary>The names of a name table, by id; empty when it cannot be read.</summary>
    internal static string[] Names(string table)
    {
        lock (_names)
        {
            if (_names.TryGetValue(table, out var cached)) return cached;
            var names = Array.Empty<string>();
            if (Data(table, out int at, out int size, out int count) && count > 0 && size / count >= 1)
            {
                int stride = size / count;
                names = new string[count];
                for (int i = 0; i < count; i++) names[i] = GameText.Decode(Pack().AsSpan(at + i * stride, stride)).Trim();
            }
            return _names[table] = names;
        }
    }

    /// <summary>The ids of a sort table in their drawn order; empty when it cannot be read.</summary>
    internal static ushort[] Sort(string table)
    {
        lock (_sorts)
        {
            if (_sorts.TryGetValue(table, out var cached)) return cached;
            var ids = Array.Empty<ushort>();
            if (Data(table, out int at, out int size, out int count) && count > 0 && count * 2 <= size)
            {
                ids = new ushort[count];
                for (int i = 0; i < count; i++) ids[i] = BinaryPrimitives.ReadUInt16BigEndian(Pack().AsSpan(at + i * 2));
            }
            return _sorts[table] = ids;
        }
    }

    /// <summary>The raw rows of a DATA table (big-endian fields), by id; empty when it cannot be read.</summary>
    internal static byte[][] Rows(string table)
    {
        lock (_rows)
        {
            if (_rows.TryGetValue(table, out var cached)) return cached;
            var rows = Array.Empty<byte[]>();
            if (Data(table, out int at, out int size, out int count) && count > 0 && size / count >= 1)
            {
                int stride = size / count;
                rows = new byte[count][];
                for (int i = 0; i < count; i++) rows[i] = Pack().AsSpan(at + i * stride, stride).ToArray();
            }
            return _rows[table] = rows;
        }
    }

    private static bool Data(string table, out int at, out int size, out int count)
    {
        at = size = count = 0;
        byte[] pack = Pack();
        byte[] name = System.Text.Encoding.ASCII.GetBytes(table + "\0");
        int n = pack.AsSpan().IndexOf(name);
        if (n < 0) return false;
        int w = pack.AsSpan(n).IndexOf(new byte[] { (byte)'w', (byte)'T', (byte)'D', (byte)'0' });
        if (w < 0) return false;
        w += n;
        if (w + 0x2C > pack.Length) return false;
        size = BinaryPrimitives.ReadInt32BigEndian(pack.AsSpan(w + 0x20));
        count = BinaryPrimitives.ReadInt32BigEndian(pack.AsSpan(w + 0x24));
        at = w + 0x2C;
        return size > 0 && at + size <= pack.Length;
    }

    private static byte[] Pack()
    {
        if (_pack != null) return _pack;
        string path = GameTablePath("MYPTABLE.BIN");
        try { _pack = File.Exists(path) ? File.ReadAllBytes(path) : Array.Empty<byte>(); }
        catch (Exception ex) { LogError($"[MypTables] {ex.Message}"); _pack = Array.Empty<byte>(); }
        if (_pack.Length == 0) Log("[MypTables] MYPTABLE.BIN missing — the Thieves Den's names unknown");
        return _pack;
    }
}
