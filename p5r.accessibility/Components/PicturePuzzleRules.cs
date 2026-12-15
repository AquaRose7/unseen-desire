namespace p5r.accessibility.Components;

/// <summary>
/// FUTABA'S PICTURE PUZZLES (the Great Corridor's murals; Haru, 2026-11-14: "the goal here is to make a picture with scattered pictures to make a
/// full one ... we need to make it accessible"), pure (modtests). The game's task "field script puzzle" (update FUN_1413625A0, RE §130): the mural
/// is cut into pieces, each a record that knows its SLOT and its TURN; the picture is whole when every piece is in the slot of its own number AND
/// upright (the game's own test in its state 10: the turn about the screen axis under one radian). A and D move the cursor (W and S between rows),
/// Space picks a piece up, A / D / W / S then trade it with the neighbour, Q and E turn it.
/// The three murals (puzzle ids 10, 11, 12, all on 155_2) play differently, as the game draws them:
/// - 10: five strips in a row; any two trade.
/// - 11: eight SLANTED strips in a row, wide at the bottom and wide at the top in turns: a held strip trades only with one of its own shape, two
///   slots along; E / Q turns the PAIR it belongs to (slots 1-2, 3-4 ...) half a turn - the two trade places and both turn upside down.
/// - 12: ten square tiles in two rows of five; E turns the held tile a quarter to the right, Q a quarter to the left.
/// Haru's design: each piece DESCRIBED as a sighted player sees it, the seams that meet said ("joins the left"), the whole picture once complete;
/// the moves SHORT and the details in I J K L rows. Difficulty (Haru, 2026-11-14: "the first work like how it is now and we can increase the
/// difficulty for the second and third like a real game"): the second and third say the joins and the turns, never "in place" or a count.
/// </summary>
internal static class PicturePuzzleRules
{
    internal const int Choosing = 10, Holding = 12, Solved = 0x13;

    /// <summary>One look at the board: the task's state, which mural (its puzzle id, work + 0x08), the cursor's slot, the piece in each slot, the
    /// piece being held (-1 none), and each piece's turn in quarters (0 upright, 1 a quarter to the left, 2 upside down, 3 a quarter to the right;
    /// null = all upright).</summary>
    internal readonly record struct Board(int State, int PuzzleId, int Cursor, int[] PieceAt, int Held, int[]? Turn = null)
    {
        internal int TurnOf(int piece) => Turn != null && piece >= 0 && piece < Turn.Length ? Turn[piece] : 0;
    }

    /// <summary>A mural's words, per piece (in home order): its short name, what it shows, its edges; and the whole picture. <see cref="Columns"/>
    /// = the pieces in a row when there is more than one row; <see cref="Hints"/> = "in place" and the counts are said (the first mural only).</summary>
    internal sealed record Mural(string[] Titles, string[] Shows, string[] LeftEdges, string[] RightEdges, string Picture)
    {
        internal int Columns { get; init; }
        internal bool Hints { get; init; } = true;
        internal string Piece { get; init; } = "strip";
        internal string[]? TopEdges { get; init; }
        internal string[]? BottomEdges { get; init; }
    }

    /// <summary>The murals known by puzzle id. Written from the game's own pieces, laid out in their home order (screenshots 2883 / 2884, mural 2:
    /// 2888 - 2899, mural 3: 2900 - 2904, each piece's outline from the game's own highlight): no name the game has not said.</summary>
    internal static readonly Dictionary<int, Mural> Murals = new()
    {
        [10] = new Mural(
            new[] { Describe.DescWords.En("the bird"), Describe.DescWords.En("the throne"), Describe.DescWords.En("the staff"), Describe.DescWords.En("two men in suits"), Describe.DescWords.En("one man in a suit") },
            new[]
            {
                Describe.DescWords.En("Mostly bare papyrus. At the top, a kneeling figure in white raises both hands to a teal sacred tree. At the bottom, a large dark bird with a green and red crest and red, green and blue tail feathers stands facing right."),
                Describe.DescWords.En("A woman with long orange hair and glasses, a snake on her crown, sits on a throne with a red back and a blue and yellow patterned side, on a white step with a striped base. She holds her hands out to the right. A row of small seated figures holding ankhs runs along the top."),
                Describe.DescWords.En("A hand with a gold bracelet grips a tall dark staff that stands on the end of the white step. Columns of hieroglyphs above."),
                Describe.DescWords.En("Two bird-headed men in black suits and ties walk to the left. Hieroglyphs above them."),
                Describe.DescWords.En("One more bird-headed man in a black suit walks to the left, at the back of the line. Hieroglyphs above him, bare papyrus behind him."),
            },
            new[]
            {
                Describe.DescWords.En("bare papyrus"),
                Describe.DescWords.En("columns of hieroglyphs, the throne's red back just inside"),
                Describe.DescWords.En("her arm reaching in to the staff"),
                Describe.DescWords.En("the front man's arm reaching out"),
                Describe.DescWords.En("his hand reaching forward"),
            },
            new[]
            {
                Describe.DescWords.En("the bird's beak, facing right"),
                Describe.DescWords.En("her hands held out, the white step going on"),
                Describe.DescWords.En("a dark blue sleeve holding up a small white tablet"),
                Describe.DescWords.En("the second man's back and a third man's hand"),
                Describe.DescWords.En("bare papyrus, the end of the picture"),
            },
            Describe.DescWords.En("Picture complete. A woman with long orange hair and glasses, a snake on her crown, sits on a throne holding a tall staff, a large dark bird before her. Three bird-headed men in black suits walk up to her from the right, the first holding up a tablet. Above, a kneeling figure offers to a sacred tree, and a row of seated figures with ankhs runs along the top.")),

        [11] = new Mural(
            new[] { Describe.DescWords.En("the girl's back"), Describe.DescWords.En("the girl's head"), Describe.DescWords.En("the high heels"), Describe.DescWords.En("the sun"), Describe.DescWords.En("the car's front"), Describe.DescWords.En("the woman's head"), Describe.DescWords.En("the car's door"), Describe.DescWords.En("the crossing signal") },
            new[]
            {
                Describe.DescWords.En("Wide at the bottom, narrow at the top. Bare papyrus at the left end of the picture, one small hieroglyph near the top. At the bottom, the back of a small kneeling girl: long orange hair over a white dress with a gold belt, on the end of a white step."),
                Describe.DescWords.En("Wide at the top, narrow at the bottom. Columns of hieroglyphs across the top. Below, the kneeling girl's bowed head, a gold band in her orange hair, both hands over her face."),
                Describe.DescWords.En("Wide at the bottom, narrow at the top. A column of hieroglyphs at the top, then rays of light. At the left, the girl's hands and knees at the end of the step; in the middle, a woman's foot in a high heel kicked up behind her, and lower down her other foot in a high heel."),
                Describe.DescWords.En("Wide at the top, narrow at the bottom. A pale round sun at the top, its rays fanning down. Below, the woman's dark legs, bent as she leaps."),
                Describe.DescWords.En("Wide at the bottom, narrow at the top. The woman's body in a short dark dress, leaning far forward, a white strap flying behind her. Below, the front of a dark car: its headlight and front wheel."),
                Describe.DescWords.En("Wide at the top, narrow at the bottom. The woman's head at the top: short teal hair, glasses, both arms stretched out ahead of her, yellow caution tape behind her. Below, the car's dark hood."),
                Describe.DescWords.En("Wide at the bottom, narrow at the top. A strip of yellow CAUTION KEEP OUT tape, the grey post of a crossing signal, and the dark car's windscreen and door; yellow and black hazard stripes along the bottom."),
                Describe.DescWords.En("Wide at the top, narrow at the bottom. A crossing signal showing a red standing figure, yellow CAUTION KEEP OUT tape crossed behind it, and below, narrowing into the corner, the back of the dark car."),
            },
            new[]
            {
                Describe.DescWords.En("bare papyrus, the end of the picture"),
                Describe.DescWords.En("her orange hair falling down her back"),
                Describe.DescWords.En("the girl's hands and knees on the step"),
                Describe.DescWords.En("a dark leg kicked up, the sun's rays"),
                Describe.DescWords.En("her legs bent behind her"),
                Describe.DescWords.En("her body leaning forward over the car"),
                Describe.DescWords.En("the car's hood and caution tape"),
                Describe.DescWords.En("the car's dark roof and the signal's post"),
            },
            new[]
            {
                Describe.DescWords.En("the girl's long orange hair and white dress"),
                Describe.DescWords.En("her hands at her face, hieroglyphs above"),
                Describe.DescWords.En("a dark leg reaching up to the right"),
                Describe.DescWords.En("her hips in the dark dress"),
                Describe.DescWords.En("her shoulder and the car's dark hood"),
                Describe.DescWords.En("her outstretched hands, a strip of caution tape"),
                Describe.DescWords.En("the car's roof and the signal's post"),
                Describe.DescWords.En("the end of the picture"),
            },
            Describe.DescWords.En("Picture complete. A small girl with long orange hair kneels on a white step at the left, her face hidden in her hands. Under a pale sun, a woman with short teal hair and glasses, in a short dark dress and high heels, leaps forward through the air in front of a dark car, her arms stretched out. On the right, a crossing signal shows a red figure, and yellow CAUTION KEEP OUT tape crosses the scene. Columns of hieroglyphs above the girl."))
        { Hints = false },

        [12] = new Mural(
            new[] { Describe.DescWords.En("the rainbow wing's tip"), Describe.DescWords.En("the girl's head"), Describe.DescWords.En("the woman's head"), Describe.DescWords.En("the papers"), Describe.DescWords.En("the purple wing's end"), Describe.DescWords.En("the computer"), Describe.DescWords.En("the girl"), Describe.DescWords.En("the dark trousers"), Describe.DescWords.En("the office chair"), Describe.DescWords.En("the desk") },
            new[]
            {
                Describe.DescWords.En("The dark border down the left side, and the curled tip of a great rainbow wing: long feathers in blue, yellow and red, hanging down and curling at the end."),
                Describe.DescWords.En("The rainbow wing spread along the top, a column of hieroglyphs, and at the bottom right a small girl's head: orange hair with a gold band, looking up."),
                Describe.DescWords.En("A short column of hieroglyphs. A woman with short dark hair and glasses looks back over her shoulder, in a dark sleeveless top, a stack of papers under her arm. At the bottom left, the girl's hand holds the hem of the woman's top."),
                Describe.DescWords.En("A purple and teal wing spread along the top. Below, the end of the stack of papers, and the top of a blue office chair's back."),
                Describe.DescWords.En("The end of the purple wing, its long feathers hanging down and curling, and the dark border down the right side."),
                Describe.DescWords.En("The dark border down the left side, the last red feathers of the rainbow wing at the top, and a computer monitor on a desk: a pink cat-faced sticker on it, a little dark creature beside it, cables in purple and yellow."),
                Describe.DescWords.En("The edge of the monitor, the end of the hieroglyph column, and the girl in a long white dress with a gold belt, long orange hair down her back, her arms reaching up; bare feet."),
                Describe.DescWords.En("The girl's wide white sleeve, and the woman's long legs in dark trousers, high heels."),
                Describe.DescWords.En("A blue office chair on wheels, its seat and armrest, a wisp of purple feather above."),
                Describe.DescWords.En("A desk on a blue stand, the purple wing's last feathers over it, and the dark border down the right side."),
            },
            new[]
            {
                Describe.DescWords.En("the dark border, the edge of the picture"),
                Describe.DescWords.En("the rainbow wing's feathers"),
                Describe.DescWords.En("the girl's head, her hand reaching up"),
                Describe.DescWords.En("the woman's arm and papers"),
                Describe.DescWords.En("the purple wing"),
                Describe.DescWords.En("the dark border, the edge of the picture"),
                Describe.DescWords.En("the side of the monitor"),
                Describe.DescWords.En("the girl's white dress"),
                Describe.DescWords.En("the woman's back heel"),
                Describe.DescWords.En("the chair's armrest"),
            },
            new[]
            {
                Describe.DescWords.En("the wing's feathers spreading on, yellow and red"),
                Describe.DescWords.En("the wing's end, bare papyrus"),
                Describe.DescWords.En("the stack of papers going on"),
                Describe.DescWords.En("the purple wing's feathers going on"),
                Describe.DescWords.En("the dark border, the edge of the picture"),
                Describe.DescWords.En("the monitor going on"),
                Describe.DescWords.En("the girl's wide white sleeve"),
                Describe.DescWords.En("the woman's back heel"),
                Describe.DescWords.En("the desk's edge"),
                Describe.DescWords.En("the dark border, the edge of the picture"),
            },
            Describe.DescWords.En("Picture complete. A small girl with long orange hair, in a long white dress, holds on to the dark top of a woman with short dark hair and glasses, who looks back at her over her shoulder, a stack of papers under her arm. Behind the girl, a computer on a desk; behind the woman, a blue office chair and a desk. A rainbow wing spreads over the girl, a purple wing over the woman, and columns of hieroglyphs stand between them."))
        {
            Columns = 5, Hints = false, Piece = "tile",
            TopEdges = new[]
            {
                Describe.DescWords.En("the top of the frame"), Describe.DescWords.En("the top of the frame"), Describe.DescWords.En("the top of the frame"), Describe.DescWords.En("the top of the frame"), Describe.DescWords.En("the top of the frame"),
                Describe.DescWords.En("the rainbow wing's red feathers"), Describe.DescWords.En("the girl's head and the hieroglyphs"), Describe.DescWords.En("the woman's waist, the girl's hand on her top"),
                Describe.DescWords.En("the chair's back rising"), Describe.DescWords.En("the purple wing's feathers hanging down"),
            },
            BottomEdges = new[]
            {
                Describe.DescWords.En("the wing's last red feathers by the border"), Describe.DescWords.En("the hieroglyphs going on down, the girl's orange hair and shoulders"),
                Describe.DescWords.En("the woman's waist and dark trousers"), Describe.DescWords.En("the chair's back going down"), Describe.DescWords.En("the wing's feathers hanging over a desk"),
                Describe.DescWords.En("the bottom of the frame"), Describe.DescWords.En("the bottom of the frame"), Describe.DescWords.En("the bottom of the frame"), Describe.DescWords.En("the bottom of the frame"), Describe.DescWords.En("the bottom of the frame"),
            },
        },
    };

    /// <summary>A piece's turn as said: "" upright, "Turned left.", "Upside down.", "Turned right.".</summary>
    internal static string TurnWord(int quarters) => (((quarters % 4) + 4) % 4) switch
    {
        1 => ModWords.Get("puz.turned_left", "Turned left."), 2 => ModWords.Get("puz.upside_down", "Upside down."),
        3 => ModWords.Get("puz.turned_right", "Turned right."), _ => "",
    };

    private static bool Home(Board b, int slot) => b.PieceAt[slot] == slot && b.TurnOf(slot) == 0;

    /// <summary>Every piece in the slot of its own number and upright: the picture whole (the game's own test).</summary>
    internal static bool IsWhole(Board b) => b.PieceAt.Length > 0 && Enumerable.Range(0, b.PieceAt.Length).All(s => Home(b, s));

    internal static int InPlace(Board b) => Enumerable.Range(0, b.PieceAt.Length).Count(s => Home(b, s));

    /// <summary>The seams of one row (no turns): "Joins the left.", "Joins the right.", "Joins both sides.", or "".</summary>
    internal static string Seams(int[] pieceAt, int slot) => Seams(new Board(Choosing, 0, 0, pieceAt, -1), slot, 0);

    /// <summary>The seams the piece in <paramref name="slot"/> makes with its neighbours, as the picture does: a neighbour joins when it is the
    /// piece that belongs beside this one there and both stand upright. <paramref name="columns"/> 0 = one row; else rows of that many, and the
    /// pieces above and below join too: "Joins the left and above.", "Joins both sides." (left and right only), or "" (none).</summary>
    internal static string Seams(Board b, int slot, int columns)
    {
        int n = b.PieceAt.Length;
        if (slot < 0 || slot >= n) return "";
        int p = b.PieceAt[slot];
        if (b.TurnOf(p) != 0) return "";
        int cols = columns > 0 && columns < n ? columns : n;
        bool Joins(int other, int want) => other >= 0 && other < n && b.PieceAt[other] == want && b.TurnOf(want) == 0;
        bool left = slot % cols > 0 && p % cols > 0 && Joins(slot - 1, p - 1);
        bool right = slot % cols < cols - 1 && p % cols < cols - 1 && Joins(slot + 1, p + 1);
        bool above = cols < n && slot >= cols && p >= cols && Joins(slot - cols, p - cols);
        bool below = cols < n && slot + cols < n && p + cols < n && Joins(slot + cols, p + cols);
        if (left && right && !above && !below) return ModWords.Get("puz.joins_both", "Joins both sides.");
        var sides = new List<string>();
        if (left) sides.Add(ModWords.Get("puz.side_left", "the left"));
        if (right) sides.Add(ModWords.Get("puz.side_right", "the right"));
        if (above) sides.Add(ModWords.Get("puz.side_above", "above"));
        if (below) sides.Add(ModWords.Get("puz.side_below", "below"));
        if (sides.Count == 0) return "";
        string list = sides.Count == 1 ? sides[0] : string.Join(", ", sides.Take(sides.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + sides[^1];
        return ModWords.Fill("puz.joins", "Joins {s1}.", ("s1", list));
    }

    private static int Rows(Mural? mural, int n) => mural is { Columns: > 0 } m && m.Columns < n ? (n + m.Columns - 1) / m.Columns : 1;

    private static string RowName(int row, int rows) => rows == 2 ? (row == 0 ? ModWords.Get("puz.top_row", "Top row") : ModWords.Get("puz.bottom_row", "Bottom row"))
        : ModWords.Fill("puz.row_n", "Row {s1}", ("s1", row + 1));

    /// <summary>A slot as said: "Slot 3" in one row, "Top row, 3" / "Bottom row, 2" in two.</summary>
    internal static string SlotName(Mural? mural, int slot, int count)
    {
        int rows = Rows(mural, count);
        return rows == 1 ? ModWords.Fill("puz.slot_n", "Slot {s1}", ("s1", slot + 1)) : $"{RowName(slot / mural!.Columns, rows)}, {slot % mural.Columns + 1}";
    }

    private static bool Tiles(Mural? mural) => mural?.Piece == "tile";   // lang: id (the mural's kind of piece)

    private static string Title(Mural? mural, int p) => mural != null && p >= 0 && p < mural.Titles.Length ? Describe.DescWords.Say(mural.Titles[p])
        : Tiles(mural) ? ModWords.Get("puz.the_tile", "the tile") : ModWords.Get("puz.the_strip", "the strip");

    /// <summary>The short words for a slot: its piece, its turn, its joins, and "In place." when it is home (the first mural only):
    /// "Slot 2: the throne. Joins the left. In place."</summary>
    internal static string SlotLine(Mural? mural, Board b, int slot, bool withTitle = true)
    {
        int p = b.PieceAt[slot];
        string name = SlotName(mural, slot, b.PieceAt.Length);
        var parts = new List<string> { withTitle && mural != null ? ModWords.Fill("puz.slot_title", "{s1}: {s2}.", ("s1", name), ("s2", Title(mural, p))) : $"{name}." };
        if (TurnWord(b.TurnOf(p)) is { Length: > 0 } turn) parts.Add(turn);
        if (Seams(b, slot, mural?.Columns ?? 0) is { Length: > 0 } seams) parts.Add(seams);
        if ((mural?.Hints ?? true) && Home(b, slot)) parts.Add(ModWords.Get("puz.in_place", "In place."));
        return string.Join(" ", parts);
    }

    /// <summary>What to say from one look at the board to the next; null = nothing. <paramref name="before"/> null = the puzzle just opened.</summary>
    internal static string? Line(Board? before, Board now, Mural? mural)
    {
        bool hints = mural?.Hints ?? true;
        int n = now.PieceAt.Length;
        // solved: the game leaves its choosing states with every piece home (its state 0x13 may last only a moment)
        if (now.State is not (Choosing or Holding))
            return before is { State: Choosing or Holding } && IsWhole(now)
                ? mural != null ? Describe.DescWords.Say(mural.Picture) : ModWords.Get("puz.complete", "Picture complete.") : null;
        if (before is not { } b || b.State is not (Choosing or Holding))
        {
            int rows = Rows(mural, n);
            string count = rows > 1
                ? Tiles(mural) ? ModWords.Fill("puz.tiles_rows", "{s1} tiles in {s2} rows", ("s1", n), ("s2", rows)) : ModWords.Fill("puz.strips_rows", "{s1} strips in {s2} rows", ("s1", n), ("s2", rows))
                : Tiles(mural) ? ModWords.Fill("puz.tiles", "{s1} tiles", ("s1", n)) : ModWords.Fill("puz.strips", "{s1} strips", ("s1", n));
            return (hints ? ModWords.Fill("puz.opening_hints", "Picture puzzle, {s1}, {s2} in place. <I> <J> <K> <L> for the details.", ("s1", count), ("s2", InPlace(now)))
                          : ModWords.Fill("puz.opening", "Picture puzzle, {s1}. <I> <J> <K> <L> for the details.", ("s1", count))) + " " + SlotLine(mural, now, now.Cursor);
        }
        if (b.State == Choosing && now.State == Holding) return ModWords.Fill("puz.holding", "Holding {s1}.", ("s1", Title(mural, now.Held)));
        if (b.State == Holding && now.State == Choosing)
            return hints ? ModWords.Fill("puz.put_down_hints", "Put down. {s1} in place.", ("s1", ModWords.Of(InPlace(now), n))) : ModWords.Get("puz.put_down", "Put down.");
        if (now.Cursor != b.Cursor || !now.PieceAt.SequenceEqual(b.PieceAt))
            return SlotLine(mural, now, now.Cursor, withTitle: now.State == Choosing);
        // Q / E turned the piece where it stands: its new turn ("Upright." once straight), what it joins now
        if (Enumerable.Range(0, n).Any(p => now.TurnOf(p) != b.TurnOf(p)))
        {
            int p = now.PieceAt[now.Cursor];
            var parts = new List<string> { TurnWord(now.TurnOf(p)) is { Length: > 0 } turn ? turn : ModWords.Get("puz.upright", "Upright.") };
            if (Seams(now, now.Cursor, mural?.Columns ?? 0) is { Length: > 0 } seams) parts.Add(seams);
            if (hints && Home(now, now.Cursor)) parts.Add(ModWords.Get("puz.in_place", "In place."));
            return string.Join(" ", parts);
        }
        return null;
    }

    /// <summary>The I J K L rows for the piece under the cursor (the held one while holding): what it shows (upright; its turn first when it is
    /// turned); its edges (one item each); how it fits; the picture so far, by short names (one item each), and how many are home on the first
    /// mural. Each row: its text read whole, and its items for J / L.</summary>
    internal static List<(string Text, string[] Items)> PanelRows(Board now, Mural? mural)
    {
        var rows = new List<(string, string[])>();
        int slot = now.Cursor, p = now.PieceAt[slot], n = now.PieceAt.Length;
        string turn = TurnWord(now.TurnOf(p));
        if (mural != null && p < mural.Shows.Length)
        {
            string picture = Describe.DescWords.Say(mural.Shows[p]);
            string shows = turn.Length > 0 ? ModWords.Fill("puz.turned_shows", "{s1} Upright, it shows: {s2}", ("s1", turn), ("s2", picture)) : picture;
            rows.Add((shows, new[] { shows }));
            var edges = new List<string>
            {
                ModWords.Fill("puz.left_edge", "Left edge: {s1}.", ("s1", Describe.DescWords.Say(mural.LeftEdges[p]))),
                ModWords.Fill("puz.right_edge", "Right edge: {s1}.", ("s1", Describe.DescWords.Say(mural.RightEdges[p]))),
            };
            if (mural.TopEdges is { } top && p < top.Length) edges.Add(ModWords.Fill("puz.top_edge", "Top edge: {s1}.", ("s1", Describe.DescWords.Say(top[p]))));
            if (mural.BottomEdges is { } bottom && p < bottom.Length) edges.Add(ModWords.Fill("puz.bottom_edge", "Bottom edge: {s1}.", ("s1", Describe.DescWords.Say(bottom[p]))));
            rows.Add((string.Join(" ", edges), edges.ToArray()));
        }
        string fit = SlotLine(mural, now, slot);
        rows.Add((fit, new[] { fit }));
        var names = Enumerable.Range(0, n).Select(s =>
        {
            int q = now.PieceAt[s];
            string w = TurnWord(now.TurnOf(q));
            return w.Length > 0 ? $"{Title(mural, q)}, {w.TrimEnd('.', '。').ToLowerInvariant()}" : Title(mural, q);
        }).ToArray();
        int rowCount = Rows(mural, n);
        string sofar = rowCount == 1
            ? ModWords.Fill("puz.so_far", "So far: {s1}.", ("s1", string.Join(", ", names)))
            : ModWords.Fill("puz.so_far_rows", "So far, {s1}", ("s1", string.Join(" ", Enumerable.Range(0, rowCount).Select(r =>
                  ModWords.Fill("puz.row_names", "{s1}: {s2}.", ("s1", r == 0 ? RowName(r, rowCount).ToLowerInvariant() : RowName(r, rowCount)),
                                ("s2", string.Join(", ", names.Skip(r * mural!.Columns).Take(mural.Columns))))))));
        var items = names.ToList();
        if (mural?.Hints ?? true)
        {
            string home = ModWords.Fill("puz.n_in_place", "{s1} in place.", ("s1", ModWords.Of(InPlace(now), n)));
            sofar += " " + home;
            items.Add(home);
        }
        rows.Add((sofar, items.ToArray()));
        return rows;
    }
}
