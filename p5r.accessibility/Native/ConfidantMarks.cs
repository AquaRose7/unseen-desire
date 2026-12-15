using p5r.accessibility.Components.Describe;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Whether the Confidant page draws HEARTS instead of stars, read as the game decides it (FUN_140C10200 → FUN_140D3A000 →
/// FUN_140D39F70, RE §43i): the arcana's Confidant with the highest rank (the two alias pairs at 0x142407570 count for each
/// other: Kasumi's ids 33 / 34 and Sumire's 36 / 37) shows hearts when its cmmFormat row has the romance bit (byte + 4, bit 0) and
/// its rank has reached the row's romance rank (byte + 9). A romance-capable Confidant on the friends' route is another id whose
/// row has no romance bit. Temperance (Kawakami) goes by flag 0x100002EF instead. Checked on Haru's save of August 14: Ann at rank
/// 10 hearts, every other Confidant stars, as the screen showed.
/// The poll thread of <see cref="Components.CampConfidant"/> only (its buffers are shared).
/// </summary>
internal static unsafe class ConfidantMarks
{
    private static readonly nint RankList = unchecked((nint)0x1428C4248L);   // pointer; + 2 + k × 0x10: u16 + 4 id, + 6 rank (0x18 rows)
    private static readonly nint Format = unchecked((nint)0x1428C4330L);     // cmmFormat.ctd, 0xBC a Confidant
    private static readonly nint AliasPairs = unchecked((nint)0x142407570L); // { u16, u16 } × 2, 8 bytes apart
    private const int Temperance = 15, Rows = 0x18, LastId = 0x25, Stride = 0xBC;
    private const uint KawakamiFlag = 0x100002EF;

    private static readonly byte[] _ranks = new byte[2 + Rows * 0x10 + 0x10];
    private static readonly byte[] _format = new byte[(LastId + 1) * Stride];
    private static readonly ushort[] _alias = new ushort[8];

    /// <summary>Hearts for a row of this arcana, or null when the tables cannot be read.</summary>
    internal static bool? Hearts(int arcana)
    {
        if (arcana == Temperance) return GameFlags.IsSet(KawakamiFlag);
        nint list = 0;
        if (!TryReadRaw(RankList, &list, 8) || list < 0x10000) return null;
        nint format = FtdTable.Entries(Format, out uint count);
        if (format == 0 || count < LastId + 1) return null;
        fixed (byte* r = _ranks)
        fixed (byte* f = _format)
        fixed (ushort* a = _alias)
        {
            if (!TryReadRaw(list, r, _ranks.Length) || !TryReadRaw(format, f, _format.Length) || !TryReadRaw(AliasPairs, a, 16))
                return null;
        }
        byte[] ranks = _ranks, rows = _format;
        var pairs = new (int, int)[] { (_alias[0], _alias[1]), (_alias[4], _alias[5]) };
        return ConfidantArt.Hearts(arcana,
            id => (uint)id <= LastId ? new ConfidantArt.Bond(rows[id * Stride + 8], rows[id * Stride + 4], rows[id * Stride + 9]) : default,
            id =>
            {
                for (int k = 0; k < Rows; k++)
                    if (BitConverter.ToUInt16(ranks, 6 + k * 0x10) == id) return BitConverter.ToUInt16(ranks, 8 + k * 0x10);
                return 0;
            },
            pairs);
    }
}
