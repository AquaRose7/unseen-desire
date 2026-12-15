using System.Buffers.Binary;
using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --door-reach [out file] : inside each Palace field, which of its doors to other fields can be reached from which, on foot and
// through its climbs, jumps and Grappling Hooks (RoutePlanner). The Palace list routes door to door with it: a field is not one place
// (the Central Hall's door to East Building 2F is on the upper floor, out of reach from its ground floor). Written for the mod as
// navmesh\palace_door_reach.txt: "F151_002 ax az bx bz bx bz ...", a door's rounded x z and the doors it reaches. In the walk map's own pose
// (moving collision as shipped), so a puzzle's other state can differ; the row the player stands on is always routed live.
internal static class DoorReach
{
    private const string Data = @"D:\P5R_Extracted\BASE\FIELD\DATA";

    internal static void Run(string dir, string? outFile)
    {
        var rows = File.ReadLines(Path.Combine(dir, "navmesh", "palace_actions.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.ToList());
        var doors = new Dictionary<string, List<Vector3>>();
        void Add(string f, Vector3 p) { if (!doors.TryGetValue(f, out var l)) doors[f] = l = new(); l.Add(p); }
        foreach (var (f, rs) in rows)
            foreach (var p in rs)
                if (p[1] == "16" && p.Length >= 10 && int.Parse(f.Substring(5, 3)) < 51) Add(f, new Vector3(float.Parse(p[2]), float.Parse(p[3]), float.Parse(p[4])));
        // A WALK-IN way on ("walkin <hit>", palace_links.py): its point becomes a place to stand in its trigger, on the side the field's other doors
        // reach. Its centre can lie past the wall it opens onto: 153_12's way to 153_3 is centred on a ramp behind a barrier the zone reaches 75 cm
        // past, and from the centre no door reached it (U: "Nothing new here", 2026-11-04). Written back into palace_links.txt beside the out file.
        string linksPath = Path.Combine(dir, "navmesh", "palace_links.txt");
        var links = File.ReadAllLines(linksPath).ToList();
        var walkins = new List<int>();
        for (int n = 0; n < links.Count; n++)
        {
            if (links[n].StartsWith('#')) continue;
            var p = links[n].Split(' ');
            if (p.Length >= 8 && p[6] == "walkin") walkins.Add(n);
            else if (p.Length >= 6) Add(p[0], new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3])));
        }
        int moved = 0;
        var pending = new List<(string Field, Vector3 At)>();
        foreach (int n in walkins)
        {
            var p = links[n].Split(' ');
            var centre = new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]));
            int major = int.Parse(p[0].Substring(1, 3)), minor = int.Parse(p[0].Substring(5, 3));
            var at = centre;
            string fbn = Path.Combine(Data, $"{p[0]}_00.FBN");
            if (WalkMap.For(major, minor) is { } map && File.Exists(fbn) && ZoneMode.Block(File.ReadAllBytes(fbn), 1, 0x64) is var triggers && int.Parse(p[7]) is var hit && hit < triggers.Count)
            {
                var zone = ZoneMode.ZoneOf(triggers[hit]);
                var others = doors.TryGetValue(p[0], out var l) ? l : new List<Vector3>();
                var edges = rows.TryGetValue(p[0], out var rs) ? Plan.Edges(rs) : new();
                edges.AddRange(Grapples(major, minor, map));
                if (StandFor(map, zone, centre.Y, others, edges) is { } stand)
                {
                    moved++;
                    string N(float v) => v.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
                    links[n] = string.Join(' ', new[] { p[0], N(stand.X), N(stand.Y), N(stand.Z) }.Concat(p.Skip(4)));
                    // keyed by the value as WRITTEN: the mod rounds what it reads back (101.46 is written 101.5 and read as 102; review, 2026-11-04)
                    float W(float v) => float.Parse(N(v), System.Globalization.CultureInfo.InvariantCulture);
                    at = new Vector3(W(stand.X), W(stand.Y), W(stand.Z));
                }
            }
            pending.Add((p[0], at));
        }
        foreach (var (f, at) in pending) Add(f, at);   // after all: each walk-in judged by the field's other doors only
        var (warpLines, warpEdges, warpsPlaced) = PlaceWarps(dir, doors, rows);
        var lines = new List<string> { "# walktest --door-reach: a door's rounded x z, then the doors of its field it reaches (x z pairs)" };
        int fields = 0, pairs = 0, reached = 0, grapples = 0;
        foreach (var (f, list) in doors.OrderBy(k => k.Key))
        {
            int major = int.Parse(f.Substring(1, 3)), minor = int.Parse(f.Substring(5, 3));
            if (WalkMap.For(major, minor) is not { } map) continue;
            fields++;
            var edges = rows.TryGetValue(f, out var rs) ? Plan.Edges(rs) : new();
            var hooks = Grapples(major, minor, map);
            grapples += hooks.Count;
            edges.AddRange(hooks);
            if (warpEdges.TryGetValue(f, out var warps)) edges.AddRange(warps);
            foreach (var a in list)
            {
                var to = new List<string>();
                foreach (var b in list)
                {
                    if (a == b) continue;
                    pairs++;
                    if (RoutePlanner.Plan(map, a, b, edges) == null) continue;
                    reached++;
                    to.Add($"{(int)MathF.Round(b.X)} {(int)MathF.Round(b.Z)}");
                }
                lines.Add($"{f} {(int)MathF.Round(a.X)} {(int)MathF.Round(a.Z)} {string.Join(' ', to)}".TrimEnd());
            }
        }
        Console.WriteLine($"{fields} fields, {pairs} door pairs, {reached} reached, {grapples} grappling hooks landed; {moved} of {walkins.Count} walk-ins stood in their trigger; " +
                          $"{warpsPlaced} of {warpLines.Count(l => !l.StartsWith('#'))} warps placed on the walk map");
        if (outFile != null)
        {
            File.WriteAllLines(outFile, lines);
            Console.WriteLine($"wrote {outFile}");
            // palace_links.txt keeps LF (palace_links.py writes it so)
            string text = string.Join("\n", links) + "\n";
            File.WriteAllText(linksPath, text);
            string beside = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outFile))!, "palace_links.txt");
            if (!string.Equals(Path.GetFullPath(beside), Path.GetFullPath(linksPath), StringComparison.OrdinalIgnoreCase)) { File.WriteAllText(beside, text); Console.WriteLine($"wrote {beside}"); }
            // palace_warps.txt the same (LF, palace_warps.py writes it so)
            string warpsPath = Path.Combine(dir, "navmesh", "palace_warps.txt"), warpText = string.Join("\n", warpLines) + "\n";
            File.WriteAllText(warpsPath, warpText);
            string warpsBeside = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outFile))!, "palace_warps.txt");
            if (!string.Equals(Path.GetFullPath(warpsBeside), Path.GetFullPath(warpsPath), StringComparison.OrdinalIgnoreCase)) { File.WriteAllText(warpsBeside, warpText); Console.WriteLine($"wrote {warpsBeside}"); }
        }
    }

    /// <summary>
    /// THE WARPS (navmesh\palace_warps.txt, tools\palace_warps.py): each one's stand moved to a place to stand in its trigger (<see cref="StandFor"/>, as a walk-in's,
    /// judged with the field's climbs, jumps, hooks and the other warps; never on the island it lands on), each landing onto the nearest open ground (the game's position
    /// can stand in a picture's frame). Their edges join the door reach with the landing of their LAST case: the story flags are not known offline, and the last case is
    /// the one before any of them is set (153_8's Sayuri warps send him back to the start until their part is done). A second run reads the placed points and keeps them.
    /// </summary>
    private static (List<string> Lines, Dictionary<string, List<RoutePlanner.Edge>> Edges, int Placed) PlaceWarps(string dir, Dictionary<string, List<Vector3>> doors, Dictionary<string, List<string[]>> rows)
    {
        string path = Path.Combine(dir, "navmesh", "palace_warps.txt");
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
        var parsed = lines.Select(WarpRows.Parse).ToList();
        var edges = new Dictionary<string, List<RoutePlanner.Edge>>();
        int placed = 0;
        foreach (var field in parsed.Where(r => r != null).Select(r => r!.Field).Distinct().ToList())
        {
            int major = int.Parse(field.Substring(1, 3)), minor = int.Parse(field.Substring(5, 3));
            string fbn = Path.Combine(Data, $"{field}_00.FBN");
            if (WalkMap.For(major, minor) is not { } map || !File.Exists(fbn)) continue;
            var triggers = ZoneMode.Block(File.ReadAllBytes(fbn), 1, 0x64);
            var others = doors.TryGetValue(field, out var l) ? l : new List<Vector3>();
            var fixedEdges = rows.TryGetValue(field, out var rs) ? Plan.Edges(rs) : new();
            fixedEdges.AddRange(Grapples(major, minor, map));
            // the landings first (they do not depend on the stands), then each stand judged with every other warp's edge
            var mine = new List<int>();
            for (int n = 0; n < parsed.Count; n++)
            {
                if (parsed[n] is not { } r || r.Field != field) continue;
                mine.Add(n);
                parsed[n] = r with { Cases = r.Cases.Select(c => c with { Land = Ground(map, c.Land) is { } g ? Written(g) : c.Land }).ToArray() };
            }
            List<RoutePlanner.Edge> WarpEdges() => mine.Select(n => parsed[n]!).Select(r => new RoutePlanner.Edge(r.Word, r.Stand, r.Cases[^1].Land, null, r.Hit)).ToList();
            foreach (int n in mine)
            {
                var r = parsed[n]!;
                if (r.Hit >= triggers.Count) continue;
                var zone = ZoneMode.ZoneOf(triggers[r.Hit]);
                var others0 = fixedEdges.Concat(WarpEdges().Where(e => e.Hit != r.Hit)).ToList();
                // not on the island it lands on: a stand there would be a step that goes nowhere. Only when EVERY case lands there: 153_8's third Sayuri
                // warp sends him back beside itself until its part is done, and onward after (its trigger touches no other ground)
                var islands = r.Cases.Select(c => map.IslandOf(c.Land, 60f)).Distinct().ToList();
                int landsOn = islands.Count == 1 ? islands[0] : -1;
                if (StandFor(map, zone, r.Stand.Y, others, others0, landsOn) is { } stand)
                {
                    placed++;
                    parsed[n] = r with { Stand = Written(stand) };
                }
                else Console.WriteLine($"  warp {field} hit {r.Hit}: no place to stand in its trigger on the walk map");
            }
            foreach (int n in mine)
            {
                var r = parsed[n]!;
                lines[n] = WarpRows.Format(r);
                Console.WriteLine($"  warp {field} hit {r.Hit} {r.Word}: stand ({r.Stand.X:F0}, {r.Stand.Y:F0}, {r.Stand.Z:F0}) island {map.IslandOf(r.Stand, 60f)}; " +
                                  string.Join("; ", r.Cases.Select(c => $"{(c.When.Length == 0 ? "*" : string.Join('&', c.When.Select(w => $"{w.Flag}={(w.On ? 1 : 0)}")))} lands ({c.Land.X:F0}, {c.Land.Y:F0}, {c.Land.Z:F0}) island {map.IslandOf(c.Land, 60f)}")));
            }
            edges[field] = WarpEdges();
        }
        return (lines, edges, placed);
    }

    // a point as the file keeps it (one decimal): the mod reads back what is written (review, 2026-11-04)
    private static Vector3 Written(Vector3 v)
    {
        static float W(float f) => float.Parse(f.ToString("F1", System.Globalization.CultureInfo.InvariantCulture), System.Globalization.CultureInfo.InvariantCulture);
        return new Vector3(W(v.X), W(v.Y), W(v.Z));
    }

    /// <summary>The open ground nearest a warp's landing: up to 1.5 m around it and 1.5 m over or under it (the height counts half).</summary>
    private static Vector3? Ground(WalkMap map, Vector3 at)
        => GroundWithin(map, at, 150f) ?? GroundWithin(map, at, FallCm);

    // NOTHING TO STAND ON within 1.5 m of the game's own point: he falls to the floor beneath it. Madarame's 153_3 duct emerges at its mouth, 3 m up
    // (-1904.6, 900, -319.9); the game set Joker down on the floor at 600 (Haru's walk from there, 2026-11-04), the landing kept the mouth's height,
    // and with no floor under it no route went on past the duct: the walk to the Control Terminal behind the lasers ended at the wall (Haru, 2026-11-24)
    private const float FallCm = 600f;

    private static Vector3? GroundWithin(WalkMap map, Vector3 at, float below)
    {
        Vector3? best = null;
        float bestD = float.MaxValue;
        for (float dx = -150f; dx <= 150f; dx += 10f)
            for (float dz = -150f; dz <= 150f; dz += 10f)
            {
                if (dx * dx + dz * dz > 150f * 150f) continue;
                foreach (var p in map.OpenPointsAt(at.X + dx, at.Z + dz, at.Y - below, at.Y + 150f))
                {
                    float d = dx * dx + dz * dz + (p.Y - at.Y) * (p.Y - at.Y) * 0.25f;
                    if (d < bestD) (best, bestD) = (p, d);
                }
            }
        return best;
    }

    /// <summary>Where a walk-in way on is walked to: a place to stand in its trigger (<see cref="WalkMap.StandIn"/>), on the island inside the zone that most of the
    /// field's other doors reach; then the bigger island; then the one nearest the zone's centre. Null: no place in it.</summary>
    private static Vector3? StandFor(WalkMap map, PromptZone zone, float y, List<Vector3> others, List<RoutePlanner.Edge> edges, int notIsland = -1)
    {
        float reach = zone.Shape == PromptZone.Quad ? new[] { zone.C0, zone.C1, zone.C2, zone.C3 }.Max(c => Vector2.Distance(c, zone.Centre)) : zone.Radius;
        if (!zone.HasArea || !float.IsFinite(reach) || reach <= 0f || reach > 5000f) return null;
        var reps = new Dictionary<int, Vector3>();
        for (float x = zone.Centre.X - reach; x <= zone.Centre.X + reach; x += 20f)
            for (float z = zone.Centre.Y - reach; z <= zone.Centre.Y + reach; z += 20f)
            {
                if (!zone.Contains(x, z)) continue;
                foreach (var p in map.OpenPointsAt(x, z, y - 120f, y + 120f))
                    if (map.IslandOf(p, 10f) is var island and >= 0 && island != notIsland && !reps.ContainsKey(island)) reps[island] = p;
            }
        Vector3? best = null;
        (int Doors, int Cells, float Gap) bestScore = (-1, -1, float.MaxValue);
        foreach (var p in reps.Values)
        {
            if (map.StandIn(zone, p, p.Y) is not { } stand) continue;
            int doors = others.Count(o => RoutePlanner.Plan(map, o, stand, edges) != null);
            int cells = map.DistancesFrom(stand)?.Dist.Count ?? 0;
            float gap = Vector2.DistanceSquared(new(stand.X, stand.Z), zone.Centre);
            if (doors > bestScore.Doors || (doors == bestScore.Doors && (cells > bestScore.Cells || (cells == bestScore.Cells && gap < bestScore.Gap))))
                (best, bestScore) = (stand, (doors, cells, gap));
        }
        return best;
    }

    // The field's Grappling Hooks as edges: FieldTargets.GrappleSpots + FieldNavigator.ResolveGrapples, offline.
    internal static List<RoutePlanner.Edge> Grapples(int major, int minor, WalkMap map)
    {
        var edges = new List<RoutePlanner.Edge>();
        string path = Path.Combine(Data, $"F{major:D3}_{minor:D3}_00.FBN");
        if (!File.Exists(path)) return edges;
        byte[] d = File.ReadAllBytes(path);
        List<byte[]> Block(int type, int size)
        {
            var list = new List<byte[]>();
            for (int o = 0; o + 16 <= d.Length;)
            {
                int t = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(o)), sz = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(o + 8)), lo = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(o + 12));
                if (sz < 16 || o + sz > d.Length) break;
                if (t == type && lo != 0)
                {
                    int n = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(o + 16));
                    for (int i = 0; i < n && o + 32 + (i + 1) * size <= o + sz; i++) list.Add(d.AsSpan(o + 32 + i * size, size).ToArray());
                    break;
                }
                o += sz;
            }
            return list;
        }
        var anchors = new Dictionary<ushort, (float X, float Y, float Z)>();
        var places = new Dictionary<ushort, Vector3>();
        foreach (var r in Block(25, 0x30))
        {
            float F(int o) => BinaryPrimitives.ReadSingleBigEndian(r.AsSpan(o));
            ushort kind = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x06)), id = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x28));
            int d1 = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x2C)), d2 = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x2E));
            float qx = F(0x14), qy = F(0x18), qz = F(0x1C), qw = F(0x20);
            float fx = 2f * (qx * qz + qw * qy), fz = 1f - 2f * (qx * qx + qy * qy), len = MathF.Sqrt(fx * fx + fz * fz);
            if (float.IsFinite(F(0x08)) && float.IsFinite(F(0x0C)) && float.IsFinite(F(0x10))) places[id] = new Vector3(F(0x08), F(0x0C), F(0x10));
            // the mod's rule (FieldTargets.GrappleAnchors): past the anchor by the first distance, every kind
            if (d1 > 0 && len > 0.5f) anchors[id] = (F(0x08) - fx / len * d1, F(0x0C), F(0x10) - fz / len * d1);
        }
        // the mod's TWO-WAY SWING (FieldTargets.TwinLandings): two anchors at one place, one zone each — each lands at the other's zone
        var zoneList = Block(26, 0x64);
        var zonesOf = zoneList.GroupBy(z => BinaryPrimitives.ReadUInt16BigEndian(z.AsSpan(0x08)))
            .ToDictionary(g => g.Key, g => g.Select(z => (X: BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x0C)), Y: BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x10)),
                                                          Z: BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x14))))
                .Where(z => float.IsFinite(z.X) && float.IsFinite(z.Y) && float.IsFinite(z.Z)).ToList());
        var twinFloor = new Dictionary<ushort, float>();   // ... and lands on that zone's FLOOR (FieldTargets.TwinLandings, 2026-11-06)
        foreach (var (id, at) in places)
        {
            var others = places.Where(o => o.Key != id && Vector3.Distance(o.Value, at) < 1f).Select(o => o.Key).ToList();
            if (others.Count == 1 && zonesOf.TryGetValue(id, out var mine) && mine.Count == 1 && zonesOf.TryGetValue(others[0], out var theirs) && theirs.Count == 1)
            {
                anchors[id] = (theirs[0].X, at.Y, theirs[0].Z);
                twinFloor[id] = theirs[0].Y;
            }
        }
        foreach (var z in zoneList)
        {
            ushort anchorId = BinaryPrimitives.ReadUInt16BigEndian(z.AsSpan(0x08));
            if (!anchors.TryGetValue(anchorId, out var a)) continue;
            var from = new Vector3(BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x0C)), BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x10)), BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x14)));
            bool twin = twinFloor.TryGetValue(anchorId, out float floorY);
            float low = twin ? floorY - 150f : a.Y - 1500f, high = twin ? floorY + 150f : a.Y + 200f;
            Vector3? best = null;
            for (float dx = -60f; dx <= 60f; dx += 20f)
                for (float dz = -60f; dz <= 60f; dz += 20f)
                    foreach (var p in map.OpenPointsAt(a.X + dx, a.Z + dz, low, high))
                        if (best is not { } b || p.Y > b.Y + 1f) best = p;
            if (best is { } land) edges.Add(new RoutePlanner.Edge("Grappling Hook", from, land));
            if (Environment.GetEnvironmentVariable("WT_HOOKS") == "1")   // each hook's edge: the zone, where it lands
                Console.WriteLine($"  hook F{major:D3}_{minor:D3} zone ({from.X:F0}, {from.Y:F0}, {from.Z:F0}) -> {(best is { } l2 ? $"({l2.X:F0}, {l2.Y:F0}, {l2.Z:F0})" : "no floor")}");
        }
        return edges;
    }
}
