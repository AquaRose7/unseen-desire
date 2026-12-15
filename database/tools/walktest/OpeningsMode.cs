using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --openings [filter] : THE OPENING WINDS on real floors (plan 2026-11-05-opening-winds). Per field (WT_GLOB, default
// F1*.tri = the Palaces; F0*.tri = the real world): from a start on open ground to every other entrance and to seeded open points,
// the route P guides along (WalkMap.FindPath) walked 40 cm a poll through OpeningRules with the wall sounds' own measure
// (WalkMap.ClearDistance), with the room cut's REAL WAYS in a Palace as OpeningWinds asks them (WT_REAL=0: without). Prints the
// meters walked, the winds, winds per 100 m and the most within any 10 m of one route; and RECALL: of the room cut's openings the
// routes pass beside (1 – 3 m off, walking across), how many were told (Haru, 2026-11-06: real ways first — "we don't leave
// important places or real turns"). WT_OPENV=1 lists every wind; WT_MISSED=1 every way passed and not told.
internal static class OpeningsMode
{
    internal static void Run(string dir, string filter)
    {
        var entrances = File.Exists(Path.Combine(dir, "navmesh", "entrances.txt"))
            ? File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
                .ToDictionary(g => g.Key, g => g.Select(p => new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))).ToList())
            : new();
        bool verbose = Environment.GetEnvironmentVariable("WT_OPENV") == "1";
        bool useReal = Environment.GetEnvironmentVariable("WT_REAL") != "0";
        double allMeters = 0;
        int allWinds = 0, fields = 0, worstWindow = 0, bursts = 0, notTold = 0, passed = 0, told = 0, unexplained = 0, realWinds = 0;
        string worstAt = "";
        HashSet<string>? outdoorIds = null;
        var missed = new List<string>();
        var why = new Dictionary<string, int>();
        var others = new List<string>();
        // WT_GLOB may list several patterns, comma-separated. ⚠ The REAL WORLD is F00? – F02? only (F001 – F022): F050 – F095 are Palace
        // ROOM TILES (WalkMap.Floor assembles a Palace floor from them), never a field of their own — "F0*.tri" swept 633 floors
        // of which ~480 were tiles (the night of 2026-11-06).
        var globs = (Environment.GetEnvironmentVariable("WT_GLOB") ?? "F1*.tri").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string file in globs.SelectMany(g => Directory.GetFiles(Path.Combine(dir, "navmesh"), g)).Distinct().OrderBy(f => f))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (!name.Contains(filter)) continue;
            int major = int.Parse(name.Substring(1, 3)), minor = int.Parse(name.Substring(5, 3));
            var map = WalkMap.For(major, minor);
            if (map == null) continue;
            var pts = new List<Vector3>();
            if (entrances.TryGetValue(name, out var ents)) pts.AddRange(ents.Where(e => map.OpenAt(e.X, e.Y, e.Z) > 0));
            pts.AddRange(ScanMode.Seeded(file, map, 21 - Math.Min(pts.Count, 10)));
            if (pts.Count < 2) continue;
            fields++;
            int passedBefore = passed, toldBefore = told;
            double meters = 0;
            int winds = 0, window = 0;
            float Clear(Vector3 from, Vector2 d) => map.ClearDistance(from, d.X, d.Y, OpeningRules.Foot.MaxRangeCm);
            var tuning = OpeningRules.Foot with
            {
                AlongCm = Env("WT_ALONG", OpeningRules.Foot.AlongCm), StartCm = Env("WT_START", OpeningRules.Foot.StartCm), QuietCm = Env("WT_QUIET", OpeningRules.Foot.QuietCm),
                WidthCm = Env("WT_WIDTH", OpeningRules.Foot.WidthCm), DepthPastCm = Env("WT_PAST", OpeningRules.Foot.DepthPastCm),
                BlockSpan = Env("WT_SPAN", OpeningRules.Foot.BlockSpan),
                WayCm = Env("WT_WAY", OpeningRules.Foot.WayCm), RealAlongCm = Env("WT_REALALONG", OpeningRules.Foot.RealAlongCm),
            };
            // the room cut, as OpeningWinds asks it in a Palace (no doors offline: the pinches alone); its openings are the real ways
            var rooms = major >= 100 && major < 200 ? map.Rooms(pts[0], Array.Empty<Vector3>()) : null;
            // another space, not a POCKET (a niche, a dead-end alcove: WalkMap.IsPocket) — the yardstick always; the rules too, unless
            // WT_POCKETS=keep (as shipped before the night of 2026-11-06's last fix)
            bool keepPockets = Environment.GetEnvironmentVariable("WT_POCKETS") == "keep";
            Func<Vector3, Vector3, bool>? CutReal(WalkMap.RoomMap? cut, bool pockets) => cut == null ? null
                : (h, p) => map.SpaceAt(cut, h) is { } a && map.SpaceAt(cut, p) is { } b && !ReferenceEquals(a, b) && (pockets || !map.IsPocket(cut, b));
            Func<Vector3, Vector3, bool>? real = useReal ? CutReal(rooms, false) : null;
            // the real world: the street graph — a way into another street or crossing is real (WT_STREETS=0: without)
            if (major < 100 && useReal && Environment.GetEnvironmentVariable("WT_STREETS") != "0"
                && map.Streets(pts[0], true, Array.Empty<WalkMap.Landmark>()) is { } streets)
                real = (h, p) => map.RegionAt(streets, h) is { } a && map.RegionAt(streets, p) is { } b && a.Id != b.Id;
            // WT_OUTDOORS=<file of field ids>: the RULES ask what the mod asks (OpeningWinds): outdoors the street graph, a small indoor
            // space (its street map up to ZoneTracker.IndoorRoomsM2 = 400 m2) the room cut, a big indoor space nothing — the yardstick
            // (real) stays the street graph's
            Func<Vector3, Vector3, bool>? rulesReal = rooms != null && useReal ? CutReal(rooms, keepPockets) : real;
            if (major < 100 && Environment.GetEnvironmentVariable("WT_OUTDOORS") is { } outFile)
            {
                outdoorIds ??= File.ReadAllLines(outFile).Select(l => l.Split('\t')[0].Trim()).Where(l => l.Length > 0).ToHashSet();
                if (outdoorIds.Contains(name)) rulesReal = real;
                else if (map.Streets(pts[0], false, Array.Empty<WalkMap.Landmark>()) is { AreaM2: <= 400f })
                    rulesReal = CutReal(map.Rooms(pts[0], Array.Empty<Vector3>()), keepPockets);
                else   // a big indoor space: the room cut as the mod asks it (since the night of 2026-11-06); WT_BIGINDOOR=careful the old rule
                    rulesReal = Environment.GetEnvironmentVariable("WT_BIGINDOOR") switch
                    {
                        "careful" => null,
                        "streets" => real,
                        _ => CutReal(map.Rooms(pts[0], Array.Empty<Vector3>()), keepPockets),
                    };
            }
            var ways = rooms?.Rooms.SelectMany(r => r.Openings.Where(o => o.WidthM <= Env("WT_WAYM", 3f)).Select(o => o.At)).ToList() ?? new List<Vector3>();   // doors and corridor mouths, not a room running on wide open
            foreach (var to in pts.Skip(1))
            {
                var corners = map.FindPath(pts[0], to);
                if (corners is not { Count: > 0 }) continue;
                var rules = new OpeningRules();
                var at = new List<(float S, Vector3 P, Vector2 Dir)>();   // where along this route a wind came, and which way
                var walkedAt = new List<(float S, Vector3 P, Vector2 Walk)>();
                var said = new List<(float S, Vector2 Dir, string Why)>();
                var states = new List<(float S, (float Line, float Far, bool InWay, float Off, bool Armed)[] St)>();
                float walked = 0f;
                var prev = pts[0];
                foreach (var c in corners)
                {
                    float leg = Vector3.Distance(new(prev.X, 0, prev.Z), new(c.X, 0, c.Z));
                    int steps = Math.Max(1, (int)(leg / 40f));
                    var legDir = leg > 1f ? Vector2.Normalize(new Vector2(c.X - prev.X, c.Z - prev.Z)) : Vector2.Zero;
                    for (int s = 1; s <= steps; s++)
                    {
                        var p = Vector3.Lerp(prev, c, s / (float)steps);
                        float sNow = walked + leg * s / steps;
                        walkedAt.Add((sNow, p, legDir));
                        var stepWinds = rules.Step(p, Clear, tuning, Environment.GetEnvironmentVariable("WT_RULESREAL") == "0" ? null : rulesReal);
                        notTold += rules.NotTold.Count;
                        foreach (var n in rules.NotTold) said.Add((sNow, n.Dir, n.Why));
                        states.Add((sNow, OpeningRules.Directions.Select(rules.State).ToArray()));
                        foreach (var w in stepWinds)
                        {
                            at.Add((sNow, p, w));
                            // which rule told it: a REAL way (the rules' own test, 1.5 / 3 / 4.5 m in) or the careful same-room rules
                            if (rulesReal != null && new[] { 150f, 300f, 450f }.Any(k => rulesReal(p, new Vector3(p.X + w.X * k, p.Y, p.Z + w.Y * k)))) realWinds++;
                            if (verbose) Console.WriteLine($"    {name} wind {Compass(w)} at ({p.X:F0}, {p.Y:F0}, {p.Z:F0}), {sNow / 100:F1} m along the route to ({to.X:F0}, {to.Y:F0}, {to.Z:F0})");
                        }
                    }
                    walked += leg;
                    prev = c;
                }
                meters += walked / 100.0;
                winds += at.Count;
                for (int i = 0; i < at.Count; i++)
                {
                    int n = at.Count(a => a.S >= at[i].S && a.S < at[i].S + 1000f);
                    if (n >= 3) bursts++;
                    if (n > window) window = n;
                    if (n > worstWindow) (worstWindow, worstAt) = (n, $"{name} at {at[i].S / 100:F0} m of the route to ({to.X:F0}, {to.Y:F0}, {to.Z:F0})");
                    // a wind with no opening of the room cut within 4 m in its direction: a way the cut does not know (or a false one)
                    var (_, wp, wd) = at[i];
                    if (ways.Count > 0 && !ways.Any(o => { var v = new Vector2(o.X - wp.X, o.Z - wp.Z); float l = v.Length(); return l < 400f && MathF.Abs(o.Y - wp.Y) < 200f && (l < 50f || Vector2.Dot(v / l, wd) > 0.6f); }))
                        unexplained++;
                }
                // RECALL against the GEOMETRY, not the rules: every place a side of the route (walking across it, within 30 degrees) opens —
                // from within 6 m to 2 m deeper inside 80 cm of walking, 80 cm wide along the walk — into another room, corridor or
                // passage of the room cut (or off a corridor he walks): a real way. Told = a wind within 3 m of the route there, its way.
                if (real != null)
                {
                    var events = new List<(float S, Vector3 P, Vector2 Dir, float Before, float Now)>();
                    for (int j = 1; j < walkedAt.Count; j++)
                    {
                        var (sj, pj, wj) = walkedAt[j];
                        if (wj == Vector2.Zero || sj < 600f) continue;
                        foreach (var way in OpeningRules.Directions)
                        {
                            if (MathF.Abs(Vector2.Dot(wj, way)) > 0.5f) continue;
                            float before = float.MaxValue;
                            for (int back = j - 1; back >= 0 && sj - walkedAt[back].S <= 80f; back--) before = MathF.Min(before, Clear(walkedAt[back].P, way));
                            if (before == float.MaxValue || before > 600f) continue;
                            float now = Clear(pj, way);
                            if (now < before + 200f || now < 300f) continue;
                            bool wide = true;
                            for (float f = 20f; f <= 80f && wide; f += 20f)
                            {
                                var q = new Vector3(pj.X + wj.X * f, pj.Y, pj.Z + wj.Y * f);
                                wide = Clear(q, way) >= before + 200f;
                            }
                            if (!wide) continue;
                            float inside = before + 150f;
                            if (!real(pj, new Vector3(pj.X + way.X * inside, pj.Y, pj.Z + way.Y * inside))) continue;
                            if (events.Any(e => sj - e.S < 200f && Vector2.Dot(e.Dir, way) > 0.5f)) continue;   // the same way, seen again
                            events.Add((sj, pj, way, before, now));
                        }
                    }
                    foreach (var (se, pe, de, eb, en) in events)
                    {
                        passed++;
                        if (at.Any(w => MathF.Abs(w.S - se) <= 300f && Vector2.Dot(w.Dir, de) > 0.6f)) { told++; continue; }
                        var reason = said.Where(n => MathF.Abs(n.S - se) <= 120f && Vector2.Dot(n.Dir, de) > 0.6f).Select(n => n.Why.Split(' ')[0] + " " + (n.Why.Split(' ').Length > 1 ? n.Why.Split(' ')[1] : "")).FirstOrDefault();
                        if (reason == null)
                        {
                            // the rules' own state for that direction just before: why no way was seen
                            int di = Array.FindIndex(OpeningRules.Directions, x => Vector2.Dot(x, de) > 0.99f);
                            var st = states.LastOrDefault(x => x.S < se - 1f).St;
                            reason = st == null ? "no state" : st[di] switch
                            {
                                { InWay: true } => "still in an earlier way",
                                { Line: var l } when float.IsNaN(l) => "no wall line (not walled)",
                                { Far: var f, Line: var l2 } when f > l2 + 80f => "the wall's farthest too far",
                                _ => "other",
                            };
                            if (reason == "other" && others.Count < 30)
                                others.Add($"    other: {name} {Compass(de)} at ({pe.X:F0}, {pe.Y:F0}, {pe.Z:F0}) before {eb:F0} now {en:F0} | line {st![di].Line:F0} far {st[di].Far:F0} off {st[di].Off:F0} armed {st[di].Armed}");
                        }
                        why[reason] = why.GetValueOrDefault(reason) + 1;
                        if (missed.Count < 400) missed.Add($"    {name} way {Compass(de)} at ({pe.X:F0}, {pe.Y:F0}, {pe.Z:F0}), {se / 100:F1} m along the route from ({pts[0].X:F0}, {pts[0].Y:F0}, {pts[0].Z:F0}) to ({to.X:F0}, {to.Y:F0}, {to.Z:F0}): {reason}");
                    }
                }
            }
            allMeters += meters;
            allWinds += winds;
            Console.WriteLine($"{name}: {meters:F0} m walked, {winds} winds, {(meters > 0 ? winds * 100 / meters : 0):F1} per 100 m, at most {window} in 10 m, real ways told {told - toldBefore} of {passed - passedBefore}");
        }
        if (Environment.GetEnvironmentVariable("WT_MISSED") == "1") foreach (var m in missed) Console.WriteLine(m);
        foreach (var (r, n) in why.OrderByDescending(kv => kv.Value)) Console.WriteLine($"  missed: {n} x {r}");
        if (Environment.GetEnvironmentVariable("WT_OTHERS") == "1") foreach (var o in others) Console.WriteLine(o);
        Console.WriteLine($"TOTAL fields {fields}: {allMeters:F0} m, {allWinds} winds, {(allMeters > 0 ? allWinds * 100 / allMeters : 0):F1} per 100 m ({notTold * 100 / Math.Max(allMeters, 1):F1} not told); 3+ within 10 m: {bursts} times; most in 10 m: {worstWindow} ({worstAt}); into a real way {realWinds}, by the careful same-space rules {allWinds - realWinds}");
        if (passed > 0)
            Console.WriteLine($"RECALL real ways passed (the geometry + the room cut): {told} of {passed} told ({100.0 * told / passed:F0} %); winds with no opening of the cut near them: {unexplained} of {allWinds}");
    }

    /// <summary>walktest &lt;dir&gt; --openwalk MAJOR MINOR Y x0 z0 x1 z1 [x2 z2 …] : one walk along a line, 40 cm a poll (WT_STEP), every
    /// poll's eight distances (east first, clockwise as the map shows: east, south east, south …), the armed ones and the winds.</summary>
    internal static void Line(string[] args)
    {
        var map = WalkMap.For(int.Parse(args[2]), int.Parse(args[3]))!;
        float y = float.Parse(args[4]);
        var pts = new List<Vector3>();
        for (int i = 5; i + 1 < args.Length; i += 2) pts.Add(new Vector3(float.Parse(args[i]), y, float.Parse(args[i + 1])));
        var tuning = OpeningRules.Foot with
        {
            AlongCm = Env("WT_ALONG", OpeningRules.Foot.AlongCm), StartCm = Env("WT_START", OpeningRules.Foot.StartCm), QuietCm = Env("WT_QUIET", OpeningRules.Foot.QuietCm),
            WidthCm = Env("WT_WIDTH", OpeningRules.Foot.WidthCm), DepthPastCm = Env("WT_PAST", OpeningRules.Foot.DepthPastCm),
            WayCm = Env("WT_WAY", OpeningRules.Foot.WayCm), RealAlongCm = Env("WT_REALALONG", OpeningRules.Foot.RealAlongCm),
        };
        float step = Env("WT_STEP", 40f);
        float Clear(Vector3 from, Vector2 d) => map.ClearDistance(from, d.X, d.Y, tuning.MaxRangeCm);
        var rooms = int.Parse(args[2]) is >= 100 and < 200 && Environment.GetEnvironmentVariable("WT_REAL") != "0" ? map.Rooms(pts[0], Array.Empty<Vector3>()) : null;
        Func<Vector3, Vector3, bool>? real = rooms == null ? null
            : (h, p) => map.SpaceAt(rooms, h) is { } a && map.SpaceAt(rooms, p) is { } b && !ReferenceEquals(a, b)
                        && (Environment.GetEnvironmentVariable("WT_POCKETS") == "keep" || !map.IsPocket(rooms, b));
        // the real world: the street graph, as the sweep asks it
        if (int.Parse(args[2]) < 100 && Environment.GetEnvironmentVariable("WT_REAL") != "0"
            && map.Streets(pts[0], true, Array.Empty<WalkMap.Landmark>()) is { } streets)
            real = (h, p) => map.RegionAt(streets, h) is { } a && map.RegionAt(streets, p) is { } b && a.Id != b.Id;
        var rules = new OpeningRules();
        for (int k = 0; k + 1 < pts.Count; k++)
        {
            var a = pts[k]; var b = pts[k + 1];
            int steps = Math.Max(1, (int)(Vector3.Distance(a, b) / step));
            for (int s = 0; s <= steps; s++)
            {
                if (k > 0 && s == 0) continue;
                var p = Vector3.Lerp(a, b, s / (float)steps);
                var winds = rules.Step(p, Clear, tuning, real);
                string dists = string.Join(" ", OpeningRules.Directions.Select(d => $"{Clear(p, d):F0}"));
                string armed = string.Join(",", rules.Armed.Select(t => Compass(t.Dir)));
                Console.WriteLine($"({p.X:F0}, {p.Z:F0})  {dists}  armed [{armed}]{(winds.Count > 0 ? "  WIND " + string.Join(", ", winds.Select(Compass)) : "")}{string.Concat(rules.NotTold.Select(n => $"  (not told {Compass(n.Dir)}: {n.Why})"))}");
                if (Environment.GetEnvironmentVariable("WT_STATE") == "1")   // each direction's line / farthest / off / in a way
                    Console.WriteLine("      " + string.Join(" | ", OpeningRules.Directions.Select(d => rules.State(d) is var st ? $"{Compass(d)} L{st.Line:F0} F{st.Far:F0} O{st.Off:F0}{(st.InWay ? " way" : "")}" : "")));
            }
        }
    }

    private static float Env(string name, float fallback) => float.TryParse(Environment.GetEnvironmentVariable(name), out float v) ? v : fallback;

    private static string Compass(Vector2 d)
    {
        // north is -z (Compass.Toward)
        string[] names = { "east", "south east", "south", "south west", "west", "north west", "north", "north east" };
        float a = MathF.Atan2(d.Y, d.X) * 180f / MathF.PI;
        return names[((int)MathF.Round(a / 45f) % 8 + 8) % 8];
    }
}
