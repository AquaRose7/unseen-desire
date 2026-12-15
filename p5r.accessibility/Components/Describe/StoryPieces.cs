using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// THE STORY'S PIECES IN THE CITY (phase 3; Haru, 2026-12-01: "as well as the docerations themself"): models the engine lays out at RUN
/// TIME from the story's state (kind 13, + 0x18 flag 0x40, as the attic's; 0x8 hidden), found by frida\runtime_pieces_watch.py walking the
/// city - the Velvet Room's door (M100_001) on Central Street and in Kichijoji on April 24 (the last area's pieces stay loaded with
/// 0x41 / 0x43 a while: PieceFlags). gamedata\piece_looks.txt: <c>*+MAJ_MIN</c> (anywhere in the real
/// world) or <c>MMM_NNN+MAJ_MIN</c> (one area). Said after the place's line on arrival, each piece once by the "Place descriptions" setting
/// (a piece new to an area heard alone on a later visit, the attic's way), and on Y. The attic keeps its own reader (AtticPieces).
/// </summary>
internal static class StoryPieces
{
    private static LookTable? _table;
    private static readonly List<LayoutModels.Laid> _laid = new();
    private static readonly object _lock = new();

    private static LookTable Table => _table ??= LookFile.Load("piece_looks.txt", "[StoryPieces]");

    /// <summary>The pieces laid out in this area now that have a line, in the order the table lists them - (heard-mark key, text); empty
    /// in the Metaverse, when none, or when the models cannot be read.</summary>
    internal static List<(string Key, string Text)> Present(int major, int minor)
    {
        var shown = new List<(string, string)>();
        if (major >= 100) return shown;
        lock (_lock)
        {
            if (!LayoutModels.TryGet(_laid)) return shown;
            var said = new HashSet<string>();
            foreach (var l in _laid)
                if (PieceFlags.Shown(l.Flags) && Table.Piece(major, minor, l.Major, l.Minor) is { } piece
                    && said.Add(piece.Key))
                    shown.Add(piece);
        }
        return shown;
    }
}
