namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The words for a ROOM (Haru, 2026-10-17: "yes we want the room description"; the spiral-stair room "was circle and one way
/// in it is open with the stairs in it"): its shape and size, then its ways out by compass, clockwise from north, each with
/// what it is when that is known — "Round room, 9 meters across. One way out: east, stairs up." — and for a CORRIDOR only the
/// way it runs (Haru, 2026-10-18: "in corridors saying corridor south north etc will be nice"): "Corridor, north to south,
/// 23 meters." / "Corridor, north and east." The shapes L, T, U, H and cross come from the NOTCHES the room leaves in its
/// smallest rectangle (Haru: "U shaped T etc might be better wording" than "odd-shaped"). The room itself comes from
/// <see cref="WalkMap"/>'s room cut (WalkMap.Rooms.cs). Pure (modtests).
/// </summary>
internal static class RoomRules
{
    internal enum Shape { Round, Square, Rectangle, Long, LShape, TShape, UShape, HShape, Cross, Odd, OpenArea }

    /// <summary>A notch: a part of the room's smallest rectangle the room leaves empty, by the rectangle's SIDES it touches —
    /// each the compass bearing of that side's outward direction (0 north, 90 east). A corner notch touches two sides, a notch
    /// in the middle of a side one.</summary>
    internal readonly record struct Notch(float[] Sides);

    /// <summary>The room seen from above: the smallest rectangle around it (long and short side, the long side's compass
    /// bearing folded to 0..180), how much of that rectangle it fills, how much its outline's distance from the centre varies
    /// (std / mean), its floor, its levels, its notches, and whether it is a corridor.</summary>
    internal readonly record struct Outline(float LengthM, float WidthM, float LongAxisDeg, float Fill, float RadiusSpread, float AreaM2,
                                            int Levels = 1, Notch[]? Notches = null, bool Corridor = false);

    /// <summary>A way out: where it leaves the room, as an offset from the room's centre (cm), and what it is ("stairs up",
    /// "door to West Building 1F", "wide open"), or null when it is a plain opening. Inside: not a way out but the room's
    /// own stairs (a room on two levels) — said before the ways out, "Stairs up on the east side."</summary>
    internal readonly record struct Way(float Dx, float Dz, string? What, bool Inside = false, string? Beyond = null, bool Unexplored = false, float Y = float.NaN);

    /// <summary>Something in the room (2026-10-18, Haru: "1 and 2 is good"): its KIND for the counts ("treasure", "Shadow",
    /// "Treasure Demon", "hiding spot", "action" = by its name), its NAME for the details, its offset from Joker (cm), a note
    /// said when it is alone in its group ("facing away").</summary>
    internal readonly record struct Thing(string Kind, string Name, float Dx, float Dz, string? Note = null);

    private static readonly HashSet<string> Proper = new() { "Shadow", "Treasure Demon", "Will Seed", "Reaper" };
    // an acronym the game writes in capitals keeps them ("a TV", not "a tv" — Leblanc, 2026-10-19): every capitalised word in
    // its name tables has 2 or 3 letters (ATM, AV, ID, PE, PIN, QR, TV, VIP); a longer one is a shouted word
    private static string Lower(string name) => Proper.Contains(name) ? name
        : string.Join(" ", name.Split(' ').Select(w => w.Length is 2 or 3 && w.All(char.IsUpper) ? w : w.ToLowerInvariant()));
    // The game's names ending in a single s are already plural (Books, Iron Bars, Shutters — "Scissorses" was heard); "-ss" takes
    // "es" (Hydraulic Press), "-lf" takes "ves" (Kamoshida's Shelf). A name is as plural as its HEAD, the noun before its first
    // joining word ("Shelf with Old Books", "Door to the Ruins", "Door at Top of the Stairs" are one shelf, one door), and a word
    // ending in -is / -us is one thing ("Oasis"; "Bus").
    private static readonly string[] Joints = { " with ", " to ", " at ", " of ", " on ", " in ", " for ", " from " };
    private static (string Head, string Tail) HeadOf(string n)
    {
        int at = Joints.Select(j => n.IndexOf(j, StringComparison.Ordinal)).Where(i => i > 0).DefaultIfEmpty(-1).Min();
        return at < 0 ? (n, "") : (n[..at], n[at..]);
    }
    private static bool IsPlural(string n) => IsPluralWord(HeadOf(n).Head);
    private static bool IsPluralWord(string n) => n.EndsWith("s") && !n.EndsWith("ss") && !n.EndsWith("is") && !n.EndsWith("us");   // lang: mod text
    private static string Plural(string n) { var (head, rest) = HeadOf(n); return PluralWord(head) + rest; }
    private static string PluralWord(string n) => n == "person" ? "people"   // lang: mod text
        : n.EndsWith("ss") || n.EndsWith("x") || n.EndsWith("z") || n.EndsWith("ch") || n.EndsWith("sh") || n.EndsWith("is") || n.EndsWith("us") ? n + "es"   // lang: mod text
        : IsPluralWord(n) ? n
        : n.EndsWith("lf") ? n[..^1] + "ves"   // lang: mod text
        : n + "s";
    private static string Count(int n, string name) => n == 1 ? $"1 {name}" : $"{n} {Plural(name)}";

    /// <summary>A count of one of the mod's own kinds ("2 treasures", "1 person") in the game's language, its plural by the language's
    /// rule; another kind the English way.</summary>
    private static string KindCount(int n, string kind, bool englishNames) => (kind switch
    {
        "treasure" => ModWords.Plural("nav.room.treasure", n, "{n} treasure", "{n} treasures"),
        "hiding spot" => ModWords.Plural("nav.room.hiding_spot", n, "{n} hiding spot", "{n} hiding spots"),
        "person" => ModWords.Plural("nav.room.person", n, "{n} person", "{n} people"),
        "thing" => ModWords.Plural("nav.room.thing", n, "{n} thing", "{n} things"),
        _ => englishNames ? Count(n, kind) : $"{n} {NavNames.Say(kind)}",
    }).Replace("{n}", n.ToString());   // lang: id (a slot)
    private static string Article(string w) => w.Length > 0 && "aeiouAEIOU".Contains(w[0]) || w.StartsWith("L-") || w.StartsWith("H-") ? "an" : "a";   // lang: mod text
    private static float BearingOf(float dx, float dz) => ((MathF.Atan2(dx, -dz) * 180f / MathF.PI) % 360f + 360f) % 360f;

    /// <summary>"In it: 2 treasures, 1 Shadow, 3 hiding spots. Actions: climb." (short: counts by kind) or "In it: a chest, east;
    /// 2 vases, south and north west; a Shadow, south, facing away; … Actions: climb, north." (full: each name with its
    /// directions from Joker, clockwise from north); "" when the room holds nothing the mod knows. Actions are verbs (Consult,
    /// Pull Lever): named, never counted — the safe room said "In it: 1 consult." (live, 2026-10-18).</summary>
    /// <param name="englishNames">The game shows English (GameLanguage.IsEnglish): its names take English grammar - plurals, "a" / "an",
    /// lower case. Outside English a name is said as the game writes it, counted with a digit ("2 Truhe"); the mod's own kind words keep
    /// theirs (all the game's languages, 2026-12-10).</param>
    internal static string Contents(IReadOnlyList<Thing> things, bool full, bool englishNames = true)
    {
        // a name the game left empty is said by its kind: "a treasure", never "a , south"
        var items = things.Where(t => t.Kind != "action").Select(t => string.IsNullOrWhiteSpace(t.Name) ? t with { Name = t.Kind } : t).ToList();   // lang: mod text
        var actions = things.Where(t => t.Kind == "action").ToList();   // lang: mod text
        var said = new List<string>();
        if (items.Count > 0)
        {
            // a PERSON (the real world) keeps their own name, alone, no article: "Sojiro, south"
            var parts = full ? items.GroupBy(t => t.Kind == "person" ? "\u0001" + t.Name + t.Dx + "," + t.Dz : englishNames ? Lower(t.Name) : t.Name).Select(g =>   // lang: mod text
                               {
                                   if (g.First().Kind == "person") return $"{g.First().Name}, {Where(g)}{(g.First().Note is { } pn ? $", {pn}" : "")}";   // lang: mod text
                                   // a name already plural ("Books") takes no article: "books, south east", not "a books"
                                   string head = !englishNames ? (g.Count() > 1 ? $"{g.Count()} {NavNames.Say(g.Key)}" : NavNames.Say(g.Key))
                                               : g.Count() > 1 ? Count(g.Count(), g.Key) : IsPlural(g.Key) ? g.Key : $"{Article(g.Key)} {g.Key}";
                                   string note = g.Count() == 1 && g.First().Note is { } n ? $", {n}" : "";
                                   return $"{head}, {Where(g)}{note}";
                               })
                             : items.GroupBy(t => t.Kind).Select(g => KindCount(g.Count(), g.Key, englishNames));
            said.Add(ModWords.Fill("nav.room.in_it", "In it: {s1}.", ("s1", string.Join(full ? "; " : ", ", parts))));
        }
        if (actions.Count > 0)
            said.Add(ModWords.Fill("nav.room.actions", "Actions: {s1}.", ("s1", string.Join(full ? "; " : ", ", actions.GroupBy(t => Lower(t.Name)).Select(g => full ? $"{g.Key}, {Where(g)}" : g.Key)))));
        return string.Join(" ", said);
    }

    private static string Where(IEnumerable<Thing> g)
    {
        var dirs = g.OrderBy(t => BearingOf(t.Dx, t.Dz)).Select(t => Compass.Toward(t.Dx, t.Dz)).Distinct().ToList();
        return dirs.Count == 1 ? dirs[0] : $"{string.Join(", ", dirs.Take(dirs.Count - 1))}{ModWords.Get("nav.fn.and", " and ")}{dirs[^1]}";
    }

    /// <summary>A room in a few words, for what lies beyond a way out: "a corridor", "a round room", "an L-shaped room" …</summary>
    internal static string Brief(Outline o) => Briefs.Value[BriefIndex(o)];

    private static readonly PerLanguage<string[]> Briefs = new(() => ModWords.List("nav.room.brief", "a round room", "a square room", "a room",
        "a corridor", "a long hall", "an L-shaped room", "a T-shaped room", "a U-shaped room", "an H-shaped room", "a cross-shaped room",
        "an open area", "an odd-shaped room"));

    /// <summary>Back in a room whose contents did not change: "L-shaped room again."</summary>
    internal static string Again(Outline o) => ModWords.Fill("nav.room.again", "{s1} again.", ("s1", Shapes.Value[BriefIndex(o)]));

    private static readonly PerLanguage<string[]> Shapes = new(() => ModWords.List("nav.room.shape", "Round room", "Square room", "Room",
        "Corridor", "Long hall", "L-shaped room", "T-shaped room", "U-shaped room", "H-shaped room", "Cross-shaped room", "Open area",
        "Odd-shaped room"));

    /// <summary>The shape's place in <see cref="Brief"/>'s and <see cref="Again"/>'s lists.</summary>
    private static int BriefIndex(Outline o) => o.Corridor ? 3 : ShapeOf(o) switch
    {
        Shape.Round => 0, Shape.Square => 1, Shape.Rectangle => 2, Shape.Long => o.WidthM < 5f ? 3 : 4, Shape.LShape => 5, Shape.TShape => 6,
        Shape.UShape => 7, Shape.HShape => 8, Shape.Cross => 9, Shape.OpenArea => 10, _ => 11,
    };

    /// <summary>What a way holds ("stairs up", "door to Kitchen", "wide open", ", on the upper level"), said in the game's language: the
    /// walk map builds it in English, and tests it so.</summary>
    internal static string WhatSaid(string? what)
    {
        if (string.IsNullOrEmpty(what)) return what ?? "";
        string level = "";
        foreach (var (english, said) in new[] { (", on the upper level", ModWords.Get("nav.room.upper", ", on the upper level")),
                                                (", on the lower level", ModWords.Get("nav.room.lower", ", on the lower level")) })
            if (what.EndsWith(english, StringComparison.Ordinal)) { what = what[..^english.Length]; level = said; }
        if (what is "on the upper level") return ModWords.Get("nav.room.upper_alone", "on the upper level");
        if (what is "on the lower level") return ModWords.Get("nav.room.lower_alone", "on the lower level");
        string head = what switch
        {
            "stairs up" => ModWords.Get("nav.room.stairs_up", "stairs up"),
            "stairs down" => ModWords.Get("nav.room.stairs_down", "stairs down"),
            "wide open" => ModWords.Get("nav.room.wide_open", "wide open"),
            "door" => ModWords.Get("nav.room.door", "door"),
            _ when what.StartsWith("door to ", StringComparison.Ordinal) => ModWords.Fill("nav.room.door_to", "door to {s1}", ("s1", what[8..])),   // lang: mod text
            _ => what,
        };
        return head + level;
    }

    private const float RoundSpread = 0.07f;   // a circle ~0.02, an octagon ~0.04, a square ~0.10
    private const float OpenM2 = 1500f, OpenFill = 0.5f;   // a sprawl: big and filling under half its rectangle
    private const float SquareAspect = 1.25f, LongAspect = 2.5f, Filled = 0.85f, StraightCorridor = 1.5f, FilledNoNotch = 0.75f;

    internal static Shape ShapeOf(Outline o)
    {
        float aspect = o.LengthM / MathF.Max(o.WidthM, 0.1f);
        if (o.AreaM2 > OpenM2 && o.Fill < OpenFill) return Shape.OpenArea;   // offline: 119 by 111 meters, 30 %, 12 ways
        if (aspect >= LongAspect && o.Fill >= 0.7f) return Shape.Long;
        if (aspect < 1.3f && o.RadiusSpread < RoundSpread) return Shape.Round;
        if (o.Fill >= Filled) return aspect < SquareAspect ? Shape.Square : Shape.Rectangle;
        var n = o.Notches ?? Array.Empty<Notch>();
        if (n.Length == 1) return n[0].Sides.Length == 2 ? Shape.LShape : n[0].Sides.Length == 1 ? Shape.UShape : Shape.Odd;
        if (n.Length == 2 && n.All(x => x.Sides.Length == 2) && Shared(n[0], n[1]) is not null) return Shape.TShape;
        if (n.Length == 2 && n.All(x => x.Sides.Length == 1) && Near(n[0].Sides[0] + 180f, n[1].Sides[0])) return Shape.HShape;
        if (n.Length == 4 && n.All(x => x.Sides.Length == 2)) return Shape.Cross;
        // no real notch: walls that step in a little — a rectangle all the same (Haru, 2026-10-18: "L shaped, but not really an L")
        if (n.Length == 0 && o.Fill >= FilledNoNotch) return aspect < SquareAspect ? Shape.Square : Shape.Rectangle;
        return Shape.Odd;
    }

    private static bool Near(float a, float b) => MathF.Abs(((a - b) % 360f + 540f) % 360f - 180f) < 10f;
    private static float? Shared(Notch a, Notch b) => a.Sides.Where(s => b.Sides.Any(t => Near(s, t))).Select(s => (float?)s).FirstOrDefault();
    private static float Norm(float b) => (b % 360f + 360f) % 360f;
    private static string Wind(float bearing) => Compass.Toward(MathF.Sin(bearing * MathF.PI / 180f), -MathF.Cos(bearing * MathF.PI / 180f));

    /// <summary>"north and east", "east, south and west" — clockwise from north.</summary>
    private static string Winds(IEnumerable<float> bearings)
    {
        var w = bearings.Select(Norm).OrderBy(b => b).Select(Wind).ToList();
        return w.Count <= 1 ? string.Concat(w) : string.Join(", ", w.Take(w.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + w[^1];
    }

    private static string[] Axes => ModWords.List("nav.street.axis", "north to south", "north east to south west", "east to west", "north west to south east");
    private static string Axis(float deg) => Axes[(int)MathF.Round(((deg % 180f + 180f) % 180f) / 45f) % 4];
    private static int M(float m) => Math.Max(1, (int)MathF.Round(m));

    /// <summary>"Round room, 9 meters across." "Room, 14 by 9 meters, north to south." "L-shaped room, about 14 by 9 meters." …
    /// and ", on two levels" for a room with a floor over another, joined by stairs; a corridor: the way it runs.</summary>
    internal static string ShapeWords(Outline o)
    {
        if (o.Corridor) return CorridorWords(o);
        string s = Shape1(o);
        return o.Levels < 2 ? s : ModWords.Fill("nav.room.levels", "{s1}, on {s2} levels.", ("s1", s[..^1]),
            ("s2", o.Levels == 2 ? ModWords.Get("nav.room.two", "two") : o.Levels.ToString()));
    }

    private static string Shape1(Outline o)
    {
        string about = ModWords.Fill("nav.room.about", "about {s1} by {s2} meters", ("s1", M(o.LengthM)), ("s2", M(o.WidthM)));
        var n = o.Notches ?? Array.Empty<Notch>();
        int across = M((o.LengthM + o.WidthM) / 2f), length = M(o.LengthM), width = M(o.WidthM);
        return ShapeOf(o) switch
        {
            Shape.Round => ModWords.Fill("nav.room.round", "Round room, {s1} meters across.", ("s1", across)),
            Shape.Square => ModWords.Fill("nav.room.square", "Square room, {s1} meters.", ("s1", across)),
            Shape.Rectangle => ModWords.Fill("nav.room.rectangle", "Room, {s1} by {s2} meters, {s3}.", ("s1", length), ("s2", width), ("s3", Axis(o.LongAxisDeg))),
            Shape.Long => o.WidthM < 5f ? ModWords.Fill("nav.room.long_corridor", "Corridor, {s1} meters, {s2}.", ("s1", length), ("s2", Axis(o.LongAxisDeg)))
                                        : ModWords.Fill("nav.room.long_hall", "Long hall, {s1} by {s2} meters, {s3}.", ("s1", length), ("s2", width), ("s3", Axis(o.LongAxisDeg))),
            Shape.LShape => ModWords.Fill("nav.room.l_shaped", "L-shaped room, {s1}.", ("s1", about)),
            Shape.TShape => ModWords.Fill("nav.room.t_shaped", "T-shaped room, {s1}.", ("s1", about)),
            Shape.UShape => ModWords.Fill("nav.room.u_shaped", "U-shaped room, {s1}, open to the {s2}.", ("s1", about), ("s2", Wind(n[0].Sides[0]))),
            Shape.HShape => ModWords.Fill("nav.room.h_shaped", "H-shaped room, {s1}.", ("s1", about)),
            Shape.Cross => ModWords.Fill("nav.room.cross_shaped", "Cross-shaped room, {s1}.", ("s1", about)),
            Shape.OpenArea => ModWords.Fill("nav.room.open_area", "Open area, {s1}.", ("s1", about)),
            _ => ModWords.Fill("nav.room.odd_shaped", "Odd-shaped room, {s1}.", ("s1", about)),
        };
    }

    /// <summary>A corridor by the way it runs: straight "Corridor, north to south, 23 meters."; turning "Corridor, north and
    /// east." (its two arms, from the corner); a T "Corridor, east, south and west."; else just "Corridor."</summary>
    private static string CorridorWords(Outline o)
    {
        var n = o.Notches ?? Array.Empty<Notch>();
        float aspect = o.LengthM / MathF.Max(o.WidthM, 0.1f);
        switch (ShapeOf(o))
        {
            case Shape.LShape: return ModWords.Fill("nav.room.corridor_ways", "Corridor, {s1}.", ("s1", Winds(n[0].Sides)));
            case Shape.TShape:
                float stem = Shared(n[0], n[1])!.Value;
                return ModWords.Fill("nav.room.corridor_ways", "Corridor, {s1}.", ("s1", Winds(new[] { stem, stem + 90f, stem - 90f })));
            case Shape.UShape: return ModWords.Fill("nav.room.u_corridor", "U-shaped corridor, open to the {s1}.", ("s1", Wind(n[0].Sides[0])));
            case Shape.Cross: return ModWords.Get("nav.room.cross_corridor", "Corridor, north, east, south and west.");
            case Shape.Long or Shape.Rectangle or Shape.Square or Shape.Odd when aspect >= StraightCorridor:
                return ModWords.Fill("nav.room.straight_corridor", "Corridor, {s1}, {s2} meters.", ("s1", Axis(o.LongAxisDeg)), ("s2", M(o.LengthM)));
            default: return ModWords.Get("nav.room.corridor", "Corridor.");
        }
    }

    /// <summary>The whole line: the shape, the room's own stairs ("Stairs up on the east side."), then "One way out: east, stairs up." /
    /// "3 ways out: north, door; east; south west." A corridor says only the way it runs (CorridorGuide speaks its junctions).</summary>
    /// <param name="full">Each way also says what lies beyond it ("to a corridor"); an unexplored way says so either way.</param>
    internal static string Line(Outline o, IReadOnlyList<Way> ways, bool full = false)
    {
        if (o.Corridor) return CorridorWords(o);
        if (ShapeOf(o) == Shape.OpenArea) return ShapeWords(o);   // its ways are too many to list
        static float Bearing(Way w) => ((MathF.Atan2(w.Dx, -w.Dz) * 180f / MathF.PI) % 360f + 360f) % 360f;
        string line = ShapeWords(o);
        // the room's own stairs by the SIDE they are on (live: "Stairs up, south." from the centre, next to CorridorGuide's
        // "Stairs up, north east, 2 meters." from Joker, sounded like two flights)
        var inside = ways.Where(w => w.Inside).OrderBy(Bearing)
                         .Select(w => ModWords.Fill("nav.room.on_side", "{s1} on the {s2} side", ("s1", WhatSaid(w.What)), ("s2", Compass.Toward(w.Dx, w.Dz)))).ToList();
        if (inside.Count > 0) { string s = string.Join("; ", inside); line += $" {char.ToUpperInvariant(s[0])}{s[1..]}."; }
        var outs = ways.Where(w => !w.Inside).OrderBy(Bearing)
                       .Select(w => (w.What is { } what ? $"{Compass.Toward(w.Dx, w.Dz)}, {WhatSaid(what)}" : Compass.Toward(w.Dx, w.Dz))
                                    // a way into fog never names what lies beyond (the spoiler rule; review, 2026-10-18)
                                    + (full && !w.Unexplored && w.Beyond is { } beyond ? ModWords.Fill("nav.room.to", ", to {s1}", ("s1", beyond)) : "")
                                    + (w.Unexplored ? ModWords.Get("nav.room.unexplored", ", unexplored") : "")).ToList();
        // the same way twice in a row is said once with its count ("2 ways east"; offline, West Building 1F said
        // "east; east; south east; south west; west; west")
        var said = new List<string>();
        for (int i = 0; i < outs.Count; )
        {
            int j = i;
            while (j < outs.Count && outs[j] == outs[i]) j++;
            // a PLACE's name (capitalised: "Inside", "Door to …") is said once, the other ways by their direction — "2 ways north
            // east, Inside" read as if both were named (Haru's new game, Leblanc's attic, 2026-10-26); a kind ("door", "stairs up")
            // keeps its count
            int comma = outs[i].IndexOf(", ", StringComparison.Ordinal);
            if (j - i > 1 && comma > 0 && comma + 2 < outs[i].Length && char.IsUpper(outs[i][comma + 2]))
            {
                said.Add(outs[i]);
                for (int k = i + 1; k < j; k++) said.Add(outs[i][..comma]);
            }
            else said.Add(j - i == 1 ? outs[i] : ModWords.Fill("nav.room.n_ways", "{s1} ways {s2}", ("s1", j - i), ("s2", outs[i])));
            i = j;
        }
        if (outs.Count > 0)
            line += " " + (outs.Count == 1 ? ModWords.Fill("nav.room.one_way_out", "One way out: {s1}.", ("s1", string.Join("; ", said)))
                                           : ModWords.Fill("nav.room.ways_out", "{s1} ways out: {s2}.", ("s1", outs.Count), ("s2", string.Join("; ", said))));
        return line;
    }
}
