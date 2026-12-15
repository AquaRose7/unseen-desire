using System.Text;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The game's OWN config strings — the description line drawn above every Settings row.
///
/// Two static pointers hold loaded FTD string tables (RE_FINDINGS §13):
///
///   0x1428C4218  descriptions, 46 entries x 0x80   ("Change game resolution.")
///   0x1428C41F8  names,       104 entries x 0x40   ("Resolution")
///
///   entry = table + *(uint*)(table + 0x10) + 0x10 + index * stride
///
/// which is, token for token, the expression in the game's draw code
/// (FUN_140C2C890, FUN_140C33050, FUN_140C425E0, FUN_140C237B0), including its
/// "index below 0x2E" guard. Which index a ROW uses is also the game's own data: each screen
/// has a fixed table of {nameIndex, helpIndex} pairs in the executable, listed in
/// <c>ConfigMenu</c>. Nothing here is authored or inferred, so it follows the game's language.
///
/// ⚠ The two tables are NOT index-aligned (name 18 "Camera Speed" pairs with help 17), and
/// the older, shorter copies beside them (0x1428C41B0/B8, 0x1428C41E0..0x1428C4210) carry
/// different wording. Only ever pair them through the game's row tables.
/// </summary>
internal static unsafe class ConfigText
{
    private static readonly nint HelpTableStatic = unchecked((nint)0x1428C4218L);
    private static readonly nint NameTableStatic = unchecked((nint)0x1428C41F8L);
    private const int HelpStride = 0x80;
    private const int NameStride = 0x40;
    private const uint NameLimit = 0x68;          // the game's own bound
    private const uint HelpLimit = 0x2E;          // the game's own bound

    /// <summary>"What setting will you change?" — drawn over the tab list (help index 45,
    /// the game's hard-coded offset 0x1690 in FUN_140C2AEE0).</summary>
    internal const uint TabListHelp = 45;

    /// <summary>The description with this index, or null when any hop fails.</summary>
    internal static string? Help(uint index)
        => index < HelpLimit ? Entry(HelpTableStatic, index, HelpStride) : null;

    /// <summary>The setting / key-config action NAME with this index (the game guards it with
    /// "index below 0x68" in FUN_140C3D950), or null when any hop fails.</summary>
    internal static string? Name(uint index)
        => index < NameLimit ? Entry(NameTableStatic, index, NameStride) : null;

    private static string? Entry(nint tableStatic, uint index, int stride)
        => FtdTable.Text(tableStatic, index, stride);

    /// <summary>Description for a row of a screen whose rows are a fixed {name, help} pair
    /// table in the executable (Sound, Graphics, Display).</summary>
    internal static string? HelpForRow(nint pairTable, int row)
    {
        uint help = 0;
        return TryReadRaw(pairTable + row * 8 + 4, &help, 4) ? Help(help) : null;
    }

    /// <summary>Description for a System setting ID (a plain uint array indexed by id).</summary>
    internal static string? HelpForId(nint helpById, int id)
    {
        uint help = 0;
        return TryReadRaw(helpById + id * 4, &help, 4) ? Help(help) : null;
    }
}
