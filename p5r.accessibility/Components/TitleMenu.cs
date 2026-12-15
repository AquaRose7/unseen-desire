using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Title screen reader — the first baked-art screen, and the template for every menu that
/// follows: find the task, read its work struct, speak the cursor.
///
/// Task <c>TITLE_DRAW</c> (RE_FINDINGS.md §6), work fields measured live with
/// <c>frida\watch_work.py</c> while Haru moved across the options:
///   work + 0x02  state/phase   (2 loading, 4 = the INTRO animation, 9 = "PRESS ANY BUTTON",
///                12 = the option row — from FUN_14138E3C0, timed live 2026-09-26, §47b)
///   work + 0x0A  **cursor**    — stepped 0 1 2 3 exactly in time with the movement
///   work + 0x0C  the same values one change behind = slide animation, NOT the cursor
///
/// Read-only polling, like <see cref="SelectionCursor"/> — nothing is hooked or written.
/// </summary>
internal unsafe class TitleMenu
{
    private const string TaskName = "TITLE_DRAW";
    /// <summary>The title screen's update function, FUN_14138E3C0. ⚠ After New Game a SECOND task
    /// named TITLE_DRAW runs the opening contract (FUN_1413713B0, <see cref="OpeningContract"/>);
    /// its state 12 is a fade timer, and without this check "New Game" was announced over it.</summary>
    private const int TitleFunction = 0x138E3C0;
    private const int StateOffset = 0x02;
    private const int CursorOffset = 0x0A;

    /// <summary>The intro after the opening movie (~11 s; a button skips it). ⚠ It is already on
    /// screen in state 2 (the task "loads" while the animation plays) — speaking at state 4 came
    /// ~4 s late (Haru). States 1..4 all count; it is said once per task.</summary>
    private const int StateIntroFirst = 1, StateIntroLast = 4;
    private const int StatePressAnyButton = 9;
    /// <summary>New Game chosen: the update sets 0x10 (FUN_14138E3C0's choice 0), then 17 while the swoop plays, 18 at its end.</summary>
    private const int StateNewGameChosen = 0x10;
    private const string NewGameLook =
        "The view swoops away from the red figures, past the NEW GAME graffiti and over the grey crowd on the crossing toward " +
        "a tall round building, chasing a streak of red light that shoots in through its windows; a thin red slash cuts " +
        "across the black, and all goes dark.";
    /// <summary>The state in which the option row is actually on screen and navigable.
    /// ⚠ Gating on "not the press-any-button state" was wrong: during the opening animation
    /// the task passes through other states with the cursor sitting at 0, and the mod
    /// announced "New Game" before the title had even finished appearing.</summary>
    private const int StateOptionRow = 12;

    /// <summary>
    /// The four entries, left to right, confirmed against the screen.
    /// ⚠ Slot 2 is the Thieves Den, which the game itself draws as "????" until it is
    /// unlocked — so the mod says the same thing, and "Thieves Den" once the game draws it (Haru's call:
    /// a new player meets the screen the way the game presents it).
    /// </summary>
    private static readonly string[] Options = { "New Game", "Load Game", "????", "Config" };
    private static readonly string[] OptionKeys = { "title.new", "title.load", "", "title.config" };   // ScreenWords: the art in each language
    private const string DenName = "Thieves Den";   // the title's art once open (screenshot 2026-10-22: "THIEVES DEN")

    /// <summary>The SYSTEM flags (shared by every save on the PC, SYSTEM.DAT): bit 0x02 = the Thieves Den is open. The title's
    /// draw (FUN_141396D30) picks the slot-2 art by it and its confirm (FUN_14138F720) buzzes while it is clear; the game sets it
    /// when the May 5 flag 0x400001FF is on (FUN_14148B440; RE_FINDINGS §98). Live 2026-10-22: clear at the title before, set
    /// as Leblanc loaded after the "Thieves Den has been unlocked" tutorial.</summary>
    private const int SystemFlags = 0x28DC740;   // image-relative
    private const byte DenOpen = 0x02;

    private static string OptionName(int cursor)
    {
        if (cursor != 2) return ScreenWords.Get(OptionKeys[cursor], Options[cursor]);   // the language's own (RE §153)
        byte flags = 0;
        return TryReadRaw(BaseAddress + SystemFlags, &flags, 1) && (flags & DenOpen) != 0 ? ScreenWords.Get("title.den", DenName) : Options[2];
    }

    // ── Look lines (Haru, 2026-09-26: "to make it perfect"), authored from screenshots. How often
    // each is read is the mod menu's "Menu and animation descriptions" (Looks); the intro at most once per play.
    private const string IntroLook =
        "Night over the city. A red streak of light whips between the skyscrapers: Joker, a red silhouette, swinging on a " +
        "grappling line past walls of lit windows.";
    private const string PressAnyButtonLook =
        "Joker stands in red silhouette on the crossing, coat flaring, with more masked figures in red " +
        "scattered through a grey crowd, and the {logo} logo glows above them.";
    // ⚠ The keys at the bottom right are the PLAYER's (the first look named the pad's "LT" and "Menu button"; the keyboard
    // screen shows Ctrl and H — 2026-10-19). End Game = Key Configuration action 59 (the title's update FUN_14138E3C0 tests
    // the per-action state + 0x3B; bound to H); License Information's action is not known, so its key is not named.
    private const int EndGameAction = 59;
    // the two labels as the game's language draws them (TITLE\LICENSE.SPD 1 2; ScreenWords, RE §153) - the 3D scenes' own words
    // (NEW GAME, CONFIG ...) are English in every language (a French screenshot, 2026-12-12). Two whole templates through DescWords
    // (Haru, 2026-12-14: the boot and title looks were still English - a sentence put together from parts has no table line)
    private static string MenuLook
    {
        get
        {
            string license = ScreenWords.Get("title.license", "License Information"), end = ScreenWords.Get("title.endgame", "End Game");
            return KeyBindings.Keys(EndGameAction) is { } keys
                ? Describe.DescWords.Fill("Title menu. The options run along the bottom in ransom-note letters, and the view swings to a new " +
                    "corner of the night crossing for each one. Bottom right: {license}, and {end} on {keys}.", ("license", license), ("end", end), ("keys", keys))
                : Describe.DescWords.Fill("Title menu. The options run along the bottom in ransom-note letters, and the view swings to a new " +
                    "corner of the night crossing for each one. Bottom right: {license}, and {end}.", ("license", license), ("end", end));
        }
    }
    /// <summary>The screen changes with every option; one short look each, in <see cref="Options"/> order.</summary>
    private static readonly string[] OptionLooks =
    {
        Describe.DescWords.En("Giant red graffiti sprayed over the buildings above the crossing spells NEW GAME, and a tall masked figure looms in the left foreground."),
        // re-checked on a screenshot 2026-10-19 (Haru: "Take Your … or take your time?"): the billboard reads TAKE YOUR HEART
        Describe.DescWords.En("A red cat-shaped figure sits in the right foreground before a huge red screen, holding up a sign that says Load Game. " +
            "Across the street a billboard with a top-hat logo reads Take Your Heart, and a masked figure stands on a round building between them."),
        Describe.DescWords.En("Close on a dark vending machine: a cat-shaped figure peers over its top, masked figures crouch and lean in from the left, and a girl with a long ponytail waits on the right."),
        Describe.DescWords.En("Looking up at the night towers: the lit windows of a skyscraper spell CONFIG, with two masked figures in the foreground."),
    };
    private bool _introSpoken;

    /// <summary>The option row is up and taking input (state 12) — the setup wizard opens over it the first time.</summary>
    internal static volatile bool OptionRowUp;
    /// <summary>Say the option under the cursor again (the setup wizard just closed over the row).</summary>
    internal static volatile bool SayAgain;

    private readonly Thread _thread;
    private nint _node;
    private int _lastCursor = -1;
    private int _lastState = -1;

    internal TitleMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.TitleMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                // Resolve fresh every poll — a cached node validated by name survives the
                // task being destroyed and recreated (the freed memory still holds the old
                // name), which silently strands the reader on a dead work struct.
                nint node = TaskRegistry.FindNode(TaskName, TitleFunction);
                if (node != _node)
                {
                    _node = node;
                    _introSpoken = false;
                    _lastCursor = -1;
                    _lastState = -1;
                }

                nint work = TaskRegistry.WorkOf(_node);
                if (work == 0) { _lastCursor = -1; _lastState = -1; OptionRowUp = false; continue; }

                ushort state = 0, cursor = 0;
                if (!TryReadRaw(work + StateOffset, &state, 2)) continue;
                if (!TryReadRaw(work + CursorOffset, &cursor, 2)) continue;

                OptionRowUp = state == StateOptionRow;   // before the state-change branches, which can end the poll early (review, 2026-10-29)
                if (state != _lastState)
                {
                    _lastState = state;
                    _lastCursor = -1;       // a state change ends the current row
                    LogDebug($"[Title] state -> {state}");
                    if (state is >= StateIntroFirst and <= StateIntroLast)
                    {
                        if (!_introSpoken) { _introSpoken = true; if (Looks.Take("title.intro")) Speech.SayAsync(Describe.DescWords.Say(IntroLook)); }
                        continue;
                    }
                    if (state == StateNewGameChosen)
                    {
                        // the ~6 s swoop that follows New Game (states 16 → 17 → 18; burst frames 2026-10-19, Haru: "when you
                        // press new game an animation start, we want to describe it")
                        if (Looks.Take("title.newgame")) Speech.SayAsync(Describe.DescWords.Say(NewGameLook));
                        continue;
                    }
                    if (state == StatePressAnyButton)
                    {
                        // Queued: it follows the intro line, which is usually still being read.
                        // the logo as drawn: PERSONA5 ROYAL in the five Western games, PERSONA5 THE ROYAL in the four Asian (P5R_TITLE.SPD
                        // sprite 17; Haru's Japanese listen, 2026-12-13)
                        string logo = ScreenWords.Get("title.logo", "Persona 5 Royal");
                        string look = Looks.Take("title.press.any") ? " " + Describe.DescWords.Fill(PressAnyButtonLook, ("logo", logo)) : "";   // the look in the game's language, the logo's name in it
                        Speech.SayEventAsync($"{LoadedLine.Take()}{logo}. {ScreenWords.Get("title.press", "Press any button.")}{look}");
                        continue;
                    }
                }

                // Speak the cursor ONLY while the option row is up.
                if (state != StateOptionRow) continue;
                if (SetupWizard.IsOpen || cursor >= Options.Length) continue;
                bool after = SayAgain;   // the wizard's last line is still being read: this one waits behind it
                if (after) { SayAgain = false; _lastCursor = -1; }
                if (cursor == _lastCursor) continue;

                // The whole screen's look AFTER the choice and its look (Haru, 2026-10-19: "the choice > its description > the
                // full screen description, more smooth"; 2026-10-23: "read item then descriptions") — except the very first
                // time it is ever heard: then FIRST, so a new player hears the title menu before its options (2026-10-25).
                _lastCursor = cursor;
                string line = OptionName(cursor);
                if (Looks.Take($"title.option.{cursor}")) line = $"{Describe.Sentences.Ended(line)} {Describe.DescWords.Say(OptionLooks[cursor])}";
                // after the setup wizard the main menu's description once, FIRST, whatever the descriptions setting (Haru,
                // 2026-10-29: "when the wizard finishes let it read the description for the main menu … so they know it"; "the main
                // menu didn't come first for that place only")
                if (after) { Looks.Take("title.menu"); line = $"{MenuLook} {line}"; }
                else line = Looks.FirstBefore(line, "title.menu", MenuLook);
                if (after) Speech.SayEventAsync(line); else Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Title] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
