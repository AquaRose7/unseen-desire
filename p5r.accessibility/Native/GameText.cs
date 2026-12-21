using System.Text;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The game's own text encoding: bytes below 0x80 are ASCII; a byte of 0x80 or more starts a TWO-byte glyph that indexes the font table
/// of the game's LANGUAGE (2026-12-10, <see cref="GameLanguage.FontTable"/>): AtlusScript's P5R_EFIGS for English, French, Italian, German
/// and Spanish ("Café Leblanc" is 43 61 66 84 9E…: accented letters, full-width digits, symbols), P5R_Japanese, P5R_CHS (Simplified
/// Chinese), P5R_CHT (Traditional) and P5R_Korean (Persona 5's with the Royal's symbols and hanja: kr_table.py) - 16 glyphs per row, shipped beside
/// the mod (database\charsets).
///
/// Index, fitted on three known glyphs (é = 84 9E -> 574, '0' = 80 90 -> 48, '9' = 80 99 -> 57) and the same for every table (E124_001
/// decoded cleanly in all nine languages; database\tools\lang\glyph_coverage.py checks every message):
///   index = (high - 0x80) * 0x80 + (low - 0x80) + 0x20
/// A glyph past a table's end, or one the table writes as an escape, is empty: never a neighbouring character.
/// </summary>
internal static class GameText
{
    private sealed record Loaded(string Of, string[] Glyphs);
    private static volatile Loaded? _loaded;   // one object: the table's name and its glyphs never mismatch across threads

    private static string[] Glyphs()
    {
        string table = GameLanguage.FontTable;
        var loaded = _loaded;
        if (loaded != null && loaded.Of == table) return loaded.Glyphs;
        loaded = new Loaded(table, LoadTable(DataPath(table + ".tsv", "charsets")));
        _loaded = loaded;
        return loaded.Glyphs;
    }

    /// <summary>A font table file: tab-separated rows of 16 glyphs. Index 0x20 (bytes 80 80) is the SPACE in every table (EFIGS, JP and
    /// CHT write it as a backslash-u escape, CHS as "*": dropped, it ran two words together - 1,389 English texts, glyph_coverage.py); an
    /// escaped ideographic space (U+3000) is a space too; any other escape (a control code) is empty; P5R_CHS's "*" placeholders (its
    /// empty cells) are empty, its real star at 42 stays.</summary>
    internal static string[] LoadTable(string path)
    {
        var list = new List<string>();
        try
        {
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                foreach (string raw in line.Split('\t'))
                {
                    string cell = raw.TrimStart((char)0xFEFF);
                    int index = list.Count;
                    bool escape = cell.Length == 6 && cell[0] == '\\' && cell[1] == 'u';
                    if (index == 0x20 || (escape && cell.Substring(2) == "3000")) list.Add(" ");
                    else if (escape || (cell == "*" && index != 42)) list.Add("");
                    else list.Add(cell);
                }
        }
        catch (Exception ex) { LogError($"[GameText] glyph table {Path.GetFileName(path)}: {ex.Message}"); }
        return list.ToArray();
    }

    private static volatile Tuple<string, HashSet<char>>? _draws;

    /// <summary>Does the game's language's font draw this character (the name picker's Korean syllables: its table holds 2,350)?</summary>
    internal static bool Draws(char c)
    {
        var draws = _draws;
        if (draws == null || draws.Item1 != GameLanguage.FontTable)
            _draws = draws = Tuple.Create(GameLanguage.FontTable, Glyphs().Where(g => g.Length == 1).Select(g => g[0]).ToHashSet());
        return draws.Item2.Contains(c);
    }

    /// <summary>Load the table now — call once at startup, so a hook never pays for the file read.</summary>
    internal static void Initialise() => Log($"[GameText] {GameLanguage.FontTable}: {Glyphs().Length} glyphs loaded");

    /// <summary>One two-byte glyph of the game's language; empty when the table has nothing there.</summary>
    internal static string Glyph(byte high, byte low) => Glyph(high, low, Glyphs());

    internal static string Glyph(byte high, byte low, string[] glyphs)
    {
        int index = (high - 0x80) * 0x80 + (low - 0x80) + 0x20;
        return index >= 0 && index < glyphs.Length ? glyphs[index] : "";
    }

    /// <summary>A line break read as a space? Not in Japanese or Chinese after one of their own characters: they write no spaces between
    /// words, and "その場所か[n]らアクション" read as "場所か らアクション" paused inside a word (2026-12-10). Korean spaces its words; the
    /// Western languages too; after a Latin letter a space still parts it from the next line.</summary>
    internal static bool SpaceAtLineBreak(char before, string code)
        => !(code is "JP" or "SC" or "TC") || before <= '\u007F';

    /// <summary>Each character of <paramref name="from"/> that stands, slot for slot, where <paramref name="to"/> has another glyph: the
    /// Japanese table read as EFIGS is 112 of them (悪 → —, 姻 → é, 稲 → à), no character twice. ASCII and empty slots are left out.</summary>
    internal static Dictionary<char, string> SlotMap(string[] from, string[] to)
    {
        var map = new Dictionary<char, string>();
        for (int i = 0x21; i < Math.Min(from.Length, to.Length); i++)
            if (from[i].Length == 1 && from[i][0] > '\u007F' && to[i] != from[i]) map.TryAdd(from[i][0], to[i]);
        return map;
    }

    /// <summary>The text with every character the map holds replaced by its glyph; the same string when none is there.</summary>
    internal static string Remap(string text, IReadOnlyDictionary<char, string> map)
    {
        StringBuilder? sb = null;
        for (int i = 0; i < text.Length; i++)
        {
            if (map.TryGetValue(text[i], out var glyph)) (sb ??= new StringBuilder(text, 0, i, text.Length)).Append(glyph);
            else sb?.Append(text[i]);
        }
        return sb?.ToString() ?? text;
    }

    internal static string Decode(ReadOnlySpan<byte> bytes) => Decode(bytes, Glyphs());

    internal static string Decode(ReadOnlySpan<byte> bytes, string[] glyphs)
    {
        var sb = new StringBuilder(bytes.Length);
        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            if (b == 0) break;
            if (b < 0x80) { sb.Append((char)b); continue; }
            if (i + 1 >= bytes.Length) break;
            sb.Append(Glyph(b, bytes[++i], glyphs));
        }
        return sb.ToString();
    }
}
