using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// F2 OUTSIDE BATTLE: THE SCREEN'S KEYS (Haru, 2026-11-25: "can we add in every menu its key hints with F2, like how we did in battle"; LT + LB on a
/// pad). The game draws each screen's key bar - the key, then a label - and the labels are PICTURES (RE_FINDINGS §139: nothing in memory names them;
/// the mouse's KeyHelpButton objects know only the button). So each screen's bar is written here as the game draws it, left to right, read from
/// its own screenshots, each label with the game ACTION it presses (the Key Configuration's ids): the player's own key or pad button is said
/// (<see cref="KeyBindings.Keys"/>, the device in use), a rebinding too. A screen not written yet says the two every menu has, Confirm and Back;
/// the map cursor and the map screen say the mod's own keys. The battle has its own F2 (BattleKeys).
/// </summary>
internal sealed class KeyHelp
{
    // the Key Configuration's actions (frida\keycfg_capture.txt; the live table read 2026-11-25: 3 N, 19 H, 16 / 17 Q / E, 18 B, 32 N, 33 Ctrl ...)
    private const int Confirm = 0, Cancel = 1, Menu = 2, Details = 3, MoveForward = 5, MoveBack = 6, MoveLeft = 7, MoveRight = 8, PageLeft = 16, PageRight = 17, Log = 18, System = 19, Auto = 21, Network = 23, Chat = 32,
                      ThirdEye = 33, Map = 34, Dash = 35, Assist = 37, ThiefAssist = 42, Background = 49, PersonaDelete = 59;
    // 49 and 59 are the game's own, not on the Key Configuration screen: a status page's Ctrl Background, the Persona list's H Delete (CampPersona)

    /// <summary>A bar entry: its label and the action it presses; <paramref name="also"/> a second action drawn with it ("A D Toggle": "Toggle, A and D").</summary>
    private static (string Label, int Action, int Also) K(string label, int action, int also = -1) => (label, action, also);

    /// <summary>Each screen's bar as the game draws it (screenshots of 2026-11-25 and the older RE screenshots in database\screenshots), left to right.</summary>
    private static Dictionary<string, (string Label, int Action, int Also)[]> Bars => _bars.Value;
    private static readonly PerLanguage<Dictionary<string, (string Label, int Action, int Also)[]>> _bars = new(() => new()   // once per language: the labels in the game's language
    {
        // the field: in a Palace, its safe room (Save), the real world, the Velvet Room
        ["field.palace"] = new[] { K(ModWords.Get("kh.third_eye", "Third Eye"), ThirdEye), K(ModWords.Get("kh.thief_assist", "Thief Assist"), ThiefAssist), K(ModWords.Get("kh.menu", "Menu"), Menu), K(ModWords.Get("kh.map", "Map"), Map), K(ModWords.Get("kh.dash", "Dash"), Dash) },
        ["field.saferoom"] = new[] { K(ModWords.Get("kh.third_eye", "Third Eye"), ThirdEye), K(ModWords.Get("kh.thief_assist", "Thief Assist"), ThiefAssist), K(ModWords.Get("kh.menu", "Menu"), Menu), K(ModWords.Get("kh.map", "Map"), Map), K(ModWords.Get("kh.dash", "Dash"), Dash), K(ModWords.Get("kh.save", "Save"), System) },
        ["field.town"] = new[] { K(ModWords.Get("kh.assist", "Assist"), Assist), K(ModWords.Get("kh.third_eye", "Third Eye"), ThirdEye), K(ModWords.Get("kh.log", "Log"), Log), K(ModWords.Get("kh.im", "IM"), Chat), K(ModWords.Get("kh.menu", "Menu"), Menu), K(ModWords.Get("kh.map", "Map"), Map), K(ModWords.Get("kh.dash", "Dash"), Dash), K(ModWords.Get("kh.save", "Save"), System) },
        ["field.velvet"] = new[] { K(ModWords.Get("kh.log", "Log"), Log), K(ModWords.Get("kh.menu", "Menu"), Menu), K(ModWords.Get("kh.save", "Save"), System) },
        // the camp menu and its commands (each command's first screen)
        ["camp"] = new[] { K(ModWords.Get("kh.close", "Close"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["camp.skill"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["camp.item"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_page", "Previous page"), PageLeft), K(ModWords.Get("kh.next_page", "Next page"), PageRight) },
        ["camp.equip"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["camp.persona"] = new[] { K(ModWords.Get("kh.stats", "Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.persona_change", "Persona Change"), Confirm), K(ModWords.Get("kh.delete", "Delete"), PersonaDelete) },
        ["camp.stats"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.stats", "Stats"), Confirm) },
        ["camp.confidant"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["camp.request"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.info", "Info"), Confirm), K(ModWords.Get("kh.previous_order", "Previous order"), PageLeft), K(ModWords.Get("kh.next_order", "Next order"), PageRight) },
        ["camp.calendar"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.job_detail", "Job Detail"), Confirm), K(ModWords.Get("kh.previous_month", "Previous month"), PageLeft), K(ModWords.Get("kh.next_month", "Next month"), PageRight) },
        ["camp.system"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        // the hideout (the team's meeting spot), as HideoutMenu reads it
        ["hideout"] = new[] { K(ModWords.Get("kh.menu", "Menu"), Menu), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.network", "Network"), Network), K(ModWords.Get("kh.save", "Save"), System) },
        // the Velvet Room: Igor's menus, and choosing a Persona to fuse
        ["velvet.menu"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        // the Velvet screens FusionScreens reads, by its screen name (FusionScreens.Current): the two fusion pickers
        ["fusion.pick4"] = new[] { K(ModWords.Get("kh.persona_stats", "Persona Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.select", "Select"), Confirm) },
        ["fusion.pick6"] = new[] { K(ModWords.Get("kh.persona_stats", "Persona Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.select", "Select"), Confirm) },
        ["fusion.pickstats"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.previous_persona", "Previous Persona"), PageLeft), K(ModWords.Get("kh.next_persona", "Next Persona"), PageRight) },
        ["fusion.fusepreview"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_tab", "Previous tab"), PageLeft), K(ModWords.Get("kh.next_tab", "Next tab"), PageRight) },
        // Fuse by Result: its list, then its tabbed preview
        ["fusion.search"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.fuse", "Fuse"), Confirm) },
        ["fusion.searchpreview"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_tab", "Previous tab"), PageLeft), K(ModWords.Get("kh.next_tab", "Next tab"), PageRight) },
        // the compendium: its list (Q / E the sort tabs), a Persona's page (Q / E through them), Register
        ["fusion.cpd"] = new[] { K(ModWords.Get("kh.lock", "Lock"), Details), K(ModWords.Get("kh.toggle_list", "Toggle List"), Menu), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_sort", "Previous sort"), PageLeft), K(ModWords.Get("kh.next_sort", "Next sort"), PageRight) },
        ["fusion.cpdpage"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.buy", "Buy"), Confirm), K(ModWords.Get("kh.previous_persona", "Previous Persona"), PageLeft), K(ModWords.Get("kh.next_persona", "Next Persona"), PageRight) },
        ["fusion.register"] = new[] { K(ModWords.Get("kh.register_all", "Register All"), Details), K(ModWords.Get("kh.select", "Select"), Menu), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        // a public facility's list (the batting cages' courses, the gym ...: PublicShop), and the batting itself - its one drawn key, then the bat's
        // angle (W lowers it, S raises it: Batting; the game's tutorial names the stick)
        ["publicshop"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["batting"] = new[] { K(ModWords.Get("kh.swing", "Swing"), Confirm), K(ModWords.Get("kh.bat_down", "Bat down"), MoveForward), K(ModWords.Get("kh.bat_up", "Bat up"), MoveBack) },
        // a tutorial page: Confirm turns it (the window draws only the page's number, screenshot 3016)
        ["tutorial"] = new[] { K(ModWords.Get("kh.next_page", "Next page"), Confirm) },
        // a dialogue: its message box's two (darts' talk, screenshot 1951: X Auto, B Log; Haru, 2026-11-26: "in the dialog to read these")
        ["dialogue"] = new[] { K(ModWords.Get("kh.auto", "Auto"), Auto), K(ModWords.Get("kh.log", "Log"), Log) },
        // the minigames (the older RE screenshots: fishing 2015 / 2016, darts 1987, crossword 1981, Tycoon 2108)
        ["fishing.aim"] = new[] { K(ModWords.Get("kh.cast", "Cast"), Confirm), K(ModWords.Get("kh.quit", "Quit"), Cancel), K(ModWords.Get("kh.turn_the_arrow", "Turn the arrow"), MoveLeft, MoveRight) },
        ["fishing.reel"] = new[] { K(ModWords.Get("kh.fight", "Fight"), MoveLeft, MoveRight), K(ModWords.Get("kh.pull", "Pull"), Confirm) },
        ["darts"] = new[] { K(ModWords.Get("kh.challenge_guide", "Challenge Guide"), PageLeft), K(ModWords.Get("kh.score_guide", "Score Guide"), Details), K(ModWords.Get("kh.reset", "Reset"), Menu), K(ModWords.Get("kh.hold_to_aim", "Hold to aim"), Dash) },
        ["crossword"] = new[] { K(ModWords.Get("kh.erase", "Erase"), Details), K(ModWords.Get("kh.redo", "Redo"), Menu), K(ModWords.Get("kh.quit", "Quit"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["tycoon"] = new[] { K(ModWords.Get("kh.select_card", "Select Card"), Confirm), K(ModWords.Get("kh.retract", "Retract"), Cancel) },
        // shops and menus: the ordinary shops, Jose, the vintage shop, the job listings, the work desk (its Palace / Battle tabs on Q / E), the Den
        ["shop"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["jose"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["vintage"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["jobs"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["craft"] = new[] { K(ModWords.Get("kh.info", "Info"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_tab", "Previous tab"), PageLeft), K(ModWords.Get("kh.next_tab", "Next tab"), PageRight) },
        ["den"] = new[] { K(ModWords.Get("kh.close", "Close"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        // the twins' Challenge Battles, Lockdown, and the Velvet screens still unwritten above (screenshots 1633, 1811 - 1844, 1892 - 1895, 2819)
        ["challenge"] = new[] { K(ModWords.Get("kh.toggle", "Toggle"), MoveLeft, MoveRight), K(ModWords.Get("kh.menu", "Menu"), Menu), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["velvet.lockdown"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["fusion.detain"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["fusion.incense"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["fusion.gallows5"] = new[] { K(ModWords.Get("kh.persona_stats", "Persona Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.select", "Select"), Confirm) },
        ["fusion.gallows7"] = new[] { K(ModWords.Get("kh.persona_stats", "Persona Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.select", "Select"), Confirm) },
        ["fusion.gallowspreview"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_tab", "Previous tab"), PageLeft), K(ModWords.Get("kh.next_tab", "Next tab"), PageRight) },
        ["fusion.puboffer"] = new[] { K(ModWords.Get("kh.persona_stats", "Persona Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["fusion.pubpreview"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_tab", "Previous tab"), PageLeft), K(ModWords.Get("kh.next_tab", "Next tab"), PageRight) },
        ["fusion.preview"] = new[] { K(ModWords.Get("kh.background", "Background"), Background), K(ModWords.Get("kh.skills", "Skills"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        // the Electric Chair (Itemize): its list (state 7), Verify the results (11; 12 its Normal version in an alarm: Q / E through the Personas), Compare (Q / E the members)
        ["fusion.elect7"] = new[] { K(ModWords.Get("kh.persona_stats", "Persona Stats"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm) },
        ["fusion.elect11"] = new[] { K(ModWords.Get("kh.compare", "Compare"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_persona", "Previous Persona"), PageLeft), K(ModWords.Get("kh.next_persona", "Next Persona"), PageRight) },
        ["fusion.elect12"] = new[] { K(ModWords.Get("kh.compare", "Compare"), Details), K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.previous_persona", "Previous Persona"), PageLeft), K(ModWords.Get("kh.next_persona", "Next Persona"), PageRight) },
        ["fusion.electcmp"] = new[] { K(ModWords.Get("kh.back", "Back"), Cancel), K(ModWords.Get("kh.previous_member", "Previous member"), PageLeft), K(ModWords.Get("kh.next_member", "Next member"), PageRight) },
    });

    /// <summary>A screen whose mod keys are its own, not the rows' (darts: J and L stay the game's, they turn the oval), in the keyboard's words and
    /// the pad's (the help's "controller" map; Haru, 2026-11-26: the keys "for what you are playing with").</summary>
    private static Dictionary<string, (string Keyboard, string Pad)> ModKeys => new()
    {
        ["darts"] = (ModWords.Get("kh.mod.darts", "Mod keys: <minus> and <equals>, the target's ring; <brackets>, its number; <comma>, where the oval is; <I> and <K>, the rows."),
                     ModWords.Get("kh.mod.darts_pad", "Mod keys: LT and the d-pad left and right, the target's ring; LT and up and down, its number; the right stick up and down, the rows.")),
        ["dialogue"] = (ModWords.Get("kh.mod.dialogue", "Mod keys: <I>, who is speaking; <K>, the line; Shift and <slash>, the dialogue reader on or off."),
                        ModWords.Get("kh.mod.dialogue_pad", "Mod keys: the right stick up, who is speaking; down, the line; RT and the d-pad down, the dialogue reader on or off.")),
        // the station map's scanner (Haru, 2026-12-05): its categories, stations and route, then the station's rows
        ["railmap"] = (ModWords.Get("kh.mod.railmap", "Mod keys: <minus> and <equals>, the categories; <brackets>, the stations, with the way there; <P>, the route; <I> and <K>, the rows."),
                       ModWords.Get("kh.mod.railmap_pad", "Mod keys: LT and the d-pad, the categories and the stations, with the way there; LT and Y, the route; the right stick up and down, the rows.")),
    };
    private static string RowsKeyboard => ModWords.Get("kh.mod.rows", "Mod keys: <I> and <K>, the rows; <J> and <L>, a row's items.");
    private static string RowsPad => ModWords.Get("kh.mod.rows_pad", "Mod keys: the right stick up and down, the rows; left and right, a row's items.");
    private static string Device((string Keyboard, string Pad) words) => KeyBindings.PadInUse ? Input.PadWords.Say(words.Pad) : Input.KeyLayout.Say(words.Keyboard);

    /// <summary>Screens by their game task, checked in this order after the camp and the Velvet screens and before the field: a menu that keeps
    /// Joker free (the job listings) is a screen, not the field.</summary>
    private static readonly (string Task, string Screen)[] Tasks =
    {
        ("BattingSceneCreate", "batting"), ("FishingSceneCreate", "fishing"), ("DARTS_MAIN_TASK", "darts"), ("cross_word", "crossword"),
        ("DAIFUGOU", "tycoon"), ("FCL_CMB_CLG_BTL_SEL_PROC", "challenge"), ("tool window(FLD)", "craft"), ("CMP_ARBEIT_BOOK", "jobs"),
        ("FCL_PUBLIC_SHOP_LIST", "publicshop"), ("fcl_shop_base", "shop"), ("FCL_MS_PROC", "jose"), ("FCL_VINTAGE_SHOP_DRAW", "vintage"),
        ("MYP_SOUND_VIEWER_PROC", "den"), ("MYP_VIDEO_VIEWER_PROC", "den"), ("MYP_IMAGE_VIEWER_PROC", "den"), ("myp_award_viewer", "den"),
    };

    // FishingSceneCreate's work (Fishing): + 0x9D8 the scene (18 = the fishing itself), + 0x9DC the phase (0 aiming, 5 reeling)
    private const int FishScene = 0x9D8, FishPhase = 0x9DC, FishingScene = 18, FishAim = 0, FishReel = 5;

    /// <summary>The camp's commands by CAMP_MAIN's index (work + 0x0A while work + 0x00 = 6: CampItem's rule).</summary>
    private static readonly string[] CampCommands = { "camp.skill", "camp.item", "camp.equip", "camp.persona", "camp.stats", "camp.confidant",
                                                      "camp.request", "camp.calendar", "camp.system", "camp" };
    private const int CampInCommand = 6;

    /// <summary>The General setting "Say a screen's keys when it opens" (on by default).</summary>
    internal const string OnOpenKey = "screen_keys_on_open";
    internal static bool OnOpen => ModSettings.GetBool(OnOpenKey, Defaults.ScreenKeysOnOpen);

    /// <summary>A menu's OPENING line with its keys after it - last, after its description (Haru, 2026-11-25: "you hear the menu > description if you
    /// are turning it on > and we want to add the keys afterward"; "every time you open the menu") - when the setting is on and the screen is written.
    /// <paramref name="rows"/>: the reader offers I J K L rows on this screen. Its own word, not the live panel: as a screen opens the panel can
    /// still be the last screen's (Igor's menu said the rows of the dialogue before it, 2026-11-25).</summary>
    internal static string WithKeys(string line, string screen, bool rows = false)
        => OnOpen && Bars.ContainsKey(screen) ? $"{line} {Line(screen, rows)}" : line;

    /// <summary>The mod's rows keys alone, as a page inside a screen opens with rows of its own (a Confidant's details page).</summary>
    internal static string WithRows(string line) => OnOpen ? $"{line} {Device((RowsKeyboard, RowsPad))}" : line;

    internal KeyHelp()
    {
        Hotkeys.Register("screen keys", Hotkeys.VkF2, Say, mode: Hotkeys.KeyMode.Both);
    }

    private static void Say()
    {
        try
        {
            string screen = Screen();
            string line = Line(screen);
            Speech.SayAsync(line);
            Log($"[KeyHelp] {(screen.Length > 0 ? screen : "a screen not written")}{(Bars.ContainsKey(screen) || screen.StartsWith("map ", StringComparison.Ordinal) ? "" : " (no bar)")}: {line}");   // lang: mod text
            // a screen not written yet: its tasks in the log, so it can be named and its bar read from a screenshot (Haru on it)
            if (!Bars.ContainsKey(screen) && !screen.StartsWith("map ", StringComparison.Ordinal) && screen != "name") Log($"[KeyHelp] the tasks now: {string.Join(", ", TaskRegistry.Names().Distinct().Take(80))}");   // lang: mod text
        }
        catch (Exception ex) { LogError($"[KeyHelp] {ex.GetType().Name}: {ex.Message}"); }
    }

    /// <summary>The screen's keys; the mod's rows after them when <paramref name="rows"/> (F2: the panel up now - the screen has settled).</summary>
    internal static string Line(string screen, bool? rows = null)
    {
        if (screen == "name") return NameEntry.KeyLine();   // lang: mod text
        if (screen == "map cursor")   // lang: mod text
            return Device((ModWords.Get("kh.map_cursor", "Map cursor keys. <I>, <J>, <K> and <L> move it, two together between them; Shift and a key, by room. <Minus>, <equals> and <brackets>, the scanner. <P>, its beacon; twice, there. Shift and <P>, guide you there. Backspace, walk there. <M>, the bookmark. <Comma>, where it is. Home, back to you. <G> or Escape, close."),
                 ModWords.Get("kh.map_cursor_pad", "Map cursor keys. The right stick moves it, north up; LT and the right stick, by room. LT and the d-pad, the scanner. LT and Y, its beacon; twice, there. LT and the left stick click, walk there. RT and A, where it is. LT and A, back to you. B, close.")));
        if (screen == "map screen")   // lang: mod text
            return Device((ModWords.Get("kh.map_screen", "Map screen keys. <I>, <J>, <K> and <L> move the cursor a square; Shift and a key, on until something. Tab, zoom. <Q> and <E>, the pages. Backspace, the bookmark. <Comma>, where it is. Home, back to you."),
                 ModWords.Get("kh.map_screen_pad", "Map screen keys. The right stick moves the cursor a square; LT and the right stick, through the nearest door. Y, zoom. RT and A, where it is. LT and X, the square again. LT and the left stick click, the bookmark. LT and A, back to you. B, close.")));
        var bar = Bars.TryGetValue(screen, out var b) ? b : new[] { K(ModWords.Get("kh.confirm", "Confirm"), Confirm), K(ModWords.Get("kh.back", "Back"), Cancel) };
        static string Of(int action) => KeyBindings.Keys(action) ?? ModWords.Get("kh.not_bound", "not bound");
        string keys = string.Join(" ", bar.Select(e => $"{e.Label}, {(e.Also >= 0 ? $"{Of(e.Action)}{ModWords.Get("nav.fn.and", " and ")}{Of(e.Also)}" : Of(e.Action))}."));
        // then the mod's own keys there (Haru, 2026-11-25: "add the mod keys in those menus after the game keys"): a screen's own (darts), else the
        // rows wherever the mod offers them
        if (ModKeys.TryGetValue(screen, out var mine)) return $"{keys} {Device(mine)}";
        return rows ?? MenuPanel.Offered ? $"{keys} {Device((RowsKeyboard, RowsPad))}" : keys;
    }

    /// <summary>The screen up now, by the game's own tasks and state; "" = a screen not written yet (Confirm and Back).</summary>
    internal static unsafe string Screen()
    {
        if (MapCursor.IsOpen) return "map cursor";
        if (NameEntry.ScreenUp) return "name";   // "Sign your name" and the group's name (NameEntry)
        if (MapScreen.IsOpen) return "map screen";
        if (RailMap.TryOpen(out _)) return "railmap";   // the station map (its scanner's keys: ModKeys)
        // a tutorial window (CALL_TUTORIAL; the review, 2026-11-26: it said the generic bar and dumped the tasks) - over the field and menus alike
        if (TutorialText.TryCurrent(out _, out _, out _, out _)) return "tutorial";
        nint camp = TaskRegistry.WorkOf(TaskRegistry.FindNode("CAMP_MAIN"));
        if (camp != 0)
        {
            byte* w = stackalloc byte[0x10];
            if (TryReadRaw(camp, w, 0x10))
                return *(int*)w == CampInCommand && *(short*)(w + 0x0A) is var c and >= 0 and < 10 ? CampCommands[c] : "camp";
        }
        if (FusionScreens.Current is { } velvet) return "fusion." + velvet;   // under Igor's menu: first
        foreach (var (task, name) in Tasks)
        {
            nint node = TaskRegistry.FindNode(task);
            if (node == 0) continue;
            if (name != "fishing") return name;   // lang: mod text
            int scene = 0, phase = -1;
            nint fw = TaskRegistry.WorkOf(node);
            if (fw != 0 && TryReadRaw(fw + FishScene, &scene, 4) && scene == FishingScene && TryReadRaw(fw + FishPhase, &phase, 4))
                return phase == FishAim ? "fishing.aim" : phase == FishReel ? "fishing.reel" : "fishing";
            return "fishing";
        }
        if (TaskRegistry.FindNode("fclCmbMenu") != 0) return "velvet.menu";
        if (HideoutMenu.HideoutUp()) return "hideout";
        // a talk or a scene's dialogue (not the crowd's chatter): after every screen, whose own bubbles (Igor's, a shopkeeper's) keep their menu's keys
        if (DialogueReader.TalkOnScreen) return "dialogue";
        if (Field.JokerCanMove() && Field.TryGetCurrent(out int major, out int minor, out _))
        {
            if (major == 10) return "field.velvet";
            if (!Field.IsMetaverse(major)) return "field.town";
            // a Palace's safe rooms are its fields from 50 on (153_51, 154_51, 155_51 ...); Mementos and the rest: not written yet
            if (major is >= 150 and < 160) return minor >= 50 ? "field.saferoom" : "field.palace";
        }
        return "";
    }
}
