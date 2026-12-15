using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// A loaded FTD ("0DTF") table — the format of every fixed-string table the game keeps in memory
/// (config names / help, the tutorial titles <c>ttrTitleName_*.ttd</c>, camp captions…):
///
///   data  = table + *(uint*)(table + 0x10)
///   count = *(uint*)(data + 8)
///   entry = data + 0x10 + index * stride
///
/// The same expression the game's draw code uses (RE_FINDINGS §13, §43).
/// </summary>
internal static unsafe class FtdTable
{
    /// <summary>Address of entry <paramref name="index"/> of the table a static points at, or 0.</summary>
    internal static nint EntryAddress(nint tableStatic, uint index, int stride)
    {
        nint table = 0;
        if (!TryReadRaw(tableStatic, &table, 8) || table < 0x10000) return 0;

        uint dataOff = 0, count = 0;
        if (!TryReadRaw(table + 0x10, &dataOff, 4) || dataOff > 0x1000) return 0;
        if (!TryReadRaw(table + (nint)dataOff + 8, &count, 4) || index >= count) return 0;
        return table + (nint)dataOff + 0x10 + (nint)(index * (uint)stride);
    }

    /// <summary>
    /// Start of the entries (data + 0x10) and the header's count, or 0. ⚠ The count is ROWS, not
    /// entries, for tables the game indexes in flat units: cmmPC_PARAM_EXP.ctd says 5 (5 stats × 4
    /// thresholds), cmmPC_PARAM_Help.ctd says 5 (5 stats × 5 titles). Bound those by rows × width.
    /// </summary>
    internal static nint Entries(nint tableStatic, out uint count)
    {
        count = 0;
        nint table = 0;
        uint dataOff = 0, c = 0;
        if (!TryReadRaw(tableStatic, &table, 8) || table < 0x10000) return 0;
        if (!TryReadRaw(table + 0x10, &dataOff, 4) || dataOff > 0x1000) return 0;
        if (!TryReadRaw(table + (nint)dataOff + 8, &c, 4)) return 0;
        count = c;
        return table + (nint)dataOff + 0x10;
    }

    /// <summary>
    /// A NUL-terminated string entry, or null when any hop fails. The entries are in the game's own
    /// encoding, not UTF-8: Kasumi's "Chaînés Hook" is 43 68 61 84 A3 6E 84 9E 73… (INIT\CMM.BIN).
    /// </summary>
    internal static string? Text(nint tableStatic, uint index, int stride)
    {
        if (stride <= 0 || stride > 0x100) return null;
        nint entry = EntryAddress(tableStatic, index, stride);
        if (entry == 0) return null;

        byte* buf = stackalloc byte[0x100];
        if (!TryReadRaw(entry, buf, stride)) return null;
        int len = 0;
        while (len < stride && buf[len] != 0) len++;
        return len == 0 ? null : GameText.Decode(new ReadOnlySpan<byte>(buf, len)).Trim();
    }
}
