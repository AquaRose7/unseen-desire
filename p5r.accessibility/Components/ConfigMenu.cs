using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The Settings menu — the tab list plus each settings sub-screen.
///
/// ⚠⚠ EACH SCREEN REACHES ITS CURSOR ITS OWN WAY. There is no single rule — trying to
/// impose one broke four working screens (see "the shape theory" below).
///
/// Two shapes exist, and which one a screen uses is a MEASURED FACT, not a guess:
///   * behind a widget pointer — <c>work+W</c> -> widget, count at <c>+0x40</c>,
///     cursor at <c>+0x5C</c>  (tab list, Sound, Display)
///   * a plain field in the work struct                        (System, Graphics)
///
/// ⚠ THE SHAPE THEORY, AND WHY IT FAILED. Sound's cursor really is behind a widget, so the
/// reader was changed to find EVERY screen's cursor by scanning for a widget whose item count
/// equals that screen's row count. Sound kept working and everything else went silent, because
/// **widget+0x40 is the number of VISIBLE rows, not the number of rows.** Sound shows all 5 of
/// 5 and Display all 4 of 4, so those matched; System has 20 rows but displays about 7, so its
/// widget reports 7 and the test rejected it. `ConfigCategoryMenu` also has no widget at all
/// while a sub-screen is open. One screen's layout is not a law — measure each.
///
/// ⚠ Hard-coded offsets are still dangerous where they are LARGE. `ConfigSoundMenu work+0x3EC`
/// was measured stepping 0..4 in one run and `work+0x414` in another, and in a third both sat
/// in a run of 0xFF past the end of the allocation — they were a neighbouring heap object
/// whose distance from `work` varies per run. The reader then read 0xFFFFFFFF, failed its
/// range check, and the screen went silent mid-session (Haru: "the tab itself broke now moving
/// up/down right left read nothing"). Sound therefore goes through its widget at work+0x90.
/// The direct offsets kept below (System 0x434, Graphics 0x2C4) are the ones that have held
/// across many sessions; treat any NEW large offset as suspect until it survives a restart.
///
///   tab list          ConfigCategoryMenu    5 rows
///   System Settings   ConfigExMenu present  20 rows   (cursor lives in the tab task)
///   Sound Settings    ConfigSoundMenu       5 rows  + values
///   Graphics Settings ConfigGraphicsMenu    7 rows
///   Display Settings  ConfigDisplayMenu     4 rows
///   Key Config        ConfigKeyConfigMenu   NOT a flat list — see below
///
/// Values live in a repeating per-row record INSIDE the work struct (Sound: row N at
/// 0x0D0 + N*0x24, range 0-10) — low offsets, comfortably inside the allocation, unlike the
/// bogus cursor offsets above.
/// </summary>
internal unsafe class ConfigMenu
{
    private const string TabTask = "ConfigCategoryMenu";

    /// <summary>Cursor offset inside the widget object. ⚠ There is deliberately no constant
    /// for the item count at +0x40: it does not mean what it appears to (7 on a 4-row screen)
    /// and every attempt to validate against it has silenced a working screen.</summary>
    private const int WidgetCursor = 0x5C;

    /// <summary>The tab list keeps its cursor in a widget, like Sound and Display.</summary>
    private const int TabWidget = 0x90;

    private static readonly string[] Tabs =
    {
        "System Settings", "Sound Settings", "Graphics Settings",
        "Display Settings", "Key Configuration",
    };

    /// <summary>A settings sub-screen.</summary>
    /// <param name="Present">Task whose PRESENCE means this screen is open. System Settings
    /// has no menu task of its own, so it is detected by `ConfigExMenu`, which exists only
    /// there. ⚠ Using the tab index instead made the TAB "System Settings" announce
    /// "Japanese Voice", because sitting ON the tab looked identical to being inside it.</param>
    /// <param name="Owner">Task whose work struct holds the widget (System's lives in the
    /// tab task, since System has no task of its own).</param>
    /// <param name="ValueBase">Offset of row 0's VALUE, or -1 if this screen's values are not
    /// mapped. Row N's value is at <c>ValueBase + N * ValueStride</c>.</param>
    /// <param name="ValueMax">Largest legal value; a reading above it is treated as "unknown"
    /// and nothing is spoken, because announcing a wrong setting is worse than silence.</param>
    /// <param name="Cursor">Cursor offset — inside the widget when <paramref name="Widget"/>
    /// is set, otherwise inside the work struct itself.</param>
    /// <param name="Widget">Offset of the pointer to hop through, or -1 to read the cursor
    /// straight out of the work struct.</param>
    /// <param name="ValueHops">Pointer hops from the work struct to the object holding the
    /// per-row values, or null when this screen keeps its values in the work struct itself
    /// (Sound does). Found by decompiling the screen's own function in Ghidra — see
    /// <see cref="ReadValue"/>.</param>
    private readonly record struct SubScreen(string Present, string Owner, string[] Rows,
                                             int Cursor, int Widget = -1,
                                             int ValueBase = -1, int ValueStride = 0,
                                             uint ValueMax = 0, int[]? ValueHops = null,
                                             int IdArray = -1, int ToggleRows = 0,
                                             string[]?[]? Options = null,
                                             long HelpPairs = 0, long HelpById = 0,
                                             int WideValueBase = -1, bool IsDisplay = false,
                                             int[]? OkPath = null, int CountAt = -1, int[]? NameIds = null);

    /// ⚠ ORDER MATTERS. The first entry whose marker task is present wins, so the screens
    /// that own a dedicated task come FIRST and System — detected by a shared helper task —
    /// comes LAST. Ordering it first made it match inside Sound and Graphics, which then read
    /// System's frozen cursor: one row announced on entry, then silence. A greedy fallback
    /// must always be the fallback.
    private static readonly SubScreen[] SubScreens =
    {
        new("ConfigSoundMenu", "ConfigSoundMenu", new[]
        {
            "Master Volume", "BGM Volume", "SE Volume", "Voice Volume", "Movie Volume",
        }, Cursor: WidgetCursor, Widget: 0x90,
           ValueBase: 0x0D0, ValueStride: 0x24, ValueMax: 10,
           HelpPairs: 0x141885CE0,     // game's {name, help} row table, read by FUN_140C425E0
           OkPath: new[] { 0xC0 }, NameIds: new[] { 26, 27, 28, 29, 30 }),

        // CONFIRMED BY SCREENSHOT (database\screenshots_current.png): the screen shows
        // exactly these 7 rows. ⚠ "Anisotropic Filtering" is NOT among them, though it sits
        // in the middle of the label table's graphics section — so the table's order is NOT
        // the screen's order, and the earlier "take the first seven contiguous entries"
        // reasoning was wrong. Read the screen, do not infer from the table.
        new("ConfigGraphicsMenu", "ConfigGraphicsMenu", new[]
        {
            "Graphic Quality", "Rendering Scale", "Shadow Quality", "Screen Brightness",
            "Framerate Limit", "Anti-aliasing", "Depth of Field",
        }, Cursor: WidgetCursor, Widget: 0x230,
           // Values: a plain per-row int array in the work struct, work+0xA0 + row*4.
           //
           // Every option name below was READ OFF THE SCREEN with its index captured in the
           // same instant (database\screenshots-031). Only the selected option is ever
           // drawn, so Haru's method was to step EVERY row one notch per round and screenshot
           // — five names per round instead of one, and Graphic Quality done last because it
           // is a preset that rewrites the other rows.
           // ⚠ Nothing here is inferred from the label table or from a numbering hunch: the
           // last two Rendering Scale steps were checked individually rather than assumed
           // from the 25% pattern.
           ValueBase: 0xA0, ValueStride: 4, ValueMax: 31, Options: new string[]?[]
           {
               new[] { "low", "middle", "high", "custom" },                 // Graphic Quality
               new[] { "50%", "75%", "100%", "125%", "150%", "175%", "200%" }, // Rendering Scale
               new[] { "low", "middle", "high" },                          // Shadow Quality
               null,                                                       // Screen Brightness: a slider
               new[] { "30", "60", "120" },                                // Framerate Limit
               new[] { "none", "FXAA", "SMAA" },                           // Anti-aliasing
               new[] { "off", "low", "high" },                             // Depth of Field
           }, HelpPairs: 0x141885270,  // game's {name, help} row table, read by FUN_140C33050
           OkPath: new[] { 0x88 }, NameIds: new[] { 31, 32, 33, 34, 35, 37, 38 }),

        // Rows and labels confirmed by screenshot (database\screenshots\013_*.png).
        new("ConfigDisplayMenu", "ConfigDisplayMenu", new[]
        {
            "Resolution", "Screen Mode", "Monitor", "V Sync",
        }, Cursor: WidgetCursor, Widget: 0x188,
           HelpPairs: 0x141884F50,     // game's {name, help} row table, read by FUN_140C2C890
           // Values, from the draw function FUN_140C2BCA0 and then checked on screen
           // (RE_FINDINGS §17): rows 0-2 are ints at work+0x9C + row*4 — Resolution is an INDEX
           // into the game's own list at *(work+0x190) (0x18-byte entries, width then height,
           // count at work+0x198), Screen Mode 0/1/2, Monitor is drawn +1. ⚠ V Sync is NOT the
           // fourth int (+0xA8 never moves): it is the BYTE at work+0x99, 1 = on. An earlier
           // hunt concluded "these fields are wrong" from a V Sync toggle that changed none of
           // the ints — the ints were right, V Sync simply lives elsewhere.
           IsDisplay: true, ValueBase: 0x9C, ValueStride: 4, ValueMax: 63,
           OkPath: new[] { 0x80 }, NameIds: new[] { 40, 41, 42, 43 }),

        // ⚠ ROWS READ OFF THE SCREEN, not from the label table
        // (database\screenshots_verify_sys.png = rows 0-6, 021_sys_bottom.png = 13-19).
        // An earlier version built the tail from CMPTABLE.BIN's order and invented
        // "Select Server", "Screen Brightness" and "Change Difficulty", none of which are on
        // this screen — the SAME mistake Graphics caught. The table stores every config
        // string in the game; it is not any one screen's running order. Use it to spell a
        // name, never to decide which names appear or in what order.
        //
        // ⚠ The last four rows are NOT toggles: three sliders and one multi-choice
        // (Button Display shows "AUTO FIND"), which is why only rows 0-15 are said on/off.
        new("ConfigExMenu", "ConfigExMenu", new[]
        {
            "Japanese Voice", "Vibration", "Dialogue Voices", "Auto-Advance",
            "Animation Subtitles", "Maintain Fast-Forward", "Cursor Memory", "Battle Memory",
            "Persona Memory", "Horizontal Invert", "Vertical Invert", "Camera Shake",
            "Camera Auto-Adjust", "Camera Auto-Adjust During Cover", "Rotate Mini Map with Camera",
            "Network Functions", "Camera Speed", "Mouse Sensitivity", "Controller Sensitivity",
            "Button Display",
            // IN-GAME only (camp → System → Config; screenshot 1555_config_last.png, 2026-10-19 — Haru: "the last item is
            // for the difficulty and the mod doesn't read it"): row 21, setting id 22, control type 4 (a list), its value the
            // int at record + 4 (Easy = 1 on slot 6). The title's screen has 20 rows: the count below decides.
            "Change Difficulty",
                }, Cursor: WidgetCursor, Widget: 0x0B8,
           // Values, straight out of the game's own code (FUN_140C29F90):
           //     obj   = work+0x88 -> +0x48
           //     id    = *(short*)(obj + 0x20  + row*2)
           //     value = *(byte *)(obj + 0x388 + id*0x20)
           // ⚠ The ID ARRAY IS NOT THE ROW INDEX — ids run 0..15 then jump (row 16 -> id 18,
           // row 17 -> id 19), so indexing by row would read the wrong setting near the
           // bottom of the list. Verified against the screen: all seven visible rows matched.
           ValueHops: new[] { 0x88, 0x48 }, IdArray: 0x20,
           ValueBase: 0x388, ValueStride: 0x20, ValueMax: 63, ToggleRows: 16,
           HelpById: 0x141884CD0,      // help index per SETTING ID, read by FUN_140C237B0
           // The four rows below the toggles (RE_FINDINGS §17). Their CURRENT value is the int
           // at record+0x14 (obj + 0x38C + id*0x20), with the last SAVED value beside it at
           // +0x390 — not the toggle byte at +0x388, which is why they once read 0.
           // Verified by single moves: Camera Speed 2 -> 3 changed exactly this field; both
           // sensitivities held right to the end read 4. All three are five-level sliders
           // (Camera Speed's own description says "five levels"). Button Display's five
           // options were each screenshotted at the instant its value changed (050-057).
           WideValueBase: 0x38C, Options: SystemOptions(),
           OkPath: new[] { 0x88, 0x48 },
           // the screen's own ROW COUNT, a short right after the 24-entry id array (21 in-game, measured live 2026-10-19)
           CountAt: 0x50,
           NameIds: new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 18, 24, 23, 25, 19 }),

        // ⚠ Key Configuration is deliberately absent, and NOT because its cursor is unknown:
        // it is not a flat list at all. The screen carries THREE nested selectors — device
        // tabs (Keyboard / Mouse / Gamepad), category tabs (Common / Event-Movie /
        // Field-Dungeon / Battle), and the row list, whose contents change per category and
        // whose rows each show a bound key. Reading only a row index would announce the wrong
        // name whenever the category differs, so it needs its own component rather than an
        // entry here. Confirmed by screenshot (database\screenshots\014_keyconfig.png).
    };

    /// <summary>The game's per-setting CONTROL TYPE table (int at +id*8), read by the System
    /// draw function FUN_140C237B0: 1 toggle, 2 slider, 3/4 lists not on this screen, 5 the
    /// Button Display multi-choice.</summary>
    private static readonly nint ControlTypeTable = unchecked((nint)0x142400D10L);

    private static string[]?[] SystemOptions()
    {
        var levels = new[] { "1 of 5", "2 of 5", "3 of 5", "4 of 5", "5 of 5" };
        var options = new string[]?[21];            // rows 0-15 stay null: spoken as on / off
        options[16] = levels;                       // Camera Speed
        options[17] = levels;                       // Mouse Sensitivity
        options[18] = levels;                       // Controller Sensitivity
        options[19] = new[] { "Auto Find", "DualShock 4", "DualSense", "XInput", "Pro Controller" };
        options[20] = new[] { "Safe", "Easy", "Normal", "Hard", "Merciless" };   // Change Difficulty (DifficultySelect's order; Word -> its words)
        return options;
    }

    /// <summary>
    /// THE OK BUTTON. It is not a row: Down wraps the list, and CONFIRM moves focus to OK
    /// (Back returns to the last row) — Haru's description, then measured. Every list screen's
    /// draw code tests the same bit, <c>*(uint*)(obj + 0x1C) &amp; 0x10</c>, and hands it to the
    /// OK-button draw (<c>FUN_140C43C50(…, flags >> 4 &amp; 1)</c>), but <c>obj</c> is a DIFFERENT
    /// object per screen — the <c>OkPath</c> of each table entry. Recorded live on all four
    /// (`database\frida\ok_watch.py`): 0x01 on the rows, 0x10 on OK, every time.
    /// ⚠ The first recording assumed Display's path (work+0x80) for every screen and read
    /// garbage on the other three — the "one screen's layout is not a rule" lesson again.
    /// </summary>
    private const uint OkFocusBit = 0x10;
    private const int OkRow = -2;       // _lastRow marker: "OK" was the last thing announced

    private static bool OkFocused(nint work, int[] path)
    {
        nint obj = work;
        foreach (int hop in path)
        {
            nint next = 0;
            if (!TryReadRaw(obj + hop, &next, 8) || next < 0x10000) return false;
            obj = next;
        }
        uint flags = 0;
        return TryReadRaw(obj + 0x1C, &flags, 4) && (flags & OkFocusBit) != 0;
    }

    /// <summary>The camp's Config as it opens (a burst, 2026-12-06; Haru: "the other stuf in the camp menu").</summary>
    private const string CampLook =
        "Joker's black silhouette leaps across the scene behind, tinted red, and a jagged black panel covers it, a torn white strip along its bottom; " +
        "the five settings stand centered in white, the chosen one on a red slash.";

    private readonly Thread _thread;
    private nint _tabNode;
    private int _lastTab = -1;
    private string _lastSub = "";
    private int _lastRow = -1;
    private long _lastValue = -1;
    private bool _introPending;     // the tab list's label, owed to the next tab announcement

    internal ConfigMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ConfigMenu" };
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

                // Resolve fresh: backing out of a sub-screen destroys and recreates these
                // tasks, and a cached node stays "valid" because the freed memory still
                // holds its name — that is what made the tab list go silent.
                //
                // ⚠ NOTHING here may be gated on the tab task existing. It used to be, and a
                // single poll where `ConfigCategoryMenu` was missing killed the reader AND
                // wiped the active-screen tracking — after which every lingering task looked
                // "newly appeared" at once and the active screen was picked arbitrarily.
                // Display Settings is exactly the screen expected to rebuild the UI (it
                // changes resolution and screen mode), and it is the screen that broke
                // everything (Haru: "display > broke everything").
                nint tabNode = TaskRegistry.FindNode(TabTask);
                nint tabWork = tabNode != 0 ? TaskRegistry.WorkOf(tabNode) : 0;

                if (tabNode != _tabNode)
                {
                    _tabNode = tabNode;
                    _lastTab = -1; _lastRow = -1; _lastSub = ""; _lastValue = -1;
                    // ⚠ Do NOT speak the label here. It used to be spoken on its own and the
                    // tab name interrupted it 40 ms later, so Haru never heard it. It is held
                    // and spoken in the SAME utterance as the first tab instead.
                    _introPending = tabNode != 0;
                }

                // A sub-screen owns the screen whenever its task exists; otherwise the
                // tab list is in front. No widget-null trickery, no history — the task
                // lifetime IS the signal, and it was measured rather than assumed.
                var sub = ActiveSubScreen(out nint present);
                if (sub is not null)
                {
                    nint work = TaskRegistry.WorkOf(sub.Value.Owner == sub.Value.Present ? present : TaskRegistry.FindNode(sub.Value.Owner));
                    if (work == 0) goto next;

                    if (sub.Value.OkPath is not null && OkFocused(work, sub.Value.OkPath))
                    {
                        // Mirror the game: the button is drawn as the single word OK. Leaving
                        // _lastRow at the marker makes the row re-announce when Back returns
                        // focus to it.
                        if (_lastSub != sub.Value.Owner || _lastRow != OkRow)
                        {
                            _lastSub = sub.Value.Owner;
                            _lastRow = OkRow;
                            _lastTab = -1;
                            _lastValue = -1;
                            _introPending = false;
                            Speech.SayAsync("OK");
                        }
                        goto next;
                    }

                    int row = ReadCursor(work, sub.Value.Cursor, sub.Value.Widget, sub.Value.Rows.Length);
                    if (row < 0) goto next;      // not resolvable: stay silent

                    long value = ReadValue(sub.Value, work, row);
                    bool movedRow = sub.Value.Owner != _lastSub || row != _lastRow;

                    if (movedRow)
                    {
                        _lastSub = sub.Value.Owner;
                        _lastRow = row;
                        _lastTab = -1;
                        _lastValue = value;
                        // Landing on a row: say what it is AND what it is set to. A settings
                        // screen that only reads labels tells Haru where the cursor is but
                        // not what anything is set to, which is the point of the screen.
                        // The description comes LAST so fast scrolling still hears the
                        // name and value first; the next row interrupts the rest.
                        string line = value < 0 ? RowName(sub.Value, row)
                                                : $"{RowName(sub.Value, row)}, {Spoken(sub.Value, work, row, value)}";
                        line += $", {ModWords.Of(row + 1, RowCount(sub.Value, work))}";
                        string? help = Description(sub.Value, work, row);
                        _introPending = false;
                        Speech.SayAsync(help is null ? line : $"{line}. {help}");
                    }
                    else if (value >= 0 && value != _lastValue)
                    {
                        // Adjusting a value: speak the value ALONE. Repeating "Master Volume"
                        // on every press of left/right would bury the number that changed.
                        _lastValue = value;
                        Speech.SayAsync(Spoken(sub.Value, work, row, value));
                    }
                    goto next;
                }

                if (tabWork == 0) goto next;
                int tab = ReadCursor(tabWork, WidgetCursor, TabWidget, Tabs.Length);
                if (tab < 0) goto next;

                _lastSub = ""; _lastRow = -1; _lastValue = -1;
                if (tab == _lastTab) goto next;
                _lastTab = tab;
                if (_introPending)
                {
                    // The line drawn over the tab list, from the game's own table; the literal
                    // is only the fallback for a failed read.
                    _introPending = false;
                    string intro = ConfigText.Help(ConfigText.TabListHelp) ?? "What setting will you change?";
                    string first = $"{intro} {TabName(tab)}";
                    // the camp's look only: from the title the same list stands over the title's own art
                    Speech.SayAsync(TaskRegistry.FindNode("CAMP_MAIN") != 0 ? Looks.After(first, "camp.config", CampLook) : first);
                }
                else Speech.SayAsync(TabName(tab));

            next: ;
            }
            catch (Exception ex)
            {
                LogError($"[Config] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>
    /// This row's current setting, or -1 when it cannot be read.
    ///
    /// Two shapes, both taken from the game's own code rather than guessed:
    ///   * Sound keeps its values in the work struct — <c>work + 0xD0 + row*0x24</c>, which
    ///     <c>FUN_140C40A80</c> reads verbatim.
    ///   * System keeps them in an object two hops out, indexed by a per-row SETTING ID:
    ///     <c>obj = work+0x88 -> +0x48</c>, <c>id = *(short*)(obj+0x20 + row*2)</c>,
    ///     <c>value = *(byte*)(obj+0x388 + id*0x20)</c>  (<c>FUN_140C29F90</c>).
    ///
    /// ⚠⚠ FOUR memory hunts failed to find the System value before this was decompiled — it
    /// is a single BYTE, two hops out, at child offset 0x388, and the watcher only scanned
    /// children 0x200 deep, so it could never have been found. When a well-formed hunt keeps
    /// coming back empty, question the SHAPE of the search and go read the game's code.
    /// </summary>
    /// <summary>
    /// The description line the game draws above the rows, from the game's own tables
    /// (see <see cref="ConfigText"/>). Null = say nothing.
    /// </summary>
    private static string? Description(SubScreen sub, nint work, int row)
    {
        if (sub.HelpPairs != 0) return ConfigText.HelpForRow((nint)sub.HelpPairs, row);
        if (sub.HelpById == 0) return null;

        if (!ResolveObject(sub, work, row, out nint obj, out int id)) return null;

        // ⚠ The game special-cases setting 0 (Japanese Voice) when obj+0x14 != 2, i.e. when
        // Settings is opened in-game: it draws a DIFFERENT line there ("This can only be
        // changed from the title screen", via a lookup not yet decoded). obj+0x14 reads 2 at
        // the title, as the code expects. Until the in-game line is verified, silence beats
        // reading the wrong sentence.
        if (id == 0)
        {
            int mode = 0;
            if (!TryReadRaw(obj + 0x14, &mode, 4) || mode != 2) return null;
        }
        return ConfigText.HelpForId((nint)sub.HelpById, id);
    }

    /// <summary>Follows the screen's value hops and resolves the row to its setting id (the
    /// row itself when the screen has no id array).</summary>
    private static bool ResolveObject(SubScreen sub, nint work, int row, out nint obj, out int id)
    {
        obj = work; id = row;
        if (sub.ValueHops is not null)
            foreach (int hop in sub.ValueHops)
            {
                nint next = 0;
                if (!TryReadRaw(obj + hop, &next, 8) || next < 0x10000) return false;
                obj = next;
            }

        if (sub.IdArray >= 0)
        {
            // ⚠ Never index by ROW. The ids run 0..15 then jump, so the bottom rows would
            // report a different setting.
            short raw = 0;
            if (!TryReadRaw(obj + sub.IdArray + row * 2, &raw, 2)) return false;
            if (raw < 0 || raw > 63) return false;
            id = raw;
        }
        return true;
    }

    /// <summary>The screen's own row count where it is known (<see cref="SubScreen.CountAt"/>, in the value object), else
    /// the rows named here. A count outside 1..names is not trusted.</summary>
    private static int RowCount(SubScreen sub, nint work)
    {
        if (sub.CountAt < 0 || !ResolveObject(sub with { IdArray = -1 }, work, 0, out nint obj, out _)) return sub.Rows.Length;
        short count = 0;
        return TryReadRaw(obj + sub.CountAt, &count, 2) && count >= 1 && count <= sub.Rows.Length ? count : sub.Rows.Length;
    }

    private const int DifficultyId = 22;   // "Change Difficulty": setting id 22, control type 4

    private long ReadValue(SubScreen sub, nint work, int row)
    {
        if (sub.ValueBase < 0) return -1;

        if (sub.IsDisplay && row == 3)              // V Sync: a byte, away from the int array
        {
            byte vsync = 0;
            return TryReadRaw(work + 0x99, &vsync, 1) && vsync <= 1 ? vsync : -1;
        }
        if (!ResolveObject(sub, work, row, out nint obj, out int index)) return -1;

        // ⚠ Only rows whose value has been CHECKED against the drawn screen report one.
        // System's last four rows (three sliders and Button Display) all read 0 from this
        // table while their sliders sit mid-range on screen — so their real value lives
        // somewhere else, and speaking this one would announce "Camera Speed, 0" for a
        // slider that is visibly half way up. Silence beats a confident wrong number.
        if (sub.ToggleRows > 0 && row >= sub.ToggleRows)
        {
            if (sub.WideValueBase < 0) return -1;

            // Trust the game's own control-type table rather than the row number: a slider (2), the
            // multi-choice (5) and the in-game difficulty list (4, id 22) keep their value in this field.
            // A list is read only where it was checked against the screen: another type-4 row stays silent.
            int type = 0;
            if (!TryReadRaw(ControlTypeTable + index * 8, &type, 4) || (type != 2 && type != 5 && !(type == 4 && index == DifficultyId))) return -1;

            int wide = 0;
            if (!TryReadRaw(obj + sub.WideValueBase + index * sub.ValueStride, &wide, 4)) return -1;
            return wide is >= 0 and <= 31 ? wide : -1;
        }

        uint value = 0;
        nint at = obj + sub.ValueBase + index * sub.ValueStride;
        bool ok = sub.ValueHops is null ? TryReadRaw(at, &value, 4)
                                        : TryReadRaw(at, &value, 1);
        if (!ok) return -1;
        return value <= sub.ValueMax ? value : -1;
    }

    /// <summary>
    /// The sub-screen in front, or null when the tab list is.
    ///
    /// Simply: the sub-screen whose task exists. A live capture of every appear/disappear
    /// event across a full walk of the menu showed each screen's task being created on entry
    /// and destroyed on exit, cleanly, with **no two menu tasks ever registered at once**.
    ///
    /// ⚠ An earlier version believed tasks LINGERED after their screen closed and built
    /// appearance-tracking on top of that belief. The belief was wrong, and the machinery
    /// erected on it became the bug — screens read correctly on their FIRST visit and went
    /// silent on the second, which is exactly what stale tracking state does.
    /// </summary>
    private SubScreen? ActiveSubScreen(out nint node)
    {
        // one walk of the task lists for all four (they were four walks every 40 ms, the menu closed or not: full review,
        // 2026-10-26); never two at once, so the first found is the one
        node = TaskRegistry.FindAny(PresentNames, out int which);
        return which >= 0 ? SubScreens[which] : null;
    }

    private static readonly string[] PresentNames = SubScreens.Select(s => s.Present).ToArray();

    // THE GAME'S LANGUAGE (RE §153): the names are the game's own config name table (ConfigText.Name, the loaded
    // cmpConfigItemSteam.ctd: 104 names, the same order in every language - each screen's indexes beside its rows, matched in the
    // English table); the values are the camp sheet's pictures (INIT_P5CAMP_00SPD 1204 - 1229, 455 / 456 on / off).
    private static string RowName(SubScreen sub, int row)
        => sub.NameIds is { } ids && row < ids.Length && ConfigText.Name((uint)ids[row]) is { Length: > 0 } name ? name : sub.Rows[row];

    /// <summary>The tabs are names 97 - 101 of the same table.</summary>
    private static string TabName(int tab) => ConfigText.Name((uint)(97 + tab)) is { Length: > 0 } name ? name : Tabs[tab];

    /// <summary>A value word as the screen draws it (the English kept lower case, as before).</summary>
    private static string Word(string english)
        => System.Text.RegularExpressions.Regex.Match(english, @"^(\d) of (\d)$") is { Success: true } level   // a slider's level, "3 of 5"; lang: id
            ? ModWords.Of(int.Parse(level.Groups[1].Value), int.Parse(level.Groups[2].Value))
            : ScreenWords.Get("config.value." + english.ToLowerInvariant().Replace(" ", ""), english);   // lang: id

    /// <summary>How a value is said aloud. Only rows KNOWN to be toggles are said "on"/"off";
    /// everything else is spoken as its number — unhelpful for a slider, but never WRONG, and
    /// a volume genuinely is a number. ⚠ System's last four rows are three sliders and a
    /// multi-choice ("Button Display: AUTO FIND"), so calling every 0/1 value a toggle would
    /// have announced "off" for a slider sitting at its lowest notch.</summary>
    private static readonly string[] ScreenModes = { "Full Screen", "Borderless", "Window" };

    /// <summary>Display's values need more than a lookup: the resolution is an index into a
    /// list the game built for this monitor, so it is read, not authored.</summary>
    private static string? SpokenDisplay(nint work, int row, long value)
    {
        switch (row)
        {
            case 0:
                nint list = 0; long count = 0;
                if (!TryReadRaw(work + 0x190, &list, 8) || list < 0x10000) return null;
                if (!TryReadRaw(work + 0x198, &count, 8) || value >= count) return null;
                int* size = stackalloc int[2];
                if (!TryReadRaw(list + (nint)value * 0x18, size, 8)) return null;
                return size[0] is > 0 and < 20000 && size[1] is > 0 and < 20000 ? ModWords.Fill("cfg.resolution", "{s1} by {s2}", ("s1", size[0].ToString()), ("s2", size[1].ToString())) : null;
            case 1: return value < ScreenModes.Length ? Word(ScreenModes[value]) : null;
            case 2: return (value + 1).ToString();
            case 3: return Toggle(value);
            default: return null;
        }
    }

    /// <summary>A toggle's word: the screen's ON / OFF pictures (455 / 456), not the slider's OFF (1217).</summary>
    private static string Toggle(long value) => value == 0 ? ScreenWords.Get("config.off", "off") : ScreenWords.Get("config.on", "on");

    private static string Spoken(SubScreen sub, nint work, int row, long value)
    {
        if (sub.IsDisplay) return SpokenDisplay(work, row, value) ?? ModWords.Get("cfg.unknown", "unknown");

        // A named option always wins — "SMAA" beats "2". Falls through to on/off for known
        // toggles, then to the bare number, which is unhelpful for a slider but never wrong.
        var names = sub.Options is not null && row < sub.Options.Length ? sub.Options[row] : null;
        if (names is not null && value >= 0 && value < names.Length) return Word(names[value]);
        if (row < sub.ToggleRows) return Toggle(value);
        return value.ToString();
    }

    /// <summary>
    /// The highlighted row, or -1 if it cannot be established.
    ///
    /// Follows the path the screen was MEASURED to use: through a widget pointer when
    /// <paramref name="widget"/> is set, otherwise straight out of the work struct. When a
    /// widget is used its item count is checked as a sanity guard, but only as
    /// <c>count &lt;= rows</c> — ⚠ NOT equality: <c>widget+0x40</c> is the number of VISIBLE
    /// rows, and System shows about 7 of its 20. Demanding equality silenced every scrolling
    /// screen.
    ///
    /// ⚠ Returning -1 must stay silent, never "row 0" — the bug this replaces read a
    /// neighbouring allocation, got 0xFFFFFFFF, and killed the whole screen's speech.
    /// </summary>
    private int ReadCursor(nint work, int cursorOff, int widget, int rows)
    {
        if (widget >= 0)
        {
            nint obj = 0;
            if (!TryReadRaw(work + widget, &obj, 8) || obj < 0x10000) return -1;

            // ⚠ NOTHING is validated against widget+0x40. Two different readings of that
            // field have now broken screens: requiring count == rows silenced everything that
            // scrolls (System shows ~7 of 20), and requiring count <= rows silenced Display,
            // whose widget reports 7 for a 4-row screen. Whatever that field means, it is not
            // a row count, and the cursor range check below is the guard that actually holds.
            work = obj;
        }

        uint cursor = 0;
        if (!TryReadRaw(work + cursorOff, &cursor, 4)) return -1;
        return cursor < (uint)rows ? (int)cursor : -1;
    }
}
