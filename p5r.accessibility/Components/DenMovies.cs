using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The THIEVES DEN's MOVIES — "Watch Movie" in the Den (START_VIDEO_VIEWER): task <c>MYP_VIDEO_VIEWER_PROC</c> (update
/// FUN_141505C20; the card carousel's input FUN_14150B4F0, the purchase FUN_14150B1A0; C:\p5r_re\scripts\den_video*.out),
/// measured live on 2026-10-22 (RE_FINDINGS §100):
///
///   work + 0x02  u16  STEP      0x0B the three categories · 0x0F the Archive's arcs · 0x12 the movie cards · 0x15 "Purchase this
///                               movie?" · from 0x16 a movie plays
///   work + 0x0C  s16  the CARD (PREV / NEXT) · + 0x0E the CATEGORY (Archive, PV, Special) · + 0x10 the ARC · + 0x12 a question's
///                     answer, 0 YES / 1 NO (Up / Down measured)
///   a card's movie = u16 at work + 0x176C + ((category * 11 + arc) * 90 + card) * 2 · the list's length = u16 at work + 0x2EA0 +
///                     list * 2 · the movie table = *(work + 0x3010), 0x1C per movie, the PRICE (P Medals) at + 6
///   the PC-wide bits by movie id: 0x1428DC790 UNLOCKED, 0x1428DC780 OWNED, 0x1428DC7C0 SEEN (set as the cursor LEAVES a card)
///   the description = message 1 + id of mypVideoMsg.bmd (task MYP_VIDEO_VIEWER_RES_PROC, work + 0x3B8); message 0 = the question
///   TITLES: MYPTABLE's mypVideoNameTable (the screen's own words); the arcs' order = its sort tables (OP, KAMOSHIDA … SHOWTIME),
///   their names the exe's English strings ("Prologue", "Kamoshida Arc" …); the categories and their lines are artwork.
/// A locked card / arc draws "???", as the mod says it.
/// </summary>
internal sealed unsafe class DenMovies
{
    private const string TaskName = "MYP_VIDEO_VIEWER_PROC", ResTaskName = "MYP_VIDEO_VIEWER_RES_PROC";
    private const int StepCategories = 0x0B, StepArcs = 0x0F, StepCards = 0x12, StepBuy = 0x15;
    private const int OffStep = 0x02, OffCard = 0x0C, OffCategory = 0x0E, OffArc = 0x10, OffAnswer = 0x12;
    private const int OffIds = 0x176C, ListLength = 90, OffCounts = 0x2EA0, OffTable = 0x3010, MovieStride = 0x1C;
    private const int Unlocked = 0x28DC790, Owned = 0x28DC780, Seen = 0x28DC7C0;
    private const int ResOffMessages = 0x3B8, ArcsPerCategory = 11;

    /// <summary>A category in the game's language, off its own art (MYPALACE\MOVIE\MENU.SPD; ScreenWords, RE §153).</summary>
    private static string CategoryName(int category) => ScreenWords.Get($"den.movies.{category}", Categories[category].Name);

    private static readonly (string Name, string Line)[] Categories =
    {
        ("Archive", "View various scenes from the game."), ("PV", "View the anime PV."), ("Special", "View bonus videos."),
    };
    /// <summary>An arc in the game's language: the exe's table for each language (ScreenWords "den.movies.arc.*", 2026-12-14).</summary>
    private static string ArcName(int arc) => ScreenWords.Get($"den.movies.arc.{arc}", Arcs[arc]);

    private static readonly string[] Arcs =
    {
        "Prologue", "Kamoshida Arc", "Madarame Arc", "Kaneshiro Arc", "Futaba Arc", "Okumura Arc", "Niijima Arc", "Shido Arc",
        "Yaldabaoth Arc", "Maruki Arc", "Showtime",
    };
    private const string Look =
        "After a moment of black, MOVIE in huge red and black letters takes the top left, over a wall of glowing screens that " +
        "show the Phantom Thieves' red top-hat logo; the three categories sit below on red slashes with NEW stickers, a stack " +
        "of framed screens on the right shows dim scene stills, Joker sits on a red sofa at the bottom left, and your P " +
        "Medals are at the top right.";

    internal DenMovies()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DenMovies" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0;
        int lastStep = -1, spokenCategory = -1, spokenArc = -1, spokenCard = -1, cardsList = -1, spokenAnswer = -1, seenAnswer = -1;
        bool intro = false;
        short* head = stackalloc short[10];

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, head, 20))
                {
                    if (openWork != 0) MenuPanel.Clear(this);
                    openWork = 0;
                    lastStep = spokenCategory = spokenArc = spokenCard = cardsList = spokenAnswer = seenAnswer = -1;
                    continue;
                }
                if (work != openWork)
                {
                    openWork = work;
                    lastStep = spokenCategory = spokenArc = spokenCard = cardsList = spokenAnswer = seenAnswer = -1;
                    intro = true;
                }

                int step = (ushort)head[OffStep / 2], card = head[OffCard / 2], category = head[OffCategory / 2], arc = head[OffArc / 2];
                if (step != lastStep)
                {
                    lastStep = step;
                    spokenAnswer = seenAnswer = -1;
                    if (step == StepCategories) { spokenCategory = spokenArc = cardsList = -1; MenuPanel.Clear(this); }
                    if (step == StepArcs) { spokenArc = cardsList = -1; MenuPanel.Clear(this); }
                    // back on the cards from anywhere — the question passes through steps of its own — the card again ("owned")
                    if (step == StepCards) spokenCard = -1;
                }

                if (step == StepCategories)
                {
                    if ((uint)category >= (uint)Categories.Length || category == spokenCategory) continue;
                    spokenCategory = category;
                    string line = $"{CategoryName(category)}, {ModWords.Of(category + 1, Categories.Length)}. {ScreenWords.Get($"den.movies.line.{category}", Categories[category].Line)}";
                    if (intro) { intro = false; line = KeyHelp.WithKeys(Looks.After(OpenLine() + " " + line, "den.movie", Look), "den"); }
                    Speech.SayAsync(line);
                }
                else if (step == StepArcs)
                {
                    if ((uint)arc >= (uint)Arcs.Length || arc == spokenArc) continue;
                    spokenArc = arc;
                    int list = category * ArcsPerCategory + arc;
                    var (unlocked, isNew) = ListState(work, list);
                    string line = $"{(unlocked ? ArcName(arc) : "???")}, {ModWords.Of(arc + 1, Arcs.Length)}{(isNew ? ", " + ModWords.Get("camp.eq.new", "new") : "")}.";
                    Speech.SayAsync(line);
                }
                else if (step == StepCards)
                {
                    int list = category * ArcsPerCategory + arc;
                    int count = Count(work, list);
                    if (count <= 0 || (uint)card >= (uint)count) continue;
                    int key = list * 1000 + card;
                    if (key == spokenCard) continue;
                    spokenCard = key;
                    if (MovieAt(work, list, card) is not int movie) continue;
                    string line = CardLine(work, movie, card, count);
                    if (list != cardsList) line = $"{ListName(category, arc)}. {line}";
                    cardsList = list;
                    Speech.SayAsync(line);
                    OfferPanel(movie);
                }
                else if (step == StepBuy)
                {
                    short answer = 0;
                    if (!TryReadRaw(work + OffAnswer, &answer, 2)) continue;
                    int list = category * ArcsPerCategory + arc;
                    if (DenShared.Answer(answer, ref seenAnswer, ref spokenAnswer, () => QuestionLine(work, list, card)) is { } line)
                        Speech.SayAsync(line);
                }
            }
            catch (Exception ex)
            {
                LogError($"[DenMovies] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string OpenLine()
    {
        string line = ModWords.Get("den.movie", "Movie.");
        line += ModWords.Get("den.buy_and_view_movies", " Buy and view movies.");
        if (DenShared.MedalsLine() is { Length: > 0 } medals) line += " " + medals;
        return line;
    }

    private static string ListName(int category, int arc)
        => category == 0 && (uint)arc < (uint)Arcs.Length ? ArcName(arc) : (uint)category < (uint)Categories.Length ? CategoryName(category) : "";

    private static int Count(nint work, int list)
    {
        ushort count = 0;
        return list is >= 0 and < 3 * ArcsPerCategory && TryReadRaw(work + OffCounts + list * 2, &count, 2) && count <= ListLength ? count : 0;
    }

    private static int? MovieAt(nint work, int list, int card)
    {
        ushort id = 0;
        if (list is < 0 or >= 3 * ArcsPerCategory || card is < 0 or >= ListLength) return null;
        return TryReadRaw(work + OffIds + (list * ListLength + card) * 2, &id, 2) && id < 512 ? id : null;
    }

    /// <summary>An arc is shown once one of its movies is unlocked; NEW while one of those is not seen yet.</summary>
    private static (bool Unlocked, bool New) ListState(nint work, int list)
    {
        bool unlocked = false, isNew = false;
        int count = Count(work, list);
        for (int i = 0; i < count; i++)
        {
            if (MovieAt(work, list, i) is not int movie || !DenShared.Bit(Unlocked, movie)) continue;
            unlocked = true;
            if (!DenShared.Bit(Seen, movie)) isNew = true;
        }
        return (unlocked, isNew);
    }

    private static int? Price(nint work, int movie)
    {
        nint table = 0;
        ushort price = 0;
        return TryReadRaw(work + OffTable, &table, 8) && table >= 0x10000 && TryReadRaw(table + movie * MovieStride + 6, &price, 2)
               && price <= 9999 ? price : null;
    }

    private static string? Title(int movie)
    {
        var names = MypTables.Names("mypVideoNameTable.mtd");
        return movie < names.Length && names[movie].Length > 0 ? names[movie] : null;
    }

    /// <summary>"The Phantom Thief Arrives, 3 of 11, 5 P Medals, new." · "…, owned." · a locked card: "???, 4 of 11."</summary>
    private static string CardLine(nint work, int movie, int card, int count)
    {
        if (!DenShared.Bit(Unlocked, movie)) return $"???, {ModWords.Of(card + 1, count)}.";
        var parts = new List<string> { Title(movie) ?? "???", $"{ModWords.Of(card + 1, count)}" };
        bool priced = false;
        if (DenShared.Bit(Owned, movie)) parts.Add(ModWords.Get("den.owned", "owned"));
        else if (Price(work, movie) is int price) { parts.Add(DenShared.MedalsWord(price)); priced = true; }
        if (!DenShared.Bit(Seen, movie)) parts.Add(ModWords.Get("camp.eq.new", "new"));
        // what there is to spend, after a row with a price (Haru, 2026-10-22: "like the velvet room compendium")
        return string.Join(", ", parts) + "." + (priced ? DenShared.YouHave() : "");
    }

    /// <summary>"The Phantom Thief Arrives, 5 P Medals. Purchase this movie?" — the question is the game's message 0.</summary>
    private static string QuestionLine(nint work, int list, int card)
    {
        string question = DenShared.Message(ResTaskName, ResOffMessages, 0) ?? ModWords.Get("den.purchase_this_movie", "Purchase this movie?");
        if (MovieAt(work, list, card) is not int movie) return question;
        string title = Title(movie) ?? "";
        return Price(work, movie) is int price ? ModWords.Fill("den.buy_line", "{s1}, {s2} P Medals. {s3}", ("s1", title), ("s2", price), ("s3", question)) : $"{title}. {question}";
    }

    /// <summary>I J K L: the movie's description, the P Medals.</summary>
    private void OfferPanel(int movie)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        string text = DenShared.Bit(Unlocked, movie) ? DenShared.Message(ResTaskName, ResOffMessages, 1 + movie) ?? "" : "";
        if (text.Length > 0) rows.Add(new(text, new[] { text }));
        if (DenShared.MedalsLine() is { Length: > 0 } medals) rows.Add(new(medals, new[] { medals }));
        if (rows.Count > 0) MenuPanel.Set(this, $"den.movie.{movie}", rows);
        else MenuPanel.Clear(this);
    }
}
