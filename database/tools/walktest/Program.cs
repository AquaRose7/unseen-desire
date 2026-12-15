using System.Numerics;
using p5r.accessibility.Components.Navigation;

namespace p5r.accessibility
{
    internal static class Utils
    {
        internal static string ModDir = "";
        internal static bool Quiet;
        internal static void Log(string s) { if (!Quiet) Console.WriteLine(s); }
        internal static void LogDebug(string s) { }
        internal static void LogError(string s) => Console.Error.WriteLine(s);
        internal static string DataPath(string fileName, string dbSubdir = "") => fileName;   // ModWords: English reads no table
    }
}

// OFFLINE test harness for the mod's own WalkMap (it compiles the mod's WalkMap*.cs directly — CLAUDE.md "Offline test
// harness"; RE_FINDINGS §57). `dotnet run -c Release -- <dir> …` where <dir> holds navmesh\*.tri + navmesh\entrances.txt
// (lines "F151_001 x y z"; build_dungeon_navmesh.py <dir> writes both for the Palaces).
//   walktest <dir> [filter]                     every field: entrances on open ground, routes from the first, islands
//                                               (set WT_GLOB=F0*.tri for overworld fields; default F1*.tri)
//   walktest <dir> --probe 151 2 x y z tx ty tz open ground around a point, its island and the target's, where they
//                                               come closest (what separates them), and the route
//   walktest <dir> --streets F151_002 …         the street graph's names per island (what ZoneTracker would say)
//   walktest <dir> --reach 151 2 x y z          every Palace action / door Joker can walk to from there
//   walktest <dir> --plan [filter]              routes THROUGH actions (RoutePlanner): per Palace field, from the first
//                                               entrance to every other one and every action spot: walk / via actions / none
//   walktest <dir> --plan 151 2 x y z tx ty tz  one plan, leg by leg
// Before changing WalkMap, run the sweep with the old and the new code and compare field by field (2026-09-28: the
// doorway fix, Palace routes 665 → 674, no field worse).
internal static class Program
{
    private static void Main(string[] args)
    {
        p5r.accessibility.Utils.ModDir = args[0];
        // WT_DOORS=open: every door of navmesh\door_leaves.bin in its first open pose (the old-vs-new sweep of the open doors, plan 2026-11-13-door-leaves)
        if (Environment.GetEnvironmentVariable("WT_DOORS") is { } wd && wd.StartsWith("open"))
        {
            WalkMap.AllDoorsOpen = true;
            if (wd.StartsWith("open:")) WalkMap.AllDoorsPose = int.Parse(wd[5..]);   // WT_DOORS=open:4 - every door that has pose 4 in it (the other side's swing)
        }
        // WT_POSES="151 1 82:0": the field's MOVING collision in these poses (resId:animation), as MovingCollision publishes
        // them in the game (RE_FINDINGS §82; <dir>\navmesh\movable.bin). Unset = the static map, as before.
        if (Environment.GetEnvironmentVariable("WT_POSES") is { Length: > 0 } wp && wp.Split(' ') is { Length: >= 2 } wpa)
            WalkMap.LivePoses = new(int.Parse(wpa[0]), int.Parse(wpa[1]),
                wpa.Skip(2).Select(x => x.Split(':')).ToDictionary(x => int.Parse(x[0]), x => int.Parse(x[1])), wp);
        // WT_SPINS="154 5 3200:0 3203:20": spinning models (navmesh\moving_spin.txt) at these LIVE yaws (degrees, as LayoutModels.TryReadFacing reads
        // them), turned as MovingCollision turns them; merged with WT_POSES (the vault rings, RE_FINDINGS §125)
        if (Environment.GetEnvironmentVariable("WT_SPINS") is { Length: > 0 } wsp && wsp.Split(' ') is { Length: >= 2 } wspa)
        {
            int sMajor = int.Parse(wspa[0]), sMinor = int.Parse(wspa[1]);
            var was = WalkMap.LivePoses;
            var anims = was.Major == sMajor && was.Minor == sMinor ? new Dictionary<int, int>(was.AnimByRes) : new Dictionary<int, int>();
            var spins = new Dictionary<int, WalkMap.Spin>();
            foreach (var kv in wspa.Skip(2).Select(x => x.Split(':')))
            {
                int res = int.Parse(kv[0]);
                if (!WalkMap.SpinTable.TryGetValue((sMajor, sMinor, res), out var r)) { Console.Error.WriteLine($"WT_SPINS: {res} is not in moving_spin.txt"); continue; }
                spins[res] = new WalkMap.Spin(WalkMap.Turn(float.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture), r.Yaw), r.Pivot, r.Pivot);
                anims[res] = -1;
            }
            WalkMap.LivePoses = new(sMajor, sMinor, anims, "spins " + wsp, spins);
        }
        // WT_SHIFTS="156 11 5:0,1200,0": a model the game moves WHOLE (MovingPose.Shift) - its pose (WT_POSES) moved by this offset; 156_11's elevator car up
        if (Environment.GetEnvironmentVariable("WT_SHIFTS") is { Length: > 0 } wsh && wsh.Split(' ') is { Length: >= 2 } wsha)
        {
            var was = WalkMap.LivePoses;
            var spins = was.Spins != null ? new Dictionary<int, WalkMap.Spin>(was.Spins) : new Dictionary<int, WalkMap.Spin>();
            var c = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var kv in wsha.Skip(2).Select(x => x.Split(':')))
            {
                var o = kv[1].Split(',').Select(f => float.Parse(f, c)).ToArray();
                spins[int.Parse(kv[0])] = new WalkMap.Spin(0f, Vector3.Zero, new Vector3(o[0], o[1], o[2]));
            }
            WalkMap.LivePoses = new(was.Major, was.Minor, was.AnimByRes, was.Key + " shifts " + wsh, spins, was.Doors);
        }
        // WT_FLOOR="191 1 <record>": a MEMENTOS floor assembled from a recorded layout (frida\map_parts.py --record, or a
        // [Floor] log line's pieces), as MovingCollision publishes it in the game (RE_FINDINGS §101b; <dir>\navmesh\F09N_*.tri).
        if (Environment.GetEnvironmentVariable("WT_FLOOR") is { Length: > 0 } wf && wf.Split(' ', 3) is { Length: 3 } wfa)
            WalkMap.LiveFloor = WalkMap.ReadFloorRecord(int.Parse(wfa[0]), int.Parse(wfa[1]), wfa[2]);
        // WT_STEEP=<cm>: CorridorRules' slope test for the flights inside one region (stairs spots) — to tune it offline
        if (Environment.GetEnvironmentVariable("WT_STEEP") is { Length: > 0 } ws) CorridorRules.SteepCm = float.Parse(ws);
        // WT_SEAM=<cm>: the widest crack WalkMap.FillSeams bridges (20 = the maps before 2026-11-11, one cell) — the old side of a sweep
        if (Environment.GetEnvironmentVariable("WT_SEAM") is { Length: > 0 } wsm) WalkMap.SeamCm = float.Parse(wsm);
        // WT_RISERS=0: a step's riser closes its cell again (the maps before 2026-11-14) — the old side of a sweep
        if (Environment.GetEnvironmentVariable("WT_RISERS") == "0") WalkMap.StepRisers = false;
        // WT_LASERS="<a play log's [Lasers] line>": that field's lasers closed and their Slide / Jump steps in --plan (Lasers.cs)
        Lasers.Load();
        if (args.Length > 1 && args[1] == "--locks") { p5r.accessibility.Utils.Quiet = true; LockCheck.Run(); return; }
        if (args.Length > 1 && args[1] == "--door-aim") { p5r.accessibility.Utils.Quiet = true; PlanBatch.DoorAim(args); return; }
        if (args.Length > 2 && args[1] == "--plan-batch") { p5r.accessibility.Utils.Quiet = true; PlanBatch.Run(args); return; }
        if (args.Length > 1 && args[1] == "--plan") { p5r.accessibility.Utils.Quiet = true; Plan.Run(args); return; }
        if (args.Length > 2 && args[1] == "--reach") { p5r.accessibility.Utils.Quiet = true; Reach.Run(args); return; }
        if (args.Length > 1 && args[1] == "--act-reach") { p5r.accessibility.Utils.Quiet = true; ActReach.Run(args); return; }
        if (args.Length > 1 && args[1] == "--plan-chain") { p5r.accessibility.Utils.Quiet = true; PlanChain.Run(args); return; }
        if (args.Length > 1 && args[1] == "--gaps") { p5r.accessibility.Utils.Quiet = true; GapsMode.Run(args); return; }
        if (args.Length > 1 && args[1] == "--zones") { p5r.accessibility.Utils.Quiet = true; ZoneMode.Run(args); return; }
        if (args.Length > 19 && args[1] == "--stand") { p5r.accessibility.Utils.Quiet = true; ZoneMode.Stand(args); return; }
        if (args.Length > 2 && args[1] == "--probe") { p5r.accessibility.Utils.Quiet = true; Probe.Run(args); return; }
        if (args.Length > 6 && args[1] == "--cells") { p5r.accessibility.Utils.Quiet = true; CellsMode.Run(args); return; }
        if (args.Length > 6 && args[1] == "--regions") { p5r.accessibility.Utils.Quiet = true; Regions.Run(args); return; }
        // walktest <dir> --dead-actions [F155] : every Climb / Jump Down / Jump whose room-model zone (navmesh\action_zones.txt) no body can stand in
        // (WalkMap.BodyStandsIn: FieldNavigator leaves those out of the lists and the routes) - the field, the row, its action id and place
        if (args.Length > 1 && args[1] == "--dead-actions")
        {
            p5r.accessibility.Utils.Quiet = true;
            string deadFilter = args.Length > 2 ? args[2] : "";
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var rows = new Dictionary<string, List<string[]>>();
            foreach (var line in File.ReadLines(Path.Combine(args[0], "navmesh", "palace_actions.txt")))
            {
                var p = line.Split(' ');
                if (p.Length < 6 || p[0].Length != 8) continue;
                if (!rows.TryGetValue(p[0], out var l)) rows[p[0]] = l = new();
                l.Add(p);
            }
            int total = 0, dead = 0;
            string[] names = { "", "Target", "Climb", "Jump Down", "Jump" };
            var deadZones = new HashSet<(string, int)>();
            foreach (var line in File.ReadLines(Path.Combine(args[0], "navmesh", "action_zones.txt")))
            {
                var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (line.StartsWith('#') || p.Length < 11 || !p[0].StartsWith(deadFilter)) continue;
                int major = int.Parse(p[0].Substring(1, 3)), minor = int.Parse(p[0].Substring(5, 3)), idx = int.Parse(p[1]);
                if (WalkMap.For(major, minor) is not { } map) continue;
                var c = new System.Numerics.Vector2[4];
                for (int k = 0; k < 4; k++) c[k] = new(float.Parse(p[2 + 2 * k], inv), float.Parse(p[3 + 2 * k], inv));
                var zone = new p5r.accessibility.Components.Navigation.PromptZone(p5r.accessibility.Components.Navigation.PromptZone.Quad, 0, (c[0] + c[1] + c[2] + c[3]) / 4f, 0f, c[0], c[1], c[2], c[3]);
                total++;
                if (map.BodyStandsIn(zone, float.Parse(p[10], inv))) continue;
                dead++;
                deadZones.Add((p[0], idx));
                var r = rows.TryGetValue(p[0], out var fr) && idx < fr.Count ? fr[idx] : null;
                int id = r != null ? int.Parse(r[1]) : -1;
                Console.WriteLine($"{p[0]} row {idx} {(id >= 0 && id < names.Length ? names[id] : id.ToString())} at ({r?[2]}, {r?[3]}, {r?[4]}): zone x {c.Min(v => v.X):F0}..{c.Max(v => v.X):F0} z {c.Min(v => v.Y):F0}..{c.Max(v => v.Y):F0} y {p[10]}");
            }
            Console.WriteLine($"{dead} of {total} action zones no body stands in");
            // a Jump whose other end is a Jump with a dead zone lands where no body stands (FieldTargets.LandingZone, FieldNavigator.NoBodyStands; 155_5's Jump 3)
            int landing = 0;
            foreach (var (field, fr) in rows)
            {
                if (!field.StartsWith(deadFilter)) continue;
                for (int i = 0; i < fr.Count; i++)
                {
                    if (fr[i][1] != "4" || deadZones.Contains((field, i))) continue;
                    int j = int.Parse(fr[i][5]);
                    if (j < 0) j = fr.FindIndex(o => o[5] == i.ToString(inv));
                    if (j < 0 || j >= fr.Count || fr[j][1] != "4" || !deadZones.Contains((field, j))) continue;
                    landing++;
                    Console.WriteLine($"{field} row {i} Jump at ({fr[i][2]}, {fr[i][3]}, {fr[i][4]}): lands in row {j}'s zone, where no body stands");
                }
            }
            Console.WriteLine($"{landing} jumps land where no body stands");
            return;
        }
        // walktest <dir> --side 155 13 x y z tx ty tz c0x c0z c1x c1z c2x c2z c3x c3z : a route that never crosses the quad (a chase's other trigger line,
        // FieldNavigator.AvoidOf: the quad and 60 cm round it) - the route, the auto walk's and the wide one
        if (args.Length > 17 && args[1] == "--side")
        {
            p5r.accessibility.Utils.Quiet = true;
            var sm = WalkMap.For(int.Parse(args[2]), int.Parse(args[3]))!;
            float F(int i) => float.Parse(args[i], System.Globalization.CultureInfo.InvariantCulture);
            var from = new System.Numerics.Vector3(F(4), F(5), F(6)); var to = new System.Numerics.Vector3(F(7), F(8), F(9));
            var quad = new p5r.accessibility.Components.Navigation.PromptZone(p5r.accessibility.Components.Navigation.PromptZone.Quad, 0,
                new((F(10) + F(12) + F(14) + F(16)) / 4f, (F(11) + F(13) + F(15) + F(17)) / 4f), 0f, new(F(10), F(11)), new(F(12), F(13)), new(F(14), F(15)), new(F(16), F(17)));
            const float m = 60f;
            Func<float, float, bool> avoid = (x, z) => quad.Reaches(x, z) || quad.Reaches(x + m, z) || quad.Reaches(x - m, z) || quad.Reaches(x, z + m) || quad.Reaches(x, z - m);
            string Show(List<System.Numerics.Vector3>? p) => p == null ? "none" : string.Join(" -> ", p.Select(c => $"({c.X:F0}, {c.Z:F0})"));
            float Len(List<System.Numerics.Vector3>? p) { if (p == null) return -1; float t = 0; var a = from; foreach (var c in p) { t += MathF.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Z - a.Z) * (c.Z - a.Z)); a = c; } return t / 100f; }
            bool Crosses(List<System.Numerics.Vector3>? p)
            {
                if (p == null) return false;
                var a = from;
                foreach (var c in p) { for (int k = 1; k <= 50; k++) { var q = System.Numerics.Vector3.Lerp(a, c, k / 50f); if (quad.Reaches(q.X, q.Z)) return true; } a = c; }
                return false;
            }
            var plain = sm.FindPath(from, to);
            var side = sm.FindPath(from, to, avoid: avoid);
            var walk = sm.FindStandingPath(from, to, avoid: avoid);
            var wide = sm.FindStandingPath(from, to, wide: true, avoid: avoid);
            Console.WriteLine($"plain {Len(plain):F1} m, crosses the line: {Crosses(plain)}: {Show(plain)}");
            Console.WriteLine($"side  {Len(side):F1} m, crosses the line: {Crosses(side)}: {Show(side)}");
            Console.WriteLine($"walk  {Len(walk):F1} m, crosses the line: {Crosses(walk)}: {Show(walk)}");
            Console.WriteLine($"wide  {Len(wide):F1} m, crosses the line: {Crosses(wide)}: {Show(wide)}");
            return;
        }
        if (args.Length > 9 && args[1] == "--path")   // walktest <dir> --path 151 3 x y z tx ty tz : the route's corners
        {
            p5r.accessibility.Utils.Quiet = true;
            var pm = WalkMap.For(int.Parse(args[2]), int.Parse(args[3]))!;
            var pts = pm.FindPath(new(float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6])), new(float.Parse(args[7]), float.Parse(args[8]), float.Parse(args[9])));
            foreach (var c in pts ?? new()) Console.WriteLine($"{c.X:F0} {c.Y:F0} {c.Z:F0}");
            // the path a walk to an ACTION takes (StickWalker with a ledge's face: FindPath wide, no fallback)
            var widePts = pm.FindPath(new(float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6])), new(float.Parse(args[7]), float.Parse(args[8]), float.Parse(args[9])), wide: true);
            Console.WriteLine("wide path: " + (widePts == null ? "none" : string.Join(" -> ", widePts.Select(c => $"({c.X:F0}, {c.Y:F0}, {c.Z:F0})"))));
            if (pts is { Count: > 0 })   // where a walk STOPS (never against a wall; "stop" is the teleport's SafeStop)
            {
                var s = pm.SafeStop(pts.Count > 1 ? pts[^2] : new(float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6])), pts[^1]);
                Console.WriteLine($"stop {s.X:F0} {s.Y:F0} {s.Z:F0}");
                var standing = pm.FindStandingPath(new(float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6])), new(float.Parse(args[7]), float.Parse(args[8]), float.Parse(args[9])));
                Console.WriteLine("narrow: " + (standing == null ? "nowhere to stand" : string.Join(" -> ", standing.Select(c => $"({c.X:F0}, {c.Y:F0}, {c.Z:F0})"))
                                  + (standing.Count > 0 ? $", room {pm.BodyRoom(standing[^1])}" : "")));
                // the auto walk's route: the stick walk's WIDE one (a body's width off blocked ground where there is room; plan 2026-11-12-stick-walk.md)
                var wide = pm.FindStandingPath(new(float.Parse(args[4]), float.Parse(args[5]), float.Parse(args[6])), new(float.Parse(args[7]), float.Parse(args[8]), float.Parse(args[9])), wide: true);
                Console.WriteLine("wide: " + (wide == null ? "nowhere to stand" : string.Join(" -> ", wide.Select(c => $"({c.X:F0}, {c.Y:F0}, {c.Z:F0})"))));
            }
            return;
        }
        if (args.Length > 9 && args[1] == "--corridor-sim") { p5r.accessibility.Utils.Quiet = true; Regions.Sim(args); return; }
        if (args.Length > 3 && args[1] == "--covers")   // walktest <dir> --covers 151 14 : the field's hiding spots, open floor within 60 cm?
        {
            p5r.accessibility.Utils.Quiet = true;
            int cmaj = int.Parse(args[2]), cmin = int.Parse(args[3]);
            var cmap = WalkMap.For(cmaj, cmin)!;
            var covers = CoverParse.Parse(File.ReadAllBytes($@"D:\P5R_Extracted\BASE\FIELD\DATA\F{cmaj:D3}_{cmin:D3}_00.FBN"));
            int ok = 0, ends = 0;
            foreach (var c in covers)
            {
                int i60 = cmap.IslandOf(c.Stand, 60f), ia = cmap.IslandOf(c.A, 30f), ib = cmap.IslandOf(c.B, 30f);
                if (i60 >= 0) ok++;
                if (ia >= 0 && ib >= 0) ends++;
                Console.WriteLine($"[{c.Index,2}] kind {c.Kind,3} {(c.Point ? "point" : "strip")} stand ({c.Stand.X:F0}, {c.Stand.Y:F0}, {c.Stand.Z:F0})  island@60 {i60}  a@30 {ia}  b@30 {ib}");
            }
            Console.WriteLine($"{ok} / {covers.Count} with open floor within 60 cm of the stand; {ends} with open floor within 30 cm of both ends");
            return;
        }
        if (args.Length > 6 && args[1] == "--rooms") { p5r.accessibility.Utils.Quiet = true; RoomsMode.Run(args); return; }
        if (args.Length > 2 && args[1] == "--anchors") { p5r.accessibility.Utils.Quiet = true; RoomsMode.Anchors(args[0], args[2]); return; }
        if (args.Length > 2 && args[1] == "--unanchored")
        {
            p5r.accessibility.Utils.Quiet = true;
            RoomsMode.Unanchored(args[0], args[2], args.Length > 3 ? float.Parse(args[3]) : float.MaxValue, args.Length > 4 ? args[4] : "");
            return;
        }
        if (args.Length > 1 && args[1] == "--cursor") { p5r.accessibility.Utils.Quiet = true; CursorMode.Run(args[0], args.Length > 2 ? args[2] : ""); return; }
        if (args.Length > 1 && args[1] == "--rooms-stats") { p5r.accessibility.Utils.Quiet = true; RoomsMode.Stats(args[0], args.Length > 2 ? args[2] : ""); return; }
        if (args.Length > 1 && args[1] == "--regions-stats") { p5r.accessibility.Utils.Quiet = true; Regions.Stats(args[0]); return; }
        if (args.Length > 1 && args[1] == "--drawing") { DrawingMode.Run(args.Length > 2 ? args[2] : "", args.Length > 3 ? args[3] : @"D:\P5R_Extracted"); return; }
        if (args.Length > 2 && args[1] == "--grid") { GridMode.Run(args[2], args.Length > 4 ? float.Parse(args[3]) : null, args.Length > 4 ? float.Parse(args[4]) : null, args.Length > 5 ? args[5] : @"D:\P5R_Extracted"); return; }
        if (args.Length > 8 && args[1] == "--openwalk") { p5r.accessibility.Utils.Quiet = true; OpeningsMode.Line(args); return; }
        if (args.Length > 1 && args[1] == "--openings") { p5r.accessibility.Utils.Quiet = true; OpeningsMode.Run(args[0], args.Length > 2 ? args[2] : ""); return; }
        if (args.Length > 1 && args[1] == "--scan") { p5r.accessibility.Utils.Quiet = true; ScanMode.Run(args[0], args.Length > 2 ? args[2] : ""); return; }
        if (args.Length > 1 && args[1] == "--warp-reach") { p5r.accessibility.Utils.Quiet = true; WarpReach.Run(args); return; }
        if (args.Length > 1 && args[1] == "--door-reach") { p5r.accessibility.Utils.Quiet = true; DoorReach.Run(args[0], args.Length > 2 ? args[2] : null); return; }
        if (args.Length > 1 && args[1] == "--stops") { p5r.accessibility.Utils.Quiet = true; StopsMode.Run(args[0], args.Length > 2 ? args[2] : ""); return; }
        if (args.Length > 2 && args[1] == "--dead-triggers") { p5r.accessibility.Utils.Quiet = true; DeadTriggersMode.Run(args[0], args[2]); return; }
        if (args.Length > 2 && args[1] == "--streets") { p5r.accessibility.Utils.Quiet = true; foreach (var n in args.Skip(2)) { Console.WriteLine(n); StreetDump.Run(args[0], n); } return; }
        string filter = args.Length > 1 ? args[1] : "";
        var entrances = File.ReadAllLines(Path.Combine(args[0], "navmesh", "entrances.txt"))
            .Select(l => l.Split(' ')).GroupBy(p => p[0])
            .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList());
        int fields = 0, loaded = 0, pairs = 0, routed = 0, onMap = 0, points = 0, allIslands = 0;
        p5r.accessibility.Utils.Quiet = true;
        foreach (string file in Directory.GetFiles(Path.Combine(args[0], "navmesh"), Environment.GetEnvironmentVariable("WT_GLOB") ?? "F1*.tri").OrderBy(f => f))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!name.Contains(filter)) continue;
            fields++;
            int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
            var map = WalkMap.For(major, minor);
            if (map == null) { Console.WriteLine($"{name}: NO MAP"); continue; }
            loaded++;
            if (!entrances.TryGetValue(name, out var ents) || ents.Count == 0) { Console.WriteLine($"{name}: no entrances"); continue; }
            int open = ents.Count(e => map.OpenAt(e.X, e.Y, e.Z) > 0);
            onMap += open; points += ents.Count;
            int ok = 0;
            for (int i = 1; i < ents.Count; i++)
            {
                var path = map.FindPath(ents[0], ents[i]);
                if (path != null) ok++;
                // WT_CORNERS=1: every route's corners, for an exact old-vs-new comparison of a pathfinder change
                if (Environment.GetEnvironmentVariable("WT_CORNERS") == "1")
                    Console.WriteLine($"  {name} 0->{i}: " + (path == null ? "none" : string.Join(" ", path.Select(c => $"{c.X:F0},{c.Y:F0},{c.Z:F0}"))));
            }
            pairs += ents.Count - 1; routed += ok;
            // Walkable ISLANDS: entrances joined by a route share one (union-find over routes to each island's first member).
            var islands = new List<List<int>>();
            for (int i = 0; i < ents.Count; i++)
            {
                var home = islands.FirstOrDefault(g => map.FindPath(ents[g[0]], ents[i]) != null);
                if (home != null) home.Add(i); else islands.Add(new List<int> { i });
            }
            allIslands += islands.Count;
            Console.WriteLine($"{name}: entrances {ents.Count}, on open ground {open}, routes from the first {ok}/{ents.Count - 1}, " +
                $"islands {islands.Count} ({string.Join(" ", islands.Select(g => g.Count))})");
            // WT_ISLANDS=1: each island's entrances (index and place)
            if (Environment.GetEnvironmentVariable("WT_ISLANDS") == "1")
                foreach (var g in islands)
                    Console.WriteLine("  island: " + string.Join("; ", g.Select(k => $"{k} ({ents[k].X:F0}, {ents[k].Y:F0}, {ents[k].Z:F0})")));
        }
        Console.WriteLine($"TOTAL fields {fields}, maps {loaded}, entrances on open ground {onMap}/{points}, routes {routed}/{pairs}, islands {allIslands}");
    }
}
