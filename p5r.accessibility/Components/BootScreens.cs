using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The screens between launch and the opening movie, all drawn by ONE task, <c>LOGO_DRAW</c>
/// (update FUN_14137CFC0, created by GAME_SEQUENCE state 7). Its state is the int at
/// work + 0x04; each number below was matched to a screenshot on 2026-09-26 (RE_FINDINGS §47a):
///
///  1-3  the JAPANESE game's anti-piracy notice (region 0 only, once a launch; about 8 s; Haru's Japanese listen, 2026-12-13)
///    7  the photosensitivity WARNING (about 6 s; a button skips it)
///   10  waiting for the Thieves Guild question (<see cref="NetworkPrompt"/> reads it)
///   13  the question's text fades, the mask emblem stays
///   14  the mask falls onto Joker's shadow, he leaps, the city's windows form ATLUS (about 7 s)
///   15-16  the ATLUS logo takes its colours
///   18-19  the P-STUDIO logo (about 3 s)
///   20-23  fade to black, then the opening movie (MOVIE_DRAW — left alone)
///
/// ⚠ Every screen is artwork (the warning's words are not in memory), so the lines are authored
/// from screenshots. After the title screen idles, the game loops back through these screens and
/// the movie; they are described again then, because that is what is on screen.
/// </summary>
/// <summary>"Unseen Desire loaded." ONCE a launch, before the first boot warning (Haru, 2026-12-06: "I'm thinking to say it before the
/// worning" - said at the mod's start it came before the game had a window); the title's "Press any button" carries it when the warning
/// went unread (the game not in front).</summary>
internal static class LoadedLine
{
    private static int _said;

    /// <summary>The line with its trailing space the first time; "" after.</summary>
    internal static string Take() => Interlocked.Exchange(ref _said, 1) == 0 ? ModWords.Get("boot.loaded", "Unseen Desire loaded. ") : "";
}

internal unsafe class BootScreens
{
    private const string TaskName = "LOGO_DRAW";
    private const int LogoFunction = 0x137CFC0;
    private const int StateWarning = 7, StateMaskFalls = 14, StateStudioLogo = 18;

    private const string Warning =
        "Warning. This game will feature flashing screens and bright effects. " +
        "In very rare cases, some people may experience temporary muscle cramps, loss of consciousness, " +
        "or other symptoms from watching strong light stimuli, flashing lights, or the TV screen. " +
        "If you have experienced any of these symptoms in the past, please be sure to consult your doctor " +
        "before playing this game. Also, if you experience any of these symptoms while playing, " +
        "stop playing immediately and seek medical attention.";

    // LOGO_DRAW's states 1 - 3 (FUN_14137CFC0: state 0 goes to 1 only when the region DAT_14286AAE0 is 0, Japan, the first time a launch;
    // 2 and 3 are timed): TITLE_LOGO.SPD's tyuui01 - "WARNING" over the notice's words (every language's sheet carries the Japanese
    // text; only the Japanese game shows it). English authored for the record; the Japanese line is its picture's (screen_words.txt).
    private const int StatePiracy = 2;
    private const string Piracy =
        "Warning. Distributing game software over the internet without the rights holder's permission, and downloading it while knowing " +
        "it is an illegal distribution, are strictly prohibited by law. Thank you for your understanding and cooperation.";

    private const string MaskFallsLook =
        // "A", not "the" (Haru, 2026-10-19: "it's like you know it but we don't")
        "A white mask drops through the dark onto the shadow of a young man in a long coat. He leaps away, " +
        "the view dives between towers of lit windows, and the windows light up to spell ATLUS, in blue and red.";

    private const string StudioLogoLook = "P-Studio: a black ribbon shape on a white card.";

    private readonly Thread _thread;

    internal BootScreens()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BootScreens" };
        _thread.Start();
    }

    private void Poll()
    {
        int lastState = -1;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, LogoFunction));
                int state = 0;
                if (work == 0 || !TryReadRaw(work + 0x04, &state, 4)) { lastState = -1; continue; }
                if (state == lastState) continue;
                lastState = state;
                LogDebug($"[Boot] logo state -> {state}");

                // The mask line INTERRUPTS: before it comes only the Thieves Guild notice, which the
                // player just dismissed — queued behind it, the line came late (Haru). The P-Studio
                // line queues, so it never cuts off the mask line.
                if (state == StatePiracy) Speech.SayAsync(LoadedLine.Take() + ScreenWords.Get("boot.piracy", Piracy));   // Japan's notice: "loaded" goes first, on it
                else if (state == StateWarning) Speech.SayAsync(LoadedLine.Take() + ScreenWords.Get("boot.warning", Warning));   // in the game's language (§153)
                else if (state == StateMaskFalls) { if (Looks.Take("boot.mask")) Speech.SayAsync(Describe.DescWords.Say(MaskFallsLook)); }   // look lines: the mod menu decides
                else if (state == StateStudioLogo) { if (Looks.Take("boot.studio")) Speech.SayEventAsync(Describe.DescWords.Say(StudioLogoLook)); }
            }
            catch (Exception ex)
            {
                LogError($"[Boot] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
