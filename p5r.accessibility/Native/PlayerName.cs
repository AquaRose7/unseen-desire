using System.Text;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The protagonist's name as the player typed it — spliced into text by the message functions
/// <c>[f 4 1]</c> (family name, bytes F1 81), <c>[f 4 2]</c> (given name, F1 82) and <c>[f 4 3]</c>
/// (full name, F1 83) (AtlusScript P5R library; the decoder used to skip them, so "sign a
/// confession with only his name, ." lost the name — RE_FINDINGS §43c).
///
/// Stored in the save-data block as FULL-WIDTH UTF-8 ("Ｈａｒｕ"), which is why a plain search
/// finds nothing: full name at image+0x28653E6, family name +0x286544E, given name +0x2865482
/// (matched against the load screen's "Haru" and the save header's family-then-given order).
/// The GROUP's name ("A Name for the Group...", May 5) is <c>[f 4 28]</c> (F1 9C, MSG_NAMEENTRY.BMD's
/// NAME_ENTRY_CONF_PHANTOM) at image+0x2865522, in the same form — its space is U+3006, not U+3000 (read live
/// 2026-10-19: "Ｔｈｅ〆Ｐｈａｎｔｏｍｓ").
/// </summary>
internal static unsafe class PlayerName
{
    private const int FullAddress = 0x28653E6, FamilyAddress = 0x286544E, GivenAddress = 0x2865482, TeamAddress = 0x2865522;
    private const int MaxBytes = 0x34;

    internal static string? Given => Read(GivenAddress);
    internal static string? Family => Read(FamilyAddress);
    internal static string? Full => Read(FullAddress);
    internal static string? Team => Read(TeamAddress);

    private static string? Read(int offset)
    {
        byte* buf = stackalloc byte[MaxBytes];
        if (!TryReadRaw(BaseAddress + offset, buf, MaxBytes)) return null;
        int len = 0;
        while (len < MaxBytes && buf[len] != 0) len++;
        if (len == 0) return null;

        string s;
        try { s = new UTF8Encoding(false, true).GetString(buf, len); }
        catch (DecoderFallbackException) { return null; }    // not a name: stay silent

        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
            sb.Append(c is >= '！' and <= '～' ? (char)(c - 0xFEE0) : c is '　' or '〆' ? ' ' : c);
        return sb.ToString().Trim();
    }
}
