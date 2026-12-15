using System.Numerics;
using p5r.accessibility.Components.Describe;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE PAINTINGS ONE WALKS INTO (a player's report, an Arabic player via Haru, 2026-11-28: "Painting 1, 2 ..." told him nothing). Madarame's gallery
/// (153_7) is a wall of paintings: each a floor of its own in the walk map, its walk-in triggers moving the party into the next. Which painting a
/// trigger stands in is the game's own word, its procedure's name (D2_07_DESERT_PCT_00 ...: navmesh\painting_names.txt, tools\painting_names.py), so a
/// painting is the walk-map ISLAND of its triggers. Haru's ruling: a painting is named in the pathfinder only after the player has been in it - the
/// rows into it say "Painting" until then, "Clouds painting" after (FieldNavigator.SpotName); its description is said once on stepping in
/// (painting_looks.txt, the Place descriptions setting). Being in one is kept in mod_settings.json (<see cref="SeenKey"/>).
/// </summary>
internal static class PaintingNames
{
    internal const string SeenKey = "paintings_seen";
    private static readonly object _lock = new();
    private static List<(string Stem, int Hit, string Name, Vector3 At)>? _table;
    private static HashSet<string>? _seen;
    private static LookTable? _looks;
    private static string _here = "";

    private static string Stem(int major, int minor, int div) => $"F{major:D3}_{minor:D3}_{div:D2}";
    private static string Key(int major, int minor, string name) => $"{major:D3}_{minor:D3}:{name}";

    private static List<(string Stem, int Hit, string Name, Vector3 At)> Table()
    {
        if (_table != null) return _table;
        var rows = new List<(string, int, string, Vector3)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "painting_names.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    if (line.StartsWith('#')) continue;
                    var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 6 || !int.TryParse(p[1], out int hit)) continue;
                    var ic = System.Globalization.CultureInfo.InvariantCulture;
                    if (!float.TryParse(p[3], System.Globalization.NumberStyles.Float, ic, out float x) || !float.TryParse(p[4], System.Globalization.NumberStyles.Float, ic, out float y)
                        || !float.TryParse(p[5], System.Globalization.NumberStyles.Float, ic, out float z)) continue;
                    rows.Add((p[0], hit, p[2], new Vector3(x, y, z)));
                }
        }
        catch (Exception ex) { LogError($"[Paintings] painting_names.txt: {ex.Message}"); }
        return _table = rows;
    }

    /// <summary>The field has paintings one walks into.</summary>
    internal static bool Here(int major, int minor, int div) => Table().Any(r => r.Stem == Stem(major, minor, div));

    /// <summary>The painting whose floor holds <paramref name="p"/>, or null (none, or two paintings on one island: no name). Asked afresh each time: the
    /// walk map renumbers its islands when it changes (<see cref="WalkMap.SameIsland"/>).</summary>
    internal static string? At(int major, int minor, int div, WalkMap map, Vector3 p)
    {
        string stem = Stem(major, minor, div);
        string? found = null;
        foreach (var r in Table().Where(r => r.Stem == stem))
        {
            if (!map.SameIsland(p, r.At, IslandReachCm)) continue;
            if (found != null && found != r.Name) return null;
            found = r.Name;
        }
        return found;
    }
    private const float IslandReachCm = 100f;

    /// <summary>Has the player been in this painting?</summary>
    internal static bool Seen(int major, int minor, string name)
    {
        lock (_lock)
        {
            _seen ??= new HashSet<string>(ModSettings.GetStrings(SeenKey));
            return _seen.Contains(Key(major, minor, name));
        }
    }

    /// <summary>One poll (ZoneTracker, in the Metaverse): Joker at (x, y, z). Stepping into a painting for the first time names it in the pathfinder and
    /// says its look (the Place descriptions setting decides how often).</summary>
    internal static void Observe(int major, int minor, int div, float x, float y, float z)
    {
        if (!Here(major, minor, div)) { _here = ""; return; }
        var map = WalkMap.For(major, minor);
        if (map == null) return;
        string? name = At(major, minor, div, map, new Vector3(x, y, z));
        if ((name ?? "") == _here) return;
        _here = name ?? "";
        if (name == null) return;
        bool first;
        lock (_lock)
        {
            _seen ??= new HashSet<string>(ModSettings.GetStrings(SeenKey));
            first = _seen.Add(Key(major, minor, name));
            if (first) ModSettings.SetStrings(SeenKey, _seen);
        }
        if (first) { Log($"[Paintings] {Key(major, minor, name)}: entered for the first time"); FieldNavigator.RequestRecompose(); }
        _looks ??= LookFile.Load("painting_looks.txt", "[PaintingLooks]");
        if (_looks.Get(Key(major, minor, name)) is { } look && PlaceDescriptions.Auto.Take("painting:" + Key(major, minor, name))) Speech.SayEventAsync(look);
    }
}
