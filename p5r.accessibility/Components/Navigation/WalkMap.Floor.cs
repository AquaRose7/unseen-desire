using System.Numerics;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// MEMENTOS FLOORS (RE_FINDINGS §101b; Haru, 2026-10-23: "the navagation doesn't work at all here"). A Mementos floor is
/// laid out anew on every visit from its area's track pieces, so no shipped file can hold its map. The pieces the game placed
/// (<c>Native\FloorParts</c>: each tile's model, quarter turns and position — y too, a floor climbs and falls) are published
/// whole as <see cref="LiveFloor"/> by MovingCollision's thread, and the map is ASSEMBLED from the shipped tile collision
/// (<c>navmesh\F09N_nnn.tri</c>, each centred on its own origin): turned x' = x cos + z sin, z' = −x sin + z cos (the room
/// grid's sense, dungeon_map.py) and moved to the piece's position. The next floor (a new layout under the same field id)
/// builds a new map. walktest sets it from a record file (WT_FLOOR; <c>frida\map_parts.py --record</c>).
/// </summary>
internal sealed partial class WalkMap
{
    /// <summary>One placed track piece: its tile model (F091_203 = 91, 203), quarter turns, position.</summary>
    internal readonly record struct FloorPart(int ModelMajor, int ModelMinor, int Turns, float X, float Y, float Z);

    /// <summary>A floor's pieces for a field, with a key that changes with the layout.</summary>
    internal sealed record FloorSet(int Major, int Minor, IReadOnlyList<FloorPart> Parts, string Key);
    internal static volatile FloorSet LiveFloor = new(-1, -1, Array.Empty<FloorPart>(), "");

    /// <summary>The fields whose map is assembled from the live pieces: Mementos (majors 190–199).</summary>
    internal static bool IsAssembled(int major) => major is >= 190 and < 200;

    internal static string FloorKey(IReadOnlyList<FloorPart> parts)
        => string.Join(";", parts.Select(p => $"{p.ModelMajor}_{p.ModelMinor}:{p.Turns}@{p.X:F0},{p.Y:F0},{p.Z:F0}"));

    private static readonly Dictionary<(int, int), Vector3[]?> _tiles = new();   // under _cacheLock (For → Load)

    /// <summary>The floor's triangles (3 corners each): every piece's tile, turned and placed; the pieces with no tile file
    /// are named in <paramref name="missing"/>.</summary>
    private static Vector3[] FloorTris(FloorSet floor, out string missing)
    {
        var all = new List<Vector3>();
        var miss = new List<string>();
        foreach (var p in floor.Parts)
        {
            if (!_tiles.TryGetValue((p.ModelMajor, p.ModelMinor), out var tile))
                _tiles[(p.ModelMajor, p.ModelMinor)] = tile = ReadTri(Path.Combine(ModDir, "navmesh", $"F{p.ModelMajor:D3}_{p.ModelMinor:D3}.tri"));
            if (tile == null) { miss.Add($"F{p.ModelMajor:D3}_{p.ModelMinor:D3}"); continue; }
            foreach (var v in tile) all.Add(Place(v, p));
        }
        missing = string.Join(", ", miss.Distinct());
        return all.ToArray();
    }

    /// <summary>A tile's corner where the game put the piece: its quarter turns about the vertical, then its position.</summary>
    internal static Vector3 Place(Vector3 v, FloorPart p)
    {
        (int c, int s) = (p.Turns & 3) switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
        return new Vector3(v.X * c + v.Z * s + p.X, v.Y + p.Y, -v.X * s + v.Z * c + p.Z);
    }

    /// <summary>A <c>.tri</c> file's corners (P5NV, u32 triangle count, 9 floats each); null when missing or not one.</summary>
    private static Vector3[]? ReadTri(string path)
    {
        if (!File.Exists(path)) return null;
        byte[] d = File.ReadAllBytes(path);
        if (d.Length < 8 || d[0] != 'P' || d[1] != '5' || d[2] != 'N' || d[3] != 'V') return null;
        int count = BitConverter.ToInt32(d, 4);
        if (count <= 0 || d.Length < 8 + count * 36) return null;
        var tris = new Vector3[count * 3];
        for (int i = 0; i < count * 3; i++)
            tris[i] = new Vector3(BitConverter.ToSingle(d, 8 + i * 12), BitConverter.ToSingle(d, 12 + i * 12), BitConverter.ToSingle(d, 16 + i * 12));
        return tris;
    }

    /// <summary>A floor record (<c>frida\map_parts.py --record</c>: "cell F091_203 turns x y z" lines, # comments) as a floor
    /// of field <paramref name="major"/>_<paramref name="minor"/> — walktest's input.</summary>
    internal static FloorSet ReadFloorRecord(int major, int minor, string path)
    {
        var parts = new List<FloorPart>();
        foreach (var raw in File.ReadAllLines(path))
        {
            var f = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 6 || f[0].StartsWith('#') || f[1].Length != 8) continue;
            parts.Add(new FloorPart(int.Parse(f[1][1..4]), int.Parse(f[1][5..8]), int.Parse(f[2]),
                float.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(f[4], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(f[5], System.Globalization.CultureInfo.InvariantCulture)));
        }
        return new FloorSet(major, minor, parts, FloorKey(parts));
    }
}
