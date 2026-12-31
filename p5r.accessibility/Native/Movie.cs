using System.Text;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The ANIME MOVIE playing now and the SUBTITLE it shows (RE_FINDINGS §106, §106b).
///   PLAYERS — the game has FIVE movie players side by side, 0x142541670 + n x 0x780 (FUN_140314a40 walks them); a movie plays
///     through the one its task holds: scrMoviePlayProc's work + 0x110 (FUN_1413ac9e0 takes it at state 0), MOVIE_DRAW's
///     work + 0x08. An event's own clip can keep the first while the movie plays in the second: the awakening (MOV009) after
///     E113_002's memory flash (MOV100) — read from the first, its descriptions stood at the clip's last frame (Haru, 2026-10-26).
///   PLAYING — task <c>scrMoviePlayProc</c>: work + 0 state (3 = playing), + 8 the file ("movie/mov040.usm"); the clock is its
///     player: + 0x18 u32 the frame shown, + 0x30 u32 frames a second x 1000 (29970), + 0x3C the frame count (frame 0xFFFFFFFF
///     while loading). Measured: MOV001 82.5 s, MOV040 140.1 s, the frame counts as the clock runs.
///   SUBTITLE — the same player, + 0x5EC: the text of the subtitle on screen, copied in at its first frame and emptied (its
///     first byte 0) at its last; + 0x778 points at that line in the game's own table, in the language block the game chose
///     (two live runs of MOV006: "Please! Help!" frames 822 – 847, exactly the table's). The text is UTF-8; "&lt;BR&gt;" breaks
///     the line and 悪 (U+60AA) is the font's long dash.
/// </summary>
internal static class Movie
{
    private static readonly nint FirstPlayer = unchecked((nint)0x142541670L);
    private const int Players = 5, PlayerSize = 0x780;
    private const string MovieTask = "scrMoviePlayProc";
    private const int MoviePlaying = 3, MoviePlayer = 0x110;
    private const string BootMovieTask = "MOVIE_DRAW";
    private const int BootPlayer = 0x08;
    private const uint OpeningFrames = 2850;
    private static readonly string[] MovieTasks = { MovieTask, BootMovieTask };
    private const int ShownText = 0x5EC, ShownTextSize = 0xFC;   // up to + 0x6E8, where the next fields begin (the longest line: 194 bytes)
    private const int LineNow = 0x778, Frame = 0x18;               // the line of the table the game chose: { u32 first frame x 1000, u32 last, u64 → text }

    private static readonly byte[] _text = new byte[ShownTextSize];   // read on one thread only (AnimeSubtitles)
    private static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>The movie playing now: its code ("MOV040", "OPENING"), the frame shown and the seconds played. Null when no movie
    /// plays or it is still loading.</summary>
    internal static unsafe (string Code, uint Frame, double Seconds)? Now()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(MovieTask));
        if (work == 0) return BootMovie();
        int state = 0;
        byte* name = stackalloc byte[0x20];
        if (!TryReadRaw(work, &state, 4) || state != MoviePlaying || !TryReadRaw(work + 8, name, 0x20)) return null;
        int len = 0;
        while (len < 0x20 && name[len] != 0) len++;
        string path = Encoding.ASCII.GetString(name, len);
        int slash = path.LastIndexOf('/'), dot = path.LastIndexOf('.');
        if (slash < 0 || dot <= slash) return null;
        nint player = PlayerAt(work + MoviePlayer);
        uint frame = 0, fps1000 = 0;
        if (player == 0 || !TryReadRaw(player + 0x18, &frame, 4) || !TryReadRaw(player + 0x30, &fps1000, 4)) return null;
        if (frame == uint.MaxValue || fps1000 is < 1000 or > 240000) return null;
        return (path[(slash + 1)..dot].ToUpperInvariant(), frame, frame * 1000.0 / fps1000);
    }

    /// <summary>
    /// The game's anime OPENING (Haru, 2026-10-19: after the boot logos when nothing is pressed): not scrMoviePlayProc but task
    /// <c>MOVIE_DRAW</c>, whose work + 0x08 points at one of the same players (the first, measured live), so the clock is the same.
    /// Known by its length, 2,850 frames (95.1 s; measured live) — the scene file OPENING.txt; any other movie on this task stays
    /// silent.
    /// </summary>
    private static unsafe (string Code, uint Frame, double Seconds)? BootMovie()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(BootMovieTask));
        if (work == 0) return null;
        nint player = PlayerAt(work + BootPlayer);
        uint frame = 0, fps1000 = 0, total = 0;
        if (player == 0 || !TryReadRaw(player + 0x18, &frame, 4) || !TryReadRaw(player + 0x30, &fps1000, 4)
            || !TryReadRaw(player + 0x3C, &total, 4)) return null;
        if (total != OpeningFrames || frame >= total || fps1000 is < 1000 or > 240000) return null;
        return ("OPENING", frame, frame * 1000.0 / fps1000);
    }

    /// <summary>The player a movie task's work holds at <paramref name="at"/>, checked to be one of the five; 0 otherwise.</summary>
    private static unsafe nint PlayerAt(nint at)
    {
        nint player = 0;
        if (!TryReadRaw(at, &player, 8)) return 0;
        long offset = (long)player - FirstPlayer;
        return offset >= 0 && offset < Players * PlayerSize && offset % PlayerSize == 0 ? player : 0;
    }

    /// <summary>The subtitle on screen now, made plain (the line break a space, the font's long dash a dash); null while none is
    /// shown or its bytes do not read as text. Read from the player of the movie task running (one walk of the task lists).</summary>
    internal static unsafe string? Subtitle()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindAny(MovieTasks, out int which));
        nint player = work == 0 ? 0 : PlayerAt(work + (which == 0 ? MoviePlayer : BootPlayer));
        byte first = 0;
        if (player == 0 || !TryReadRaw(player + ShownText, &first, 1) || first == 0) return null;
        // The copy on screen says a line is up; the words come from the line it was copied from. A line with a break flips between whole and cut at the break every frame (RE_FINDINGS
        // §106c, watched in MOV005): read at 50 ms it said "lines twice, with different amounts of content" (a player, 2026-11-02). The pointer moves on a moment before the copy
        // is emptied: a line whose first frame has not come is not up yet.
        nint line = 0, words = 0;
        uint from = 0;
        int frame = 0;
        if (!TryReadRaw(player + LineNow, &line, 8) || line < 0x10000 || !TryReadRaw(line, &from, 4) || !TryReadRaw(line + 8, &words, 8) || words < 0x10000
            || !TryReadRaw(player + Frame, &frame, 4) || frame < from / 1000) return null;
        fixed (byte* p = _text)
            if (!TryReadRaw(words, p, ShownTextSize)) return null;
        int len = Array.IndexOf(_text, (byte)0);
        if (len <= 0) return null;
        string text;
        try { text = Utf8.GetString(_text, 0, len); }
        catch (DecoderFallbackException) { return null; }
        text = text.Replace("<BR>", " ");   // lang: id (the subtitle table's line-break tag)
        // the Western subtitles write EVERY glyph of the EFIGS font's own block as the Japanese font's character in the same slot: the long
        // dash as 悪, "é" as 姻, "à" as 稲, "ç" as 員 (French MOV001, 2026-12-21: "H姻... L稲-haut !"); in Japanese they are real kanji: left
        // alone there (all the game's languages, 2026-12-10)
        if (GameLanguage.FontTable == "P5R_EFIGS") text = GameText.Remap(text, _efigsOfJapanese ??= EfigsOfJapanese());   // lang: id
        text = text.Trim();
        return text.Length > 0 ? text : null;
    }

    private static Dictionary<char, string>? _efigsOfJapanese;   // read on one thread only (AnimeSubtitles)

    private static Dictionary<char, string> EfigsOfJapanese()
        => GameText.SlotMap(GameText.LoadTable(DataPath("P5R_Japanese.tsv", "charsets")),
                            GameText.LoadTable(DataPath("P5R_EFIGS.tsv", "charsets")));
}
