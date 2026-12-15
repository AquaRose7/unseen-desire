using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --rooms 151 3 x y z [radius]  : the ROOMS of the island at a point (WalkMap.Rooms.cs) — shape numbers, ways
//                                                out, and the line RoomRules says there
// walktest <dir> --rooms-stats [filter]        : per Palace field: rooms, shapes, how many DOORS the cut separates (a door's
//                                                two sides 1.2 m out in different rooms / passage), build time
// WT_ROOMCORE=<cm> overrides WalkMap.RoomCoreCm (the core clearance) to compare settings; WT_LINES=1 (with --rooms-stats)
// prints every room's line from its floor (diff old and new rules).
internal static class RoomsMode
{
    private static void Settings()
    {
        if (Environment.GetEnvironmentVariable("WT_ROOMCORE") is { } c) WalkMap.RoomCoreCm = float.Parse(c);
        if (Environment.GetEnvironmentVariable("WT_HOLE") is { } h) WalkMap.HoleReachCm = float.Parse(h);
    }

    private static List<(Vector3 At, float NX, float NZ, string Name)> Doors(string dir, int major, int minor)
        => File.ReadAllLines(Path.Combine(dir, "navmesh", "palace_actions.txt")).Select(l => l.Split(' '))
               .Where(p => p[0] == $"F{major:D3}_{minor:D3}" && p[1] == "16")
               .Select(p => (new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4])), float.Parse(p[6]), float.Parse(p[7]),
                             p.Length > 9 ? $"Door to {p[8]}_{p[9]}" : "Door")).ToList();

    private static List<(Vector3 At, bool Up)> Stairs(WalkMap map, Vector3 at)
    {
        var sm = map.Streets(at, false, Array.Empty<WalkMap.Landmark>());
        if (sm == null) return new();
        var h = sm.Regions.ToDictionary(r => r.Id, r => map.AverageHeight(r));
        return CorridorRules.StairSpots(map, sm, r => h[r.Id]).Select(s => (s.At, s.Up)).ToList();
    }

    internal static void Run(string[] a)
    {
        Settings();
        int major = int.Parse(a[2]), minor = int.Parse(a[3]);
        var at = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6]));
        float radius = a.Length > 7 ? float.Parse(a[7]) : 1e9f;
        var map = WalkMap.For(major, minor)!;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var doorsAt = Doors(a[0], major, minor).Select(d => d.At).ToList();
        var rm = map.Rooms(at, doorsAt);
        if (rm == null) { Console.WriteLine("no open ground there"); return; }
        Console.WriteLine($"island {rm.Space.Count * 0.04f:F0} m2, {rm.Rooms.Count} rooms ({rm.Rooms.Sum(r => r.AreaM2):F0} m2 in rooms), built in {sw.ElapsedMilliseconds} ms; at = room {map.RoomAt(rm, at)?.Id.ToString() ?? "none (passage)"}");
        var doors = Doors(a[0], major, minor).Select(d => (d.At, d.Name)).ToList();
        var stairs = Stairs(map, at);
        if (Environment.GetEnvironmentVariable("WT_DUMP") is { } dump)   // every cell of the island: x z y room (-1 = passage)
            File.WriteAllLines(dump, rm.Space.Select(n => { var c = map.CentreOfNode(n); return $"{c.X:F0} {c.Z:F0} {c.Y:F0} {(rm.RoomOf.TryGetValue(n, out int id) ? id : -1)}"; })
                .Concat(doors.Select(d => $"D {d.At.X:F0} {d.At.Z:F0} {d.At.Y:F0}")).Concat(stairs.Select(s => $"S {s.At.X:F0} {s.At.Z:F0} {s.At.Y:F0}")));
        foreach (var p in rm.Passages.Where(p => p.Describable && Vector3.Distance(p.Centre * new Vector3(1, 0, 1), at * new Vector3(1, 0, 1)) < radius))
        {
            var (po, _) = WalkMap.Describe(p, doors, stairs, p.FloorY);
            Console.WriteLine($"  pass {p.Id,3}: {p.AreaM2,6:F0} m2  {p.LengthM:F1} x {p.WidthM:F1} m  axis {p.LongAxisDeg:F0}  fill {p.Fill:F2}  centre ({p.Centre.X:F0}, {p.Centre.Z:F0})  {RoomRules.ShapeOf(po)}  says: {RoomRules.Line(po, Array.Empty<RoomRules.Way>())}");
        }
        foreach (var r in rm.Rooms.Where(r => Vector3.Distance(r.Centre * new Vector3(1, 0, 1), at * new Vector3(1, 0, 1)) < radius).OrderBy(r => Vector3.Distance(r.Centre, at)))
        {
            var (outline, ways) = WalkMap.Describe(r, doors, stairs, r.FloorY);
            Console.WriteLine($"  {(r.Corridor ? "corr" : "ROOM")} {r.Id,3}: peak {r.PeakCm:F0}  levels {r.Levels}  {r.AreaM2,6:F0} m2  {r.LengthM:F1} x {r.WidthM:F1} m  axis {r.LongAxisDeg:F0}  fill {r.Fill:F2}  spread {r.RadiusSpread:F3}  floor {r.FloorY:F0}  centre ({r.Centre.X:F0}, {r.Centre.Z:F0})  {RoomRules.ShapeOf(outline)}  notches [{string.Join(" | ", r.Notches.Select(n => string.Join(",", n.Sides.Select(s => s.ToString("F0")))))}]");
            foreach (var o in r.Openings)
                Console.WriteLine($"        opening at ({o.At.X:F0}, {o.At.Y:F0}, {o.At.Z:F0}) {o.WidthM:F1} m  {(o.ToRoom >= 0 ? $"into room {o.ToRoom}" : $"passage {o.PassageM2:F0} m2 -> rooms [{string.Join(",", o.LeadsTo)}]")}  rise {o.RiseCm:F0}");
            Console.WriteLine($"        says: {RoomRules.Line(outline, ways)}");
        }
    }

    /// <summary>walktest <dir> --anchors <place_looks.txt>: each Palace room line (MMM_NNN@x,y,z) - the space of the room cut its point
    /// falls in, as the mod finds it (WalkMap.SpaceAt on the cut of the island at that point: Describe.PlaceDescriptions.RoomLook), and
    /// lines that land nowhere or share a space with an earlier line (only the first is ever said).</summary>
    internal static void Anchors(string dir, string file)
    {
        Settings();
        int ok = 0, bad = 0;
        var seen = new Dictionary<(string, object), string>();
        foreach (var line in File.ReadAllLines(file))
        {
            int tab = line.IndexOf('	'), at = line.IndexOf('@');
            if (line.StartsWith("#") || tab < 0 || at < 0 || at > tab) continue;
            string key = line[..tab], field = key[..at];
            var xyz = key[(at + 1)..].Split(',').Select(float.Parse).ToArray();
            int major = int.Parse(field[..3]), minor = int.Parse(field[4..7]);
            var p = new Vector3(xyz[0], xyz[1], xyz[2]);
            var map = WalkMap.For(major, minor);
            if (major < 100)
            {
                // the real world: the STREET region (the mod: ZoneTracker.StreetsAt; the cut's shapes do not depend on the landmarks)
                var sm = map?.Streets(p, true, Array.Empty<WalkMap.Landmark>(), null);
                var reg = sm == null ? null : map!.RegionAt(sm, p);
                if (reg == null) { Console.WriteLine($"NOWHERE  {key}"); bad++; continue; }
                if (seen.TryGetValue((field, $"region {reg.Id}"), out var firstR)) { Console.WriteLine($"SHARED   {key} - the same region as {firstR}"); bad++; continue; }
                seen[(field, $"region {reg.Id}")] = key;
                Console.WriteLine($"ok       {key}: street region {reg.Id} '{reg.Name}'");
                ok++;
                continue;
            }
            var rm = map?.Rooms(p, Doors(dir, major, minor).Select(d => d.At).ToList());
            var space = rm == null ? null : map!.SpaceAt(rm, p);
            if (space == null) { Console.WriteLine($"NOWHERE  {key}"); bad++; continue; }
            string kind = space.Passage ? "passage" : space.Corridor ? "corridor" : "room";
            // a rebuilt cut can list a room's cells in another order; each island has its own cut (150_002's hanging lamps: a "room 0" of 22 m2 on each)
            string spaceKey = $"{kind} {space.Id} {space.AreaM2:F0} island {map!.IslandOf(p)}";
            if (seen.TryGetValue((field, spaceKey), out var first))
            {
                Console.WriteLine($"SHARED   {key} - the same {kind} as {first}"); bad++; continue;
            }
            seen[(field, spaceKey)] = key;
            Console.WriteLine($"ok       {key}: {kind} {space.Id}, {space.AreaM2:F0} m2");
            ok++;
        }
        Console.WriteLine($"{ok} anchors in their own space, {bad} to fix");
    }

    /// <summary>walktest <dir> --unanchored <place_looks.txt> [max m2] [filter]: every Palace ROOM of the room cut (not a corridor or passage) that no
    /// room line's anchor falls in - field, room id, its size, the cell nearest its centre (where to stand for its render and its anchor) and its
    /// floor height; rooms under the size given only (default all). The small rooms' work list (2026-11-28 night: the rooms under 60 m2).</summary>
    internal static void Unanchored(string dir, string file, float maxM2, string filter)
    {
        Settings();
        var anchors = new Dictionary<(int, int), List<Vector3>>();
        foreach (var line in File.ReadAllLines(file))
        {
            int tab = line.IndexOf('	'), at = line.IndexOf('@');
            if (line.StartsWith("#") || tab < 0 || at < 0 || at > tab) continue;
            string key = line[..tab], field = key[..at];
            var xyz = key[(at + 1)..].Split(',').Select(float.Parse).ToArray();
            int major = int.Parse(field[..3]), minor = int.Parse(field[4..7]);
            if (!anchors.TryGetValue((major, minor), out var list)) anchors[(major, minor)] = list = new();
            list.Add(new Vector3(xyz[0], xyz[1], xyz[2]));
        }
        var ents = File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
                       .Where(g => g.Key.Contains(filter));
        int total = 0, listed = 0;
        foreach (var g in ents.OrderBy(g => g.Key))
        {
            int major = int.Parse(g.Key.Substring(1, 3)), minor = int.Parse(g.Key.Substring(5, 3));
            if (major < 150 || major >= 190) continue;
            var map = WalkMap.For(major, minor);
            if (map == null) continue;
            var doorsAt = Doors(dir, major, minor).Select(d => d.At).ToList();
            var seen = new HashSet<WalkMap.RoomMap>();
            var mine = anchors.GetValueOrDefault((major, minor)) ?? new();
            foreach (var p in g)
            {
                var rm = map.Rooms(new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3])), doorsAt);
                if (rm == null || !seen.Add(rm)) continue;
                var covered = mine.Select(a => map.SpaceAt(rm, a)).Where(s => s != null).ToHashSet();
                foreach (var r in rm.Rooms.Where(r => !r.Corridor))
                {
                    total++;
                    if (covered.Contains(r) || r.AreaM2 >= maxM2) continue;
                    var at = r.Cells.Select(map.CentreOfNode).MinBy(c => (c.X - r.Centre.X) * (c.X - r.Centre.X) + (c.Z - r.Centre.Z) * (c.Z - r.Centre.Z));
                    Console.WriteLine($"{major:D3}_{minor:D3} room {r.Id}: {r.AreaM2:F0} m2, {r.LengthM:F0} x {r.WidthM:F0} m, at {at.X:F0},{at.Y:F0},{at.Z:F0}");
                    listed++;
                }
            }
        }
        Console.WriteLine($"{listed} rooms without a line (of {total} rooms)");
    }

    internal static void Stats(string dir, string filter)
    {
        Settings();
        var ents = File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
                       .Where(g => g.Key.Contains(filter));
        int fields = 0, rooms = 0, corridors = 0, twoLevel = 0, doorsAll = 0, doorsCut = 0, noWay = 0, huge = 0;
        long slowest = 0;
        var shapes = new Dictionary<RoomRules.Shape, int>();
        var corrWords = new Dictionary<string, int>();
        foreach (var g in ents.OrderBy(g => g.Key))
        {
            int major = int.Parse(g.Key.Substring(1, 3)), minor = int.Parse(g.Key.Substring(5, 3));
            var map = WalkMap.For(major, minor);
            if (map == null) continue;
            var seen = new HashSet<WalkMap.RoomMap>();
            int fr = 0, fd = 0, fc = 0;
            var doorsAt = Doors(dir, major, minor).Select(d => d.At).ToList();
            foreach (var p in g)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var rm = map.Rooms(new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3])), doorsAt);
                if (rm == null || !seen.Add(rm)) continue;
                slowest = Math.Max(slowest, sw.ElapsedMilliseconds);
                fr += rm.Rooms.Count(r => !r.Corridor);
                foreach (var c in rm.Rooms.Where(r => r.Corridor).Concat(rm.Passages.Where(p => p.Describable)))
                {
                    var (co, _) = WalkMap.Describe(c, Array.Empty<(Vector3, string)>(), Array.Empty<(Vector3, bool)>(), c.FloorY);
                    string w = RoomRules.Line(co, Array.Empty<RoomRules.Way>());
                    string k = w == "Corridor." ? "plain" : w.Contains(" to ") ? "straight" : "turning/T/U";
                    corrWords[k] = corrWords.GetValueOrDefault(k) + 1;
                }
                corridors += rm.Rooms.Count(r => r.Corridor);
                foreach (var r in rm.Rooms.Where(r => !r.Corridor))
                {
                    var (o, _) = WalkMap.Describe(r, Array.Empty<(Vector3, string)>(), Array.Empty<(Vector3, bool)>(), r.FloorY);
                    var s = RoomRules.ShapeOf(o);
                    shapes[s] = shapes.GetValueOrDefault(s) + 1;
                    if (r.Openings.Count == 0) noWay++;
                    if (r.AreaM2 > 1500f) { huge++; if (Environment.GetEnvironmentVariable("WT_HUGE") != null) Console.WriteLine($"   HUGE {g.Key} room {r.Id}: {r.AreaM2:F0} m2, {r.LengthM:F0} x {r.WidthM:F0} m, peak {r.PeakCm:F0}, fill {r.Fill:F2}, {r.Openings.Count} openings, centre ({r.Centre.X:F0}, {r.Centre.Y:F0}, {r.Centre.Z:F0})"); }
                    if (r.Levels > 1) twoLevel++;
                }
                if (Environment.GetEnvironmentVariable("WT_LINES") == "1")   // every room's line from its floor, to diff old and new rules
                {
                    var at = new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]));
                    var doors = Doors(dir, major, minor).Select(d => (d.At, d.Name)).ToList();
                    var stairs = Stairs(map, at);
                    foreach (var r in rm.Rooms.Where(r => !r.Corridor).OrderBy(r => r.Centre.X).ThenBy(r => r.Centre.Z))
                    {
                        var (o, ways) = WalkMap.Describe(r, doors, stairs, r.FloorY, rm);
                        Console.WriteLine($"   LINE {g.Key} ({r.Centre.X:F0}, {r.Centre.Z:F0}): {RoomRules.Line(o, ways)}");
                    }
                }
            }
            foreach (var (at, nx, nz, _) in Doors(dir, major, minor))
            {
                var rm = seen.FirstOrDefault(m => map.RoomAt(m, at + new Vector3(nx, 0, nz) * 120f) != null || map.RoomAt(m, at - new Vector3(nx, 0, nz) * 120f) != null);
                if (rm == null) continue;
                fd++;
                int Side(float s) => map.RoomAt(rm, at + new Vector3(nx, 0, nz) * s)?.Id ?? -1;
                int a = Side(120f), b = Side(-120f);
                if (a != b || a < 0) fc++;
            }
            fields++; rooms += fr; doorsAll += fd; doorsCut += fc;
            Console.WriteLine($"{g.Key}: {fr,3} rooms, doors cut {fc}/{fd}");
        }
        Console.WriteLine($"corridor lines: {string.Join(", ", corrWords.Select(k => $"{k.Key} {k.Value}"))}");
        Console.WriteLine($"{fields} fields, {rooms} rooms ({twoLevel} on two levels), {corridors} corridors; rooms: ({string.Join(", ", shapes.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}"))}); doors cut {doorsCut}/{doorsAll}; rooms with no way out {noWay}, over 1500 m2 {huge}; slowest island {slowest} ms  (core {WalkMap.RoomCoreCm} cm, hole reach {WalkMap.HoleReachCm} cm)");
    }
}
