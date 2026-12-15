using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// ANIME SUBTITLES (Haru, 2026-10-26: "I just want anime subtitles reading and we put its toggle in the mod settings"): the
/// subtitle the game draws over its anime movie, said the moment it appears — the movie player's own copy of the line on
/// screen (<see cref="Movie.Subtitle"/>, RE_FINDINGS §106), so the language is the one the game chose. QUEUED, like the
/// movie's descriptions: neither cuts the other (Haru, 2026-10-26: "not cut each other so they go together"). Its own switch
/// (mod menu, General, "Anime subtitles"; off by default), apart from voice mode: off, the lines only go into the speech
/// history.
/// </summary>
internal sealed class AnimeSubtitles
{
    internal const string EnabledKey = "anime_subtitles";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.AnimeSubtitles);

    private string? _shown;   // the line on screen (null = none): a line is said once, when it appears
    private string? _last;    // what the last poll read

    internal AnimeSubtitles()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.Subtitles" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(50);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Subtitles] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        string? line = Movie.Subtitle();
        // a line counts once two polls in a row read it the same
        bool steady = line == _last;
        _last = line;
        if (!steady || line == _shown) return;
        _shown = line;
        if (line == null) return;
        if (Enabled) Speech.SayEventAsync(line);
        else Speech.Record(line);
    }
}
