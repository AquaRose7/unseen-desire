using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// OBJECTS by name as Joker walks up to them — "Sofa.", "Pillar.", "Stairs." (Haru, 2026-09-28: "the maps has objects e.g.
/// chairs sofa etc … next to object it'll say sofa"). RE_FINDINGS §64f. The data is the developers' own naming, extracted
/// offline by <c>database\tools\palace_objects.py --write</c> into <c>navmesh\palace_objects.txt</c> ("F151_014 Sofa x0 x1
/// y0 y1 z0 z1", world bounds in cm): the Palace room models' named props (sofa01, chair_B15, f040_005_piller, SpiralStair …)
/// and the field's placed furniture, at body height beside open floor. 5,557 over the 147 Palace fields.
/// Said once when Joker comes within <see cref="Near"/> of one (at his height); forgotten when he is <see cref="Away"/> from it;
/// the same name is not said again within <see cref="SameName"/> of where it was last said (a row of chairs is one "Chair").
/// Movement-caused: queued, never interrupting (SayEventAsync). Runs on ZoneTracker's poll, which gates it (a field, the game in
/// front, Joker free to move). The mod menu's "Say objects nearby" turns it off.
/// </summary>
internal sealed class NearbyObjects
{
    internal const string EnabledKey = "objects_nearby";
    internal readonly record struct Obj(string Name, float X0, float X1, float Y0, float Y1, float Z0, float Z1);

    private const float Near = 100f, Away = 250f, SameName = 500f;   // cm
    private const int MinGapMs = 700;
    private static Dictionary<string, Obj[]>? _all;
    private static readonly object _loadLock = new();

    private string _field = "";
    private readonly HashSet<int> _near = new();
    private string _lastName = "";
    private float _lastX, _lastZ;
    private long _lastSaid;

    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.ObjectsNearby);

    internal void Tick(int major, int minor, float x, float y, float z)
    {
        string key = $"F{major:D3}_{minor:D3}";
        if (key != _field) { _field = key; _near.Clear(); _lastName = ""; }
        if (!Enabled || !For(key, out var objs)) return;

        _near.RemoveWhere(i => Distance(objs[i], x, z) > Away);
        int best = -1; float bestD = Near;
        for (int i = 0; i < objs.Length; i++)
        {
            if (_near.Contains(i)) continue;
            var o = objs[i];
            if (y + 180f < o.Y0 || y - 50f > o.Y1) continue;   // another floor
            float d = Distance(o, x, z);
            if (d < bestD) { bestD = d; best = i; }
        }
        if (best < 0) return;
        _near.Add(best);
        var obj = objs[best];
        long now = Environment.TickCount64;
        bool repeat = obj.Name == _lastName && MathF.Sqrt((x - _lastX) * (x - _lastX) + (z - _lastZ) * (z - _lastZ)) < SameName;
        // the GAME names it already (Leblanc's TV: "Monitor." then "Examine, TV", live 2026-10-18): a spot of the same name within 2 m
        var ps = FieldNavigator.Places;
        if (ps.Major == major && ps.Minor == minor && ps.Spots.Any(p => string.Equals(p.Name, obj.Name, StringComparison.OrdinalIgnoreCase)
                && Distance(obj, p.X, p.Z) < 200f)) return;
        if (repeat || now - _lastSaid < MinGapMs) return;
        (_lastName, _lastX, _lastZ, _lastSaid) = (obj.Name, x, z, now);
        Speech.SayEventAsync(NavNames.Say(obj.Name) + ".");   // the file's English names: the mod's own said in the language (the rest, a known gap)
    }

    /// <summary>From Joker to the object's footprint (0 inside it).</summary>
    private static float Distance(Obj o, float x, float z)
    {
        float dx = MathF.Max(0f, MathF.Max(o.X0 - x, x - o.X1)), dz = MathF.Max(0f, MathF.Max(o.Z0 - z, z - o.Z1));
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    internal static bool For(string field, out Obj[] objs)
    {
        lock (_loadLock)
        {
            if (_all == null)
            {
                _all = new();
                string path = Path.Combine(ModDir, "navmesh", "palace_objects.txt");
                try
                {
                    if (!File.Exists(path)) Log("[Objects] navmesh\\palace_objects.txt missing — no object names");
                    else
                    {
                        var lists = new Dictionary<string, List<Obj>>();
                        foreach (var line in File.ReadLines(path))
                        {
                            var p = line.Split(' ');
                            if (p.Length < 8) continue;
                            float F(int i) => float.Parse(p[i], System.Globalization.CultureInfo.InvariantCulture);
                            if (!lists.TryGetValue(p[0], out var l)) lists[p[0]] = l = new();
                            l.Add(new Obj(p[1].Replace('_', ' '), F(2), F(3), F(4), F(5), F(6), F(7)));
                        }
                        foreach (var kv in lists) _all[kv.Key] = kv.Value.ToArray();
                        Log($"[Objects] {lists.Sum(l => l.Value.Count)} named objects in {lists.Count} Palace fields");
                    }
                }
                catch (Exception ex) { LogError($"[Objects] palace_objects.txt: {ex.Message}"); }
            }
            return _all.TryGetValue(field, out objs!) && objs.Length > 0;
        }
    }
}
