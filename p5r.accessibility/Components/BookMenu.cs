using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The READING menu — "What should I read…?" at Leblanc's counter at night, on the train, in the camp — and the same screen as
/// the attic table's DVD PLAYER ("What to watch…?") and GAME CONSOLE ("What should I play…?"): ONE task, <c>cmp_book</c>
/// (update FUN_140BE8DF0; input FUN_140BE90C0, draw FUN_140BE9710, row draw FUN_140BEA080), opened by CALL_BOOK_READ with the
/// category in its flags (0x10000 books, 0x20000 DVDs, 0x40000 games; FUN_140BE8920). Confirmed at Leblanc 2026-09-26 with The
/// Great Thief (RE_FINDINGS §47e) and on slot 7 with discs and games given by F9 (2026-10-22, §95):
///
///   work + 0x02   byte  state     4 = taking input
///   work + 0x04   int   CATEGORY  0 books, 1 games, 2 DVDs (3 "MODELGUN": art only, no table row uses it)
///   work + 0x1010 int   count     rows listed
///   work + 0x17A0 short the cursor in the 5-row window · work + 0x17A4 short the first row drawn → row = both
///   work + 0x10 + row*0x20: u16 ITEM id (name = ItemText; the description box is the item's own help text, FUN_140EEF680)
///                 · u16 index in the book table · u16 PROGRESS in halves · u16 its sittings (one icon each; progress ≥ 2 ×
///                 sittings = finished, the row greys) — every row its own count: DVDs 2, games 3, Goemon 2, books 1–3
///
/// "READING" / "RENTAL VIDEO VIEWING" / "RETRO GAME" and the questions under them are artwork.
/// </summary>
internal unsafe class BookMenu
{
    private const string TaskName = "cmp_book";
    private const int BookFunction = 0xBE8DF0;
    private const int StateInput = 4;
    private const int Books = 0, Games = 1, Videos = 2;

    private const string BookLook =
        "READING in huge hand-cut letters at the top left, \"What should I read…?\" under it; the books in a black list, each " +
        "with a white bookmark icon per sitting, and the description on a white card below right.";
    private const string VideoLook = "RENTAL VIDEO VIEWING in huge hand-cut letters at the top left, \"What to watch…?\" under it; "
                                   + "the discs in a black list, each with a white disc icon per sitting, and the description on a white card below right.";
    private const string GameLook = "RETRO GAME in huge hand-cut letters at the top left, \"What should I play…?\" under it; the games "
                                  + "in a black list, a little orange console beside each and a TV screen icon per session, and the description on a white card below right.";

    private readonly Thread _thread;

    internal BookMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BookMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte state = 0;
        int count = 0, category = 0, spokenRow = -1;
        short scroll = 0, cursor = 0;
        nint spokenWork = 0;
        ushort* row = stackalloc ushort[4];

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, BookFunction));
                if (work == 0 || !TryReadRaw(work + 0x02, &state, 1)) { spokenRow = -1; spokenWork = 0; Withdraw(); continue; }
                // 0–3 open, 4 input, 5–6 close (cmp_book.out): input never comes back to the same task, so out of it = the next
                // input is a NEW opening, even on a freed address reused (full review, 2026-10-26)
                if (state != StateInput) { spokenRow = -1; spokenWork = 0; Withdraw(); continue; }
                if (!TryReadRaw(work + 0x04, &category, 4) || !TryReadRaw(work + 0x1010, &count, 4)
                    || !TryReadRaw(work + 0x17A0, &cursor, 2) || !TryReadRaw(work + 0x17A4, &scroll, 2)) continue;

                bool opening = work != spokenWork;
                if (count == 0 && opening)
                {
                    // the game draws rows of dashes and "BLANK": nothing owned
                    spokenWork = work;
                    spokenRow = -1;
                    Withdraw();
                    Speech.SayAsync(Intro(category, category switch { Videos => ModWords.Get("book.no_discs", "No discs."), Games => ModWords.Get("book.no_games", "No games."), _ => ModWords.Get("book.no_books", "No books.") }));
                    continue;
                }
                int index = scroll + cursor;
                if (!opening && index == spokenRow) continue;
                if (count is <= 0 or > 200 || (uint)index >= (uint)count) continue;
                if (!TryReadRaw(work + 0x10 + (nint)index * 0x20, row, 8)) continue;
                spokenWork = work;
                spokenRow = index;

                string name = ItemText.ItemName(row[0]) ?? Fallback(category), progress = Progress(category, row[2], row[3]);
                string? about = ItemText.ItemDescription(row[0]);
                string line = $"{name}, {ModWords.Of(index + 1, count)}, {progress}.";
                if (about is not null) line += " " + about;
                if (opening) line = Intro(category, line);
                Speech.SayAsync(line);
                Offer(work, index, name, $"{ModWords.Of(index + 1, count)}", progress, about);
            }
            catch (Exception ex)
            {
                LogError($"[Book] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The screen's title and question (artwork), then <paramref name="rest"/>, then its look the first time.</summary>
    private static string Intro(int category, string rest)
    {
        var (title, look, id) = category switch
        {
            // the title and question in the game's language, off its own art (CAMP\SHARED\KATEGORI_*.DDS; ScreenWords "book.*", §153)
            Books => (ScreenWords.Get("book.books", "Reading. What should I read?"), BookLook, "books"),   // desc: said by Looks.After below
            Videos => (ScreenWords.Get("book.videos", "Rental video. What to watch?"), VideoLook, "videos"),   // desc: said by Looks.After below
            Games => (ScreenWords.Get("book.games", "Retro game. What should I play?"), GameLook, "retro_games"),   // desc: said by Looks.After below
            _ => ("", "", ""),
        };
        return id.Length > 0 ? Looks.After($"{title} {rest}", id, look) : rest;
    }

    private static string Fallback(int category) => category switch { Videos => ModWords.Get("book.disc", "Disc"), Games => ModWords.Get("book.game", "Game"), _ => ModWords.Get("book.book", "Book") };

    /// <summary>I J K L (the right stick on a pad), as the other menus (Haru, 2026-10-28: "in the reading menu and … the CD and game
    /// consule menus … put the IJKL/R3 cursor"): the row's name and place, its progress, its description — the description in
    /// sentences on J / L.</summary>
    private void Offer(nint work, int index, string name, string place, string progress, string? about)
    {
        var rows = new List<Battle.PanelCursor.Row> { new($"{name}, {place}.", new[] { name, place }) };
        if (progress.Length > 0) rows.Add(new($"{progress}.", new[] { progress }));
        if (about is { Length: > 0 })
            rows.Add(new(about, Sentences(about)));
        MenuPanel.Set(this, $"book.{work:X}.{index}", rows);
        _panelUp = true;
    }

    private void Withdraw()
    {
        if (!_panelUp) return;
        MenuPanel.Clear(this);
        _panelUp = false;
    }

    private bool _panelUp;

    /// <summary>A description cut after each ". ", "! " or "? " (its lines joined already).</summary>
    private static string[] Sentences(string text)
    {
        var parts = System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+").Where(s => s.Length > 0).ToArray();
        return parts.Length > 0 ? parts : new[] { text };
    }

    /// <summary>The row's icons in words: "0 of 2 bookmarks read" / "1 and a half of 3 sessions played" / "not watched yet" /
    /// "finished" / "watched" / "cleared" — <paramref name="sittings"/> is the row's own count.</summary>
    internal static string Progress(int category, int halves, int sittings)
    {
        if (sittings <= 0) return "";
        if (halves >= sittings * 2) return category switch { Videos => ModWords.Get("book.watched", "watched"), Games => ModWords.Get("book.cleared", "cleared"), _ => ModWords.Get("book.finished", "finished") };
        if (halves == 0 && category == Videos) return ModWords.Get("book.not_watched", "not watched yet");
        string done = halves % 2 == 1 ? ModWords.Fill("book.and_a_half", "{s1} and a half", ("s1", halves / 2)) : (halves / 2).ToString();
        return category switch
        {
            Videos => ModWords.Fill("book.sittings_watched", "{s1} of {s2} sittings watched", ("s1", done), ("s2", sittings)),
            Games => sittings == 1 ? ModWords.Fill("book.session_played", "{s1} of {s2} session played", ("s1", done), ("s2", sittings))
                                   : ModWords.Fill("book.sessions_played", "{s1} of {s2} sessions played", ("s1", done), ("s2", sittings)),
            Books => ModWords.Fill("book.bookmarks_read", "{s1} of {s2} bookmarks read", ("s1", done), ("s2", sittings)),
            _ => ModWords.Fill("book.done", "{s1} of {s2} done", ("s1", done), ("s2", sittings)),
        };
    }
}
