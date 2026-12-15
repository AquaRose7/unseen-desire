using p5r.accessibility.Native;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// MEMENTOS: the piece of track Joker walks or drives onto, said as he enters it — slash's line, its shape and what lies on it
/// ("Straight: east, west." / "Bend: east, south. Flower, Shadow, Chained door south."; Haru, 2026-10-24: "whenever you enter a new mementos turn it
/// read like strate from east to west so you can hear it when you enter and with /"). The floor's start piece is said once he
/// can move, after the area's name. Queued, never interrupting; again on every entry (coming back says it again); only once the
/// tracker has the piece explored (the line of an unexplored piece is "Unexplored."). The same gates as the rooms' lines: the mod
/// menu's "Describe rooms and corridors", quiet while a P route or an auto-walk runs. Runs on ZoneTracker's poll (its gates apply).
/// </summary>
internal sealed class PieceGuide
{
    // cm past a piece's edge before Joker counts as on it: a car stopped on the line between two pieces said both by turns
    private const float InsideCm = 150f;
    private string _floor = "";
    private int _piece = -1;

    internal void Tick(WalkMap map, int major, int minor)
    {
        if (MementosFloor.For(major, minor) is not { } s) return;
        if (s.FloorKey != _floor) { _floor = s.FloorKey; _piece = -1; }
        if (!Field.TryGetDungeonPosition(out float x, out _, out float z)) return;
        int i = MementosFloor.PieceAt(s.Pieces, s.Half - InsideCm, x, z);
        if (i < 0 || i == _piece || !s.Explored.Contains(i)) return;
        _piece = i;
        if (!RoomGuide.Enabled || FieldNavigator.Guiding || FieldNavigator.AutoWalking) return;
        Speech.SayEventAsync(MementosFloor.PieceLine(map, s, i, you: false));
    }
}
