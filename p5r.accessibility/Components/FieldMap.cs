using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The FAST-TRAVEL MAP (RB on a pad, M on the keyboard): the district's destination list, the
/// RAIL MAP (RB again) and its City card (X). RE_FINDINGS §44. The map is a flowscript run by the
/// task <c>fld_r1_menu</c> (FUN_141585000 is a script VM) that drives three tasks:
///
/// DESTINATION LIST — <c>fld_message</c> (FUN_1411DABF0) creates <c>ITF_MPW_SELECT_SIMPLE</c>
/// (FUN_1416900C0):
///   select work + 0x02 u16 state (4, 5 = input) · + 0x0C int window cursor · + 0x10 int scroll
///                 (row = both; 5 rows show) · + 0x3550 int option COUNT
///   message work + 0x88 → the NAME of the district's destination 0; destination i's name is at
///                 that + i * 0x38 (game text, 0x30) · + 0x94 + row * 0x14 = {u16 destination,
///                 u16 KIND, f32 x, y, z}
///   Checked on screen: Yongen-Jaya (Station 0 / Backstreets 3 / Café Leblanc 4) and Shibuya
///   (6 rows, scrolling past the fifth: Station Square … Airsoft Shop).
///   The hint line under Joker's face is artwork chosen by KIND, authored from screenshots.
///
/// RAIL MAP — <c>fld_lmap</c> (FUN_141223E90), state u16 + 0x20 == 4:
///   selected station int + 0x4FFC (+ 0x5010 when bit 12 of + 0x1C is set) — Shibuya 1,
///   Yongen-Jaya 2, Aoyama-Itchome 3 · station record = *(work + 0x48 + id * 8) (⚠ + 0x50 was one
///   off and named every station after its neighbour): name + 0x00,
///   description lines + 0x30 / + 0x70, trivia title + 0xB0, trivia lines + 0xE0 + n * 0x30 (4)
///   · CITY card shown while int + 0x1904 == 1 (0 closed, 3 sliding in) — toggled on while
///   int + 0x4DEC == 1 and bit 11 of + 0x1C (a move re-slides the card) · current station row int + 0x9CC
///   · FARE (the code refuses a move it cannot pay): table *(work + 0x5040) (FTD), u32 at
///   data + 0x10 + row * 0x90 + id * 4; flags 0x3F0 / 0x40F waive it. The station badges are
///   artwork; their names and texts are the game's own.
/// ⚠ Both tasks are re-created when the view changes (rail → list → rail): look them up fresh.
///
/// WHO IS THERE — the City card (X on a pad / N on the keyboard) lists the Confidants you can
/// meet in that district today, "UP!! Ryuji" (the trivia shows only when nobody is). WHETHER
/// anyone is there: the rail map's own setup sets bit 0 of + 0xA7C + id * 0x40 for every station
/// whose count (FUN_141240080) is above 0 — the badge flag, a free read. WHO: the card's draw
/// FUN_141227190 asks FUN_14123FDD0(station, i) for person i; that answer comes from the daily
/// schedule (FUN_1410F97F0 per person, date and time) — too deep to copy from memory — so ONE
/// capture hook keeps what the draw was told, per station, for the whole map session (the
/// schedule cannot change while the map is open; the cache is cleared when it closes). The card
/// calls it for i = 0..n-1 every frame, so one frame of a station's card fills its list; later
/// visits speak at once. Then, as the draw does: Confidant = that code while it is in the state array
/// (*(0x1428C4248), 24 × 0x10: + 4 flags, + 6 id, + 8 rank); name = cmmFormat.ctd (static
/// 0x1428C4330, 0xBC stride) byte + 0x28 = party id → NAME.TBL section 15 (+ 0x24 = a flag that
/// must be set), or for a Confidant not met yet the name row of the table at lmap + 0x5048 (0x40)
/// when it is not blank. Icon: rank 10 = max; flag 0x100006E0 + code - 1 (0x100006F6 for code
/// 0x21, FUN_141227FF0) = "UP!!", the next hang-out ranks up. Checked: Aoyama-Itchome → Ryuji.
/// </summary>
internal unsafe class FieldMap
{
    /// <summary>When the map's opening line ("Palace map. Castle Gate, 1 of 8 …") was queued (TickCount64): the map-screen
    /// cursor's own line waits for it — said first, the map's line cut it off (live, 2026-10-27).</summary>
    internal static long ListIntroAt;

    /// <summary>The travel LIST is up (a Palace's safe rooms, a district's places): its rows are read here, and the map screen
    /// the game turns with each row queues its own line behind the row's (MapScreen.SetPage).</summary>
    internal static volatile bool ListUp;

    [Reloaded.Hooks.Definitions.X64.Function(Reloaded.Hooks.Definitions.X64.CallingConventions.Microsoft)]
    private delegate int CityPerson(int station, int index);     // FUN_14123FDD0: 2 args, returns int
    private const int CityPersonOffset = 0x123FDD0;
    private static Reloaded.Hooks.Definitions.IHook<CityPerson>? _cityHook;
    private static CityPerson? _cityDetour;                        // rooted: the GC must never collect it
    // What the game answered per (station, person) during this map session; bit i of _capSeen
    // [station] = person i was asked for. Cleared when the map closes.
    private const int MaxStations = 48, MaxPeople = 16;
    private static readonly int[] _capCodes = new int[MaxStations * MaxPeople];
    private static readonly int[] _capSeen = new int[MaxStations];

    private static readonly nint CoopArray = unchecked((nint)0x1428C4248L);    // → 24 × 0x10
    private static readonly nint CoopFormat = unchecked((nint)0x1428C4330L);   // cmmFormat.ctd, 0xBC rows
    private static readonly nint CoopAlias = unchecked((nint)0x142407570L);    // 2 × {u16 a, u16 b, u32 flag}
    // The select window takes input in state 4 (first frame) and 5 (until it closes; measured —
    // gating on 4 alone left the list silent).
    private const int ListInput = 4, ListActive = 5, RailInput = 4;

    private static readonly Dictionary<int, string> Hints = new()
    {
        [0] = "Where should I go...?",
        [1] = "Should I go to another station...?",
        [2] = "Should I explore around...?",
        [5] = "I should go home...",
        [17] = "Should I prep gear...?",
        // The PALACE map's kinds (read off the screen 2026-09-28, Kamoshida's Palace): 13 = the entrance, 14 = a safe room.
        [13] = "Should I return to the entrance...?",
        [14] = "Where should I start exploring...?",
        // MEMENTOS (read off the screen 2026-10-23): 15 = "Mementos Overview" at the entrance, 16 = "Go to a higher area" on
        // Aiyatsbus: Area 1.
        [15] = "Should I go there...?",
        [16] = "Where should I go...?",
    };

    private const string ListLook =
        "A gloved hand holds out a black card with the district's streets drawn on it in white and its shops marked in " +
        "yellow; the destinations fan out from it like torn white arrows, and Joker's face, in glasses, watches from the " +
        "right edge.";
    private const string PalaceLook =
        "The Palace dims behind a dark disc holding its floor plan in white, the floor's name at the top left and three " +
        "glowing gems at the bottom left; the places you can travel to fan out on the right like torn arrows, and Joker's " +
        "masked face watches from the right edge.";
    private const string MementosLook = "The map in white lines on a dark disc, Mementos and the place's name at the top left, and Joker's "
                                      + "masked face on the right; on a floor, a stamp count under the name and round EXP, MONEY and ITEM "
                                      + "badges at the bottom left.";
    private const string RailLook =
        "A red map spreads over the dimmed room, the train lines running across it in yellow and teal, the districts sitting " +
        "along them as black-and-white badges with their names in Japanese and English, yours in red with a red pin; your " +
        "money is at the top right.";

    private enum Mode { None, List, Rail, Overview }

    // MEMENTOS OVERVIEW — "Mementos Overview" on the map at the entrance or a rest area: the task fld_panel_mementos_map (update
    // FUN_141267710; RE_FINDINGS §101e). int + 0x28 == 3 and int + 0x30 == 2 = the list takes input (FUN_141269B50); the
    // chosen PATH short + 0x1870 (0 = the entrance) and its stop short + 0x1878. A path's dungeon = the static short array
    // 0x1418BC260[path]; its LEVEL = the station table *(+ 0x2F18) (an FTD, rows of 4 bytes from + *(u32)(+ 0x10) + 0x10)
    // at the row u32 + 0xC10 + (path × 0x13 + stop) × 4, short + 0. Where the player is: short + 0 the dungeon, + 2 the level
    // (the entrance = dungeon 1, level 0) — as the game's own "That's where we are now" check. The level's name is the
    // dungeon table's (FLDPLACENAME: path 1 = "Qimranut: Area 2", 482, as the screen's "PATH OF QIMRANUT / END AREA 2").
    private const string OverviewTask = "fld_panel_mementos_map";
    private const int OverviewFunction = 0x1267710, OverviewInput = 3, OverviewList = 2, PathDungeons = 0x18BC260, OverviewListFlag = 1 << 2;
    private const string Entrance = "Mementos Entrance";
    // the rail map's words as drawn (LMAP\P5_MAPDATA.SPD 182 YOU ARE HERE, 180 FARE, 181 FREE; RE §153)
    private static string HereWord => ScreenWords.Get("map.here", "You are here");
    private static string FareWord => ScreenWords.Get("map.fare", "Fare");
    private static string FreePass => ScreenWords.Get("map.free", "Free pass");
    /// <summary>The City card by its drawn CITY (P5_MAPDATA.SPD 121).</summary>
    private static string CityCard => ScreenWords.Get("map.city", "City card");   // drawn on the card, copied off the screen
    private const string OverviewLook =
        "Mementos hangs on chains under a black-and-white city: dark towers of tracks and stations over a red sea, with " +
        "lightning-red cracks; the destination cards stack on the right, the chosen one beside a little bus, each path with " +
        "its rest and end areas.";

    /// <summary>"Qimranut: Area 2." / "Mementos Entrance. You are here."</summary>
    private static string? OverviewLine(nint work)
    {
        int state = 0, list = 0, flags = 0;
        short path = 0, stop = 0, hereDng = 0, hereLevel = 0;
        if (!TryReadRaw(work + 0x28, &state, 4) || !TryReadRaw(work + 0x30, &list, 4) || state != OverviewInput || list != OverviewList) return null;
        // the LIST, not the floor-change card on the same task: its flags' bit 2 is the game's own "the list takes input" (MementosCard). Read at the gate too since the
        // night of 2026-11-03, the card's trip said "Mementos overview. Mementos Entrance." over "Path of Aiyatsbus: down from Area 5 to Area 6" (Haru, the evening)
        if (!TryReadRaw(work + 8, &flags, 4) || (flags & OverviewListFlag) == 0) return null;
        if (!TryReadRaw(work + 0x1870, &path, 2) || !TryReadRaw(work + 0x1878, &stop, 2) || path is < 0 or > 10 || stop is < 0 or >= 0x13) return null;
        TryReadRaw(work, &hereDng, 2);
        TryReadRaw(work + 2, &hereLevel, 2);
        if (path == 0) return hereDng == 1 && hereLevel == 0 ? $"{Navigation.NavNames.Say(Entrance)}. {HereWord}." : $"{Navigation.NavNames.Say(Entrance)}.";
        short dng = 0, level = 0;
        uint row = 0, data = 0;
        nint stations = 0;
        if (!TryReadRaw(BaseAddress + PathDungeons + path * 2, &dng, 2) || !TryReadRaw(work + 0xC10 + (path * 0x13 + stop) * 4, &row, 4)
            || !TryReadRaw(work + 0x2F18, &stations, 8) || stations < 0x10000 || !TryReadRaw(stations + 0x10, &data, 4) || data > 0x1000 || row > 0x100
            || !TryReadRaw(stations + (nint)data + 0x10 + (nint)row * 4, &level, 2)) return null;
        if (DungeonTable.LevelName(dng, level) is not { } name) return null;
        // the card: "PATH OF AIYATSBUS 5/8 REST AREA 4" — the tag before the area, the path's stamps found of those it holds
        int found = MementosShop.StampsFound(dng), total = DungeonTable.StampsIn(dng);
        string stamps = found >= 0 && total > 0 ? ModWords.Fill("map.stamps", ", {s1} stamps", ("s1", ModWords.Of(found, total))) : "";
        return dng == hereDng && level == hereLevel ? $"{name}{stamps}. {HereWord}." : $"{name}{stamps}.";
    }

    private readonly Thread _thread;

    internal FieldMap(Reloaded.Hooks.Definitions.IReloadedHooks? hooks)
    {
        if (hooks != null)
        {
            _cityDetour = CityDetour;
            _cityHook = hooks.CreateHook(_cityDetour, BaseAddress + CityPersonOffset);   // set before it goes live (full review)
            _cityHook.Activate();
        }
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.FieldMap" };
        _thread.Start();
    }

    /// <summary>Records the City card's people as the draw asks for them — nothing else; the
    /// game's answer is returned untouched.</summary>
    private static int CityDetour(int station, int index)
    {
        int code = _cityHook!.OriginalFunction(station, index);
        if ((uint)station < MaxStations && (uint)index < MaxPeople)
        {
            _capCodes[station * MaxPeople + index] = code;
            _capSeen[station] |= 1 << index;
        }
        return code;
    }

    private static readonly string[] MapTasks = { "at_dng_r_menu", "dng_r_menu", "fld_r1_menu", OverviewTask };

    private void Poll()
    {
        Mode mode = Mode.None;
        string? seen = null, spoken = null;
        int spokenStation = -1;
        bool spokenCard = false;
        int spokenRoute = -1;   // the station map's route target when its station was last said

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                // The PALACE map (M in a Palace: the safe rooms to travel to) is the same list run by its own script task
                // `dng_r_menu`, which, like fld_r1_menu, exists only while the map is open (checked 2026-09-28); MEMENTOS
                // runs it as `at_dng_r_menu` ("Go to a higher area" on a floor — silent until 2026-10-23).
                // closed (nearly always): ONE walk of the task lists for the three (full review, 2026-10-26)
                // THE HANGOUT MAP (Haru, 2026-11-09: "you can select a hangout spot with your friends, it opens the same map but it
                // doesn't read"): a Confidant's script opens the same rail map, fld_lmap, with no map script task of its own
                bool lmapUp = TaskRegistry.FindNode("fld_lmap") != 0;
                bool open = TaskRegistry.FindAny(MapTasks, out _) != 0 || lmapUp;
                bool atMenu = open && TaskRegistry.FindNode("at_dng_r_menu") != 0;
                bool palace = atMenu || open && TaskRegistry.FindNode("dng_r_menu") != 0;
                // the Overview also opens at the gate, Morgana's "Start partway in", with no map under it: it was silent there (the night of 2026-11-03)
                bool overviewUp = open && TaskRegistry.FindNode(OverviewTask, OverviewFunction) != 0;
                bool mementos = atMenu || overviewUp || palace && Field.TryGetCurrent(out int major, out _, out _) && WalkMap.IsAssembled(major);
                bool r1 = open && TaskRegistry.FindNode("fld_r1_menu") != 0;
                if (!open || !palace && !overviewUp && !r1 && !lmapUp)
                {
                    Array.Clear(_capSeen);
                    // the station map's route ends with the map; a map that was up counts a new visit for its scanner (before mode is reset)
                    if (mode != Mode.None) RailRoute.MapClosed();
                    else RailRoute.ClearTarget();
                    mode = Mode.None;
                    ListUp = false;
                    seen = spoken = null;
                    _peopleWaitFrom = 0;
                    _railLine = null;
                    Withdraw();
                    continue;
                }
                bool hangout = lmapUp && !r1 && !palace && !overviewUp;

                nint select = TaskRegistry.WorkOf(TaskRegistry.FindNode("ITF_MPW_SELECT_SIMPLE"));
                nint message = TaskRegistry.WorkOf(TaskRegistry.FindNode("fld_message"));
                nint lmap = TaskRegistry.WorkOf(TaskRegistry.FindNode("fld_lmap"));
                nint overview = mementos ? TaskRegistry.WorkOf(TaskRegistry.FindNode(OverviewTask, OverviewFunction)) : 0;

                string? line = null;
                Mode now = Mode.None;
                int station = -1, routeNow = -1;
                bool cardUp = false;
                string extra = "";
                if (select != 0 && message != 0)
                {
                    now = Mode.List;
                    line = ListLine(select, message);
                }
                else if (overview != 0)
                {
                    now = Mode.Overview;
                    line = OverviewLine(overview);
                }
                else if (lmap != 0)
                {
                    now = Mode.Rail;
                    line = RailLine(lmap, hangout, out station, out cardUp, out extra);
                    routeNow = RailRoute.TargetFor(lmap);
                }
                ListUp = now == Mode.List;
                // I J K L on the rail map: the station's rows (Haru, 2026-11-09: "for the map and this one … the IJKL")
                // (withdrawn while the map is not taking input: a station's talk — "Want to go?" — or the move)
                if (now != Mode.Rail || !RailTakesInput(lmap)) Withdraw();
                else if (line != null && station >= 0) Offer(lmap, station, hangout, cardUp);
                // a wait that timed out on another visit must not let this one speak at once without the Confidants
                if (now != Mode.Rail) _peopleWaitFrom = 0;
                if (line is null) continue;

                // Speak a line once two polls agree (the list is filled a frame after it opens)
                // and only when it differs from the last one.
                bool settled = line == seen;
                seen = line;
                if (!settled || (line == spoken && now == mode)) continue;
                // the station map's route turned on or off with the cursor staying put: not a move - P says the route, the station is not said again
                if (now == Mode.Rail && mode == Mode.Rail && station == spokenStation && cardUp == spokenCard && routeNow != spokenRoute)
                {
                    (spoken, spokenRoute) = (line, routeNow);
                    continue;
                }
                spoken = line;

                string say = line;
                // Opening or closing the card on the SAME station: the name, fare and description
                // were just heard — say only what changed.
                if (now == Mode.Rail && mode == Mode.Rail && station == spokenStation && cardUp != spokenCard)
                    say = cardUp ? (extra.Length > 0 ? $"{CityCard}. {extra}" : $"{CityCard}.") : ModWords.Fill("map.card_closed", "{s1} closed.", ("s1", CityCard));
                if (now == Mode.Rail) { spokenStation = station; spokenCard = cardUp; spokenRoute = routeNow; }
                bool listOpened = now != mode && now == Mode.List;
                if (now != mode)
                {
                    if (now == Mode.List)
                    {
                        string intro = mementos ? ModWords.Get("map.mementos_map", "Mementos map.") : palace ? ModWords.Get("map.palace_map", "Palace map.") : ModWords.Get("map.map", "Map.");
                        // A on a rail-map station opens that station's list OVER the rail map, which
                        // stays in state 4; the district's own list runs with the map in state 15/16
                        // (measured with lmap_timeline.py) and its header is where the player stands.
                        string? where = RailSelection(lmap) is { } s ? ModWords.Fill("map.destinations", "{s1} destinations.", ("s1", s)) : Here();
                        // a Mementos floor: the badges too — what Jose's cognition change does now (the entrance has none)
                        if (atMenu && MementosShop.Effects() is { } effects) where = where is null ? effects : $"{where} {effects}";
                        say = where is null ? $"{intro} {line}" : $"{intro} {where} {line}";
                        say = Looks.After(say, mementos ? "map.mementos" : palace ? "map.palace" : "map.list",
                                          mementos ? MementosLook : palace ? PalaceLook : ListLook);
                    }
                    else if (now == Mode.Overview)
                        say = Looks.After(ModWords.Fill("map.overview", "Mementos overview. {s1}", ("s1", line)), "map.mementos_overview", OverviewLook);
                    else
                    {
                        string intro = hangout ? ModWords.Get("map.hangout_map", "Hangout map.") : ModWords.Get("map.rail_map", "Rail map.");
                        uint money = 0;
                        if (TryReadRaw(unchecked((nint)0x1428551FCL), &money, 4))
                            intro += $" {ModWords.Number(money)} {ScreenWords.Yen}.";
                        say = Looks.After($"{intro} {line}", "map.rail", RailLook);
                    }
                    mode = now;
                }
                Speech.SayAsync(say);
                if (listOpened) ListIntroAt = Environment.TickCount64;   // after it is queued: the map cursor's line queues behind it
            }
            catch (Exception ex)
            {
                Withdraw();
                LogError($"[Map] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"Backstreets, 2 of 3. Should I explore around...?"</summary>
    private static string? ListLine(nint select, nint message)
    {
        ushort state = 0;
        int* c = stackalloc int[2];
        int count = 0;
        if (!TryReadRaw(select + 0x02, &state, 2) || state is not (ListInput or ListActive)) return null;
        if (!TryReadRaw(select + 0x0C, c, 8) || !TryReadRaw(select + 0x3550, &count, 4)) return null;
        int row = c[0] + c[1];
        if (count is <= 0 or > 40 || (uint)row >= (uint)count) return null;

        nint names = 0;
        ushort* rec = stackalloc ushort[2];
        if (!TryReadRaw(message + 0x88, &names, 8) || names < 0x10000) return null;
        if (!TryReadRaw(message + 0x94 + row * 0x14, rec, 4) || rec[0] > 200) return null;
        string name = DialogueReader.ReadText(names + rec[0] * 0x38);
        if (name.Length == 0 || name == "NULL") return null;   // lang: id

        string line = $"{name}, {ModWords.Of(row + 1, count)}.";
        // the hint in the game's language, off its own art (FIELD\PANEL\MSGSEL\MAP_TRAIN_ICON.SPD; ScreenWords "map.hint.KIND", RE §153)
        return Hints.TryGetValue(rec[1], out var hint) ? $"{line} {ScreenWords.Get($"map.hint.{rec[1]}", hint)}" : line;
    }

    /// <summary>"Shibuya. Free pass. A young person's haven, …" — with the City card up, "City: …"
    /// plus its <paramref name="extra"/>: the Confidants there, or the trivia when nobody is.</summary>
    private static long _peopleWaitFrom;   // since when the City card's people are awaited, for which station (the poll thread only)
    private static int _peopleWaitSel = -1;

    // ---- the rail map's I J K L ----

    private static readonly object PanelOwner = new();
    private static string? _panelKey;

    /// <summary>The station's rows: its name and where it stands to you (here / the fare), its description, and while the City card is
    /// open the Confidants there (or its trivia when nobody is), your money. Offered again only when one of them changes.</summary>
    private static void Offer(nint lmap, int sel, bool hangout, bool cardUp)
    {
        // what the rows depend on, from a few plain reads: the texts are decoded only when one of these changes (decoding them on
        // every 40 ms poll, with the Confidants' names, made the map lag — Haru, 2026-11-09)
        int here = -1;
        uint money = 0, badge = 0;
        TryReadRaw(lmap + 0x9CC, &here, 4);
        TryReadRaw(unchecked((nint)0x1428551FCL), &money, 4);
        TryReadRaw(lmap + 0xA7C + sel * 0x40, &badge, 4);
        int seen = (uint)sel < MaxStations ? _capSeen[sel] : 0;
        string key = $"{lmap}|{sel}|{here}|{money}|{badge}|{seen}|{cardUp}";
        if (key == _panelKey && MenuPanel.Owns(PanelOwner)) return;
        nint station = Station(lmap, sel);
        if (station == 0 || DialogueReader.ReadText(station) is not { Length: > 0 } name) { Withdraw(); return; }
        string? people = cardUp && (badge & 1) != 0 ? People(lmap, sel) : null;
        string? where = sel == here ? HereWord
            : hangout ? null : Fare(lmap, here, sel) is { } fare ? fare == 0 ? FreePass : $"{FareWord} {fare} {ScreenWords.Yen}" : null;
        var rows = new List<Battle.PanelCursor.Row> { VelvetData.Row(name, where) };
        if (Join(station, 0x30, 0x70) is { Length: > 0 } description) rows.Add(VelvetData.Row(description));
        // the City card's part only while the card is open (N), as the card draws it: the Confidants there, or the trivia when nobody
        // is (Haru, 2026-11-09: "the confidant to read when you press N and they show, not while they didn't")
        if (cardUp && (badge & 1) != 0)
        {
            if (people is { Length: > 0 }) rows.Add(VelvetData.Row(ModWords.Fill("map.confidants_here", "Confidants here: {s1}", ("s1", people))));
        }
        else if (cardUp)
        {
            string title = DialogueReader.ReadText(station + 0xB0), trivia = Join(station, 0xE0, 0x110, 0x140, 0x170);
            if (title.Length > 0 && trivia.Length > 0) rows.Add(VelvetData.Row(ModWords.Fill("map.trivia", "Trivia, {s1}: {s2}", ("s1", title), ("s2", trivia))));
        }
        rows.Add(VelvetData.Row($"{ModWords.Number(money)} {ScreenWords.Yen}"));
        MenuPanel.Set(PanelOwner, $"rail{sel}", rows);
        _panelKey = key;
    }

    private static void Withdraw()
    {
        if (_panelKey == null) return;
        MenuPanel.Clear(PanelOwner);
        _panelKey = null;
    }

    private static string? RailLine(nint lmap, bool hangout, out int id, out bool cardUp, out string extra)
    {
        id = -1;
        cardUp = false;
        extra = "";
        ushort state = 0;
        uint flags = 0;
        int sel = 0, card = 0, here = -1, toggled = 0;
        if (!TryReadRaw(lmap + 0x20, &state, 2) || state != RailInput) return null;
        if (!TryReadRaw(lmap + 0x1C, &flags, 4)) return null;
        if (!TryReadRaw(lmap + ((flags >> 12 & 1) == 0 ? 0x4FFC : 0x5010), &sel, 4) || sel is < 0 or > 40) return null;
        id = sel;
        nint station = Station(lmap, sel);
        if (station == 0) return null;
        TryReadRaw(lmap + 0x1904, &card, 4);
        TryReadRaw(lmap + 0x9CC, &here, 4);
        TryReadRaw(lmap + 0x4DEC, &toggled, 4);
        // The card is TOGGLED ON (+ 0x4DEC and bit 11 of + 0x1C, set by X, cleared by X / B) long
        // before it is drawn (+ 0x1904 == 1): opening takes ~1 s and every move slides it out and
        // back in (~0.5 s). Its texts are ready at once, so speak on the toggle, not the animation
        // — waiting for it was the "few seconds" Haru heard on every move.
        cardUp = card == 1 || (toggled == 1 && (flags >> 11 & 1) != 0);
        // the same station, card and people as the last poll: the line it built (a station's texts do not change while the map is
        // open — decoding them all every 40 ms made the map lag, Haru 2026-11-09)
        uint badgeNow = 0;
        TryReadRaw(lmap + 0xA7C + sel * 0x40, &badgeNow, 4);
        int seenNow = (uint)sel < MaxStations ? _capSeen[sel] : 0;
        int target = RailRoute.TargetFor(lmap);
        var cacheKey = (lmap, sel, here, cardUp, seenNow, badgeNow, hangout, target);
        if (_railLine != null && _railKey == cacheKey) { extra = _railExtra; return _railLine; }
        string name = DialogueReader.ReadText(station);
        if (name.Length == 0) return null;
        // a station the player can't go to now - not in the map's can-go list, the one Move checks; the game draws it grey (Haru, 2026-12-05:
        // "you hear the plaice and at last demt")
        bool dimmed = RailMap.CanGo(lmap, _canGo) && !_canGo[sel];
        // A ROUTE on (the station map's scanner, P): the name and what is left, nothing more (Haru: "reading the full text will be very bad so let's
        // go with the name + route"); on its station the full line, and the route ends
        if (target >= 0 && target != sel)
        {
            string left = RailMap.Links(lmap, _links) && RailRoute.Path(_links, sel, target) is { } path ? $" {RailRoute.Words(path)}." : "";
            // "City: " with the card up, as the full line: the card's opening or closing is then said, not swallowed (review, 2026-12-05)
            (_railKey, _railLine, _railExtra) = (cacheKey, $"{(cardUp ? ScreenWords.Get("map.city", "City") + ": " : "")}{name}{(dimmed ? ModWords.Get("nav.rail.dimmed", ", dimmed") : "")}.{left}", "");
            return _railLine;
        }
        if (target == sel) RailRoute.ClearTarget();

        var sb = new System.Text.StringBuilder(cardUp ? $"{ScreenWords.Get("map.city", "City")}: {name}." : $"{name}.");
        if (sel == here) sb.Append($" {HereWord}.");
        // the hangout map charges no fare and draws none
        else if (!hangout && Fare(lmap, here, sel) is { } fare) sb.Append(fare == 0 ? $" {FreePass}." : $" {FareWord} {fare} {ScreenWords.Yen}.");
        sb.Append(' ').Append(Join(station, 0x30, 0x70));
        if (cardUp)
        {
            uint badge = 0;
            TryReadRaw(lmap + 0xA7C + sel * 0x40, &badge, 4);
            if ((badge & 1) != 0)
            {
                // Somebody is here; who is known once the card has drawn this station (one
                // frame) — until then, wait for it rather than speak the wrong text. At most a second: with nothing caught (the
                // hook absent, the draw not run) the station was never said at all (full review, 2026-10-26).
                if (People(lmap, sel) is { } people)
                {
                    _peopleWaitFrom = 0;
                    if (people.Length > 0) extra = ModWords.Fill("map.confidants_here", "Confidants here: {s1}", ("s1", people)) + ".";
                }
                else
                {
                    long now = Environment.TickCount64;
                    if (_peopleWaitFrom == 0 || _peopleWaitSel != sel) (_peopleWaitFrom, _peopleWaitSel) = (now, sel);
                    if (now - _peopleWaitFrom < 1000) return null;
                }
            }
            else
            {
                string title = DialogueReader.ReadText(station + 0xB0);
                string trivia = Join(station, 0xE0, 0x110, 0x140, 0x170);
                if (title.Length > 0) extra = $"{title}: {trivia}";
            }
            if (extra.Length > 0) sb.Append(' ').Append(extra);
        }
        if (dimmed) sb.Append(ModWords.Get("map.dimmed", " Dimmed."));
        (_railKey, _railLine, _railExtra) = (cacheKey, sb.ToString().Trim(), extra);
        return _railLine;
    }

    // RailLine's last line and what it was built from (the poll thread only; forgotten when the map closes)
    private static (nint, int, int, bool, int, uint, bool, int) _railKey;
    private static readonly bool[] _canGo = new bool[36];        // the station map's can-go list (the poll thread only)
    private static readonly sbyte[] _links = new sbyte[36 * 4];  // its neighbour table
    private static string? _railLine;
    private static string _railExtra = "";

    /// <summary>"Ryuji, rank up ready; Ann" — the City card's people, as its draw FUN_141227190
    /// names and badges them; null until the card has drawn this station in this map session.</summary>
    private static string? People(nint lmap, int sel)
    {
        if ((uint)sel >= MaxStations) return null;
        int seen = _capSeen[sel];
        if (seen == 0) return null;
        var people = new List<string>();
        for (int i = 0; i < MaxPeople && (seen >> i & 1) != 0; i++)
        {
            int code = _capCodes[sel * MaxPeople + i];
            if (code is <= 0 or > 0x40) break;                 // past the list (FUN_14123FDD0 zero-fills)
            ushort cid = CoopId((ushort)code);
            if (CoopName(lmap, cid) is not { } name)
            {
                LogDebug($"[Map] City card: no name for code {code:X} (Confidant {cid})");
                continue;                                      // silence beats a wrong name
            }
            string? badge = Badge(lmap, cid, code);
            people.Add(badge is null ? name : $"{name}, {badge}");
        }
        return string.Join("; ", people);
    }

    /// <summary>The Confidant's state entry (array + i * 0x10: + 4 flags, + 6 id, + 8 rank,
    /// + 0xA points), or false when that Confidant has none (not met).</summary>
    private static bool CoopEntry(ushort cid, out ushort flags, out ushort rank, out ushort points)
    {
        flags = rank = points = 0;
        nint array = 0;
        if (cid == 0 || !TryReadRaw(CoopArray, &array, 8) || array < 0x10000) return false;
        ushort* e = stackalloc ushort[8];
        for (int i = 0; i < 24; i++)
        {
            if (!TryReadRaw(array + i * 0x10, e, 0x10)) return false;
            if (e[3] != cid) continue;
            flags = e[2]; rank = e[4]; points = e[5];
            return true;
        }
        return false;
    }

    /// <summary>FUN_140D39950: the schedule's code → the Confidant id the card uses. The code
    /// itself when that Confidant is in the state array; else the first of its aliases that is —
    /// FUN_140D24760 (2 pairs at 0x142407570 switched by a flag) and FUN_140D23F80 (fixed pairs).</summary>
    private static ushort CoopId(ushort code)
    {
        bool Has(ushort id) => id != 0 && CoopEntry(id, out _, out _, out _);
        if (Has(code)) return code;
        ushort a = AliasByFlag(code);
        if (a != code)
        {
            if (Has(a)) return a;
            ushort b = AliasFixed(a);
            if (b != a && Has(b)) return b;
        }
        ushort c = AliasFixed(code);
        if (c != code)
        {
            if (Has(c)) return c;
            ushort d = AliasByFlag(c);
            if (d != c)
            {
                if (Has(d)) return d;
                ushort f = AliasFixed(d);
                if (f != d && Has(f)) return f;
            }
        }
        return code;
    }

    private static ushort AliasByFlag(ushort id)
    {
        byte* t = stackalloc byte[16];
        if (!TryReadRaw(CoopAlias, t, 16)) return id;
        for (int k = 0; k < 2; k++)
        {
            ushort a = *(ushort*)(t + k * 8), b = *(ushort*)(t + k * 8 + 2);
            uint flag = *(uint*)(t + k * 8 + 4);
            if (a == id && GameFlags.IsSet(flag) == true) return b;
            if (b == id && GameFlags.IsSet(flag) == false) return a;
        }
        return id;
    }

    private static ushort AliasFixed(ushort id) => id switch
    {
        3 => 0x17, 4 => 0x18, 7 => 0x19, 10 => 0x1A, 0xB => 0x1B, 0xE => 0x1C, 0xF => 0x1D, 0x10 => 0x1E,
        0x12 => 0x1F, 0x15 => 0x20, 0x17 => 3, 0x18 => 4, 0x19 => 7, 0x1A => 10, 0x1B => 0xB, 0x1C => 0xE,
        0x1D => 0xF, 0x1E => 0x10, 0x1F => 0x12, 0x20 => 0x15, 0x21 => 0x22, 0x22 => 0x21, 0x24 => 0x25,
        0x25 => 0x24, _ => id,
    };

    /// <summary>cmmFormat.ctd row of a Confidant: data + 0x10 + cid * 0xBC.</summary>
    private static nint CoopRow(ushort cid)
    {
        nint table = 0;
        uint dataOff = 0;
        if (!TryReadRaw(CoopFormat, &table, 8) || table < 0x10000) return 0;
        if (!TryReadRaw(table + 0x10, &dataOff, 4) || dataOff > 0x1000) return 0;
        return table + (nint)dataOff + 0x10 + cid * 0xBC;
    }

    /// <summary>The Confidant's name party byte (row + 0x28), zeroed while its flag (row + 0x24) is off.</summary>
    private static int PartyByte(ushort cid)
    {
        nint row = CoopRow(cid);
        int* v = stackalloc int[2];
        if (row == 0 || !TryReadRaw(row + 0x24, v, 8) || v[1] == 0) return 0;
        if (v[0] != 0 && GameFlags.IsSet((uint)v[0]) != true) return 0;
        return v[1] & 0xFF;
    }

    /// <summary>The name the card draws: NAME.TBL section 15 by the party byte (1 = the player's
    /// name, 10 = flag 0x849 picks entry 32 over 10); a Confidant not met yet (no rank) shows
    /// the rail map's own name row (lmap + 0x5048, 0x40) unless that row is blank.</summary>
    private static string? CoopName(nint lmap, ushort cid)
    {
        bool met = CoopEntry(cid, out _, out ushort rank, out _) && rank != 0;
        if (!met)
        {
            nint entry = FtdTable.EntryAddress(lmap + 0x5048, cid, 0x40);
            byte first = 0;
            if (entry != 0 && TryReadRaw(entry, &first, 1) && first != (byte)' ' && first != 0)
                return FtdTable.Text(lmap + 0x5048, cid, 0x40);
        }
        int party = PartyByte(cid);
        return party switch
        {
            1 => Party.Name(1),
            10 => ItemText.Name(ItemText.SectionPartyGiven, GameFlags.IsSet(0x849) == true ? 32 : 10),
            _ => ItemText.Name(ItemText.SectionPartyGiven, party),
        };
    }

    /// <summary>The badge over a person: the max-rank badge, or "UP!!" when the points reach the
    /// next rank's threshold (FUN_140D22630: row + 0x10 + rank * 2); that badge is drawn dimmed
    /// while flag 0x100006E0 + code - 1 is set (FUN_141227FF0). Nothing under flag 0x3F0, or for a
    /// Confidant flagged 1 or 2 (+ 4) — the card draws no badge for those either.</summary>
    private static string? Badge(nint lmap, ushort cid, int code)
    {
        if (GameFlags.IsSet(0x3F0) == true) return null;
        if (!CoopEntry(cid, out ushort flags, out ushort rank, out ushort points) || (flags & 3) != 0) return null;
        byte early = 0;
        TryReadRaw(lmap + 0x50A8, &early, 1);
        int max = early == 0 && PartyByte(cid) == 10 ? 5 : 10;
        if (rank == max) return ModWords.Get("map.max_rank", "max rank");
        if (rank == 10) return null;
        nint row = CoopRow(cid);
        ushort threshold = 0;
        if (row == 0 || rank > 10 || !TryReadRaw(row + 0x10 + rank * 2, &threshold, 2) || points < threshold) return null;
        return CardFlag(code) is { } f && GameFlags.IsSet(f) == true ? ModWords.Get("map.rank_up_dimmed", "rank up, dimmed") : ModWords.Get("map.rank_up_ready", "rank up ready");
    }

    /// <summary>FUN_141227FF0's flag for a schedule code: 0x100006E0 + code - 1 for 1..0x16,
    /// 0x100006F6 for 0x21, 0x100006F7 for 0x23.</summary>
    private static uint? CardFlag(int code) => code switch
    {
        >= 1 and <= 0x16 => 0x100006E0u + (uint)code - 1,
        0x21 => 0x100006F6u,
        0x23 => 0x100006F7u,
        _ => null,
    };

    private static nint Station(nint lmap, int id)
    {
        nint p = 0;
        return TryReadRaw(lmap + 0x48 + id * 8, &p, 8) && p > 0x10000 ? p : 0;
    }

    /// <summary>The rail map takes input (state 4) — one read, for every poll.</summary>
    private static bool RailTakesInput(nint lmap)
    {
        ushort state = 0;
        return lmap != 0 && TryReadRaw(lmap + 0x20, &state, 2) && state == RailInput;
    }

    /// <summary>The station selected on the rail map, while the rail map (state 4) is up; else null.</summary>
    private static string? RailSelection(nint lmap)
    {
        ushort state = 0;
        uint flags = 0;
        int sel = -1;
        if (lmap == 0 || !TryReadRaw(lmap + 0x20, &state, 2) || state != RailInput) return null;
        if (!TryReadRaw(lmap + 0x1C, &flags, 4)) return null;
        if (!TryReadRaw(lmap + ((flags >> 12 & 1) == 0 ? 0x4FFC : 0x5010), &sel, 4) || sel is < 0 or > 40) return null;
        return Station(lmap, sel) is var s and not 0 && DialogueReader.ReadText(s) is { Length: > 0 } n ? n : null;
    }

    /// <summary>The fare the rail map charges for a move, or null when unknown (the code refuses
    /// a move the player cannot pay; flags 0x3F0 / 0x40F waive the charge).</summary>
    private static uint? Fare(nint lmap, int row, int id)
    {
        if (row < 0 || row > 40) return null;
        if (GameFlags.IsSet(0x3F0) == true || GameFlags.IsSet(0x40F) == true) return 0;
        nint table = 0;
        uint dataOff = 0, fare = 0;
        if (!TryReadRaw(lmap + 0x5040, &table, 8) || table < 0x10000) return null;
        if (!TryReadRaw(table + 0x10, &dataOff, 4) || dataOff > 0x1000) return null;
        return TryReadRaw(table + (nint)dataOff + 0x10 + row * 0x90 + id * 4, &fare, 4) && fare < 100000 ? fare : null;
    }

    /// <summary>Lines of a text block joined into one sentence run.</summary>
    private static string Join(nint station, params int[] offsets)
    {
        var parts = offsets.Select(o => DialogueReader.ReadText(station + o)).Where(s => s.Length > 0);
        return string.Join(" ", parts).Trim();
    }

    /// <summary>"Yongen-Jaya, Backstreets." — the line the map draws top left: where the player stands.</summary>
    private static string? Here()
        => Field.TryGetCurrent(out int major, out int minor, out int div) && FieldNames.Of(major, minor, div) is { } n ? $"{n}." : null;
}
