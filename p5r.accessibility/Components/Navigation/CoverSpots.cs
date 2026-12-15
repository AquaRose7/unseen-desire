using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>A Palace field division's HIDING SPOTS (covers, <see cref="CoverParse"/>; RE_FINDINGS §70) from the extracted
/// <c>FIELD\DATA\Fmmm_nnn_DD.FBN</c>, cached per division (as <see cref="ChestSpots"/>); any thread.</summary>
internal static class CoverSpots
{
    private static readonly object _lock = new();
    private static (int, int, int) _key = (-1, -1, -1);
    private static IReadOnlyList<CoverParse.Cover> _covers = Array.Empty<CoverParse.Cover>();

    internal static IReadOnlyList<CoverParse.Cover> For(int major, int minor, int div)
    {
        lock (_lock)
        {
            if (_key != (major, minor, div))
            {
                try
                {
                    string fbn = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "DATA", $"F{major:D3}_{minor:D3}_{div:D2}.FBN");
                    var all = Field.IsMetaverse(major) && File.Exists(fbn) ? CoverParse.Parse(File.ReadAllBytes(fbn)) : new List<CoverParse.Cover>();
                    var doors = FieldTargets.PalaceDoors(major, minor);
                    _covers = all.Where(c => !CoverParse.ByDoor(c, doors)).ToList();
                    Log($"[Covers] F{major:D3}_{minor:D3}_{div:D2}: {_covers.Count} hiding spots ({all.Count - _covers.Count} beside doors left out)");
                }
                catch (Exception ex) { LogError($"[Covers] F{major:D3}_{minor:D3}: {ex.GetType().Name}: {ex.Message}"); _covers = Array.Empty<CoverParse.Cover>(); }
                _key = (major, minor, div);
            }
            return _covers;
        }
    }
}
