using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE STREET GRAPH — the walkable space as STREETS, CROSSINGS and DEAD ENDS, so a place can be
/// called what a person would call it (Haru's design, 2026-09-19): you are on a street; in the
/// square of a crossing you hear the ways out; past it you are on whichever street you took.
///
/// Method: walking distance from one fixed seed cuts the space into bands (like growth rings).
/// Inside one band, each connected piece is a cross-section of one street. Where a piece has
/// TWO OR MORE pieces continuing it in the next band, the street forks there — a crossing. A
/// piece with nothing after it is a dead end. Chains of pieces between crossings are streets.
/// Short stubs (a booth, a niche between two parked cars) are folded back into their street.
/// A loop closes where two chains meet again; that meeting piece simply continues a street.
///
/// ⚠ Tried first and thrown away (RE_FINDINGS §29, §31): splitting by SHAPE (clearance
/// watershed) and by WIDTH class — a town of similar-width streets has neither pinches nor
/// width boundaries; both gave one giant piece.
/// </summary>
internal sealed partial class WalkMap
{
    private const float BandCm = 250f;           // thickness of a growth ring
    private const float StubAreaM2 = 5f;         // a side piece smaller than this is not a street

    internal enum RegionKind { Street, Crossing }

    internal sealed class Region
    {
        public int Id;
        public RegionKind Kind;
        public Vector3 Centre;
        public float AreaM2, LengthM, WidthM;
        public bool DeadEnd;                      // a street with a free end
        public readonly List<int> Neighbours = new();
        public string Name = "";
        /// <summary>The name as SAID, in the game's language (ModWords): built beside <see cref="Name"/>, which the code compares.</summary>
        public string Said = "";
        public int Group = -1;                    // streets that run on through a crossing share a group — and a name
        public readonly List<Node> Cells = new();
    }

    internal sealed class StreetMap
    {
        public readonly Dictionary<Node, int> RegionOf = new();
        public readonly List<Region> Regions = new();
        public Vector3 Centre;
        public float AreaM2;
        public string LandmarkKey = "";
        /// <summary>Every cell of the island it was built for — some (stubs, slivers) are in no region: asked from one of
        /// those, the cache missed and a NEW map was built and KEPT on every poll (ZoneTracker's street labels, the overworld;
        /// CorridorGuide's spiral landing repeated its line, 2026-10-17).</summary>
        public HashSet<Node> Space = new();
    }

    private readonly List<StreetMap> _streetMaps = new();

    /// <summary>The street graph of the space connected to a position (built once, kept).</summary>
    /// <summary>A fixed named place that can lend a street its name: exits and buildings, never
    /// NPCs or story-gated things (Haru, 2026-09-23 — a street's name must not change one day).</summary>
    internal readonly record struct Landmark(string Name, Vector3 Position, int Rank);

    /// <param name="landmarks">The area's fixed named places; the graph is rebuilt when the set changes.</param>
    /// <param name="placeName">The field's own place name when it names a street ("Central Street"): its biggest street takes it.</param>
    /// <param name="paths">Outdoors on open ground (a beach, a park: ZoneTracker.IsOpenGround): the strips are paths, not streets.</param>
    internal StreetMap? Streets(Vector3 around, bool outdoors, IReadOnlyList<Landmark> landmarks, string? placeName = null, bool paths = false)
    {
        if (!TrySnap(around, out Node start)) return null;
        // the words too: indoors / streets / paths name one island's strips three ways (a map named indoors was handed to an outdoor ask with no landmarks)
        string key = string.Join("|", landmarks.Select(l => l.Name)) + "#" + placeName + "#" + (!outdoors ? "i" : paths ? "p" : "s");
        int gen;
        lock (_streetMaps)
        {
            foreach (var known in _streetMaps) if (known.Space.Contains(start) && known.LandmarkKey == key) return known;
            gen = _streetsGen;
        }
        // Built OUTSIDE the lock, as the room cut is: SetClosedDoors (the Flow worker) waits on this lock (full review, 2026-10-26).
        var space = Reachable(start);
        var map = BuildStreets(space);
        map.Space = space;
        NameStreets(map, outdoors, landmarks, placeName, paths);
        map.LandmarkKey = key;
        lock (_streetMaps)
        {
            foreach (var known in _streetMaps) if (known.Space.Contains(start) && known.LandmarkKey == key) return known;   // another thread was quicker
            if (gen != _streetsGen) return map;   // a door locked meanwhile changed the map: use this once, keep none
            // TWO keys may share an island — indoors in the real world ZoneTracker's (named by its landmarks) and CorridorGuide's
            // / the map cursor's (none): keep both, so neither rebuilds the other's map; a third (the landmarks changed) drops the
            // oldest of that island (review, 2026-10-18)
            var island = _streetMaps.Where(known => known.Space.Contains(start)).ToList();
            if (island.Count >= 2) _streetMaps.Remove(island[0]);
            _streetMaps.Add(map);
            return map;
        }
    }

    /// <summary>Bumped whenever the map changes under the street graphs (a door learned locked, <see cref="SetClosedDoors"/>).</summary>
    private int _streetsGen;

    /// <summary>A street region's long axis (compass bearing folded to 0..180, from its cells' spread) and the way to each
    /// region it joins (from its middle to that region's nearest cell) — slash's street line (StreetWords).</summary>
    internal (float AxisDeg, List<(float Dx, float Dz)> Ways) StreetShape(StreetMap map, Region r)
    {
        var pts = r.Cells.Select(CentreOf).ToList();
        if (pts.Count == 0) return (0f, new());
        float mx = pts.Average(p => p.X), mz = pts.Average(p => p.Z), sxx = 0, szz = 0, sxz = 0;
        foreach (var p in pts) { sxx += (p.X - mx) * (p.X - mx); szz += (p.Z - mz) * (p.Z - mz); sxz += (p.X - mx) * (p.Z - mz); }
        float a = 0.5f * MathF.Atan2(2f * sxz, sxx - szz);   // the principal axis, in the x / z plane
        float ax = MathF.Cos(a), az = MathF.Sin(a);
        float bearing = ((MathF.Atan2(ax, -az) * 180f / MathF.PI) % 180f + 180f) % 180f;
        var ways = new List<(float, float)>();
        foreach (int id in r.Neighbours)
        {
            if (id < 0 || id >= map.Regions.Count || map.Regions[id].Cells.Count == 0) continue;
            var near = map.Regions[id].Cells.Select(CentreOf).MinBy(c => (c.X - mx) * (c.X - mx) + (c.Z - mz) * (c.Z - mz));
            ways.Add((near.X - mx, near.Z - mz));
        }
        return (bearing, ways);
    }

    internal Region? RegionAt(StreetMap map, Vector3 position)
        => TrySnap(position, out Node n, 2) && map.RegionOf.TryGetValue(n, out int id) ? map.Regions[id] : null;

    private IEnumerable<(Node node, float cost)> Steps(Node n)
    {
        int ci = n.Cell % _w, cj = n.Cell / _w;
        float y = HeightOf(n);
        for (int dj = -1; dj <= 1; dj++)
            for (int di = -1; di <= 1; di++)
            {
                if (di == 0 && dj == 0) continue;
                int layer = Neighbour(ci + di, cj + dj, y);
                if (layer >= 0) yield return (new Node((cj + dj) * _w + ci + di, layer), (di != 0 && dj != 0 ? 1.4142f : 1f) * _cell);
            }
    }

    private StreetMap BuildStreets(HashSet<Node> space)
    {
        // A FIXED seed, so the graph does not depend on where the player happened to stand.
        Node seed = space.MinBy(n => (n.Cell, n.Layer));

        var dist = new Dictionary<Node, float>(space.Count) { [seed] = 0 };
        var open = new PriorityQueue<Node, float>();
        open.Enqueue(seed, 0);
        while (open.TryDequeue(out Node cur, out float d))
        {
            if (d > dist[cur]) continue;
            foreach (var (next, cost) in Steps(cur))
                if (space.Contains(next) && (!dist.TryGetValue(next, out float old) || old > d + cost)) { dist[next] = d + cost; open.Enqueue(next, d + cost); }
        }

        // pieces: connected cells of one band
        var piece = new Dictionary<Node, int>(space.Count);
        var cells = new List<List<Node>>();
        foreach (Node n in space)
        {
            if (piece.ContainsKey(n) || !dist.ContainsKey(n)) continue;
            int band = (int)(dist[n] / BandCm), id = cells.Count;
            var list = new List<Node>();
            var stack = new Stack<Node>();
            stack.Push(n); piece[n] = id;
            while (stack.TryPop(out Node c))
            {
                list.Add(c);
                foreach (var (o, _) in Steps(c))
                    if (dist.ContainsKey(o) && !piece.ContainsKey(o) && (int)(dist[o] / BandCm) == band) { piece[o] = id; stack.Push(o); }
            }
            cells.Add(list);
        }

        var links = cells.Select(_ => new HashSet<int>()).ToList();
        foreach (var (n, id) in piece)
            foreach (var (o, _) in Steps(n))
                if (piece.TryGetValue(o, out int other) && other != id) { links[id].Add(other); links[other].Add(id); }

        // fold stubs: a leaf chain too small to be a street joins the piece it hangs from
        float cellM2 = _cell * _cell / 10000f;
        var into = Enumerable.Range(0, cells.Count).ToArray();
        int Root(int p) { while (into[p] != p) p = into[p] = into[into[p]]; return p; }
        var area = cells.Select(c => c.Count * cellM2).ToList();
        bool folded = true;
        while (folded)
        {
            folded = false;
            for (int p = 0; p < cells.Count; p++)
            {
                if (Root(p) != p) continue;
                var around = links[p].Select(Root).Where(r => r != p).Distinct().ToList();
                if (around.Count != 1 || area[p] >= StubAreaM2) continue;
                int host = around[0];
                if (links[host].Select(Root).Where(r => r != host).Distinct().Count() < 3) continue;   // only a SIDE stub, never a street's own end
                into[p] = host; area[host] += area[p];
                foreach (int l in links[p]) links[host].Add(l);
                folded = true;
            }
        }
        List<int> Around(int p) => links[p].Select(Root).Where(r => r != p).Distinct().ToList();   // a host already holds its stubs' links

        // crossings = pieces with three or more ways out; touching crossings are one crossing
        var roots = Enumerable.Range(0, cells.Count).Where(p => Root(p) == p).ToList();
        var ways = roots.ToDictionary(p => p, Around);
        var regionOfPiece = new Dictionary<int, int>();
        var map = new StreetMap();
        Region New(RegionKind kind) { var r = new Region { Id = map.Regions.Count, Kind = kind }; map.Regions.Add(r); return r; }

        foreach (int p in roots.Where(p => ways[p].Count >= 3))
        {
            if (regionOfPiece.ContainsKey(p)) continue;
            var region = New(RegionKind.Crossing);
            var stack = new Stack<int>(); stack.Push(p); regionOfPiece[p] = region.Id;
            while (stack.TryPop(out int c))
                foreach (int o in ways[c]) if (ways[o].Count >= 3 && regionOfPiece.TryAdd(o, region.Id)) stack.Push(o);
        }
        foreach (int p in roots.Where(p => ways[p].Count < 3))
        {
            if (regionOfPiece.ContainsKey(p)) continue;
            var region = New(RegionKind.Street);
            var stack = new Stack<int>(); stack.Push(p); regionOfPiece[p] = region.Id;
            while (stack.TryPop(out int c))
            {
                if (ways[c].Count <= 1) region.DeadEnd = true;
                foreach (int o in ways[c]) if (ways[o].Count < 3 && regionOfPiece.TryAdd(o, region.Id)) stack.Push(o);
            }
        }

        // measure
        var sums = map.Regions.Select(_ => (sum: Vector3.Zero, count: 0, pieces: 0)).ToList();
        foreach (var (n, p) in piece)
        {
            int r = regionOfPiece[Root(p)];
            map.RegionOf[n] = r;
            map.Regions[r].Cells.Add(n);
            var s = sums[r]; sums[r] = (s.sum + CentreOf(n), s.count + 1, s.pieces);
        }
        foreach (int p in roots) { int r = regionOfPiece[p]; var s = sums[r]; sums[r] = (s.sum, s.count, s.pieces + 1); }
        foreach (var region in map.Regions)
        {
            var s = sums[region.Id];
            region.Centre = s.sum / Math.Max(s.count, 1);
            region.AreaM2 = s.count * cellM2;
            region.LengthM = s.pieces * BandCm / 100f;
            region.WidthM = region.AreaM2 / MathF.Max(region.LengthM, 0.01f);
        }
        foreach (int p in roots)
            foreach (int o in ways[p])
                if (regionOfPiece[p] != regionOfPiece[o] && !map.Regions[regionOfPiece[p]].Neighbours.Contains(regionOfPiece[o]))
                    map.Regions[regionOfPiece[p]].Neighbours.Add(regionOfPiece[o]);

        map.AreaM2 = map.Regions.Sum(r => r.AreaM2);
        map.Centre = new Vector3(map.Regions.Sum(r => r.Centre.X * r.AreaM2), 0, map.Regions.Sum(r => r.Centre.Z * r.AreaM2)) / MathF.Max(map.AreaM2, 0.01f);
        return map;
    }

    // ── names ────────────────────────────────────────────────────────────────────────────

    private static readonly string[] Winds = { "north", "north east", "east", "south east", "south", "south west", "west", "north west" };
    private static string Wind(float dx, float dz)
    {
        float bearing = (MathF.Atan2(dx, -dz) * 180f / MathF.PI + 360f) % 360f;   // north = -Z (RE_FINDINGS §24)
        return Winds[(int)MathF.Round(bearing / 45f) % 8];
    }

    /// <summary>For CorridorGuide: where a neighbouring region lies from a region (<see cref="ArmPoint"/>), and a region's
    /// mean floor height (a neighbour 1.5 m above or below is a flight of stairs away). Read-only.</summary>
    internal Vector3 ArmPointOf(Region from, Region arm) => ArmPoint(from, arm);
    internal float AverageHeight(Region r) => r.Cells.Count == 0 ? 0f : r.Cells.Average(n => HeightOf(n));

    /// <summary>Where a neighbouring region lies as seen from a crossing: the direction to the
    /// part of it within a few metres, not to its far-off middle.</summary>
    private Vector3 ArmPoint(Region crossing, Region arm)
    {
        var near = arm.Cells.Select(CentreOf).Where(c => Vector3.Distance(c, crossing.Centre) < 700f).ToList();
        return near.Count == 0 ? arm.Centre : new Vector3(near.Average(c => c.X), near.Average(c => c.Y), near.Average(c => c.Z));
    }

    /// <summary>
    /// Automatic names. A street that runs STRAIGHT ON through a crossing keeps its name (the
    /// two arms most nearly opposite each other are one street). Per floor, the biggest street
    /// is "main"; the others are named by where they lie from the middle of the map, with the
    /// way they run added only when two would otherwise share a name. Authored names can
    /// replace these per field later.
    /// </summary>
    /// <summary>
    /// NAMES. A street is called after the most important fixed place on it — "Station street",
    /// "Leblanc street", "Theater lane" — because a place is what a person remembers; the compass
    /// name ("north east alley") is only for a street with nothing on it (Haru, 2026-09-23). Rank:
    /// exits and stations first, then buildings and shops. A street that runs straight on through
    /// a crossing keeps one name on both sides. A crossing says the streets it joins.
    /// </summary>
    /// THE GAME'S OWN NAME first (2026-10-18, live: Shibuya's Central Street was "Crêpe Shop street, dead end"): an outdoor field
    /// whose place name is a street gives that name to its biggest street; and a street with a fixed place on it (a door, a
    /// way to the next area) is no "dead end" — that end leads somewhere.
    private void NameStreets(StreetMap map, bool outdoors, IReadOnlyList<Landmark> landmarks, string? placeName = null, bool paths = false)
    {
        var streets = map.Regions.Where(r => r.Kind == RegionKind.Street).ToList();
        foreach (var s in streets) s.Group = s.Id;
        int GroupOf(Region r) { while (map.Regions[r.Group].Group != r.Group) r.Group = map.Regions[r.Group].Group; return r.Group; }

        foreach (var crossing in map.Regions.Where(r => r.Kind == RegionKind.Crossing))
        {
            var arms = crossing.Neighbours.Select(id => map.Regions[id]).Where(r => r.Kind == RegionKind.Street)
                .Select(r => (region: r, dir: Vector3.Normalize(ArmPoint(crossing, r) - crossing.Centre) * new Vector3(1, 0, 1))).ToList();
            var used = new HashSet<int>();
            foreach (var pair in (from a in arms from b in arms where a.region.Id < b.region.Id
                                  let dot = Vector3.Dot(a.dir, b.dir) where dot < -0.75f orderby dot select (a, b)))
            {
                if (!used.Add(pair.a.region.Id) || !used.Add(pair.b.region.Id)) { used.Remove(pair.a.region.Id); continue; }
                map.Regions[GroupOf(pair.b.region)].Group = GroupOf(pair.a.region);
            }
        }

        var groups = streets.GroupBy(GroupOf).Select(g => new
        {
            Id = g.Key, Members = g.ToList(), Area = g.Sum(r => r.AreaM2),
            Width = g.Sum(r => r.AreaM2) / MathF.Max(g.Sum(r => r.LengthM), 0.01f),
            Centre = new Vector3(g.Sum(r => r.Centre.X * r.AreaM2), g.Sum(r => r.Centre.Y * r.AreaM2), g.Sum(r => r.Centre.Z * r.AreaM2)) / MathF.Max(g.Sum(r => r.AreaM2), 0.01f),
        }).ToList();

        var biggest = groups.Count > 0 ? groups.MaxBy(g => g.Area)!.Id : -1;
        foreach (var floor in groups.GroupBy(g => (int)MathF.Round(g.Centre.Y / 250f)))
        {
            var main = floor.MaxBy(g => g.Area)!;
            var names = new Dictionary<int, string>();
            var said = new Dictionary<int, string>();   // the same names in the game's language (ModWords), for the speech
            var taken = new HashSet<string>();
            foreach (var g in floor.OrderByDescending(g => g.Area))
            {
                if (outdoors && placeName != null && g.Id == biggest) { names[g.Id] = said[g.Id] = placeName; continue; }
                // open ground (a beach, a park): one word whatever the width - "main path", not "main street" on the sand (Haru, 2026-12-15)
                string kind = outdoors ? (paths ? "path" : g.Width < 2.2f ? "alley" : "street") : (g.Width < 1.6f ? "passage" : "corridor");
                // the best landmark within reach of any of this street's cells, not yet used by a bigger street
                var cells = g.Members.SelectMany(r => r.Cells).Select(CentreOf).ToList();
                var best = landmarks
                    .Where(l => !taken.Contains(l.Name) && cells.Any(c => MathF.Abs(c.X - l.Position.X) < 350f && MathF.Abs(c.Z - l.Position.Z) < 350f && MathF.Abs(c.Y - l.Position.Y) < 250f))
                    .OrderBy(l => l.Rank).ThenBy(l => cells.Min(c => (c.X - l.Position.X) * (c.X - l.Position.X) + (c.Z - l.Position.Z) * (c.Z - l.Position.Z)))
                    .Select(l => l.Name).FirstOrDefault();
                if (best != null)
                {
                    taken.Add(best);
                    string named = outdoors && !paths ? (g.Width < 2.2f ? "lane" : "street") : kind;
                    names[g.Id] = $"{ShortName(best)} {named}";
                    said[g.Id] = NamedSaid(named, ShortName(best));
                }
                else
                {
                    string wind = Wind(g.Centre.X - map.Centre.X, g.Centre.Z - map.Centre.Z);
                    names[g.Id] = g == main ? $"main {kind}" : $"{wind} {kind}";
                    said[g.Id] = g == main ? MainSaid(kind) : WindSaid(kind, Compass.Say(wind));
                }
            }
            foreach (var clash in floor.GroupBy(g => names[g.Id]).Where(c => c.Count() > 1))
            {
                int n = 0;
                foreach (var g in clash.OrderByDescending(g => g.Area))
                {
                    if (++n == 1) continue;
                    names[g.Id] = $"{names[g.Id]} {n}";
                    said[g.Id] = $"{said[g.Id]} {n}";
                }
            }
            foreach (var g in floor)
                foreach (var r in g.Members)
                {
                    bool wayOff = landmarks.Any(l => r.Cells.Any(n => { var c = CentreOf(n); return MathF.Abs(c.X - l.Position.X) < 350f && MathF.Abs(c.Z - l.Position.Z) < 350f && MathF.Abs(c.Y - l.Position.Y) < 250f; }));
                    bool deadEnd = r.DeadEnd && g.Members.Count == 1 && !wayOff;
                    r.Name = names[g.Id] + (deadEnd ? ", dead end" : "");
                    r.Said = said[g.Id] + (deadEnd ? ModWords.Get("nav.street.dead_end", ", dead end") : "");
                }
        }

        foreach (var crossing in map.Regions.Where(r => r.Kind == RegionKind.Crossing))
        {
            var ways = crossing.Neighbours.Select(id => map.Regions[id])
                .Select(r => Wind(ArmPoint(crossing, r).X - crossing.Centre.X, ArmPoint(crossing, r).Z - crossing.Centre.Z)).Distinct().ToList();
            // Fewer than three ways is not a crossing to a walker (a fork whose third arm was a
            // folded stub): it simply belongs to the street running through it.
            // "crossing: Station street west, Supermarket street east, Theater lane south"
            var joins = crossing.Neighbours.Select(id => map.Regions[id]).Where(r => r.Kind == RegionKind.Street)
                .Select(r => (name: r.Name.Replace(", dead end", ""), wind: Wind(ArmPoint(crossing, r).X - crossing.Centre.X, ArmPoint(crossing, r).Z - crossing.Centre.Z)))   // lang: mod text
                .GroupBy(a => a.name).Select(grp => grp.Count() == 1 ? $"{grp.Key} {grp.First().wind}" : $"{grp.Key} {string.Join(" and ", grp.Select(a => a.wind).Distinct())}")
                .ToList();
            crossing.Name = ways.Count >= 3 ? "crossing: " + string.Join(", ", joins)
                : crossing.Neighbours.Select(id => map.Regions[id]).OrderByDescending(r => r.AreaM2).FirstOrDefault()?.Name.Replace(", dead end", "") ?? "";   // lang: mod text
            // the same, as said: each street's said name, its ways in the game's language
            var saidJoins = crossing.Neighbours.Select(id => map.Regions[id]).Where(r => r.Kind == RegionKind.Street)
                .Select(r => (name: r.Name.Replace(", dead end", ""), said: StripDeadEnd(r.Said),   // lang: mod text
                              wind: Compass.Say(Wind(ArmPoint(crossing, r).X - crossing.Centre.X, ArmPoint(crossing, r).Z - crossing.Centre.Z))))
                .GroupBy(a => a.name)
                .Select(grp => $"{grp.First().said} {string.Join(ModWords.Get("nav.fn.and", " and "), grp.Select(a => a.wind).Distinct())}")
                .ToList();
            crossing.Said = ways.Count >= 3 ? ModWords.Fill("nav.street.crossing", "crossing: {s1}", ("s1", string.Join(", ", saidJoins)))
                : StripDeadEnd(crossing.Neighbours.Select(id => map.Regions[id]).OrderByDescending(r => r.AreaM2).FirstOrDefault()?.Said ?? "");
        }
    }

    private static string StripDeadEnd(string said) => said.Replace(ModWords.Get("nav.street.dead_end", ", dead end"), "");

    /// <summary>"Leblanc street", "Station lane" in the game's language (each language's own order: "rue Leblanc").</summary>
    private static string NamedSaid(string kind, string shortName) => kind switch
    {
        "lane" => ModWords.Fill("nav.street.named_lane", "{s1} lane", ("s1", shortName)),
        "path" => ModWords.Fill("nav.street.named_path", "{s1} path", ("s1", shortName)),
        "street" => ModWords.Fill("nav.street.named_street", "{s1} street", ("s1", shortName)),
        "alley" => ModWords.Fill("nav.street.named_alley", "{s1} alley", ("s1", shortName)),
        "passage" => ModWords.Fill("nav.street.named_passage", "{s1} passage", ("s1", shortName)),
        _ => ModWords.Fill("nav.street.named_corridor", "{s1} corridor", ("s1", shortName)),
    };

    /// <summary>"main corridor" in the game's language.</summary>
    private static string MainSaid(string kind) => kind switch
    {
        "street" => ModWords.Get("nav.street.main_street", "main street"),
        "path" => ModWords.Get("nav.street.main_path", "main path"),
        "alley" => ModWords.Get("nav.street.main_alley", "main alley"),
        "passage" => ModWords.Get("nav.street.main_passage", "main passage"),
        _ => ModWords.Get("nav.street.main_corridor", "main corridor"),
    };

    /// <summary>"west corridor" in the game's language (the wind already said in it).</summary>
    private static string WindSaid(string kind, string wind) => kind switch
    {
        "street" => ModWords.Fill("nav.street.wind_street", "{s1} street", ("s1", wind)),
        "path" => ModWords.Fill("nav.street.wind_path", "{s1} path", ("s1", wind)),
        "alley" => ModWords.Fill("nav.street.wind_alley", "{s1} alley", ("s1", wind)),
        "passage" => ModWords.Fill("nav.street.wind_passage", "{s1} passage", ("s1", wind)),
        _ => ModWords.Fill("nav.street.wind_corridor", "{s1} corridor", ("s1", wind)),
    };

    /// <summary>"Café Leblanc" -> "Leblanc", "Yongen-Jaya Station" -> "Station", "Sojiro Sakura's
    /// House" -> "Sojiro's": the word a person would use in a street name.</summary>
    private static string ShortName(string name)
    {
        string n = name;
        foreach (string prefix in new[] { "Café ", "Cafe " }) if (n.StartsWith(prefix)) n = n[prefix.Length..];
        if (n.EndsWith(" Station")) return "Station";   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
        int poss = n.IndexOf("'s ", StringComparison.Ordinal);   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
        if (poss > 0) return n[..poss].Split(' ')[0] + "'s";      // "Sojiro Sakura's House" -> "Sojiro's"
        return n;
    }
}
