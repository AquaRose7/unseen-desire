using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// THE ATTIC'S STORY FURNITURE (Haru, 2026-12-01: "let's do 3 and 4" - the board's item 3; "do it on both": on arrival and on Y). Joker's
/// room above Leblanc (field 3_2, division 1) changes with the story and the seasons - a TV and a game console, posters, a plant, a figure,
/// the summer futon - and the room's own line (place_looks 003_002_1) covers the bare room. The engine lays each piece out as its own
/// model (field major 3, kind 13 in the model table, LayoutModels; the field's scripts load none of them, its layout file neither): what is
/// laid out and not hidden (+ 0x18 bit 0x8) is what the room shows now. gamedata\attic_looks.txt: "NNN<TAB>line" per model number
/// (M003_NNN.GMD), in the order they are said; a piece with no line is part of the bare room. April 24 against July 26 (live): July adds
/// 071 the TV, 074 the console, 075 a video deck, 090 the wind chime, 139 a poster, 148 a plant, 205 a plush; 210 for 211 (the summer
/// futon) - RE_FINDINGS §147.
/// </summary>
internal static class AtticPieces
{
    private const int Major = 3, Minor = 2, Div = 1;
    private static List<(int Model, string Text)>? _lines;
    private static readonly List<LayoutModels.Laid> _laid = new();
    private static readonly object _lock = new();

    /// <summary>True in the attic.</summary>
    internal static bool Here(int major, int minor, int div) => major == Major && minor == Minor && div == Div;

    /// <summary>The lines of the pieces laid out now, in the file's order; empty when none or the table cannot be read.</summary>
    internal static List<(int Model, string Text)> Present()
    {
        var lines = Lines();
        var shown = new List<(int, string)>();
        if (lines.Count == 0) return shown;
        lock (_lock)
        {
            if (!LayoutModels.TryGet(_laid)) return shown;
            var models = new HashSet<int>();
            foreach (var l in _laid)
                if (l.Major == Major && (l.Flags & HiddenFlag) == 0) models.Add(l.Minor);
            var said = new HashSet<string>();   // two models sharing a line (210 / 220: the summer futon) say it once
            foreach (var line in lines)
                if (models.Contains(line.Model) && said.Add(line.Text)) shown.Add(line);
        }
        return shown;
    }

    /// <summary>True once the room's own models are laid out (any of major 3): on arriving, Joker can move a moment before they are
    /// all there, and the pieces read then would be marked heard unsaid (review, 2026-12-01).</summary>
    internal static bool Ready()
    {
        lock (_lock)
        {
            if (!LayoutModels.TryGet(_laid)) return false;
            foreach (var l in _laid)
                if (l.Major == Major) return true;
            return false;
        }
    }

    /// <summary>The model's "hidden" bit (+ 0x18), as the NPCs' (Field.TryGetLiveNpcs): the café's crossword book and stove carry it.</summary>
    private const ulong HiddenFlag = 0x8;

    private static List<(int Model, string Text)> Lines()
    {
        lock (_lock) return _lines ??= Load();
    }

    private static List<(int Model, string Text)> Load()
    {
        var lines = new List<(int, string)>();
        try
        {
            string path = DataPath("attic_looks.txt", "gamedata");
            if (File.Exists(path))
                foreach (string raw in File.ReadAllLines(path))
                {
                    if (raw.StartsWith('#')) continue;
                    int tab = raw.IndexOf('\t');
                    if (tab > 0 && int.TryParse(raw[..tab], out int model) && raw[(tab + 1)..].Trim() is { Length: > 0 } text) lines.Add((model, DescWords.Say(text)));   // the game's language
                }
            Log($"[AtticPieces] {lines.Count} pieces");
        }
        catch (Exception ex) { LogError($"[AtticPieces] load failed: {ex.GetType().Name}: {ex.Message}"); }
        return lines;
    }
}
