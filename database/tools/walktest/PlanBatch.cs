using System.Globalization;
using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --plan-batch <file> : many --plan runs in one process, one per line "major minor x y z tx ty tz [label]" ('#' = a comment).
// y "?" = from every open floor under (x, z) - a play log's StickWalk lines give x and z only. The edges as --plan has them (the field's climbs
// and jumps, WT_LASERS' beam steps for its field, the warps, the Grappling Hooks). Prints one line per start: PLAN (its actions) or NO PLAN,
// with the start's and the goal's islands.
internal static class PlanBatch
{
    internal static void Run(string[] a)
    {
        var rows = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")).Select(l => l.Split(' '))
            .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var line in File.ReadLines(a[2]))
        {
            var p = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 8 || p[0].StartsWith('#')) continue;
            int major = int.Parse(p[0]), minor = int.Parse(p[1]);
            string label = string.Join(' ', p.Skip(8));
            if (WalkMap.For(major, minor) is not { } map) { Console.WriteLine($"{major}_{minor} {label}: no walk map"); continue; }
            var edges = Plan.Edges(rows.GetValueOrDefault($"F{major:D3}_{minor:D3}") ?? new()).Concat(Lasers.Steps(major, minor))
                .Concat(Plan.Warps(a[0], major, minor)).Concat(DoorReach.Grapples(major, minor, map)).Concat(Extra()).ToList();
            float x = F(p[2]), z = F(p[4]);
            var goal = new Vector3(F(p[5]), F(p[6]), F(p[7]));
            var heights = p[3] == "?" ? map.OpenPointsAt(x, z, -100000f, 100000f).Select(v => v.Y).ToList() : new List<float> { F(p[3]) };
            if (heights.Count == 0) Console.WriteLine($"{major}_{minor} {label} from ({x:F0}, ?, {z:F0}): no open floor under it");
            foreach (float y in heights)
            {
                var from = new Vector3(x, y, z);
                var plan = RoutePlanner.Plan(map, from, goal, edges);
                string what = plan == null ? "NO PLAN" : Words(plan);
                // the list's second aim (FieldNavigator.TriggerGoal, as P and Backspace aim): no plan to the thing itself - to a place to stand in the
                // game's trigger nearest it (a prompt, at its level, within 3.5 m), when Joker cannot stand in that trigger from here
                if (plan == null)
                {
                    // a DOOR row (the label starts with "door") with no trigger of its own: the ring before it (ZoneOf's DoorRingCm)
                    var maybe = Trigger(major, minor, goal) ?? (label.StartsWith("door") ? PromptZone.Around(goal.X, goal.Z, 150f) : (PromptZone?)null);
                    if (maybe is { } wideZone && map.StandAnywhere(wideZone, goal.Y, widest: true, near: new(goal.X, goal.Z)) is { } wide)   // the mod's GoToEntry
                        what += $"; the teleport's landing ({wide.X:F0}, {wide.Y:F0}, {wide.Z:F0})";
                    if (maybe is not { } zone)
                        what += "; no trigger near it";
                    else if (map.StandIn(zone, from, goal.Y) is { } inIt) what += $"; its trigger stands from here at ({inIt.X:F0}, {inIt.Z:F0})";
                    else if (map.StandAnywhere(zone, goal.Y) is not { } stand) what += $"; its trigger (centre {zone.Centre.X:F0}, {zone.Centre.Y:F0}) has no place to stand";
                    else what += $"; to its trigger ({stand.X:F0}, {stand.Y:F0}, {stand.Z:F0}): " + (RoutePlanner.Plan(map, from, stand, edges) is { } toStand ? Words(toStand) : "NO PLAN");
                }
                Console.WriteLine($"{major}_{minor} {label} from ({x:F0}, {y:F0}, {z:F0}) island {map.IslandOf(from, 200f)} -> goal island {map.IslandOf(goal)}: {what}");
            }
        }
    }

    /// <summary>walktest &lt;dir&gt; --door-aim [filter]: every Palace field's doors (palace_actions.txt rows 16), from each entrance: a plan to the door's own
    /// point, and where there is none, to a place in its trigger (its hit's zone, else the 1.5 m ring) as the list now aims (FieldNavigator.TriggerGoal).
    /// Prints the doors the trigger aim gains; the totals at the end. The static walk map, no moving parts, no lasers.</summary>
    internal static void DoorAim(string[] a)
    {
        string filter = a.Length > 2 ? a[2] : "F15";
        var rows = File.ReadLines(Path.Combine(a[0], "navmesh", "palace_actions.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        var entrances = File.ReadAllLines(Path.Combine(a[0], "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
            .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(F(p[1]), F(p[2]), F(p[3]))).ToList());
        int pairs = 0, raw = 0, gained = 0, none = 0;
        foreach (var (name, fieldRows) in rows.OrderBy(k => k.Key))
        {
            if (!name.StartsWith(filter) || !entrances.TryGetValue(name, out var ents)) continue;
            int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
            if (WalkMap.For(major, minor) is not { } map) continue;
            var edges = Plan.Edges(fieldRows).Concat(Plan.Warps(a[0], major, minor)).Concat(DoorReach.Grapples(major, minor, map)).ToList();
            foreach (var d in fieldRows.Where(r => r[1] == "16"))
            {
                var door = new Vector3(F(d[2]), F(d[3]), F(d[4]));
                foreach (var from in ents)
                {
                    pairs++;
                    if (RoutePlanner.Plan(map, from, door, edges) != null) { raw++; continue; }
                    var zone = Trigger(major, minor, door) ?? PromptZone.Around(door.X, door.Z, 150f);
                    if (map.StandIn(zone, from, door.Y) == null && map.StandAnywhere(zone, door.Y) is { } stand && RoutePlanner.Plan(map, from, stand, edges) is { } plan)
                    {
                        gained++;
                        Console.WriteLine($"{name} door ({door.X:F0}, {door.Y:F0}, {door.Z:F0}) from ({from.X:F0}, {from.Y:F0}, {from.Z:F0}): {Words(plan)} to ({stand.X:F0}, {stand.Z:F0})");
                    }
                    else none++;
                }
            }
        }
        Console.WriteLine($"TOTAL {pairs} entrance-door pairs: {raw} planned to the door, {gained} gained by its trigger, {none} with neither");
    }

    /// <summary>WT_EXTRA_EDGES="Climb x y z tx ty tz; ...": steps to try that the data does not hold yet (a trigger-list climb's landing).</summary>
    private static IEnumerable<RoutePlanner.Edge> Extra()
    {
        foreach (var part in (Environment.GetEnvironmentVariable("WT_EXTRA_EDGES") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var f = part.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length == 7) yield return new RoutePlanner.Edge(f[0], new(F(f[1]), F(f[2]), F(f[3])), new(F(f[4]), F(f[5]), F(f[6])));
        }
    }

    private static string Words(List<RoutePlanner.Step> plan)
        => plan.Count == 1 ? "walk" : "PLAN via " + string.Join(", ", plan.Where(s => s.Action != null).Select(s => s.Action));

    /// <summary>The field's trigger with a prompt nearest <paramref name="goal"/>: its zone centre within 3.5 m, its floor within 2 m (FieldNavigator.ZoneOf's
    /// door rule, read from the files - the mod reads the live hit records).</summary>
    private static PromptZone? Trigger(int major, int minor, Vector3 goal)
    {
        string stem = $"F{major:D3}_{minor:D3}_00", fbn = Path.Combine(ZoneMode.Data, "DATA", stem + ".FBN"), htb = Path.Combine(ZoneMode.Data, "HIT", stem + ".HTB");
        if (!File.Exists(fbn) || !File.Exists(htb)) return null;
        var triggers = ZoneMode.Block(File.ReadAllBytes(fbn), 1, 0x64);
        var hits = ZoneMode.Block(File.ReadAllBytes(htb), 5, 0x3C);
        PromptZone? best = null;
        float bestOff = 350f;
        for (int i = 0; i < Math.Min(triggers.Count, hits.Count); i++)
        {
            if (hits[i][0x19] == 0) continue;
            var zone = ZoneMode.ZoneOf(triggers[i]);
            float y = System.Buffers.Binary.BinaryPrimitives.ReadSingleBigEndian(triggers[i].AsSpan(0x0C));
            float off = Vector2.Distance(zone.Centre, new(goal.X, goal.Z));
            if (zone.HasArea && MathF.Abs(y - goal.Y) < 200f && off < bestOff) { best = zone; bestOff = off; }
        }
        return best;
    }

    private static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
}
