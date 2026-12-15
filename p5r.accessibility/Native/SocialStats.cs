using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The protagonist's five social stats, read exactly as the game ranks them (RE_FINDINGS §43h):
///
///   points: s16[stat] at image+0x28653DC (right before the typed name), stat 0 Knowledge ·
///           1 Charm · 2 Proficiency · 3 Guts · 4 Kindness
///   rank:   FUN_140D5F850 — add the stat's 4 thresholds from cmmPC_PARAM_EXP.ctd (static
///           0x1428C4368, s16[stat * 4 + i]) until the points fall below the running total; 5 if never
///   title:  cmmPC_PARAM_Help.ctd (static 0x1428C4420, 0x14 stride), entry stat * 5 + rank - 1
///           ("Oblivious", "Milquetoast"…)
///   name:   cmmPC_PARAM_Name.ctd (static 0x1428C4450, 0x14 stride), entry stat
/// </summary>
internal static unsafe class SocialStats
{
    private const int Points = 0x28653DC;
    private static readonly nint ThresholdTable = unchecked((nint)0x1428C4368L);
    private static readonly nint TitleTable = unchecked((nint)0x1428C4420L);
    private static readonly nint NameTable = unchecked((nint)0x1428C4450L);

    /// <summary>"Knowledge", "Charm"… — the game's own name for a stat.</summary>
    internal static string? Name(int stat) => (uint)stat < 5 ? FtdTable.Text(NameTable, (uint)stat, 0x14) : null;

    /// <summary>(rank 1..5, title) for a stat, or null.</summary>
    internal static (int Rank, string? Title)? Get(int stat)
    {
        if ((uint)stat >= 5) return null;
        short points = 0;
        if (!TryReadRaw(BaseAddress + Points + stat * 2, &points, 2)) return null;

        nint thresholds = FtdTable.Entries(ThresholdTable, out uint rows);
        if (thresholds == 0 || stat >= rows) return null;
        short* step = stackalloc short[4];
        if (!TryReadRaw(thresholds + stat * 8, step, 8)) return null;

        int rank = 5, total = 0;
        for (int i = 0; i < 4; i++)
        {
            total += step[i];
            if (points < total) { rank = i + 1; break; }
        }
        return (rank, Title(stat, rank));
    }

    /// <summary>A stat's rank TITLE ("Oblivious" …), rank 1..5, or null.</summary>
    internal static string? Title(int stat, int rank)
    {
        if ((uint)stat >= 5 || rank is < 1 or > 5) return null;
        nint titles = FtdTable.Entries(TitleTable, out uint rows);
        if (titles == 0 || stat >= rows) return null;
        byte* buf = stackalloc byte[0x14];
        if (!TryReadRaw(titles + (stat * 5 + rank - 1) * 0x14, buf, 0x14)) return null;
        int len = 0;
        while (len < 0x14 && buf[len] != 0) len++;
        return len == 0 ? null : System.Text.Encoding.UTF8.GetString(buf, len);
    }
}
