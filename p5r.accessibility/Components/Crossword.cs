using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The CROSSWORD (Leblanc's table at night, flowscript CROSSWORD_START with Leblanc's count 76; F9 `crossword N`) — it was
/// silent (2026-10-21, RE_FINDINGS §89). Task <c>cross_word</c> (update FUN_1413E4CD0, `C:\p5r_re\scripts\crossword.out`).
/// Its work:
///   + 0x00 uint state (6 = moving over the grid, 7 = picking a letter tile) · + 0x38 int the puzzle (CROSSWORD_nn.PAK, 0–37;
///   the screen's "Q" is it + 1) · + 0x3E short / + 0x40 short the grid cursor's column / row
///   + 0x44 the 10 × 10 squares, 0xE each (k = row × 10 + column): + 5 byte the TILE placed there (0xFF = none) · + 0xA short
///   the word whose clue the game shows on this square (0xFFFF = none) · + 0xD byte 1 = a square of the puzzle
///   + 0x5BE short / + 0x5C0 short the tile cursor's column (0–4) / row (0–3) · + 0x5C2 the 20 tiles, 4 bytes each: u16 1 =
///   used, u16 the letter (0x80A1 … 0x80BA, <see cref="GameText.Glyph"/>)
///   + 0xF50 → the puzzle's .dat: u16 x, y, direction (0 across, 1 down), word count, length — of the QUESTION's word; at
///   + 0x240 the other words, 0x18 each: u16 x, y, direction = the square where the game shows the clue (usually its start)
///   + 0xF60 → its messages (a loaded BMD): 0 the question's clue, 1 its ANSWER (never read), 2 + k word k's clue.
/// Checked offline on all 38 puzzles (the solution grid against message 1; database\tools\crossword_check.py). Every square is
/// filled from the 20 tiles. The question, the tiles and the clue boxes' captions are artwork (the look).
/// </summary>
internal sealed unsafe class Crossword
{
    private const string TaskName = "cross_word";
    private const int StateGrid = 6, StateTiles = 7, Side = 10, TileCount = 20, TileColumns = 5, MaxPuzzle = 37;
    private const int Read = 0x614, Cells = 0x44, CellSize = 0xE, TileColumn = 0x5BE, TileRow = 0x5C0, Tiles = 0x5C2;
    private const int DatPointer = 0xF50, BmdPointer = 0xF60, WordTable = 0x240, MaxWords = 6;

    private const string Look =
        "A big Q drops in with the question's number as black and white tiles tumble in from the left and settle into a ten " +
        "by ten grid; the question sits at the top right, the twenty letter tiles in four rows of five below it, two boxes " +
        "under them show a Down or Across clue, and the word being filled glows as a row of cyan circles, a red ring on the " +
        "next square.";

    /// <summary>The clue boxes' Down / Across and the question's frame in the game's language, off the crossword's own art
    /// (crossword.spd 13 / 14; 11 + 12 the Asian "第N問"; ScreenWords, RE §153).</summary>
    private static string Way(bool down) => down ? ScreenWords.Get("crossword.down", "Down") : ScreenWords.Get("crossword.across", "Across");

    private static string Question(int number) => ScreenWords.Get("crossword.question", "Question {0}").Replace("{0}", number.ToString());

    private sealed record Word(int X, int Y, bool Down, string Clue);

    private sealed record Puzzle(int Number, Word Question, int Length, List<Word> Words);

    internal Crossword()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Crossword" }.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[Read];
        nint spokenWork = 0;
        string spokenKey = "", panelKey = "";
        Puzzle? puzzle = null;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, Read))
                {
                    if (panelKey.Length > 0) { MenuPanel.Clear(this); panelKey = ""; }
                    spokenWork = 0; spokenKey = ""; puzzle = null;
                    continue;
                }
                uint state = *(uint*)w;
                if (state is not (StateGrid or StateTiles)) { spokenKey = ""; continue; }
                if (puzzle is null || work != spokenWork) puzzle = Load(work, *(int*)(w + 0x38));
                if (puzzle is null) continue;

                var grid = new Grid(w);
                string key, line;
                if (state == StateGrid)
                {
                    int x = *(short*)(w + 0x3E), y = *(short*)(w + 0x40);
                    if ((uint)x >= Side || (uint)y >= Side) continue;
                    key = $"g{x},{y},{grid.TileAt(x, y)}";
                    line = SquareLine(grid, puzzle, x, y);
                }
                else
                {
                    int c = *(short*)(w + TileColumn), r = *(short*)(w + TileRow), t = r * TileColumns + c;
                    if ((uint)c >= TileColumns || (uint)t >= TileCount || grid.Letter(t) is not { } letter) continue;
                    key = $"t{t},{grid.Used(t)}";
                    line = ModWords.Fill("cross.tile", "{s1}{s2}, row {s3} column {s4}.", ("s1", letter), ("s2", grid.Used(t) ? ModWords.Get("cross.used", ", used") : ""), ("s3", r + 1), ("s4", c + 1));
                    if (!spokenKey.StartsWith('t')) line = ModWords.Get("cross.pick_a_letter", "Pick a letter: ") + line;
                }

                string content = grid.Signature();
                if (content != panelKey) { MenuPanel.Set(this, $"crossword:{work}", Rows(grid, puzzle)); panelKey = content; }
                if (work == spokenWork && key == spokenKey) continue;
                if (work != spokenWork)
                {
                    string intro = ModWords.Fill("cross.intro", "Crossword. {s1}: {s2}. {s3} letters {s4}.", ("s1", Question(puzzle.Number)), ("s2", puzzle.Question.Clue),
                                 ("s3", puzzle.Length), ("s4", Native.GameLanguage.IsEnglish ? Way(puzzle.Question.Down).ToLowerInvariant() : Way(puzzle.Question.Down)));
                    line = KeyHelp.WithKeys(Looks.After($"{intro} {line}", "crossword", Look), "crossword", rows: true);
                }
                Speech.SayAsync(line);
                spokenWork = work;
                spokenKey = key;
            }
            catch (Exception ex)
            {
                LogError($"[Crossword] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"E, 2 of 9 across, 5 of 5 down." — and the clue the game shows on this square ("Down: The final result.").</summary>
    private static string SquareLine(Grid grid, Puzzle puzzle, int x, int y)
    {
        if (!grid.Square(x, y)) return ModWords.Get("cross.no_square", "No square.");
        var parts = new List<string> { grid.LetterAt(x, y) ?? ModWords.Get("cross.blank", "Blank") };
        foreach (bool down in new[] { false, true })
        {
            var (first, length) = grid.Run(x, y, down);
            if (length >= 2) parts.Add($"{ModWords.Of((down ? y : x) - first + 1, length)} {(down ? ModWords.Get("cw.down", "down") : ModWords.Get("cw.across", "across"))}");
        }
        string line = string.Join(", ", parts) + ".";
        int word = grid.ClueWord(x, y);
        if ((uint)word < (uint)puzzle.Words.Count) line += $" {Way(puzzle.Words[word].Down)}: {puzzle.Words[word].Clue}.";
        return line;
    }

    /// <summary>The I J K L rows: the question, each word's clue with its letters so far, the letters left.</summary>
    private static List<Battle.PanelCursor.Row> Rows(Grid grid, Puzzle puzzle)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        void Add(string label, Word word)
        {
            var letters = grid.Letters(word.X, word.Y, word.Down);
            rows.Add(new($"{label}: {word.Clue}. {string.Join(" ", letters)}.", letters.Select((l, i) => $"{i + 1}, {l}").ToList()));
        }
        Add($"{Question(puzzle.Number)}, {Way(puzzle.Question.Down).ToLowerInvariant()}", puzzle.Question);
        foreach (var word in puzzle.Words) Add(Way(word.Down), word);
        var left = Enumerable.Range(0, TileCount).Where(t => !grid.Used(t)).Select(t => grid.Letter(t) ?? "?").ToList();
        rows.Add(new(left.Count == 0 ? ModWords.Get("cross.no_letters_left", "No letters left.") : ModWords.Fill("cross.letters_left", "Letters left: {s1}.", ("s1", string.Join(", ", left))), left));
        return rows;
    }

    /// <summary>The puzzle's question and words from the game's loaded files, or null on any doubt (silence beats a wrong clue).</summary>
    private static Puzzle? Load(nint work, int number)
    {
        if ((uint)number > MaxPuzzle) return null;
        nint dat = 0, bmd = 0;
        if (!TryReadRaw(work + DatPointer, &dat, 8) || dat < 0x10000 || !TryReadRaw(work + BmdPointer, &bmd, 8) || bmd < 0x10000) return null;
        ushort* head = stackalloc ushort[5];
        if (!TryReadRaw(dat, head, 10) || head[0] >= Side || head[1] >= Side || head[2] > 1 || head[3] > MaxWords || head[4] is < 2 or > Side) return null;
        if (MessagePanel.ReadMessageAt(bmd, 0) is not { } question) return null;
        var words = new List<Word>();
        ushort* entry = stackalloc ushort[3];
        for (int k = 0; k < head[3]; k++)
        {
            if (!TryReadRaw(dat + WordTable + k * 0x18, entry, 6) || entry[0] >= Side || entry[1] >= Side || entry[2] > 1) return null;
            if (MessagePanel.ReadMessageAt(bmd, 2 + k) is not { } clue) return null;
            words.Add(new Word(entry[0], entry[1], entry[2] == 1, clue.Trim()));
        }
        return new Puzzle(number + 1, new Word(head[0], head[1], head[2] == 1, question.Trim()), head[4], words);
    }

    /// <summary>The squares and tiles as read this poll (a view over the work's bytes).</summary>
    private readonly struct Grid
    {
        private readonly byte* _w;
        internal Grid(byte* w) => _w = w;

        private byte* Cell(int x, int y) => _w + Cells + (y * Side + x) * CellSize;
        internal bool Square(int x, int y) => (uint)x < Side && (uint)y < Side && Cell(x, y)[0xD] == 1;
        internal int TileAt(int x, int y) => Square(x, y) ? Cell(x, y)[5] : 0xFF;
        internal int ClueWord(int x, int y) => *(short*)(Cell(x, y) + 0xA);
        internal bool Used(int t) => *(ushort*)(_w + Tiles + t * 4) == 1;

        internal string? Letter(int t)
        {
            if ((uint)t >= TileCount) return null;
            ushort v = *(ushort*)(_w + Tiles + t * 4 + 2);
            string s = (v >> 8) >= 0x80 ? GameText.Glyph((byte)(v >> 8), (byte)v) : "";
            return s.Length == 1 && char.IsLetter(s[0]) ? s : null;
        }

        internal string? LetterAt(int x, int y) => TileAt(x, y) is var t and < TileCount ? Letter(t) : null;

        /// <summary>The run of squares through (x, y) along a direction: its first index along it and its length.</summary>
        internal (int First, int Length) Run(int x, int y, bool down)
        {
            if (!Square(x, y)) return (0, 0);
            int dx = down ? 0 : 1, dy = down ? 1 : 0, a = x, b = y;
            while (Square(a - dx, b - dy)) { a -= dx; b -= dy; }
            int first = down ? b : a, length = 0;
            while (Square(a, b)) { length++; a += dx; b += dy; }
            return (first, length);
        }

        internal List<string> Letters(int x, int y, bool down)
        {
            var (first, length) = Run(x, y, down);
            var letters = new List<string>();
            for (int i = 0; i < length; i++)
                letters.Add((down ? LetterAt(x, first + i) : LetterAt(first + i, y)) ?? ModWords.Get("cross.blank_lower", "blank"));
            return letters;
        }

        internal string Signature()
        {
            var sb = new System.Text.StringBuilder(Side * Side + TileCount);
            for (int k = 0; k < Side * Side; k++) sb.Append((char)(_w[Cells + k * CellSize + 5] + 1));
            for (int t = 0; t < TileCount; t++) sb.Append(Used(t) ? '1' : '0');
            return sb.ToString();
        }
    }
}
