using System.Numerics;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// MEMENTOS, on its own thread a few times a second (free reads; nothing here speaks):
///   - the floor's placed pieces (<see cref="FloorParts"/>, RE_FINDINGS §101b), published as <see cref="WalkMap.LiveFloor"/> once
///     two reads in a row agree AND every piece stands in its own place — a floor being laid out holds its pieces at the
///     origin for a while (191_1, 2026-10-23: 8, then 18 pieces all at (0, 0, 0), each read twice alike); WalkMap assembles the
///     map from them;
///   - which pieces Joker has been on (only while he can move: during the load his position is the last field's — a piece far
///     away was marked, 2026-10-23), the floor's pickups and their state, the chained gates, the car — published as
///     <see cref="MementosFloor.Now"/> (what the scanner and the item sound read). A new layout starts it all afresh.
/// A pickup's state is its own model's (bucket 13, at its position): a chest M390_*, an item M091_200, a flower M091_203, a stamp
/// podium M091_202 (Aiyatsbus 2026-10-23: the same M091 models as in Qimranut — no other area's M09N_2xx ships);
/// animation 0 = still there, 2 = taken (live: the Life Stone's model went 0 → 2 as the car drove through it). A gate M190_201:
/// 0 (or -1, one never played yet: the far ones on a new floor) = chained shut, 2 = opened (Examine lifted it); each area
/// has its own gate model, M190_201 … M190_209. Jose's stand
/// M091_051 when he is on the floor (his own model M500_032 stood 0.8 m from it).
/// A gate OPENED here (seen shut, then lifted) explores the room behind it at once, as the game's map shows it — the piece past
/// the gate and the room tiles joined to it (F091_160 / F091_161, a 2 × 2 dead end with the chests): Haru, 2026-10-25, Aiyatsbus
/// Area 5, "I opened a door here and the map marked it as explored but the mod needs me to walk a litle". The map shows no other
/// piece before Joker is on it (an open end beside a driven junction stayed blank).
/// </summary>
internal sealed class MementosTracker
{
    private const int PollMs = 300;
    private const float InCarCm = 150f;       // cm: the dungeon player position this close to the car = Joker drives it
    private const float ModelMatch = 100f;    // cm: the model standing on a pickup's spot is that pickup's
    private const int CarModel = 100, CarBucket = 2, LaidBucket = 13, ChestModel = 390, RoadModel = 91, GateMajor = 190;
    // the chained doors: one model per area, M190_201 (Qimranut) … M190_209 — all "chain" + "atari_door" (Aiyatsbus's
    // M190_202 were missed: Haru, 2026-10-23, "the doors in mementos still doesn't have sounds")
    private const int GateFirst = 201, GateLast = 209;
    private const int ItemMinor = 200, StampMinor = 202, FlowerMinor = 203, JoseStand = 51, WeakWall = 100;
    private const int RoomMinor = 160, RoomDoorMinor = 161;   // the room tiles behind a chained gate
    private const float GateReach = 300f;                     // cm past half a piece: the pieces a gate stands between
    private const uint RealWall = 0x180000;

    private readonly List<WalkMap.FloorPart> _parts = new();
    private string _seenFloor = "";
    private string _key = "";
    private readonly HashSet<int> _explored = new();
    private readonly HashSet<(int, int)> _shutGates = new(), _openedGates = new();   // gate spots (m) seen shut / opened here
    private float _half = 1600f;
    private readonly List<(float X, float Y, float Z)> _pickups = new();
    private readonly List<ModelTable.Placed> _models = new();

    internal MementosTracker()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.MementosTracker" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Mementos] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(5000); }
        }
    }

    private void Tick()
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out _) || !WalkMap.IsAssembled(major)) return;
        PublishFloor(major, minor);
        var floor = WalkMap.LiveFloor;
        if (floor.Major != major || floor.Minor != minor || floor.Parts.Count == 0) return;
        if (floor.Key != _key)
        {
            (_key, _half) = (floor.Key, MementosFloor.HalfOf(floor.Parts));
            _explored.Clear();
            _shutGates.Clear();
            _openedGates.Clear();
        }
        if (!Field.JokerCanMove() || !Field.TryGetDungeonPosition(out float x, out float y, out float z)) return;

        int here = MementosFloor.PieceAt(floor.Parts, _half, x, z);
        if (here >= 0 && _explored.Add(here))
        {
            var p = floor.Parts[here];
            LogDebug($"[Mementos] on piece {here} (F{p.ModelMajor:D3}_{p.ModelMinor:D3} at {p.X:F0}, {p.Z:F0}): {_explored.Count} of {floor.Parts.Count} explored");
        }

        // the pickups, each with the model on its spot: a chest, an item, a flower or a stamp podium, and its state (animation
        // 2 = taken / opened); a pickup with none of them on it is left out (silence beats a wrong entry); the chained gates; Jose
        if (!FloorPickups.TryGet(_pickups)) _pickups.Clear();
        if (!ModelTable.TryFind(LaidBucket, -1, _models)) _models.Clear();
        var pickups = new List<MementosFloor.Pickup>();
        foreach (var p in _pickups)
        {
            var on = _models.Where(m => KindOf(m) != null
                                        && (m.X - p.X) * (m.X - p.X) + (m.Z - p.Z) * (m.Z - p.Z) <= ModelMatch * ModelMatch).ToList();
            if (on.Count == 1) pickups.Add(new MementosFloor.Pickup(p.X, p.Y, p.Z, KindOf(on[0])!.Value, on[0].Anim > 0));
        }
        var gates = _models.Where(m => m.Major == GateMajor && m.Minor is >= GateFirst and <= GateLast && m.Anim <= 0).Select(m => new Vector3(m.X, m.Y, m.Z)).ToList();
        foreach (var g in _models.Where(m => m.Major == GateMajor && m.Minor is >= GateFirst and <= GateLast))
        {
            var spot = ((int)MathF.Round(g.X / 100f), (int)MathF.Round(g.Z / 100f));
            if (g.Anim <= 0) { _shutGates.Add(spot); continue; }
            // the gate seen shut here — within 2 m, should the model shift as it lifts (the review, 2026-10-25)
            var seen = _shutGates.Where(k => Math.Abs(k.Item1 - spot.Item1) <= 2 && Math.Abs(k.Item2 - spot.Item2) <= 2).ToList();
            if (seen.Count > 0 && seen.All(k => _openedGates.Add(k))) ExploreBehind(floor.Parts, g.X, g.Z);
        }
        Vector3? jose = _models.Where(m => m.Major == RoadModel && m.Minor == JoseStand).Select(m => (Vector3?)new Vector3(m.X, m.Y, m.Z)).FirstOrDefault();
        // The WEAK WALLS that really block the road: M091_100 stands at EVERY dead end's mouth and the car drives through most of
        // them (Haru, 2026-10-24: "fake doors … where there is no door"); a real one has Flags 0x180000 from the floor's load on
        // (0x180001; 0x8180001 once the floor is set up after its first battle) — "Break Wall" (check kind 4 id 63) breaks it,
        // then it plays animation 2 (both seen live; RE_FINDINGS §101g)
        var walls = _models.Where(m => m.Major == RoadModel && m.Minor == WeakWall && (m.Flags & RealWall) != 0 && m.Anim != 2)
                           .Select(m => new Vector3(m.X, m.Y, m.Z)).ToList();

        // the car, and whether Joker is in it
        Vector3? car = null; bool inCar = false;
        if (ModelTable.TryFind(CarBucket, CarModel, _models) && _models.Count == 1)
        {
            car = new Vector3(_models[0].X, _models[0].Y, _models[0].Z);
            // in it = the car stands where the dungeon code's player is (Joker's own model rides along inside, so the scanner's
            // handle may stay his: "Car, here, 0.0 meters" was listed from the driver's seat, 2026-10-23)
            inCar = (car.Value.X - x) * (car.Value.X - x) + (car.Value.Z - z) * (car.Value.Z - z) <= InCarCm * InCarCm;
        }

        MementosFloor.Now = new MementosFloor.State(major, minor, _key, floor.Parts, new HashSet<int>(_explored),
            pickups, gates, car, inCar, _half, jose, walls);
    }

    /// <summary>A gate just opened at (x, z): the pieces it stands between not explored yet, and the room tiles joined to them.</summary>
    private void ExploreBehind(IReadOnlyList<WalkMap.FloorPart> parts, float x, float z)
    {
        var todo = new Queue<int>();
        for (int i = 0; i < parts.Count; i++)
            if (!_explored.Contains(i) && MathF.Abs(parts[i].X - x) <= _half + GateReach && MathF.Abs(parts[i].Z - z) <= _half + GateReach
                && MathF.Min(MathF.Abs(parts[i].X - x), MathF.Abs(parts[i].Z - z)) <= GateReach)
                todo.Enqueue(i);
        var added = new List<int>();
        while (todo.Count > 0)
        {
            int i = todo.Dequeue();
            if (!_explored.Add(i)) continue;
            added.Add(i);
            for (int j = 0; j < parts.Count; j++)
            {
                var (p, q) = (parts[i], parts[j]);
                float dx = MathF.Abs(p.X - q.X), dz = MathF.Abs(p.Z - q.Z);
                bool beside = (dx < 50f && MathF.Abs(dz - 2 * _half) < 50f) || (dz < 50f && MathF.Abs(dx - 2 * _half) < 50f);
                if (beside && q.ModelMajor == RoadModel && q.ModelMinor is RoomMinor or RoomDoorMinor && !_explored.Contains(j)) todo.Enqueue(j);
            }
        }
        if (added.Count > 0)
            LogDebug($"[Mementos] gate opened at ({x:F0}, {z:F0}): pieces {string.Join(", ", added)} explored, {_explored.Count} of {parts.Count}");
    }

    private static MementosFloor.PickupKind? KindOf(ModelTable.Placed m) => m.Major == ChestModel ? MementosFloor.PickupKind.Chest
        : m.Major != RoadModel ? null
        : m.Minor switch
        {
            ItemMinor => MementosFloor.PickupKind.Item,
            FlowerMinor => MementosFloor.PickupKind.Flower,
            StampMinor => MementosFloor.PickupKind.Stamp,
            _ => null,
        };

    private void PublishFloor(int major, int minor)
    {
        if (!FloorParts.TryGet(_parts) || _parts.Count == 0) return;
        string key = WalkMap.FloorKey(_parts);
        var last = WalkMap.LiveFloor;
        if (last.Major == major && last.Minor == minor && last.Key == key) return;
        if (key != _seenFloor) { _seenFloor = key; return; }
        if (_parts.Select(p => (MathF.Round(p.X), MathF.Round(p.Z))).Distinct().Count() < _parts.Count) return;
        WalkMap.LiveFloor = new(major, minor, _parts.ToList(), key);
        // the whole layout, so a floor heard in the game can be assembled again offline (walktest WT_FLOOR)
        Log($"[Floor] field {major}_{minor}: {_parts.Count} pieces | " + string.Join("; ", _parts.Select(p =>
            $"F{p.ModelMajor:D3}_{p.ModelMinor:D3} {p.Turns} {p.X:F0} {p.Y:F0} {p.Z:F0}")));
    }
}
