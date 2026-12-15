using p5r.accessibility.Components.Describe;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using p5rpc.lib.interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// World navigation — the SCANNER: what is in this area, and how far. Keys follow P4G Access:
///   - / =      category, wraps (Places, NPCs, Interactables, Exits; Bookmarks where the game marks something: an Objective)
///   [ / ]      previous / next entry — speaks name, distance, position in the list
///   P          guide me there: route + beacon, walked by the player (press again to stop)
///   \          read the selected entry: its name, the way there leg by leg ("5 meters east, 4
///              meters north"), and how far it is in all
///   Backspace  auto-walk there along our own route (again = stop) — a convenience; guided
///              self-walking stays the main way (CLAUDE.md rule 14)
///   Shift+Backspace  teleport there — early-development fallback, to be removed or hidden
///   Comma      where am I
///
/// RULE (Haru, 2026-09-19): list only what is really in the map NOW. The field files hold every
/// spot the area can ever have — Leblanc's include Sayuri from the first day — so each spot is
/// passed through the game's own condition flags (<see cref="IsPresent"/>) before it is listed.
///
/// Everything below runs on the single <see cref="Flow"/> worker, so the state needs no locks.
/// Only the CURRENT field is ever loaded or named (spoiler rule).
/// </summary>
internal class FieldNavigator
{
    // Haru's order (2026-09-19): where you can go, who is here, what you can use, the ways out —
    // and Bookmarks, offered only when there is one: what the GAME marks on its map (the minimap's Objective in a Palace and in the
    // real world, Mementos' request target). The
    // player's own bookmarks (Numpad 7) were removed (Haru, 2026-10-26: "the katagury is used when the game shows a red target
    // in the map so we use it but I ment to remove the custem bookmark we'll show the things that the game show").
    // In the METAVERSE the first slot is ACTIONS (2026-09-28): a Palace has no shops or buildings, but vents to crawl
    // into, levers, doors to open, ledges to climb (the spots' sub-type 9). N P Cs are skipped there when none are
    // present — a Palace rarely has any, and "N P Cs, 0" on every lap says nothing.
    // DOORS are their own category there (Haru, 2026-09-28: "we want to make doors a category themselves"), with what
    // the mod knows of each (passed / locked — DoorStates); skipped in a field that has none.
    // SHADOWS (Haru, 2026-09-28): second in the Metaverse, and always offered there — "Shadows, 0" says none is near. Only the
    // live ones within the minimap's reach (SpotSounds.ListRange), read from the game's own table each time (Native\Shadows.cs).
    // TREASURES (Haru, 2026-09-28, "let's name it tregers") right after: the loot spots still full — the vases, barrels, art
    // pieces the game draws "STEAL!" over (LootSpots) — only those Joker can walk to, like every other Palace list; always
    // offered too ("Treasures, 0" = nothing left to take here).
    // UNEXPLORED (2026-09-28 night, RE_FINDINGS §64): the minimap's areas the game has not revealed yet (their fog flag clear)
    // that Joker can walk to — the spot of each he reaches soonest; Palace-only, skipped when empty. The marks the game's own
    // minimap draws right now (locked / sealed doors, stairs, the objective …, PalaceMap) join INTERACTABLES in a Palace
    // (Haru: "add all the map in interactable since interactable most of the time empty and to not add so many things").
    // STAIRS (Haru, 2026-10-17: "we want to add the stairs to the pathfinder so we can walk to them and beacon them to make the
    // confusion less"): each flight's foot ("Stairs up") and top ("Stairs down") on Joker's island, from CorridorGuide's
    // stairs spots — the ones the corridor lines and the wall sounds use; Palace-only, skipped when empty.
    // THIS ROOM (Haru, 2026-11-01: "dungeons have so many things to do"): the ways out of the space Joker stands in and what lies in it,
    // nearest first, so nothing needs a whole field's lists; the first category in a Palace. PALACE: the fields he knows, by the
    // door here that starts the way (PalaceGraph); P guides on, door after door.
    private enum Cat { Places, Actions, Shadows, Treasures, Npcs, Doors, Interactables, Exits, Unexplored, Marks, Stairs, Hiding, Items, Room, Palace, Hazards, Puzzle, Player }
    private static readonly Cat[] OverworldOrder = { Cat.Places, Cat.Npcs, Cat.Interactables, Cat.Exits, Cat.Marks };
    // PUZZLE (Haru, 2026-11-14: "if we put them in a category for the puzzle here will be cleaner"): the Chamber of Guilt's pedestals in the order their codes
    // read, each with its digit (DigitRows); only where such a puzzle stands, skipped elsewhere as an empty category is
    private static readonly Cat[] MetaverseOrder = { Cat.Room, Cat.Puzzle, Cat.Actions, Cat.Hazards, Cat.Stairs, Cat.Hiding, Cat.Shadows, Cat.Treasures, Cat.Npcs, Cat.Doors, Cat.Interactables, Cat.Exits, Cat.Unexplored, Cat.Marks };
    // MEMENTOS (Haru, 2026-10-23: "item sounds … then unexplored areas to go to them and shadows … the quests will be on the
    // boockmarks tab"): the items on the road, the ways into the unexplored, the Shadows; then chests and the car, the
    // escalators, and the request's target with the Bookmarks (MementosFloor). The CHESTS are TREASURES, right after the items, as
    // a Palace's (Haru, 2026-10-25: "in mementos the chests are in items, that's not what we did for real palices we put a treger
    // katagury in the pathfinder so do the same").
    private static readonly Cat[] MementosOrder = { Cat.Items, Cat.Treasures, Cat.Unexplored, Cat.Shadows, Cat.Doors, Cat.Actions, Cat.Interactables, Cat.Exits, Cat.Marks };
    // THE SCANNER INSIDE THE MAP CURSOR (Haru, 2026-11-25: "in the pathfinder a category appears named player"): while it is open, Player first - one row,
    // the cursor back on Joker - before the world's own order
    private static readonly Cat[] OverworldCursorOrder = OverworldOrder.Prepend(Cat.Player).ToArray(), MetaverseCursorOrder = MetaverseOrder.Prepend(Cat.Player).ToArray(),
                                  MementosCursorOrder = MementosOrder.Prepend(Cat.Player).ToArray();
    private static Cat[] Order(bool metaverse)
        => MapCursor.IsOpen ? (metaverse ? (InMementos() ? MementosCursorOrder : MetaverseCursorOrder) : OverworldCursorOrder)
                            : metaverse ? (InMementos() ? MementosOrder : MetaverseOrder) : OverworldOrder;
    /// <summary>THE AREAS LIST is no category of the cycle (Haru, 2026-11-02: "remove palice"). U still goes through it when nothing is left on this map, and the row it chose stays selected while it guides him.</summary>
    private static bool Holds(Cat[] order, Cat cat) => order.Contains(cat) || (cat == Cat.Palace && (order == MetaverseOrder || order == MetaverseCursorOrder));
    private static bool InMementos() => Field.TryGetCurrent(out int major, out int minor, out _) && MementosFloor.IsGenerated(major, minor);
    // the categories in the game's language (ModWords; mod_words.txt nav.cat.0 - 17, Cat's order)
    private static string CategoryName(Cat c) => ModWords.List("nav.cat", "Places", "Actions", "Shadows", "Treasures", "N P Cs", "Doors",
        "Interactables", "Exits", "Unexplored", "Bookmarks", "Stairs", "Hiding spots", "Items", "This room", "Palace", "Hazards", "Puzzle",
        "Player")[(int)c];

    /// <summary>The current category, valid for this world: Places becomes Actions in a Palace and back outside.</summary>
    private static Cat Current(bool metaverse)
    {
        if (!Holds(Order(metaverse), _category))
            _category = _category is Cat.Places or Cat.Actions or Cat.Room or Cat.Player ? Order(metaverse)[0] : Cat.Interactables;
        return _category;
    }

    private readonly record struct Here(int Major, int Minor, int Div, int Pc, float X, float Y, float Z);

    /// <summary>One thing in the list. The game often covers ONE object with several trigger
    /// volumes (Leblanc's coffee siphon has one on each side of the counter), so an entry holds
    /// every spot of that name within <see cref="MergeRadius"/> (in the whole field for a <see cref="FieldTarget.OneObject"/>)
    /// and points at the nearest.</summary>
    /// <param name="ShadowSlot">A Shadow: its slot in the game's symbol table (-1 = not a Shadow) — what the selection follows,
    /// since a Shadow walks away from any spot.</param>
    /// <param name="Number">Its number among the category's things of its name (<see cref="Numbered"/>; 0 = the only one).</param>
    /// <param name="Heard">A pair to overhear whose conversation the game marks heard (its row's flag, <see cref="Field.LiveNpc.HeardFlag"/>).</param>
    /// <param name="Colour">A Shadow's Third Eye colour, said before its name while the eye is held (<see cref="EyeColours"/>).</param>
    private sealed record Entry(string Name, bool IsExit, List<(float X, float Y, float Z)> Spots, bool Chest = false, bool IsNpc = false, bool IsPlace = false, bool IsAction = false, bool IsDoor = false, (float X, float Z)? Face = null, (float X, float Z)? Look = null, (float X, float Z) Facing = default, System.Numerics.Vector3? Pair = null, int ShadowSlot = -1, bool TreasureDemon = false, int LootId = -1, int NpcId = -1, bool Stamp = false, int Number = 0, bool Heard = false, string? Colour = null, bool WayOut = false, (int Major, int Minor)? Goal = null, int Hops = 0, bool Hook = false, float HookY = float.NaN, bool Lever = false, PromptZone? Reveal = null, int HazardKey = -1, bool HazardWall = false, int WalkInHit = -1, bool OutOfReach = false, bool Off = false, bool Runner = false, int AvoidHit = -1, int PuzzleRow = -1, int LeverProc = -1, bool RightLever = false, bool Story = false, int Character = -1, int Outfit = -1, int StoryGroup = -1, (float Low, float High)? MarkFloor = null, int CheckId = -1, bool Dimmed = false, int GateHit = -1, System.Numerics.Vector3? Lands = null, string? Tag = null, int LeverFlag = -1, bool Walker = false)
    {
        public (float X, float Y, float Z) Nearest(Here h)
            => Spots.MinBy(p => (p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z));
    }
    private const float MergeRadius = 200f;   // 2 m
    private const float TalkNearCm = 300f;    // a talk spot this near a listed person of its name is that person
    private const float PairNearCm = 400f;    // a chatting group's people stand within this of one another (pairs ~1 m apart)

    private static (int major, int minor, int div) _loaded = (-1, -1, -1);
    private static (int major, int minor) _loadedEvent;   // the field event the list was loaded with (0, 0 = none)
    private static List<FieldTarget> _targets = new();
    private static List<(int FbnId, float X, float Y, float Z)> _npcSpots = new();
    private static readonly List<Entry> _present = new();
    private static readonly List<FieldTarget> _talk = new();   // the TALK spots there now (sub-type 10): listed with the people
    private static Cat _category = Cat.Places;
    private static int _index = -1;
    // The selection is remembered as the THING, not as a row number: the list is sorted by
    // distance, so rows move as the player walks, and the list is rebuilt when NPCs come and go.
    private static string _selectedKey = "";
    private static volatile Entry? _selected;   // the selected entry itself (set with _selectedKey; Y reads a person's character from it)
    // A climb or jump keeps its LANDING in the key: two Jump Downs from one spot to two ledges held one key, and ] stuck on
    // "Jump Down 2, 12 of 26" (the Central Hall, check-run 2026-10-28).
    // a person the story has you chase (GivenName: the bandit) by who he is, not where: he runs, and a key by place lost the selection - Haru had to press
    // = and - to hear his new place (2026-11-14)
    /// <summary>The Shadow the scanner has selected - its slot in the game's symbol table - for Y's look (Haru, 2026-11-27: "a shadow if
    /// you are targeting one in [ ]"; O selects one too); -1 when the selection is not a Shadow. Read from the hotkey thread: two plain
    /// field reads.</summary>
    internal static int SelectedShadowSlot
    {
        get
        {
            string key = _selectedKey;
            return _category == Cat.Shadows && key.StartsWith("shadow#", StringComparison.Ordinal) && int.TryParse(key.AsSpan(7), out int slot) ? slot : -1;   // lang: mod text
        }
    }

    /// <summary>The PERSON the scanner has selected - their listed name, the character their model is drawn as (Field.LiveNpc.Character;
    /// -1 unknown) and that model's number, their outfit (Field.OutfitOf) - for Y's look (Haru, 2026-11-27: "a character if you target and
    /// press y"); null when the selection is not a person.</summary>
    internal static (string Name, int Character, int Outfit)? SelectedPerson
        => _category == Cat.Npcs && _selected is { IsNpc: true } e ? (BaseName(e.Name), e.Character, e.Outfit) : null;

    /// <summary>The OBJECT the scanner has selected - the check table's name id of a thing you examine (object_looks.txt; Haru, 2026-12-01:
    /// "when you target one of them"); null when the selection is not one.</summary>
    internal static int? SelectedObject => _selected is { CheckId: > 0 } e && !e.IsNpc && e.ShadowSlot < 0 ? e.CheckId : null;

    private static string KeyOf(Entry e) => e.ShadowSlot >= 0 ? $"shadow#{e.ShadowSlot}" : e.Runner ? $"runner#{e.NpcId}#{e.WalkInHit}"
        : $"{e.Name}@{e.Spots[0].X:F0},{e.Spots[0].Z:F0}" + (e.Pair is { } q ? $">{q.X:F0},{q.Z:F0}" : "");
    private static int _pcHandle = -1;   // from FLD_PC_GET_RESHND; re-asked whenever memory disagrees
    private static readonly RouteGuide _guide = new();
    private static readonly ShadowHunt _hunt = new(_guide);   // P twice on a Shadow row (Haru, 2026-11-24)
    private static long _lastGuideP;
    private static string _shadowBeaconOffKey = "";   // the Shadow row whose beacon the last P turned off (P twice from a beacon already on)
    private const long HuntDoubleMs = 500;
    // Haru's own UI sounds (database\sounds, 2026-09-22): a flip for a category change, a tick
    // for an item step (Audio.UiSounds). Played before the speech so the sound is heard, not talked over.
    // the auto walk: the stick walk, the game moving Joker (plan 2026-11-12-stick-walk.md; the rail removed 2026-11-15)
    private static readonly StickWalker _walker = new();
    // in Mementos' car Backspace drives instead of walking: the game drives the car by a held stick (AutoDrive, Haru 2026-11-09)
    private static readonly AutoDrive _drive = new();

    /// <summary>For the sound features, which run on their own threads: the player's handle, and
    /// the named places of the field the list was last built for (published whole, never mutated).</summary>
    /// A handle that no longer finds its model (the rain's umbrella swaps Joker's: Field.TryGetPlayerHandle) is followed to the model now there, from memory.
    internal static int PlayerHandle
    {
        get
        {
            int h = Volatile.Read(ref _pcHandle);
            if (h < 0 || Field.TryGetPlayerPosition(h, out _, out _, out _) || !Field.TryGetPlayerHandle(out int now) || now == h) return h;
            Interlocked.CompareExchange(ref _pcHandle, now, h);
            return now;
        }
    }
    internal static volatile PlaceSet Places = new(-1, -1, -1, Array.Empty<Place>());
    internal sealed record PlaceSet(int Major, int Minor, int Div, Place[] Spots, bool Complete = true);
    /// <param name="IsExit">A DOOR of any kind — a way out OR a place you can go into: what the door
    /// sound and the doorway label care about.</param>
    /// <param name="IsDoor">A door Joker OPENS (a Palace's "Open Door" spots): the door tone only — not a doorway label.</param>
    /// <param name="NX">A Palace door's facing (flat unit vector; 0, 0 = unknown): which side of it Joker is on.</param>
    /// <param name="IsAction">A Palace action spot (Climb, Jump Down, Crawl …): what a room holds (RoomGuide).</param>
    /// <param name="IsNpc">A person (the real world's people: what a room holds, the map cursor's names).</param>
    /// <param name="Thing">The scanner entry it belongs to: one thing checked from several spots (Leblanc's coffee siphon, its
    /// pay phone) shares one, and a room counts it once (2026-10-19: "2 coffee siphons"). -1 = none.</param>
    /// <param name="Pair">A climb's / jump's OTHER END, where it lands Joker (null = none known): the action sound skips one that lands nowhere now.</param>
    internal readonly record struct Place(string Name, bool IsExit, float X, float Y, float Z, bool IsDoor = false, float NX = 0, float NZ = 0, bool IsAction = false, bool IsNpc = false, int Thing = -1, System.Numerics.Vector3? Pair = null);
    /// <summary>The field's climbs / jumps as route edges (each end to the other), published whole for the map cursor.</summary>
    internal static volatile EdgeSet ActionEdges = new(-1, -1, new());
    internal sealed record EdgeSet(int Major, int Minor, List<RoutePlanner.Edge> Edges);
    internal static bool Guiding => _guide.Active;
    internal static bool AutoWalking => _walker.Active || _drive.Active;

    /// <summary>Ask for the list (and the handle) to be brought up to date for the current field.
    /// Never while the game holds Joker (a scene, a talk, a tutorial): background builtins then ran beside the event's own
    /// script — the casino's hiding tutorial crashed twice in the game's cover builtin (RE_FINDINGS §73e).</summary>
    internal static void RequestRefresh()
    {
        if (!Field.JokerCanMove()) return;
        Flow.TryPostIfIdle(f => { if (Field.JokerCanMove() && TryLocateByBuiltins(f, out var h, quiet: true)) Rebuild(f, h, force: false); });
    }

    internal FieldNavigator()
    {
        // Haru, 2026-10-17: "the numpad 5 key … let's make it ,"; 2026-10-18: "remove all the numpad shortcuts except 7 for debugging"
        // while Joker can walk or a dialogue is on screen: silent in menus and the title (Haru, 2026-10-19)
        Hotkeys.Register("where am I", Hotkeys.VkComma, () =>
        {
            if (!Field.JokerCanMove() && !DialogueReader.DialogueOnScreen) return;
            if (Hotkeys.ShiftHeld && PhanSitePoll.OnScreen) return;   // Shift + comma: the poll's key
            if (!Flow.TryPost(Landed(WhereAmI))) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy."));
        });
        // [ ] and P without Ctrl: Ctrl + P [ ] are the speech history (HistoryKeys; Shift + P [ ] until 2026-10-19). Page Up /
        // Page Down step the entries as [ ] do and Home / End the categories as - = (Haru, 2026-10-26: "home end =- and page up
        // down []" — the other way round until then); Shift + [ / ] jump to the list's first / last entry ("with shift []
        // jump to the first of the list"), so while running the entries step by Page Up / Page Down (Shift ignored there).
        // The list keys answer only while Joker can move — silent in menus, talks and the title (Haru: "remove them in menus").
        ListKey("previous entry", Hotkeys.VkLeftBracket, f => Step(f, -1), shift: false, ctrl: false);
        ListKey("next entry", Hotkeys.VkRightBracket, f => Step(f, +1), shift: false, ctrl: false);
        ListKey("first entry", Hotkeys.VkLeftBracket, f => Step(f, -1, jump: true), shift: true, ctrl: false);
        ListKey("last entry", Hotkeys.VkRightBracket, f => Step(f, +1, jump: true), shift: true, ctrl: false);
        ListKey("previous entry (Page Up)", Hotkeys.VkPageUp, f => Step(f, -1));
        ListKey("next entry (Page Down)", Hotkeys.VkPageDown, f => Step(f, +1));
        // THE SCANNER INSIDE THE MAP CURSOR (Haru, 2026-11-25): - = the category, [ ] the entry (Shift: the ends), Page Up / Down; the row picked, the
        // cursor goes there (MapCursor.JumpTo). Home / End stay the cursor's own (Home: back on you).
        CursorKey("cursor previous entry", Hotkeys.VkLeftBracket, f => Step(f, -1), shift: false, ctrl: false);
        CursorKey("cursor next entry", Hotkeys.VkRightBracket, f => Step(f, +1), shift: false, ctrl: false);
        CursorKey("cursor first entry", Hotkeys.VkLeftBracket, f => Step(f, -1, jump: true), shift: true, ctrl: false);
        CursorKey("cursor last entry", Hotkeys.VkRightBracket, f => Step(f, +1, jump: true), shift: true, ctrl: false);
        CursorKey("cursor previous entry (Page Up)", Hotkeys.VkPageUp, f => Step(f, -1));
        CursorKey("cursor next entry (Page Down)", Hotkeys.VkPageDown, f => Step(f, +1));
        CursorKey("cursor previous category", Hotkeys.VkMinus, f => Category(f, -1));
        CursorKey("cursor next category", Hotkeys.VkEquals, f => Category(f, +1));
        ListKey("previous category", Hotkeys.VkMinus, f => Category(f, -1));
        ListKey("next category", Hotkeys.VkEquals, f => Category(f, +1));
        ListKey("previous category (Home)", Hotkeys.VkHome, f => Category(f, -1));
        ListKey("next category (End)", Hotkeys.VkEnd, f => Category(f, +1));
        // NUMBERED NAVIGATION (Haru, 2026-12-06: "when you press a number it'll jump you to a pathfinder category and it will go to the top one in the
        // list, pressing the same number will go to the second and so on"): 1 - 9 and 0 above the letters, each one category of this world (Digits);
        // while running too (Shift held), never with Ctrl (the Third Eye). In battle the same keys are the party's (BattleParty: battle-only bindings)
        for (int d = 0; d <= 9; d++)
        {
            int digit = d;
            ListKey($"category key {digit}", VkDigit0 + digit, f => DigitJump(f, digit), ctrl: false);   // lang: id (the key's name in the log)
            CursorKey($"cursor category key {digit}", VkDigit0 + digit, f => DigitJump(f, digit), ctrl: false);   // lang: id (the key's name in the log)
        }
        Bind("read selected entry", Hotkeys.VkBackslash, ReadEntry);
        // Backspace is a walk only where Joker walks, or to stop one: on a name screen it is the name's - it said "Busy." there (Haru, 2026-12-06)
        Hotkeys.Register("auto-walk to entry", Hotkeys.VkBackspace, () => { if (Field.JokerCanMove() || _walker.Active || _drive.Active) WhenFree(() => Post(WalkToEntry)); }, false);
        Bind("teleport to entry", Hotkeys.VkBackspace, GoToEntry, shift: true);
        Bind("guide to entry", Hotkeys.VkP, GuideToEntry, ctrl: false);
        ListKey("target the nearest Shadow", VkO, TargetNearest, ctrl: false);   // O (in battle O is whose turn: BattleParty)
        ListKey("where next", Hotkeys.VkU, WhereNext);
        // Shift + the game's camera keys (Haru, 2026-10-18: "shift + IJKL so I 8, K 2, J L 4 and 6"); InputBlock keeps I J K L
        // from the game while Shift is down, so it does not turn the camera underneath
        // Shift + I once = north, NOT locked (Haru, 2026-10-19: "so if someone want to change to north fast"); twice = locked
        // north. The double press is told apart on the key thread, when it is pressed — the jobs queue.
        // All four answer only while Joker can move: in a minigame (darts aims with Shift and J / L) they turned the field camera
        // under it and said "Camera west" (2026-10-21); the game then keeps its keys (InputBlock).
        Hotkeys.Register("camera north", Hotkeys.VkI, () =>
        {
            if (!Field.JokerCanMove()) return;
            long now = Environment.TickCount64;
            bool lockIt = now - _northPressedAt <= DoublePressMs;
            _northPressedAt = lockIt ? 0 : now;   // a third press starts a new pair
            if (!Flow.TryPost(f => TurnCamera(f, 0, lockIt ? CameraLock.Lock : CameraLock.Keep))) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy."));
        }, shift: true);
        CameraKey("camera left", Hotkeys.VkJ, f => TurnCamera(f, -1, CameraLock.Lock));
        CameraKey("camera right", Hotkeys.VkL, f => TurnCamera(f, +1, CameraLock.Lock));
        CameraKey("camera free", Hotkeys.VkK, ReleaseCamera);
    }

    private static void CameraKey(string name, int vk, Action<IFlowCaller> job)
        => Hotkeys.Register(name, vk, () => { if (Field.JokerCanMove() && !Flow.TryPost(job)) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy.")); }, shift: true);

    // (P, \ and Shift + Backspace: on the station map they are its own scanner's - RailScanner)
    private static void Bind(string name, int vk, Action<IFlowCaller> job, bool? shift = null, bool? ctrl = null)
        => Hotkeys.Register(name, vk, () => { if (!RailMap.TryOpen(out _) && !Flow.TryPost(Landed(job))) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy.")); }, shift, ctrl: ctrl);

    private static void ListKey(string name, int vk, Action<IFlowCaller> job, bool? shift = null, bool? ctrl = null)
        => Hotkeys.Register(name, vk, () => { if (Field.JokerCanMove() && !Flow.TryPost(Landed(job))) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy.")); }, shift, ctrl: ctrl);

    /// <summary>
    /// A LIST KEY PRESSED IN AN ACTION (a climb, a jump, the Grappling Hook's swing: <see cref="Field.InAction"/>) answers once Joker has landed. His
    /// position mid-climb is in the air: on 153_12's climb every exit said "no walking route", and on top three seconds later every one had its route (a
    /// player's log, 2026-12-13). The route guide waits too ("an action plays: quiet until it ends") and Backspace waits (<see cref="WhenFree"/>). The
    /// wait is on the Flow worker, not the game's frame; keys pressed meanwhile queue behind it and answer in order.
    /// </summary>
    private static Action<IFlowCaller> Landed(Action<IFlowCaller> job) => f =>
    {
        if (!Field.InAction()) { job(f); return; }
        // the WAIT is not the Flow worker's: it slept there up to 8 s and every idle job (the route guide, the camera hold) waited with it; one
        // waiter a landing, the keys pressed meanwhile answered in their order (the review, 2026-12-15)
        lock (_landLock)
        {
            _afterLanding.Add(job);
            if (_landWaiting) return;
            _landWaiting = true;
        }
        new Thread(AnswerOnLanding) { IsBackground = true, Name = "P5RAccess.Landing" }.Start();
    };
    private static readonly object _landLock = new();
    private static readonly List<Action<IFlowCaller>> _afterLanding = new();
    private static bool _landWaiting;

    /// <summary>The keys pressed in an action (<see cref="Landed"/>), answered once he has landed - and only while he is still free: a scene that
    /// starts as he lands takes them (they were said over it).</summary>
    private static void AnswerOnLanding()
    {
        List<Action<IFlowCaller>> jobs;
        try
        {
            long until = Environment.TickCount64 + LandWaitMaxMs;
            while (Field.InAction() && Environment.TickCount64 < until) Thread.Sleep(50);
            Thread.Sleep((int)WalkSettleMs);
        }
        finally
        {
            lock (_landLock) { jobs = new(_afterLanding); _afterLanding.Clear(); _landWaiting = false; }
        }
        bool free = Field.JokerCanMove();
        LogDebug($"[Nav] {jobs.Count} key(s) pressed in an action: {(!free ? "dropped, he is held now" : Field.InAction() ? "answered, still in it after the wait" : "answered, landed")}");
        if (!free) return;
        foreach (var job in jobs)
            if (!Flow.TryPost(job)) { Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy.")); break; }
    }
    private const long LandWaitMaxMs = 8000;   // the Grappling Hook's swing is the longest action, 6 s

    /// <summary>A list key in the MAP CURSOR's mode (the field's wait while it is open): only while the walk-map cursor itself is open.</summary>
    private static void CursorKey(string name, int vk, Action<IFlowCaller> job, bool? shift = null, bool? ctrl = null)
        => Hotkeys.Register(name, vk, () => { if (MapCursor.IsOpen && !Flow.TryPost(job)) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy.")); }, shift, mode: Hotkeys.KeyMode.Map, ctrl: ctrl);

    /// <summary>THE PLAYER ROW'S NAME (Haru, 2026-11-25: "Joker in palaces and your name otherwise, but we only use Joker when he gets this codename like the
    /// all-out attack; in the prologue it says masked boy before, in the cutscene a girl names him Joker and Joker afterwards till the end of the prologue,
    /// then we use his name"): in the prologue - his name still the placeholder - "Masked boy" until E100_002 calls him Joker, then "Joker"; after it the
    /// Metaverse's battle name (Party.BattleName: "Joker" once his codename scene has played, his name before) and his name in the real world.</summary>
    private static string PlayerRowName(Here h)
    {
        if (Native.PlayerName.Given is null or "Protagonist")
            return SequenceTracker.JokerNamed ? ModWords.Get("nav.fn.joker", "Joker") : ModWords.Get("nav.fn.masked_boy", "Masked boy");
        return (Field.IsMetaverse(h.Major) ? Native.Party.BattleName(1) : Native.Party.Name(1)) ?? ModWords.Get("nav.fn.you", "You");
    }

    /// <summary>In the map cursor the row picked: the cursor goes to it (the Player row: back on Joker, his knock).</summary>
    private static void CursorTo(Entry e, Here h)
    {
        var p = Target(e, h);
        MapCursor.JumpTo(new System.Numerics.Vector3(p.X, p.Y, p.Z), _category == Cat.Player);
    }

    /// <summary>THE ROW THE MAP CURSOR STANDS ON (Haru, 2026-11-25: "when I target something that can be pressed like door, table, hiding spot, NPC ... and I put
    /// the cursor on it and press auto walk, the auto walk should go to the prompt like you auto walked to it"): the nearest listed thing within
    /// <see cref="RowNearCm"/> of the point, on its floor - any category but Player, This room, Unexplored, the areas and the Shadows (a walk into one is a
    /// fight) - with its category and place there; null when none.</summary>
    private static (Cat Cat, int Index, Entry Row)? RowAt(Here h, System.Numerics.Vector3 p)
    {
        (Cat, int, Entry)? best = null;
        float bestD = RowNearCm;
        foreach (var cat in Order(Field.IsMetaverse(h.Major)))
        {
            if (cat is Cat.Player or Cat.Room or Cat.Unexplored or Cat.Shadows or Cat.Palace) continue;
            var list = ListFor(h, cat);
            for (int i = 0; i < list.Count; i++)
                foreach (var s in list[i].Spots)
                {
                    if (MathF.Abs(s.Y - p.Y) > ZoneHeightCm) continue;
                    float d = MathF.Sqrt((s.X - p.X) * (s.X - p.X) + (s.Z - p.Z) * (s.Z - p.Z));
                    if (d < bestD) (best, bestD) = ((cat, i, list[i]), d);
                }
        }
        return best;
    }
    private const float RowNearCm = 150f;

    // ── where the player is ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Field ids and the player's position. FAST PATH: all of it from memory, no game frame
    /// spent — valid only while the model in memory still carries the handle the game gave us.
    /// SLOW PATH (first press in a field, or after the models reloaded): the builtins, one
    /// frame each. False with the reason already spoken.
    /// </summary>
    private static bool TryLocate(IFlowCaller f, out Here here)
    {
        int pc = PlayerHandle;   // a model the umbrella swapped, followed from memory
        if (Field.TryGetCurrent(out int major, out int minor, out int div)
            && Field.TryGetPlayerPosition(pc, out float x, out float y, out float z))
        {
            here = new Here(major, minor, div, pc, x, y, z);
            return true;
        }
        return TryLocateByBuiltins(f, out here);
    }

    /// <param name="quiet">Background callers (wall sounds asking for a refresh) must not speak:
    /// during a loading screen there is no player for seconds on end, and the first version
    /// said "Player not found" over and over until the area had loaded (Haru).</param>
    private static bool TryLocateByBuiltins(IFlowCaller f, out Here here, bool quiet = false)
    {
        here = default;
        int major = f.FLD_GET_MAJOR(); Flow.Settle();
        if (major < 0) { if (!quiet) Speech.SayAsync(ModWords.Get("nav.fn.not_in_a_field", "Not in a field.")); return false; }
        int minor = f.FLD_GET_MINOR(); Flow.Settle();
        int div = f.FLD_GET_DIV_INDEX(); Flow.Settle();
        int pc = f.FLD_PC_GET_RESHND(0); Flow.Settle();
        if (pc < 0) { if (!quiet) Speech.SayAsync(ModWords.Get("nav.fn.player_not_found", "Player not found.")); return false; }
        float x = f.FLD_MODEL_GET_X_TRANSLATE(pc); Flow.Settle();
        float y = f.FLD_MODEL_GET_Y_TRANSLATE(pc); Flow.Settle();
        float z = f.FLD_MODEL_GET_Z_TRANSLATE(pc); Flow.Settle();
        _pcHandle = pc;
        here = new Here(major, minor, div, pc, x, y, z);
        return true;
    }

    private static void WhereAmI(IFlowCaller f)
    {
        // where he is and the way he faces from MEMORY (TryLocate; his model's own transform, what FLD_MODEL_GET_Y_ROTATE reads - they agreed live,
        // RE §71): the builtins took nine game frames a press, a delay Haru heard on the beach (2026-12-15). The camera's yaw stays a builtin, one
        // frame: its memory copy is fresh only while the player turns it.
        if (!TryLocate(f, out var h)) { Log("[Nav] where: no field / no player"); return; }
        float rot;
        if (Field.TryGetPlayerForward(h.Pc, out float fx, out float fz)) rot = MathF.Atan2(fx, fz) * 180f / MathF.PI;   // the builtin's yaw: + z = 0, + x = 90
        else { rot = f.FLD_MODEL_GET_Y_ROTATE(h.Pc); Flow.Settle(); }
        float camYaw = f.FLD_CAMERA_GET_YAW(); Flow.Settle();   // logged to calibrate the compass

        Log($"[Nav] where: field {h.Major}_{h.Minor} div {h.Div} | pc {h.Pc} at ({h.X:F1}, {h.Y:F1}, {h.Z:F1}) rot {rot:F1} camYaw {camYaw:F1}");
        Log($"[Nav] walls: {WallTones.LastReading}");

        // Landmarks make a mental map; coordinates do not. Name the nearest thing and nearest exit.
        Rebuild(f, h, force: false);
        // What he can walk to, by the route's walk (the scanner's own rule); with no walk map, the straight line.
        var listed = ByRoute(h, _present.ToList());
        var reachable = listed?.Where(_walk.ContainsKey).ToList();
        string Near(bool exits)
        {
            float Straight(Entry x) { var p = x.Nearest(h); return MathF.Sqrt((p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z)); }
            // a story spot is nothing to be seen there: not a landmark (the evening review, 2026-11-15)
            var e = (reachable ?? _present).Where(x => x.IsExit == exits && !x.Story).MinBy(x => reachable != null ? _walk[x] : Straight(x));
            if (e == null) return "";
            var p = Target(e, h);
            float m = (reachable != null ? _walk[e] : Straight(e)) / 100f;
            (string Name, object? Value)[] slots = { ("s1", Spoken(AsListed(h, e), h, p)), ("s2", Compass.Toward(p.X - h.X, p.Z - h.Z)),
                ("s3", ModWords.Meters(m, "F0")), ("s4", Height(h, p)) };
            return " " + (exits ? ModWords.Fill("nav.fn.nearest_exit", "Nearest exit {s1}, {s2}, {s3}{s4}.", slots)
                                : ModWords.Fill("nav.fn.near", "Near {s1}, {s2}, {s3}{s4}.", slots));
        }
        string where = FieldNames.Of(h.Major, h.Minor, h.Div) ?? ModWords.Fill("nav.fn.field", "Field {s1}, {s2}", ("s1", h.Major), ("s2", h.Minor)) + (Field.IsMetaverse(h.Major) ? ModWords.Get("nav.fn.metaverse", ", Metaverse") : "");
        // In a small room the label IS the area name — say it once.
        string label = ZoneTracker.LabelOf(h.Major, h.Minor, h.Div);
        // nor a part of the place line again: "Madarame's Palace, Central Garden. Central Garden." and "Madarame's Palace, Safe Room. Madarame's Palace." (2026-11-04)
        string street = label == "" || where.Split(", ").Contains(label) ? "" : $" {label}.";
        // The room he stands in (Haru, 2026-10-17: the room description), from his height: which level is the upper one.
        // (indoors in the real world too, 2026-10-18; only the room of THIS field — outdoors RoomGuide does not run)
        string room = RoomGuide.Current is { } rc && rc.Major == h.Major && rc.Minor == h.Minor ? " " + RoomGuide.LineFor(rc, h.X, h.Y, h.Z, full: false) : "";
        Speech.SayAsync(ModWords.Fill("nav.fn.facing_camera", "{s1}.{s2}{s3} Facing {s4}, camera {s5}.{s6}{s7}", ("s1", where), ("s2", street), ("s3", room), ("s4", Compass.Facing(rot)), ("s5", CompassWords.Name16(CompassWords.Wind16(camYaw))), ("s6", Near(false)), ("s7", Near(true))));
    }

    // ── the camera ───────────────────────────────────────────────────────────────────────

    /// <summary>
    /// ONE FRAME OF REFERENCE. The stick moves Joker relative to the camera, and every sound here
    /// is placed against the camera — so a camera that drifts turns the whole sound picture and
    /// the meaning of "forward" with it, and no mental map survives that (Haru, Shibuya). These
    /// keys put the camera on a compass point with the game's own FLD_ROT_WORLD_CAMERA and say
    /// which: Shift + I = north (map-up: forward is north, right ear is east, exactly like the
    /// map) — once just turns it, twice quickly LOCKS it there (Haru, 2026-10-19) — Shift + J / L =
    /// a quarter turn left / right, locked, Shift + K = let the camera go. A locked point is HELD —
    /// see <see cref="Camera"/> for why setting it once was not enough.
    /// Decompiled (nav_camera.out): (yaw degrees, frames), yaw 0 = +Z like FLD_CAMERA_GET_YAW,
    /// null-checked, only acts in the normal camera modes, and waits until the turn has finished.
    /// </summary>
    /// <param name="lockAs">Lock = held at the new point; Keep = a camera already locked stays locked (now at the new point),
    /// a free one stays free (a single Shift + I).</param>
    private static void TurnCamera(IFlowCaller f, int quarterTurns, CameraLock lockAs)
    {
        if (f.FLD_GET_MAJOR() < 0) { Speech.SayAsync(ModWords.Get("nav.fn.not_in_a_field", "Not in a field.")); return; }
        Flow.Settle();
        float now = f.FLD_CAMERA_GET_YAW(); Flow.Settle();

        // From the held direction if there is one (it can be any of 16 points since the player turns the camera too), else
        // from where it looks: Shift + L / J go on to the next main direction clockwise / anticlockwise, Shift + I is north.
        // while TARGETING holds the camera, the player's own hold from before it is what their keys go by (review, 2026-11-25)
        float own = Camera.OwnerHeldYaw;
        float from = float.IsNaN(own) ? now : own;
        float target = quarterTurns == 0 ? Camera.GameYawOf(0) : CompassWords.NextQuarterYaw(from, quarterTurns);
        string name = CompassWords.Name16(CompassWords.Wind16(target));

        // 0 frames = at once. An animated turn is REFUSED while a script holds the camera's lock
        // count (camWork+0x268 >= 1 lets only frames < 1 through) — that was the "asked 180, now
        // 61.2" in the log — and a blind player has no use for the sweep anyway.
        f.FLD_ROT_WORLD_CAMERA((int)MathF.Round(target), 0); Flow.Settle();
        float after = f.FLD_CAMERA_GET_YAW(); Flow.Settle();
        // a locked point is KEPT there: the game swings the camera by itself (Native\Camera.cs)
        bool locked = lockAs == CameraLock.Lock || !float.IsNaN(own);
        bool borrowed = Camera.Borrowed;
        Camera.GiveBack();                       // the player's own key: targeting's hold ends (its tick says "Target off.")
        if (locked) Camera.HoldYaw(target);
        else
        {
            if (borrowed) Camera.HoldYaw(float.NaN);   // their camera was free: free again, not left on targeting's hold
            Camera.Said(after);   // free: the game may swing it as Joker walks — said again when it does (Camera)
        }
        Log($"[Nav] camera: yaw {now:F1} -> asked {target:F0} ({name}) -> now {after:F1}{(locked ? ", locked" : "")}");
        bool took = MathF.Abs(((after - target) % 360f + 540f) % 360f - 180f) < 5f;
        Field.TryGetCamera(out int mode, out int locks);
        Log($"[Nav] camera mode {mode}, script locks {locks}");
        Speech.SayAsync(!took ? ModWords.Fill("nav.fn.camera_fixed_camera", "Camera {s1}, fixed camera.", ("s1", Compass.Facing(after)))
            : lockAs == CameraLock.Lock && quarterTurns == 0 ? ModWords.Fill("nav.fn.camera_locked", "Camera locked {s1}.", ("s1", name))
            : ModWords.Fill("nav.fn.camera", "Camera {s1}.", ("s1", name)));
    }

    internal enum CameraLock { Keep, Lock }
    private static long _northPressedAt;
    private const long DoublePressMs = 500;

    private static void ReleaseCamera(IFlowCaller f)
    {
        Camera.GiveBack();
        Camera.Hold(-1);
        Speech.SayAsync(ModWords.Get("nav.fn.camera_free", "Camera free."));
    }

    // ── the list ─────────────────────────────────────────────────────────────────────────

    // Answers from the game, kept between scans: a story flag's value, and who stands on an NPC
    // placement (its name, "" = nobody). The list is COMPOSED from these — never while waiting.
    private static readonly Dictionary<uint, bool> _flagValue = new();
    private static readonly HashSet<(int, int)> _loggedPeople = new();   // (FBN id, character) already logged
    private static readonly Dictionary<int, Field.LiveNpc> _liveNpcs = new();   // FBN id -> name id + live position, from memory (free)
    private static readonly List<Field.PartyWalker> _walkers = new();          // the friends walking with Joker the game offers its party talk at
    private static readonly Queue<uint> _toAsk = new();   // story flags still to ask the game about
    private static string _npcSignature = "";
    private static Thread? _scanPump;
    private const int AsksPerStep = 5;

    /// <summary>
    /// Make sure the list belongs to the field the player stands in. A KEY PRESS NEVER WAITS FOR
    /// THE GAME HERE. ⚠ It used to: every builtin costs one game frame, and asking all the story
    /// flags plus one FLD_NPC_GET_NAMEID per NPC placement (54 in Yongen-Jaya) inside the key
    /// press made "-" / "=" take over a second each — Haru: "buggy and heavy, more than before".
    /// Now a press only loads the files (milliseconds) and composes the list from the answers
    /// already known; the questions go to the game in the background, five at a time, only
    /// while the worker is idle, and the list is recomposed when they are all in.
    /// </summary>
    private static void Rebuild(IFlowCaller f, Here h, bool force)
    {
        var key = (h.Major, h.Minor, h.Div);
        Field.TryGetFieldEvent(out int evMajor, out int evMinor);   // a field event's own spots ride on the field's (the buffet)
        bool fresh = key != _loaded || (evMajor, evMinor) != _loadedEvent;
        // a prompt the game changed during the visit (the crossword put out on the booth seat): the list again, by the game's word now — asked at most twice a
        // second (Rebuild is posted on every poll of the wall and zone threads: review, 2026-11-04)
        long now = Environment.TickCount64;
        if (!fresh && now - _livePromptsAt >= LivePromptsEveryMs)
        {
            _livePromptsAt = now;
            if (!Field.IsMetaverse(h.Major))
            {
                if (LivePrompts() is var live && (live.Count != _livePrompts.Count || live.Any(p => !_livePrompts.TryGetValue(p.Key, out string? was) || was != p.Value)))
                    Compose(h.Major, h.Minor, h.Div);
            }
            // the game began or stopped hiding this Palace (its field script sets the label as the field loads, maybe after the list was made)
            else if (FieldNames.HidesNow(h.Major) != _composedHidden) Compose(h.Major, h.Minor, h.Div);
        }
        if (!fresh && Interlocked.Exchange(ref _recompose, 0) == 1) Compose(h.Major, h.Minor, h.Div);   // PaintingNames: a name the list did not have
        if (!fresh && !force) return;
        if (fresh)
        {
            _targets = FieldTargets.Load(h.Major, h.Minor, h.Div);
            _npcSpots = FieldTargets.LoadNpcs(h.Major, h.Minor, h.Div);
            if (evMajor > 0)
            {
                var (spots, npcs) = FieldTargets.LoadFieldEvent(evMajor, evMinor, h.Div, _targets);
                _targets.AddRange(spots);
                // the event's placement wins where both files place the same FBN id
                _npcSpots = npcs.Concat(_npcSpots.Where(n => npcs.All(e => e.FbnId != n.FbnId))).ToList();
                Log($"[Nav] field event {evMajor}_{evMinor}: {spots.Count} spots + {npcs.Count} NPC placements of its own");
            }
            // the field these targets are FIRST: Edges() below asks NoBodyStands of each action, which reads the walk map of _loaded - still the field he
            // left, it asked for that map once per action while the other threads asked for this one, and the shared map was rebuilt in turns until the
            // game froze (155_2 -> 155_3, Haru, 2026-11-14 21:03: no list for 155_3, "Busy.", the game gone)
            _loaded = key;
            _loadedEvent = (evMajor, evMinor);
            ResolveGrapples(h);
            _flagValue.Clear();
            _wherePending = null;   // a U press in the field he left is not a question about this one
            ActionEdges = new(h.Major, h.Minor, Edges());   // published whole for the map cursor's thread; again as the flags are answered (Compose: a warp's)
            _selectedKey = "";
            _selected = null;
            _gatesSeen = null;   // a load: the airlocks' first look again (a save reloaded in the same field is no change to say)
            Compose(h.Major, h.Minor, h.Div);   // unconditional spots at once; the rest as answers arrive
            // a load ends the way (the review, 2026-11-01: a guide started by itself toward a field from another play)
            if (_palaceGoal != null && SaveLoadMenu.LoadOpenings != _palaceLoads) _palaceGoal = null;
            if (_palaceGoal is { } goal) ContinuePalace(f, h, goal);
        }

        _toAsk.Clear();
        foreach (uint flag in _targets.SelectMany(t => t.Flags).Where(FieldTargets.IsUsed).Distinct()) _toAsk.Enqueue(flag);
        if (_scanPump == null)
        {
            // (the story-flag questions wait while the game holds Joker — no builtin beside an event's script, §73e)
            // every iteration guarded: an exception escaping a thread ends the game (full review, 2026-10-26)
            _scanPump = new Thread(() =>
            {
                bool wasFree = true, heldByLever = false;
                long leverUpAt = long.MinValue / 2;
                (int, int, int) heldIn = (-1, -1, -1);
                while (true)
                {
                    Thread.Sleep(60);
                    try
                    {
                        bool free = Field.JokerCanMove();
                        // THE GAME LET HIM GO AGAIN IN THE SAME FIELD (a prompt's script, a talk, a scene, a menu): the list's story flags are asked once
                        // more - 156_5's levers turn its airlocks on and off by their hits' own flags, and the list kept the old ones until a category
                        // key (the night of 2026-11-15). A hold that ends in another field is a load: its fresh list asks them anyway.
                        long now = Environment.TickCount64;
                        if (!free && wasFree)
                        {
                            heldIn = Field.TryGetCurrent(out int hm, out int hn, out int hd) ? (hm, hn, hd) : (-1, -1, -1);
                            heldByLever = now - leverUpAt < LeverHoldMs;   // the hold a pull starts: its prompt was up a moment ago
                        }
                        if (free && !wasFree && heldIn.Item1 >= 0 && Field.TryGetCurrent(out int fm, out int fn, out int fd) && (fm, fn, fd) == heldIn)
                        {
                            if (heldByLever && _reachBefore != null && _reachField == heldIn)
                            {
                                Volatile.Write(ref _reachCheck, 1);
                                Flow.TryPostQuiet(PullEnded);   // at once (quiet: no "scripts not ready" out of nowhere); else at the re-ask's end (ScanStep)
                            }
                            Volatile.Write(ref _askAgain, 1);
                        }
                        wasFree = free;
                        // a Pull Lever prompt up, Joker free: what he can reach now (NoteReach), once per showing of the prompt
                        bool leverUp = free && CheckPrompt.Current == (LeverPromptKind, PullLeverAction);
                        if (leverUp) leverUpAt = now;
                        if (!leverUp) Volatile.Write(ref _reachPosted, 0);
                        else if (Volatile.Read(ref _reachCheck) == 0 && Interlocked.Exchange(ref _reachPosted, 1) == 0 && !Flow.TryPostIfIdle(NoteReach))
                            Volatile.Write(ref _reachPosted, 0);   // the worker was busy: again next tick
                        if (free && Volatile.Read(ref _askAgain) == 1) Flow.TryPostIfIdle(AskAgain);
                        // a switch area's airlocks, whatever turned them (a lever, or the way past one: Haru, 2026-12-06)
                        if (free && _switchArea && _toAsk.Count == 0 && now - _gateWatchAt >= GateWatchMs) { _gateWatchAt = now; Flow.TryPostIfIdle(GateWatch); }
                        if (_toAsk.Count > 0 && free) Flow.TryPostIfIdle(ScanStep);
                    }
                    catch (Exception ex) { LogError($"[NavScan] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
                }
            })
            { IsBackground = true, Name = "P5RAccess.NavScan" };
            _scanPump.Start();
        }
    }

    private static int _askAgain;

    /// <summary>Every story flag of the list asked again (on the Flow worker, as <see cref="Rebuild"/> and <see cref="ScanStep"/> use the queue): the old
    /// answers stand until the new ones are in, then the list is composed again (ScanStep's end) - a row whose hit the game turned off goes, one it
    /// turned on comes.</summary>
    private static void AskAgain(IFlowCaller f)
    {
        Volatile.Write(ref _askAgain, 0);
        if (_toAsk.Count > 0 || !Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _loaded) return;
        foreach (uint flag in _targets.SelectMany(t => t.Flags).Where(FieldTargets.IsUsed).Distinct()) _toAsk.Enqueue(flag);
        if (_toAsk.Count == 0) SayReachChange(f);   // no flag to wait for: the list is as it is
    }

    /// <summary>
    /// THE WAY A LEVER CHANGED (Haru's yes, 2026-11-15: "The bars moved. You can reach now: Pull Lever, north east, 8 meters" - the sighted player's
    /// look at what opened; Kamoshida's dining room, whose levers swap two sets of bars). While a Pull Lever prompt is up and Joker is free, what he can
    /// reach is noted (<see cref="NoteReach"/>); when the game lets him go again in the same field with its moving parts in another pose and the
    /// list's flags answered again, the rows he can reach now and could not before are said, the nearest three by name. "The way changed", not "the
    /// bars": a lever can move other parts (151_13's gears). Queued, after the game's own lines.
    /// </summary>
    private static void NoteReach(IFlowCaller f)
    {
        if (Volatile.Read(ref _reachCheck) == 1) { Volatile.Write(ref _reachPosted, 0); return; }   // the last pull's line first: noted again after it
        if (!Field.JokerCanMove() || !TryLocate(f, out var h) || !Field.IsMetaverse(h.Major)) return;
        // the list whole first: rows whose flags are still unanswered (the first seconds after a load) would come back as "you can reach now"
        if (_toAsk.Count > 0) { Volatile.Write(ref _reachPosted, 0); return; }
        if ((h.Major, h.Minor, h.Div) != _loaded || MapFor(h) == null) return;
        string poses = WalkMap.LivePoses.Key;   // before the routes: bars that start moving meanwhile are then a change, not the snapshot's pose
        _reachBefore = Reachable(h, null).Select(r => r.Key).ToHashSet();
        (_reachField, _reachPoses) = ((h.Major, h.Minor, h.Div), poses);
        RestoreList(h);
    }

    /// <summary>A pull's hold over: the list's flags read straight from memory (<see cref="Native.GameFlags"/>, a free read - the same bits
    /// BIT_CHK answers, one game frame each, which kept the line 1 - 2 s behind Joker's release: Haru, 2026-11-15, "the time to say the route
    /// change is long"), the list composed, the line said. The BIT_CHK re-ask still follows (AskAgain) and stands for the list.</summary>
    private static void PullEnded(IFlowCaller f)
    {
        if (Volatile.Read(ref _reachCheck) == 0 || !Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _loaded) return;
        foreach (uint flag in _targets.SelectMany(t => t.Flags).Where(FieldTargets.IsUsed).Distinct())
            if (Native.GameFlags.IsSet(flag) is bool set) _flagValue[flag] = set;
        Compose(major, minor, div);
        SayReachChange(f, lookAgain: true);
    }

    /// <param name="lookAgain">The first look, at Joker's release: nothing moved yet keeps the note for the re-ask's end (a lever whose parts move
    /// after the release - the moving parts are polled every 300 ms; the review, 2026-11-15).</param>
    private static void SayReachChange(IFlowCaller f, bool lookAgain = false)
    {
        if (Interlocked.Exchange(ref _reachCheck, 0) == 0 || _reachBefore is not { } before) return;
        long started = Environment.TickCount64;
        if (!Field.JokerCanMove() || !TryLocate(f, out var h) || (h.Major, h.Minor, h.Div) != _reachField || MapFor(h) == null) { _reachBefore = null; return; }
        if (WalkMap.LivePoses.Key == _reachPoses)   // nothing moved: a Shadow called in, a talk
        {
            if (lookAgain) Volatile.Write(ref _reachCheck, 1);
            else _reachBefore = null;
            return;
        }
        _reachBefore = null;
        var opened = Reachable(h, before).Where(r => !before.Contains(r.Key)).ToList();
        RestoreList(h);
        string line = opened.Count == 0 ? ModWords.Get("nav.fn.the_way_changed_nothing", "The way changed. Nothing new to reach.")
            : ModWords.Fill("nav.fn.the_way_changed_you", "The way changed. You can reach now: {s1}", ("s1", string.Join("; ", opened.Take(ReachNamed).Select(r => r.Words))))
              + (opened.Count > ReachNamed ? ModWords.Fill("nav.fn.and_more", "; and {s1} more.", ("s1", opened.Count - ReachNamed)) : ".");
        Speech.SayEventAsync(line);
        Log($"[Nav] the way changed ({_reachPoses} -> {WalkMap.LivePoses.Key}): {opened.Count} newly reachable, {Environment.TickCount64 - started} ms");
    }

    /// <summary>Every row of the categories a lever can open the way to that Joker can walk to now (a route, or one through climbs and jumps), by
    /// key: the LEVERS first - the puzzle's next step (the first live line named three stairs behind the opened bars and left the two levers in
    /// "7 more", 2026-11-15) - then doors and exits, then the rest, each nearest by the route first. Words ("Pull Lever 3, north, 8 meters") only for a row
    /// <paramref name="before"/> lacks, the first <see cref="ReachNamed"/> of them: each costs a route (Describe), measured while its own
    /// category's route state is up.</summary>
    private static List<(string Key, float Walk, string Words)> Reachable(Here h, HashSet<string>? before)
    {
        var rows = new Dictionary<string, (float Walk, Cat Cat, Entry E)>();
        foreach (var cat in ReachCats)
            foreach (var e in ListFor(h, cat))
                if (_walk.TryGetValue(e, out float walk) && !rows.ContainsKey(KeyOf(e))) rows[KeyOf(e)] = (walk, cat, e);
        // ... then the doors and exits, the way on: the last lever opened the whole room and the line named three climbs, the way out in "33 more"
        var sorted = rows.OrderBy(r => r.Value.E.Lever ? 0 : r.Value.Cat is Cat.Doors or Cat.Exits ? 1 : 2).ThenBy(r => r.Value.Walk).ToList();
        var words = new Dictionary<string, string>();
        if (before != null)
            foreach (var cat in sorted.Where(r => !before.Contains(r.Key)).Take(ReachNamed).Select(r => r.Value.Cat).Distinct().ToList())
            {
                var list = ListFor(h, cat);   // this category's routes up again for its rows' words
                foreach (var e in list)
                    if (sorted.Where(r => !before.Contains(r.Key)).Take(ReachNamed).Any(r => r.Key == KeyOf(e) && r.Value.Cat == cat))
                        words[KeyOf(e)] = Describe(e, h, -1, 0);
            }
        return sorted.Select(r => (r.Key, r.Value.Walk, words.TryGetValue(r.Key, out var w) ? w : "")).ToList();
    }

    /// <summary>The scanner's route state (<see cref="_walk"/> …) for the category the player is in again, after <see cref="Reachable"/> walked the others.</summary>
    private static void RestoreList(Here h) => ListFor(h, Current(Field.IsMetaverse(h.Major)));

    private static readonly Cat[] ReachCats = { Cat.Puzzle, Cat.Actions, Cat.Stairs, Cat.Treasures, Cat.Doors, Cat.Exits, Cat.Interactables };
    private const int ReachNamed = 3;
    private const int LeverPromptKind = 4;   // CheckPrompt's kind for a Palace action's prompt ("Pull Lever" = kind 4, id 15)
    private const long LeverHoldMs = 1500;   // a hold that starts this soon after a Pull Lever prompt was up is its pull
    private static HashSet<string>? _reachBefore;
    private static (int, int, int) _reachField = (-1, -1, -1);
    private static string _reachPoses = "";
    private static int _reachPosted, _reachCheck;

    /// <summary>A few story flags asked of the game (BIT_CHK never waits), then yield.</summary>
    private static void ScanStep(IFlowCaller f)
    {
        if (_toAsk.Count == 0) return;
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _loaded) { _toAsk.Clear(); return; }

        for (int i = 0; i < AsksPerStep && _toAsk.TryDequeue(out uint flag); i++)
        {
            _flagValue[flag] = f.BIT_CHK(unchecked((int)flag)) != 0;
            Flow.Settle();
        }
        if (_toAsk.Count == 0)
        {
            Compose(major, minor, div);
            SayReachChange(f);   // a lever's pull: the list is whole again (does nothing unless a hold after a Pull Lever prompt armed it)
            // the U press that came before the list was whole — if it is still his question: the same field, a moment ago (a press just before a scene
            // answered after it, seconds later, was nobody's: the review, 2026-11-11)
            if (_wherePending == (major, minor, div) && Environment.TickCount64 - _wherePendingAt < WherePendingMs) WhereNext(f);
            else if (_wherePending != null) Log($"[Where] a U press waited {(Environment.TickCount64 - _wherePendingAt) / 1000.0:F1} s for the list's flags: dropped");
            _wherePending = null;
        }
    }
    private static (int, int, int)? _wherePending;
    private static long _wherePendingAt;
    private const long WherePendingMs = 5000;

    /// <summary>
    /// WHO IS HERE NOW — a free memory read of the game's live NPC array (Field.TryGetLiveNpcs),
    /// matched to the placements on file by FBN id for the position. Verified 2026-09-19 against
    /// FLD_NPC_GET_NAMEID: 0 disagreements over 54 placements in Yongen-Jaya and 29 in Leblanc, so
    /// the builtin (one game frame per placement — the list sat empty for seconds) is gone.
    /// NPCs SPAWN A FEW SECONDS AFTER AN AREA LOADS (Leblanc read 0, then 2 six seconds later), so
    /// this is re-read on every list key, not once per area.
    /// </summary>
    private static void AddLiveNpcs()
    {
        _present.RemoveAll(e => e.IsNpc);
        // a failed live read lists no live person, but the TALK spots below still (review minor, 10-27)
        if (!Field.TryGetLiveNpcs(_liveNpcs)) _liveNpcs.Clear();
        var pairs = new Dictionary<(int, string), List<Entry>>();   // a conversation (type 9): ONE entry for its people
        foreach (var spot in _npcSpots)
        {
            if (!_liveNpcs.TryGetValue(spot.FbnId, out var live)) continue;
            // a Mementos rest area keeps the whole party as NPCs and shows one: four "Ryuji" were listed where Haru met only
            // him (2026-10-23) — there, only the ones the game SHOWS
            if (WalkMap.IsAssembled(_loaded.major) && !live.Shown) continue;
            // one the game HIDES is nobody there: Hawaii's beach places Ann, Makoto and the Well-Behaved Girl hidden, with no talk script - the list named
            // all three and the walk to Ann found nobody (Haru, 2026-12-15). Was the bandit's rule only (GivenName).
            if (live.Hidden) continue;
            string name = ListedNpcName(live);
            if (name == "") continue;
            // The live model's position when it can be read; the file's placement only as a fallback.
            var at = PlaceOf(live, (spot.X, spot.Y, spot.Z));
            if (MathF.Abs(at.X - spot.X) + MathF.Abs(at.Z - spot.Z) > 300f)
                LogDebug($"[Nav] npc '{name}' is at ({at.X:F0}, {at.Z:F0}), placement says ({spot.X:F0}, {spot.Z:F0})");
            // a NAMED pair too: the investigation's "Female First-Year Duo" (FBN 836 / 837, type 9, group 836) was listed twice,
            // 0.8 m apart (Haru's play, 2026-10-27) — one entry per pair and name. A group is not always ONE conversation: the
            // field tables give two of Yongen-Jaya's pairs group 0 (FNT006_001: FBN 11 / 12 and 37 / 38) and up to 6 people one
            // group — so a person joins an entry of their group and name only within PairNearCm of it (review, 2026-10-28)
            if ((live.Listen || live.Type == Field.ListenType) && live.Group >= 0)
            {
                bool Near((float X, float Y, float Z) p) => (p.X - at.X) * (p.X - at.X) + (p.Z - at.Z) * (p.Z - at.Z) < PairNearCm * PairNearCm;
                if (!pairs.TryGetValue((live.Group, name), out var same)) pairs[(live.Group, name)] = same = new();
                if (same.FirstOrDefault(e => e.Spots.Any(Near)) is { } pair) { pair.Spots.Add(at); continue; }
                // heard: the flag the pair's conversation sets (Claude's idea, Haru 2026-10-28: yes) — on the nameless ones
                bool heard = name == ListenName && live.HeardFlag > 0 && GameFlags.IsSet((uint)live.HeardFlag) == true;
                var entry = new Entry(name, false, new() { at }, IsNpc: true, NpcId: spot.FbnId, Heard: heard, Character: live.Character, Outfit: live.Outfit);
                same.Add(entry);
                _present.Add(entry);
                continue;
            }
            if (GivenName(live) != null)
            {
                // his two SIDES while he stands at a stop (Haru, 2026-11-14: "the game want me to go from a side but the mod make a strate route to it"): one row a trigger line
                if (ChaseSides(live) is { } sides)
                {
                    foreach (var side in sides)
                        _present.Add(new Entry(ModWords.Fill("nav.fn.from_side", "{s1} from the {s2}", ("s1", NavNames.Say(name)), ("s2", side.Word)), false,
                                               new() { side.Spot }, IsNpc: true, NpcId: spot.FbnId, Runner: true,
                                               WalkInHit: side.Hit, AvoidHit: side.Other));
                    continue;
                }
                _present.Add(new Entry(name, false, new() { at }, IsNpc: true, NpcId: spot.FbnId, Runner: true, Character: live.Character, Outfit: live.Outfit));
                continue;
            }
            _present.Add(new Entry(name, false, new() { at }, IsNpc: true, NpcId: spot.FbnId, Character: live.Character, Outfit: live.Outfit));
            if (live.Character > 0 && _loggedPeople.Add((spot.FbnId, live.Character)))
                LogDebug($"[Nav] person '{name}' (FBN {spot.FbnId}) is drawn as character {live.Character}, model {live.Outfit:000}");
        }
        // the TALK spots (a person's prompt, sub-type 10) — but not one the live people already hold: the safe room's "Talk,
        // Morgana" spot stands beside Morgana herself (2026-10-27)
        foreach (var t in _talk)
        {
            string name = CleanNpcName(t.Name);
            if (name == "") continue;
            bool Near((float X, float Y, float Z) p) => (p.X - t.X) * (p.X - t.X) + (p.Z - t.Z) * (p.Z - t.Z) < TalkNearCm * TalkNearCm;
            if (_present.Any(e => e.IsNpc && e.NpcId >= 0 && e.Name == name && e.Spots.Any(Near))) continue;
            if (_present.FirstOrDefault(e => e.IsNpc && e.NpcId < 0 && e.Name == name && e.Spots.Any(Near)) is { } same) same.Spots.Add((t.X, t.Y, t.Z));
            else
            {
                // who stands at the spot: the character model nearest it (Sojiro behind Leblanc's counter is no live NPC; RE §142)
                int character = ModelTable.NearestCharacter(t.X, t.Z, TalkNearCm, out int outfit);
                _present.Add(new Entry(name, false, new() { (t.X, t.Y, t.Z) }, IsNpc: true, Character: character, Outfit: outfit));
                if (character > 0 && _loggedPeople.Add((-1 - (int)t.X, character)))
                    LogDebug($"[Nav] person '{name}' (talk spot) is drawn as character {character}");
            }
        }
        // the FRIENDS walking with Joker (Hawaii's Ryuji and Yusuke): party models, in no people list - named only where the game offers its party
        // talk (Haru, 2026-12-15: "only if they have talk prompt"; never in a Palace), by the name their prompt carries, at their live place; one
        // row a friend, kept selected as they follow him (Runner's key)
        if (Field.TryGetPartyWalkers(_walkers))
            foreach (var w in _walkers)
            {
                string name = CleanNpcName(CheckPrompt.NameOf(Native.PartyTalk.PromptKind, w.NameId));
                bool Near((float X, float Y, float Z) p) => (p.X - w.X) * (p.X - w.X) + (p.Z - w.Z) * (p.Z - w.Z) < TalkNearCm * TalkNearCm;
                if (name == "" || _present.Any(e => e.IsNpc && e.Name == name && e.Spots.Any(Near))) continue;
                _present.Add(new Entry(name, false, new() { (w.X, w.Y, w.Z) }, IsNpc: true, NpcId: WalkerId - w.Slot, Runner: true, Walker: true,
                                       Character: w.Character, Outfit: w.Outfit));
            }
        _npcSignature = string.Join(",", _present.Where(e => e.IsNpc).Select(e => e.Name));
        // the people as the list places them (the live read, else the placement on file), for the walk's person in the way (StickWalker): published whole
        // - not a chased person's SIDE rows: a trigger line's middle, nobody stands there (the review, 2026-11-15: a replan kept off a phantom)
        // - nor a friend walking with him: they trail him and stand in nobody's way; published apart, for the walk that goes to one (its person)
        People = _present.Where(e => e.IsNpc && !(e.Runner && e.WalkInHit >= 0) && !e.Walker)
            .SelectMany(e => e.Spots.Select(s => (new System.Numerics.Vector2(s.X, s.Z), e.Name))).ToList();
        Walkers = _present.Where(e => e.Walker).Select(e => (new System.Numerics.Vector2(e.Spots[0].X, e.Spots[0].Z), e.Name)).ToList();
    }

    /// <summary>The friends walking with Joker the list holds (<see cref="Field.TryGetPartyWalkers"/>), where it last read them, with the list's name:
    /// a walk's person (StickWalker), never one in its way.</summary>
    internal static volatile IReadOnlyList<(System.Numerics.Vector2 At, string Name)> Walkers = Array.Empty<(System.Numerics.Vector2, string)>();

    /// <summary>A walking friend's row id (<see cref="Entry.NpcId"/>): below every placement's and the talk spots' -1, one a party slot.</summary>
    private const int WalkerId = -100;
    private const int WalkerSoundKey = 1 << 20;   // a walking friend's target-sound key, past every FBN id

    /// <summary>The people the list holds now, each where it places them (the live read, else the placement on file - Sojiro's live read has none),
    /// with the list's name. Published whole on each list build; read by the walk on its own thread.</summary>
    internal static volatile IReadOnlyList<(System.Numerics.Vector2 At, string Name)> People = Array.Empty<(System.Numerics.Vector2, string)>();

    // The PARTY following Joker in a Palace was listed as N P Cs from the model registry (2026-09-28) and taken out the same
    // day (Haru: "remove the teammates that are following you from the pathfinder … I think we're hunting the wrong thing")
    // — RE_FINDINGS §57f keeps how to read them (32 buckets at 0x1429048C0, kind 2, character id = bits 20..31). Since 2026-12-15 the
    // friends walking with him are listed again where the game offers its PARTY TALK only (Native.PartyTalk: never in the Metaverse).

    /// <summary>Bring the NPC entries up to date before a list key answers (free).</summary>
    private static void RefreshNpcs(Here h)
    {
        if ((h.Major, h.Minor, h.Div) != _loaded) return;
        string before = _npcSignature;
        AddLiveNpcs();
        if (_npcSignature == before) return;
        Publish(h.Major, h.Minor, h.Div);
        Log($"[Nav] NPCs now: {(_npcSignature == "" ? "none" : _npcSignature)}");
    }

    // the NPC table's placeholder row 0 ("TEMP", "人物名(仮)" ...) is blanked as the table loads, in every language (FieldTargets.Names)
    private static string CleanNpcName(string name) => IsRealName(name) ? name : "";

    /// <summary>A live person's name as the N P Cs list shows it ("" = not listed) — the list's and the people sounds' (SpotSounds)
    /// one rule: their own name, else <see cref="ListenName"/> for a pair to overhear while the game offers its prompt, which
    /// names nobody (Haru, 2026-10-27: "the listening places aren't appearing in the pathfinder … these gave hints").</summary>
    internal static string ListedNpcName(Field.LiveNpc live)
        => CleanNpcName(FieldTargets.NpcName(live.NameId)) is { Length: > 0 } name ? name
         : GivenName(live) is { } given ? given
         : live.Listen && live.Prompts ? ListenName : "";

    /// <summary>A person the story has you go after whom the game names nowhere — the ONLY names the mod gives, each by the field and the id its
    /// scripts find the person by (the table row's + 0x02, <see cref="Field.LiveNpc.ResId"/>). Futaba's bandit (155_13; FINI / FNPC
    /// FLD_NPCID_SEARCH_RESHND2(8687), the developers' D155_07_THIEF): name id 0, his lines "???", the goal "Catch the bandit" — Haru,
    /// 2026-11-14: "the bandit now doesn't appear either in the pathfinder or have a route"; "Bandit" was Haru's pick. Only while the
    /// game shows him (hidden before the meeting and after the fight) and where his own model's place is read (<see cref="Field.LiveNpc.Model"/>:
    /// he has none at entry + 0x20, and his file placement is the first node of his run). Everyone else is read as before (Haru: "so far
    /// everything about the NPCs was great so we only have this odd case to fix").</summary>
    internal static string? GivenName(Field.LiveNpc live)
        => live.Model != null && !live.Hidden && live.ResId >= 0 && Field.TryGetCurrent(out int major, out int minor, out _)
           && GivenNames.TryGetValue((major, minor, live.ResId), out string? name) ? name : null;

    /// <summary>Where a listed person stands: a given-name person's own model (<see cref="GivenName"/>), else the live read, else the file's placement.</summary>
    internal static (float X, float Y, float Z) PlaceOf(Field.LiveNpc live, (float X, float Y, float Z) placement)
        => GivenName(live) != null && live.Model is { } own ? own : live.HasPosition ? (live.X, live.Y, live.Z) : live.Model ?? placement;

    /// <summary>THE CHASED ONE'S TWO SIDES (Haru, 2026-11-14: "Two side rows"): standing at a stop of his run, the walk-in lines the game's script ties to that
    /// stop (navmesh\chase_points.txt, database\tools\chase_points.py: each acts only at its stop and sends him on, away from the side Joker came from;
    /// RE_FINDINGS §128) - each a row "Bandit from the north" whose route ends in that line and never crosses the other (<see cref="AvoidOf"/>). Which
    /// side corners him is the game's puzzle: no word of it. Null while he runs, or when a line's live record is not read.</summary>
    private static List<(string Word, (float X, float Y, float Z) Spot, int Hit, int Other)>? ChaseSides(Field.LiveNpc live)
    {
        if (live.Model is not { } at || !Field.TryGetCurrent(out int major, out int minor, out int div)) return null;
        var here = ChasePoints().Where(c => (c.Major, c.Minor, c.Div, c.Res) == (major, minor, div, live.ResId)
                                            && MathF.Abs(c.Stop.X - at.X) < StopNearCm && MathF.Abs(c.Stop.Z - at.Z) < StopNearCm && MathF.Abs(c.Stop.Y - at.Y) < StopLevelCm).ToList();
        if (here.Count != 2) return null;
        var sides = new List<(string, (float, float, float), int, int)>();
        for (int k = 0; k < 2; k++)
        {
            if (!Native.HitRecords.TryLive(here[k].Hit, out var zone, out float y) || !zone.HasArea) return null;
            sides.Add((Compass.Toward(zone.Centre.X - at.X, zone.Centre.Y - at.Z), (zone.Centre.X, y, zone.Centre.Y), here[k].Hit, here[1 - k].Hit));
        }
        return sides;
    }
    private const float StopNearCm = 150f, StopLevelCm = 300f;

    /// <summary>Ground a side's route never crosses: the other side's trigger line and <see cref="AvoidMarginCm"/> round it (his body passes beside his centre).
    /// Null for any other row.</summary>
    private static Func<float, float, bool>? AvoidOf(Entry e)
    {
        if (e.AvoidHit < 0 || !Native.HitRecords.TryLive(e.AvoidHit, out var zone, out _) || !zone.HasArea) return null;
        const float m = AvoidMarginCm;
        return (x, z) => zone.Reaches(x, z) || zone.Reaches(x + m, z) || zone.Reaches(x - m, z) || zone.Reaches(x, z + m) || zone.Reaches(x, z - m);
    }
    private const float AvoidMarginCm = 60f;

    private static List<(int Major, int Minor, int Div, int Hit, int Res, System.Numerics.Vector3 Stop)>? _chasePoints;

    private static List<(int Major, int Minor, int Div, int Hit, int Res, System.Numerics.Vector3 Stop)> ChasePoints()
    {
        if (_chasePoints != null) return _chasePoints;
        var rows = new List<(int, int, int, int, int, System.Numerics.Vector3)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "chase_points.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (line.StartsWith('#') || f.Length < 7 || f[0].Length != 11) continue;
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    rows.Add((int.Parse(f[0][1..4]), int.Parse(f[0][5..8]), int.Parse(f[0][9..11]), int.Parse(f[1]), int.Parse(f[2]),
                              new(float.Parse(f[4], inv), float.Parse(f[5], inv), float.Parse(f[6], inv))));
                }
        }
        catch (Exception ex) { LogError($"[Chase] chase_points.txt: {ex.Message}"); }
        return _chasePoints = rows;
    }

    private static readonly Dictionary<(int Major, int Minor, int ResId), string> GivenNames = new()
    {
        [(155, 13, 8687)] = "Bandit",
    };

    /// <summary>The game's own word on a pair's prompt (CheckPrompt kind 7).</summary>
    internal const string ListenName = "Listen";

    private const int PrologueCasino = 150, PrologueMainFloor = 2;   // F150_002: the prologue's casino floor

    /// <summary>Build the list from what is known. A spot whose flag has not been answered yet is
    /// left OUT (silence beats a spoiler); it appears when the answer arrives.</summary>
    private static void Compose(int major, int minor, int div)
    {
        ComposeSwitchArea(major);
        _present.Clear();
        _talk.Clear();
        _livePrompts = LivePrompts();
        _composedHidden = Field.IsMetaverse(major) && FieldNames.HidesNow(major);
        var hiddenPrompts = _composedHidden ? Native.HitRecords.Prompts() : null;
        PlaceDoorsLive(major);
        foreach (var t in _targets)
        {
            bool known = t.Flags.Where(FieldTargets.IsUsed).All(_flagValue.ContainsKey);
            // a named check of prompt kind 2, or 3: six hits in every Palace, among them 156_11's boss-lift "Lift Switch" (its hit runs D156_BOSS_EV_START), listed
            // nowhere while only kind 2 passed (Haru, 2026-11-26: "this exit isn't listed at all"); its two Elevators passed only as exits
            // a way into another field the game HIDES is named its hidden word ("???", "？？？"): a way on still, listed so (it fell out of Exits as a
            // letterless name - the walk-ins of Maruki's October visit, Kamoshida's first, Shujin's 002_002; 2026-12-14)
            bool named = IsRealName(t.Name) || t.LeadsTo != null && HiddenNames.IsHidden(t.Name);
            if (!known || !IsPresent(t, _flagValue) || !named || !(t.IsExit || t.PromptType is 2 or 3 || t.Warp != null || t.StorySpot)) continue;
            // THE PROLOGUE'S CASINO, its main floor (150_2; field 150 is the prologue's alone, Sae's Palace is 157): its way on is the walk-in into the
            // Staff-Only Area, and its three balcony doors are the room models' own, with no script of the run - listed, they only mislead a new player
            // (Haru, 2026-12-14: "making the doors not appearing will be cleaner since the exit is the only way"). The staff area's door (150_3) stays.
            if (t.IsDoor && major == PrologueCasino && minor == PrologueMainFloor) continue;
            if (NoBodyStands(t)) continue;
            if (t.IsTalk) _talk.Add(t);
            else AddSpot(t, hiddenPrompts != null && t.NamedByPlace ? HiddenName(t, major, hiddenPrompts)
                : _livePrompts.TryGetValue(t.Index, out string? live) && t.FieldHit ? live : SpotName(t));
        }
        AddLiveNpcs();

        Publish(major, minor, div);
        // a warp's step waits for its hit's flags, as its row: the map cursor's edges follow the list
        if (_targets.Any(t => t.Warp != null)) ActionEdges = new(major, minor, Edges());
        if (_toAsk.Count == 0)
            Log($"[Nav] field {major}_{minor} div {div}: {_targets.Count} spots + {_npcSpots.Count} NPC placements on file -> {_present.Count(e => !e.IsNpc)} places, {_present.Count(e => e.IsNpc)} NPCs listed"
                + (_targets.Any(t => t.Warp != null) ? $"; moves inside the field: " + string.Join(", ", WarpEdges().Select(w => $"{w.Name} (hit {w.Hit}) -> ({w.To.X:F0}, {w.To.Y:F0}, {w.To.Z:F0})")) : ""));
    }

    /// <summary>The list as it stands, whole, for the other threads — Complete once every story flag it waits for is answered
    /// (a room's line counted "2 things" on arrival in Leblanc's attic, where-am-I 9 a moment later: 2026-10-19).</summary>
    private static void Publish(int major, int minor, int div)
        => Places = new PlaceSet(major, minor, div,
            _present.SelectMany((e, i) => e.Spots.Select(p => new Place(e.Name, e.IsExit || e.IsPlace, p.X, p.Y, p.Z, e.IsDoor, e.Facing.X, e.Facing.Z, e.IsAction, e.IsNpc, i, e.Pair))).ToArray(),
            _targets.SelectMany(t => t.Flags).Where(FieldTargets.IsUsed).All(_flagValue.ContainsKey));

    /// <summary>THE GAME'S OWN WORD FOR A SPOT NOW, in the real world: the prompt it has set on the spot's live hit record (Native.HitRecords.Prompts), where that
    /// differs from the file's — Leblanc's booth seat offers "Study" in the evening and "Crossword Puzzle" once the puzzle is out, its coffee siphon "Brew
    /// Coffee"; the list said "Booth Seat" and the crossword was nowhere (Haru, 2026-11-04: "these intraks that are inside something else are not reading
    /// right"). By the field hit's index; a Palace keeps its own names (Exit, Door, the safe room's: their rules are FieldTargets').</summary>
    private static Dictionary<int, string> LivePrompts()
    {
        var names = new Dictionary<int, string>();
        if (Field.IsMetaverse(_loaded.major)) return names;
        var prompts = Native.HitRecords.Prompts();   // one read of each list for every spot
        var renamed = new List<FieldTarget>();
        foreach (var t in _targets)
            if (t.FieldHit && !t.IsTalk && !t.IsExit && !t.IsDoor && prompts.TryGetValue(t.Index, out var p)
                && FieldTargets.PromptName(p.Sub, p.TextId, false) is { } live && live != t.Name && IsRealName(live))
            {
                names[t.Index] = live;
                if (p.Sub == 0 && !t.IsAction && t.TextId > 0) renamed.Add(t);
            }
        // ONE OBJECT, TWO ZONES: the attic's desk is hits 5 and 19 (1.4 m apart, the same file name "Work Desk", the same script: proc 16
        // Main_MyDesk_HitEx calls MAIN_MY_Desk), and on the first day the game renames only hit 5 - to "Cluttered Work Desk" (live (0, 26);
        // hit 19 kept (0, 22)): the scanner listed both (a player's report, 2026-11-27: "two scannable objects for the desk"). A twin left
        // with its file name takes the object's NEW NAME (a check name, sub 0: never an offered action such as Leblanc's "Study") and merges.
        foreach (var t in renamed)
            foreach (var u in _targets)
                if (u != t && u.FieldHit && !u.IsTalk && !u.IsExit && !u.IsDoor && !u.IsAction && !names.ContainsKey(u.Index) && u.TextId == t.TextId
                    && (u.X - t.X) * (u.X - t.X) + (u.Z - t.Z) * (u.Z - t.Z) < MergeRadius * MergeRadius)
                    names[u.Index] = names[t.Index];
        return names;
    }
    private static Dictionary<int, string> _livePrompts = new();
    private static bool _composedHidden;   // the list was made while the game hid this Palace (FieldNames.HidesNow)

    /// <summary>
    /// A spot named from the place table while the GAME HIDES this Palace (<see cref="FieldNames.HidesNow"/>: Maruki's on its October visit, Kamoshida's
    /// castle on the first): a move prompt by the game's LIVE prompt - 162_1's script renames its exit FLD_HIT_SET_TYPE(0, 11, 250) "???", or 441 "???
    /// Entrance Hall" - a walk-in or a door into another field of it by FieldNames' hidden word; a way out of the Palace keeps its name. The mod said
    /// "Exits, Laboratory Entrance Hall" there (a player's report, 2026-11-28). "???" when the live prompt is not read: silence beats a wrong name.
    /// </summary>
    private static string HiddenName(FieldTarget t, int major, Dictionary<int, (int Sub, int TextId)> prompts)
    {
        if (t.LeadsTo is { } to)
            return to.Major != major ? t.Name : (t.IsDoor ? FieldTargets.DoorTo : "") + (FieldNames.PlaceOf(to.Major, to.Minor, to.Div) ?? FieldNames.HiddenWord);
        return t.FieldHit && prompts.TryGetValue(t.Index, out var p) && p.Sub == FieldTargets.SubTypePlace && FieldNames.DrawnPlace(p.TextId) is { } shown
            ? shown : FieldNames.HiddenWord;
    }
    private static long _livePromptsAt;
    private const long LivePromptsEveryMs = 500;

    /// <summary>A DOOR THE GAME MOVES: Kaneshiro's vault doors ride its rotating rings (154_5's "Dummy04" / "Dummy05", ids 3205 / 3206), so the file's place —
    /// where the room lays them out — was 20 m off and a floor above; the scanner said "Door to Vault: 1F, no walking route" with Haru standing at it,
    /// the game's "Open Vault" up (2026-11-11). Where the game's live door list has the door (Native.DoorModels, by its id's low 12 bits, one match only)
    /// more than a meter from the file's place, it is listed there; its facing is then unknown. Asked at every list build: a ring that turns moves them.</summary>
    private static void PlaceDoorsLive(int major)
    {
        _movedDoors.Clear();
        if (!Field.IsMetaverse(major) || !_targets.Any(t => t.IsDoor && t.DoorId >= 0)) return;
        var live = Native.DoorModels.Read();
        foreach (var t in _targets)
        {
            if (!t.IsDoor || t.DoorId < 0) continue;
            // the whole id, as the door list now reads it (14 bits, DoorModels.IdMask) - never a bare-number match here: it could move a door onto
            // another room's. The data's room keys must be the game's: 155_2's were one off (dungeon_map.read_map, 2026-11-14), and its door 1601 was
            // moved onto 3201's place a floor below - Haru stood at a door the list did not have ("here is a door that the mod doesn't list")
            var at = live.Where(d => d.ResId == t.DoorId).ToList();
            if (at.Count != 1) continue;
            var p = at[0].At;
            if ((p.X - t.X) * (p.X - t.X) + (p.Y - t.Y) * (p.Y - t.Y) + (p.Z - t.Z) * (p.Z - t.Z) < LiveDoorMovedCm * LiveDoorMovedCm) continue;
            Log($"[Nav] door {t.DoorId} ('{t.Name}') is at ({p.X:F0}, {p.Y:F0}, {p.Z:F0}) in the game, ({t.X:F0}, {t.Y:F0}, {t.Z:F0}) in the file: listed where the game has it");
            if (float.IsNaN(t.FileX)) (t.FileX, t.FileZ) = (t.X, t.Z);
            (t.X, t.Y, t.Z, t.DoorNX, t.DoorNZ) = (p.X, p.Y, p.Z, 0f, 0f);
        }
        // the Palace door map (palace_actions' doors, palace_door_reach) keeps the file's place: a moved door is looked up there by it. Matched by the live
        // place only, U took "Door to Vault: 1F" for a door with something new behind it for ever (Haru, 2026-11-11: "now in the big room u only point at the f1 room")
        foreach (var t in _targets)
            if (t.IsDoor && !float.IsNaN(t.FileX)) _movedDoors[((int)MathF.Round(t.X), (int)MathF.Round(t.Z))] = (t.FileX, t.FileZ);
    }
    private const float LiveDoorMovedCm = 100f;
    private static readonly Dictionary<(int X, int Z), (float X, float Z)> _movedDoors = new();

    /// <summary>Where the Palace door map has a door the game moved (<see cref="PlaceDoorsLive"/>), else the spot itself.</summary>
    private static (float X, float Z) FileDoorAt((float X, float Y, float Z) s)
        => _movedDoors.TryGetValue(((int)MathF.Round(s.X), (int)MathF.Round(s.Z)), out var f) ? f : (s.X, s.Z);

    private static void AddSpot(FieldTarget t, string name)
    {
        // an ACTION merges only with one that lands in the same place: the escape's stepping stones carry two jumps a meter
        // apart (the one just used, the next one on), and the next hid in "Jump, here" (152_2, 2026-10-27)
        // ... and faces the same way: ledges one floor apart merged by the map's x and z alone, and the walk took the first one's way to the other's spot
        // (155_2's Jump Downs at y 5000 and 6000; ActionMerge)
        bool SameLanding(Entry e) => !t.IsAction || (e.Pair is not { } ep ? float.IsNaN(t.PairX)
            : !float.IsNaN(t.PairX) && (ep.X - t.PairX) * (ep.X - t.PairX) + (ep.Z - t.PairZ) * (ep.Z - t.PairZ) < MergeRadius * MergeRadius)
            && ActionMerge.SameWay(e.Face, float.IsNaN(t.FaceX) ? null : (t.FaceX, t.FaceZ));
        // two walk-ins stay apart: an entry walks into ONE trigger, its own (review, 2026-11-04). A nameless warp is walked into the same way.
        int walkIn = (t.IsWalkIn || t.Warp != null && t.PromptType != 2) && t.FieldHit ? t.Index : -1;
        // two LEVERS whose hits run different procedures are two levers, each its own model and script: 151_15's GIM_08 and GIM_09 stand 1.9 m apart
        // on the two sides of a bar line, and as one row the walk took the near one while the other, the way on to the last lever, was in no list
        // (live, 2026-11-15). Of every Pull Lever pair within the merge radius in the game, it is the only one that runs two procedures.
        int leverProc = t.IsAction && t.TextId == PullLeverAction && t.FieldHit ? t.Procedure : -1;
        var same = _present.FirstOrDefault(e => e.Name == name && e.IsExit == t.IsExit && e.IsAction == t.IsAction && !e.IsNpc && SameLanding(e)
            && e.WalkInHit == walkIn && e.PuzzleRow == t.DigitRow   // each pedestal of a code row is its own entry
            && e.LeverProc == leverProc
            && (t.OneObject || e.Spots.Any(p => (p.X - t.X) * (p.X - t.X) + (p.Z - t.Z) * (p.Z - t.Z) < MergeRadius * MergeRadius)));
        if (same != null) same.Spots.Add((t.X, t.Y, t.Z));
        else _present.Add(new Entry(name, t.IsExit, new() { (t.X, t.Y, t.Z) }, IsPlace: t.IsPlace, IsAction: t.IsAction, IsDoor: t.IsDoor,
            Face: float.IsNaN(t.FaceX) ? null : (t.FaceX, t.FaceZ), Facing: (t.DoorNX, t.DoorNZ),
            Look: float.IsNaN(t.LookX) ? null : (t.LookX, t.LookZ),
            Pair: float.IsNaN(t.PairX) ? null : new System.Numerics.Vector3(t.PairX, t.PairY, t.PairZ),
            Hook: t.IsAction && t.TextId == GrappleAction, HookY: t.AnchorY, Lever: t.IsAction && t.TextId == PullLeverAction,
            WalkInHit: walkIn, PuzzleRow: t.DigitRow, LeverProc: leverProc, RightLever: t.RightLever, Story: t.StorySpot, StoryGroup: t.StoryGroup,
            CheckId: t.CheckTable ? t.TextId : -1, GateHit: IsGate(t) ? t.Index : -1, Lands: IsGate(t) ? GateLanding(t) : null, Tag: t.LeverColour, LeverFlag: t.LeverFlag));
    }

    /// <summary>
    /// The game's own presence conditions: slots 0–2 = "here only while this flag is ON", slots
    /// 3–5 = "gone while this flag is ON". Measured 2026-09-19 in Leblanc (RE_FINDINGS §22):
    /// Sayuri (slot 0, flag 0x65 off) stayed out, and the attic's before/after pairs — Messy
    /// Table / Table, Junk-littered Floor / Houseplant — swap on one shared flag exactly so.
    /// </summary>
    private static bool IsPresent(FieldTarget t, Dictionary<uint, bool> flagValue)
    {
        for (int s = 0; s < 6; s++)
        {
            if (!FieldTargets.IsUsed(t.Flags[s])) continue;
            bool on = flagValue[t.Flags[s]];
            if (s < 3 ? !on : on) return false;
        }
        return true;
    }

    /// <summary>The name table is padded with developer placeholders ("NULL", "CHK005").</summary>
    private static bool IsRealName(string name)
        => name.Length > 0 && name.Normalize(System.Text.NormalizationForm.FormKC) is var n   // the Chinese tables write ＮＵＬＬ, ＣＨＫ００５ (review)
           && n != "NULL" && !(n.StartsWith("CHK") && n.Skip(3).All(char.IsDigit))   // lang: id
           && name.Any(char.IsLetter);   // the tables' unused rows are letterless in every language ("032", "???", "？？？"): a Japanese, Korean or
                                         // Chinese name is a real one (an A-Z test dropped every action and exit there - Haru's Japanese prologue, 2026-12-14)

    /// <summary>The overworld's few actions ("Go to Bed", "Train") stay Interactables; in the Metaverse they are the first category.</summary>
    private static List<Entry> Unsorted(Here h, Cat cat)
    {
        bool metaverse = Field.IsMetaverse(h.Major);
        if (cat == Cat.Player) return MapCursor.IsOpen ? new List<Entry> { new(PlayerRowName(h), false, new() { (h.X, h.Y, h.Z) }) } : new();
        if (cat == Cat.Shadows) return LiveShadows(h);
        if (MementosFloor.IsGenerated(h.Major, h.Minor)) return MementosList(h, cat);
        if (cat == Cat.Treasures) return LiveLoot(h).Concat(MementosStamps(h)).ToList();
        if (cat == Cat.Unexplored) return Unexplored(h);
        if (cat == Cat.Room) return ThisRoom(h);
        if (cat == Cat.Palace) return PalaceList(h);
        if (cat == Cat.Stairs) return StairsList(h);
        if (cat == Cat.Hiding) return HidingList(h);
        if (cat == Cat.Hazards) return HazardList(h);
        // PUZZLE: a code row's pedestals, and a Palace's LEVERS (Haru, 2026-11-15, after the dining room: "we want to put the levers in puzzle category")
        // ... and in a SWITCH AREA every airlock with them, "dimmed" while its flags say off (Haru, 2026-12-06: "in puzle, we put all the Airlocks")
        bool switchArea = metaverse && IsSwitchArea();
        if (cat == Cat.Puzzle)
        {
            var levers = _present.Where(e => e.PuzzleRow >= 0 || metaverse && e.Lever).ToList();
            return switchArea ? levers.Concat(GateEntries()).ToList() : levers;
        }
        if (cat == Cat.Interactables && metaverse) return WithMapMarks(h, _present.Where(e => !e.IsNpc && !e.IsExit && !e.IsPlace && !e.IsAction && !e.IsDoor && e.PuzzleRow < 0 && !e.Story
            && !(switchArea && e.GateHit >= 0)).ToList());
        if (cat == Cat.Exits && metaverse) return WithWayOutMarks(h, _present.Where(e => e.IsExit).ToList());
        // BOOKMARKS = what the game marks for you: the minimap's Objective — in a Palace "an importent thing you need to intract
        // with and it only shows one at time mostly", in the real world the main quests (Haru, 2026-10-26)
        // + the player's own, made with Backspace on the map screen (Haru, 2026-10-26: "a custom bookmark that will show then in
        // the pathfinder where we route"; MapScreen, CustomBookmarks)
        if (cat == Cat.Marks)
        {
            var marks = MapMarks(h, realWorld: !metaverse).Where(e => e.Name == ObjectiveMark).ToList();
            // STORY SPOTS (Haru, 2026-11-15: "put it in bookmarks as a bookmark"): the walk-in scenes still to come - but none where the game's own
            // Objective stands, which IS that place ("when the game real objective appear we don't want to mix it with the story spot")
            // ... on the mark's own minimap floor: x and z alone took a story trigger a floor above or below the mark for the Objective, and its
            // walk went there instead (review, 2026-11-28; 153_9's window, y 1773, stands on its Objective's floor 2, 1500 up)
            bool OnFloor(Entry mark, Entry s) => mark.MarkFloor is not { } band || s.Spots.Any(q => q.Y >= band.Low - MarkFloorSlackCm && q.Y < band.High + MarkFloorSlackCm);
            bool Near(Entry a, Entry b) => OnFloor(a, b) && a.Spots.Any(p => b.Spots.Any(q => (p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z) < StoryAtObjectiveCm * StoryAtObjectiveCm));
            bool AtObjective(Entry s) => marks.Any(o => Near(o, s));
            // ... and where they meet, the Objective's row IS the story spot under the Objective's name: it walks INTO the scene's trigger. The mark is placed
            // on reachable ground near the minimap's icon, a few meters off the trigger: Madarame's escape window (153_9 hit 9) has its Objective 4.2 m away,
            // only "Objective" was listed, and its walk ended short of the window - the scene never started (a player's report, 2026-11-28)
            // ... the trigger NEAREST the mark, not the list's first (review, 2026-11-28)
            float Gap(Entry a, Entry b) => a.Spots.Min(p => b.Spots.Min(q => (p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z)));
            var objectives = marks.Select(o => _present.Where(s => s.Story && Near(o, s)).MinBy(s => Gap(o, s)) is { } story ? story with { Name = ObjectiveMark } : o).ToList();
            // ONE ROW A SCENE: a scene with several triggers (story_spots.txt's group: Kamoshida's 151_4 mini-scene has three entrances, Kaneshiro's
            // guard room a left and a right look) is listed by its nearest; a scene with a trigger by the Objective is the Objective (2026-11-28)
            float Away(Entry e) { var p = e.Nearest(h); return (p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z); }
            var objectiveScenes = _present.Where(e => e.Story && AtObjective(e)).Select(e => e.StoryGroup).ToHashSet();
            var stories = _present.Where(e => e.Story && !objectiveScenes.Contains(e.StoryGroup)).GroupBy(e => e.StoryGroup).Select(g => g.MinBy(Away)!);
            // STORY WAYS (StoryWays, tools\story_ways.py): on a guided story day, the ways on Haru chose to mark - the first school morning's
            // "Station Square" in Shibuya's walkway, the way to the Ginza Line that no exit names (a player's report, 2026-11-27). Named as
            // the exit; the game's own Objective first.
            var storyWays = new List<Entry>();
            foreach (int hit in FieldTargets.StoryWayTable().Marks(StoryEvent(), Stem(h)))
                if (_targets.FirstOrDefault(t => t.FieldHit && t.Index == hit) is { } t
                    && _present.FirstOrDefault(e => e.IsExit && e.Spots.Any(p => MathF.Abs(p.X - t.X) < 10f && MathF.Abs(p.Z - t.Z) < 10f)) is { } way
                    && !storyWays.Contains(way) && !AtObjective(way))
                    storyWays.Add(way);
            return objectives
                .Concat(storyWays)
                .Concat(stories)
                .Concat(CustomBookmarks.For(h.Major, h.Minor, h.Div).Select(b => new Entry(b.Name, false, new() { (b.X, b.Y, b.Z) })))
                .ToList();
        }
        return _present.Where(e => cat switch
        {
            Cat.Npcs => e.IsNpc,
            Cat.Exits => e.IsExit,
            Cat.Places => e.IsPlace,
            Cat.Actions => e.IsAction && !e.IsExit && !e.IsDoor && !(metaverse && e.Lever),   // a Palace's levers are in Puzzle
            Cat.Doors => e.IsDoor,
            _ => !e.IsNpc && !e.IsExit && !e.IsPlace && !(metaverse && (e.IsAction || e.IsDoor)) && !e.Story,
        }).ToList();
    }

    /// <summary>HAZARDS (Haru, 2026-11-03: "does the sighted able to see them without the thired eye, if yes let's put a third katagury called hazerds and
    /// put lazers here and the cameras in later dungeon ... we name the lazers one for the one you can slide on and one for the one you can't"): the
    /// infrared lasers on now (Native.Beams), once the game's own tutorial on them has played. A Slide or Jump laser is listed by where he stands for it on each
    /// side (BeamLine.Crossings: the beam itself is closed in the walk map then; P and Backspace end there, turned across it); a Laser wall by points along its
    /// line, the nearest its row's.</summary>
    private static List<Entry> HazardList(Here h)
    {
        var list = new List<Entry>();
        // KANESHIRO'S CAMERAS (the night of 2026-11-11), once the game's own scene has shown them: each by its spot of light; a trap camera's sound is the
        // laser wall's, the others the laser's with a way through; "off" said while one is off
        if (Native.Cameras.Shown)
            foreach (var c in Native.Cameras.Read().Where(c => c.Live))
                list.Add(new Entry(CameraName, false, new() { (c.Spot.X, c.Y, c.Spot.Y) }, HazardKey: Native.Cameras.Key + c.Row,
                                   HazardWall: c.Kind == Native.Cameras.Kind.Trap, Off: !c.On));
        if (!Native.Beams.Shown) return list;
        foreach (var (key, b) in Native.Beams.Live(h.Major, h.Minor))
        {
            string name = b.State switch { BeamLine.Slide => SlideLaserName, BeamLine.Jump => JumpLaserName, _ => LaserWallName };
            // a Slide or Jump laser by where he stands for it, on each side (the beam itself is closed in the walk map): the row's is the one on his side, and the
            // walk ends there turned across it (WalkToEntry)
            var spots = BeamLine.Crossings(b) is { Length: 2 } ways
                ? ways.Select(w => (w.From.X, w.From.Y, w.From.Z)).ToList()
                : BeamLine.CentreSpots(b, WallSpotCm).Select(p => (p.X, b.Y, p.Y)).ToList();
            list.Add(new Entry(name, false, spots, HazardKey: key, HazardWall: !b.CanPass));
        }
        return list;
    }
    internal const string SlideLaserName = "Slide laser", JumpLaserName = "Jump laser", LaserWallName = "Laser wall", CameraName = "Camera";
    private const float WallSpotCm = 150f;

    private const string StairsUpName = "Stairs up", StairsDownName = "Stairs down";
    private static bool IsStairs(string name) => name.StartsWith(StairsUpName) || name.StartsWith(StairsDownName);   // "Stairs up, on the upper level" too
    private const int JoseName = 291;   // his talk prompt's name id (kind 5), seen live: "Talk, Jose"
    private const float JoseFront = 450f;   // cm in front of his stand
    private const float EdgeNudge = 150f;   // cm: a door on a boundary, a weak wall 1 m inside a mouth

    /// <summary>A MEMENTOS floor's lists (<see cref="MementosFloor"/>; Haru, 2026-10-23: "we don't want to show unexplore area"):
    /// the items, flowers, chests, stamp podiums, chained gates and Jose on the pieces Joker has been on, or near enough to hear
    /// (<see cref="SpotSounds.SoundRange"/>); the car
    /// while he is out of it; the escalators of the pieces he has been on; the ways into the unexplored; the request's target
    /// (the game's minimap points at it from anywhere) under Bookmarks. Each at ground Joker can reach: an item floats
    /// ~1.5 m over the road; the escalators stand on the platform, a separate island from the car's track.</summary>
    private static List<Entry> MementosList(Here h, Cat cat)
    {
        var list = new List<Entry>();
        if (MementosFloor.For(h.Major, h.Minor) is not { } s || MapFor(h) is not { } map) return list;
        var here = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        bool Known(float x, float z)
        {
            int i = MementosFloor.PieceAt(s.Pieces, s.Half, x, z);
            return (i >= 0 && s.Explored.Contains(i)) || (x - h.X) * (x - h.X) + (z - h.Z) * (z - h.Z) <= SpotSounds.SoundRange * SpotSounds.SoundRange;
        }
        // a door or wall ON a boundary belongs to both pieces: known when either is (a shut door 25 m off sat on the line to an
        // unexplored piece — the first piece the test found — and was never listed, 2026-10-23)
        bool KnownEdge(float x, float z) => Known(x, z) || Known(x + EdgeNudge, z) || Known(x - EdgeNudge, z) || Known(x, z + EdgeNudge) || Known(x, z - EdgeNudge);
        System.Numerics.Vector3 Ground(float x, float y, float z)
            => map.OpenPointsAt(x, z, y - 400f, y + 50f).Select(p => (System.Numerics.Vector3?)p).LastOrDefault() ?? new(x, y, z);
        System.Numerics.Vector3? Stand(System.Numerics.Vector3 at, float reach)
            => map.DistancesFrom(here) is { } field ? MementosFloor.StandNear(map, field, at, reach) : null;
        switch (cat)
        {
            case Cat.Items:
                for (int i = 0; i < s.Pickups.Count; i++)
                    if (s.Pickups[i] is { OnRoad: true, Taken: false } p && Known(p.X, p.Z) && Ground(p.X, p.Y, p.Z) is var g)
                        list.Add(new Entry(p.Kind == MementosFloor.PickupKind.Flower ? "Flower" : "Item", false, new() { (g.X, g.Y, g.Z) }, LootId: i));
                break;
            case Cat.Treasures:
                // the CHESTS (Haru, 2026-10-25: "the treger chests doesn't apear in the pathfinder" — they were under Interactables;
                // then their own Treasures, as a Palace's); opened from the car at a dead end ("Open Chest")
                for (int i = 0; i < s.Pickups.Count; i++)
                    if (s.Pickups[i] is { Kind: MementosFloor.PickupKind.Chest, Taken: false } p && Known(p.X, p.Z) && Ground(p.X, p.Y, p.Z) is var g)
                        list.Add(new Entry("Chest", false, new() { (g.X, g.Y, g.Z) }, LootId: i));
                // the STAMP PODIUMS with them, with their own sound - ONE place on every Mementos floor (Haru, 2026-12-06: "mementos stamps are
                // appearing once in items and once in chests ... make them in one place"): a rest area's are Treasures (it has the Palace's
                // categories, no Items), so a generated floor's are too - stopped at, as a chest (Haru 2026-10-23 had "put the stamps in items",
                // before Mementos had Treasures). The tutorial's words, "stamp podiums placed by Jose"; one stamp each, a used one left out
                for (int i = 0; i < s.Pickups.Count; i++)
                    if (s.Pickups[i] is { Kind: MementosFloor.PickupKind.Stamp, Taken: false } p && Known(p.X, p.Z))
                        list.Add(new Entry("Stamp podium", false, new() { (p.X, p.Y, p.Z) }, LootId: i, Stamp: true));
                break;
            case Cat.Actions:
                // the car (Haru, 2026-10-23: "put them both under actions"), named by the game's own prompts: getting out where
                // the tiles stop the car, while driving; getting back in at the car, on foot
                if (s.InCar)
                {
                    if (CheckPrompt.NameOf(1, MementosFloor.GetOutName) is { Length: > 0 } getOut)
                        foreach (var o in MementosFloor.GetOutSpots(s))
                            list.Add(new Entry(getOut, false, new() { (o.X, o.Y, o.Z) }, IsAction: true));
                }
                else if (s.Car is { } car && CheckPrompt.NameOf(1, MementosFloor.GetInName) is { Length: > 0 } getIn && Stand(car, 900f) is { } at)
                    list.Add(new Entry(getIn, false, new() { (at.X, at.Y, at.Z) }, IsAction: true));
                break;
            case Cat.Interactables:
                // Jose: in front of his stand, toward his piece's middle — "Talk, Jose" showed 4.3 and 7.3 m out that way; ON the
                // stand (a model, not a wall) the teleport sank the car into it and no prompt came (2026-10-23). Listed on unexplored ground too:
                // the game's own map draws his icon there (Haru, 2026-11-09: "jose appears on the mini map on the unexplored area")
                if (s.Jose is { } jose && CheckPrompt.NameOf(CheckPrompt.TalkKind, JoseName) is { Length: > 0 } name
                    && MementosFloor.PieceAt(s.Pieces, s.Half, jose.X, jose.Z) is var stand and >= 0
                    && Stand(MementosFloor.Toward(jose, s.Pieces[stand], JoseFront), 400f) is { } by)
                    list.Add(new Entry(name, false, new() { (by.X, by.Y, by.Z) }));
                // the weak walls that really block the road (Haru, 2026-10-24: "add the breakable walls in the intraktions"); the
                // game's own prompt at one is "Break Wall". Known from either side: one stands just inside a dead end's mouth
                foreach (var w in s.WeakWalls.Where(w => KnownEdge(w.X, w.Z)))
                    list.Add(new Entry(MementosFloor.WeakWallName, false, new() { (w.X, w.Y, w.Z) }));
                break;
            case Cat.Doors:
                // a chained door still shut: Examine opens it (the game names it nothing — the prompt is a bare "Examine"); Haru
                // calls them doors (2026-10-23: "the doors in mementos that you open doesn't have sounds or apear in doors")
                foreach (var g in s.ClosedGates.Where(g => KnownEdge(g.X, g.Z)))
                    list.Add(new Entry(MementosFloor.DoorName, false, new() { (g.X, g.Y, g.Z) }, IsDoor: true));
                break;
            case Cat.Exits:
                foreach (var (down, e) in MementosFloor.Escalators(s))
                    if (Stand(e, 2000f) is { } st)
                        list.Add(new Entry(down ? "Escalator down" : "Escalator up", true, new() { (st.X, st.Y, st.Z) }));
                break;
            case Cat.Unexplored:
                foreach (var o in MementosFloor.Openings(map, s)) list.Add(new Entry("Unexplored area", false, new() { (o.X, o.Y, o.Z) }));
                break;
            case Cat.Marks:
                // the target's hall, only while its request waits (the tile stays after the win: Haru, 2026-11-08)
                if (DungeonTable.TargetWaitsHere())
                    foreach (var t in s.Pieces.Where(p => p.ModelMinor == MementosFloor.TargetTile))
                        list.Add(new Entry("Target", false, new() { (t.X, t.Y, t.Z) }));
                // the player's bookmark, set on this floor's map (Haru, 2026-10-27: "it can be uput in any map you can open")
                foreach (var b in CustomBookmarks.For(h.Major, h.Minor, h.Div))
                    list.Add(new Entry(b.Name, false, new() { (b.X, b.Y, b.Z) }));
                break;
        }
        return list;
    }

    private static readonly List<Shadows.Symbol> _symbols = new();

    /// <summary>A rest area's stamp podium (Aiyatsbus: Area 4, 2026-10-23: "the stamp isn't apearing in the pathfinder") — the
    /// pickups table holds it on a fixed Mementos floor too.</summary>
    private static IEnumerable<Entry> MementosStamps(Here h)
        => MementosFloor.For(h.Major, h.Minor) is { } s
            ? s.Pickups.Select((p, i) => (p, i)).Where(t => t.p is { Kind: MementosFloor.PickupKind.Stamp, Taken: false })
                       .Select(t => new Entry("Stamp podium", false, new() { (t.p.X, t.p.Y, t.p.Z) }, LootId: t.i, Stamp: true))
            : Enumerable.Empty<Entry>();

    /// <summary>The Shadows as the minimap shows them: alive, within <see cref="SpotSounds.ListRange"/> in a straight line (walls
    /// do not hide a red dot), where they are NOW — read fresh on every key, they walk. "Treasure Demon" for the rare golden
    /// one (what it contains stays unsaid until the fight, spoiler rule). A Savage one says so after its name ("Shadow 2, Savage"
    /// — its red aura shows without the Third Eye); while the THIRD EYE is held each says its colour first ("Red Shadow 2"; Haru,
    /// 2026-10-29: "they appear only when you hold the third eye … when you release it you only hear shadow"). A Treasure Demon
    /// has no colour (none seen).</summary>
    private static List<Entry> LiveShadows(Here h)
    {
        var list = new List<Entry>();
        if (!Shadows.TryGet(_symbols)) return list;
        var eye = Field.ThirdEyeHeld() ? Shadows.EyeContext() : null;
        foreach (var s in _symbols)
            if ((s.X - h.X) * (s.X - h.X) + (s.Z - h.Z) * (s.Z - h.Z) <= SpotSounds.ListRange * SpotSounds.ListRange)
            {
                // its type by the guard model it is drawn as (Haru, 2026-11-27: "knight Shadow", "Reaper"; Describe\ShadowLooks)
                // the Reaper is "Reaper" alone (Haru): no Savage, no Third Eye colour (review, 2026-11-27)
                bool plain = s.TreasureDemon || s.Model == ShadowLooks.ReaperModel;
                string name = !plain && s.Kind == Shadows.KindSavage ? ModWords.Fill("nav.shadow.savage", "{s1}, Savage", ("s1", ShadowLooks.Name(s))) : ShadowLooks.Name(s);
                string? colour = eye is { } c && !plain && s.MaxLevel > 0
                    ? EyeColours.Word(c.Joker, s.MaxLevel, c.CanInstaKill, c.Gap, s.NoInstaKill) : null;
                list.Add(new Entry(name, false, new() { (s.X, s.Y, s.Z) }, ShadowSlot: s.Slot, TreasureDemon: s.TreasureDemon,
                                   Facing: (s.FacingX, s.FacingZ), Colour: colour));
            }
        return list;
    }

    /// <summary>The loot spots still full (<see cref="LootSpots"/>: their flags read free, so a spot just stolen from drops out
    /// at the next key), then the chests and Will Seeds still closed (<see cref="ChestSpots"/>; no LootId = no mod sound, the
    /// game has its own). The list rule (ByRoute) is applied by the caller like any list.</summary>
    private static List<Entry> LiveLoot(Here h)
        => LootSpots.For(h.Major, h.Minor, h.Div).Where(LootSpots.Available)
                    .Select(l => new Entry(l.Name, false, new() { (l.X, l.Y, l.Z) }, LootId: l.ObjectId))
                    .Concat(ChestSpots.For(h.Major, h.Minor, h.Div).Where(ChestSpots.Closed)
                    .Select(c => new Entry(c.Name, false, new() { (c.X, c.Y, c.Z) }, Chest: true))).ToList();

    /// <summary>A Palace's Interactables plus the minimap's marks shown now — a mark is left out when the list already has that
    /// thing: the same name within <see cref="MarkMerge"/> (the Velvet Room is both a spot and a mark; marks are drawn a few metres
    /// off), or, for a door mark, a door the Doors list holds there.</summary>
    private static List<Entry> WithMapMarks(Here h, List<Entry> list)
    {
        foreach (var mark in MapMarks(h))
        {
            if (mark.Name == ObjectiveMark) continue;   // the Objective is the Bookmarks' entry
            var p = mark.Spots[0];
            bool Near(Entry e, float r) => e.Spots.Any(s => (s.X - p.X) * (s.X - p.X) + (s.Z - p.Z) * (s.Z - p.Z) < r * r);
            bool door = mark.Name.EndsWith("Door");   // lang: mod text
            if (list.Any(e => e.Name == mark.Name && Near(e, MarkMerge)) || (door && _present.Any(e => e.IsDoor && Near(e, 400f)))) continue;
            // a Sealed Door mark over the thing it seals (the escape's Iron Bars): that row says ", sealed" (Describe) — the
            // mark itself was a third row for one dead end (live, 152_2, 2026-10-27)
            if (mark.Name == SealedMark && SealedBy(p.X, p.Z) is { Count: > 0 } owned && list.Any(e => owned.Any(o => SameThing(e, o)))) continue;
            list.Add(mark);
        }
        return list;
    }
    private const float MarkMerge = 800f;   // cm
    private const string ObjectiveMark = "Objective";   // PalaceMap's name for the minimap's red mark (icon type 5)
    private const float StoryAtObjectiveCm = 800f;   // a story spot this near the game's Objective mark is that place: the Objective's row only
    private const float MarkFloorSlackCm = 100f;     // a minimap mark's floor band, as a story trigger on it may stand a step off it
    private const float MarkReachCm = 600f;              // a real-world mark's walkable ground is looked for this far around it
    private const float HideReach = 60f;    // cm: a hiding spot needs open floor this close (no snapping across its wall)
    private const float HideNearCm = 1500f; // cm walked: hiding spots this close are listed from outside their room too

    /// <summary>HIDING SPOTS (Haru, 2026-10-18: "the hide points"): the covers of the room or corridor Joker is in, and any
    /// within 15 m' walk (Haru: "only in the room you are in, so to not make confusion … and 10 or 20 meters around it" — the
    /// whole field listed 65). Each is named by the way to FACE: Enter hides Joker facing the cover (live 2026-10-18, the
    /// barrel at West Building 1F's entry 58: facing it hid him, facing away did nothing); Backspace's walk turns him that way.
    /// A wall cover = its two ENDS (a teleport to its middle landed across the wall); open floor within 60 cm of the stand
    /// (the walk rule's 3 m reach accepted a cover from the corridor behind its wall).</summary>
    private static List<Entry> HidingList(Here h)
    {
        if (MapFor(h) is not { } hm) return new();
        var here = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var field = hm.DistancesFrom(here);
        var sp = RoomGuide.Map;   // one read: the static is replaced (or nulled) by a field change on another thread (review)
        WalkMap.Room? mine = sp != null && sp.Major == h.Major && sp.Minor == h.Minor ? sp.Walk.SpaceAt(sp.Rooms, here) : null;
        bool Listed(System.Numerics.Vector3 s)
            => (mine != null && (ReferenceEquals(sp!.Walk.SpaceAt(sp.Rooms, s), mine) || WalkMap.InOrBeside(mine, s, 100f)))
               || (field != null && hm.WalkDistance(field, s) is { } d && d <= HideNearCm);
        var list = new List<Entry>();
        foreach (var c in CoverSpots.For(h.Major, h.Minor, h.Div))
        {
            if (hm.IslandOf(c.Stand, HideReach) < 0 || !Listed(c.Stand)) continue;
            var f = new System.Numerics.Vector2(-c.Facing.X, -c.Facing.Z);   // toward the cover
            (float X, float Z)? face = f.LengthSquared() > 0.01f ? (f.X / f.Length(), f.Y / f.Length()) : null;
            string name = CoverWords.Face(c.Facing) is { } word ? $"Hiding spot, face {word}" : "Hiding spot";   // lang: mod text (a name the code compares: NavNames says it)
            list.Add(new Entry(name, false, c.Point ? new() { (c.A.X, c.A.Y, c.A.Z) } : new() { (c.A.X, c.A.Y, c.A.Z), (c.B.X, c.B.Y, c.B.Z) }, Face: face));
        }
        return list;
    }

    /// <summary>The minimap's marks drawn right now (<see cref="PalaceMap"/>: each shown while its flag == want), put on the
    /// open ground within 2 m of the mark on its own floor (a mark sits on a door or a wall); none there = not listed.</summary>
    private static List<Entry> MapMarks(Here h, bool realWorld = false)
    {
        var list = new List<Entry>();
        // (a row whose origin is a stand-in places nothing: PalaceMap.Map.Placed)
        if (PalaceMap.For(h.Major, h.Minor, h.Div, realWorld) is not { Placed: true } m || MapFor(h) is not { } walk) return list;
        // In the real world each floor of a building is its own field on ONE shared sheet, and the minimap draws the floor
        // Joker is on: a mark is his floor's only (live, Shujin: 1F's objective was offered on 2F through stray low ground
        // in 2F's walk map, 2026-10-26). A Palace field holds its floors whole: its marks stay listed from any of them.
        int onFloor = realWorld ? Array.FindIndex(m.Floors, f => h.Y >= f.Low && h.Y < f.High) : -1;
        // In the real world the mark goes on ground Joker can WALK to, within MarkReachCm: Station Square's Objective ("Head to
        // Central Street") fell on a sliver of open ground 4 m past the street's walkable end — "No route to Objective" (Haru,
        // 2026-10-28). Not in a Palace: a mark there may stand on a ledge Joker climbs to, and the floor below must not take it.
        int mine = realWorld ? walk.IslandOf(new System.Numerics.Vector3(h.X, h.Y, h.Z)) : -1;
        // In a Palace the mark goes on ground Joker can GET TO (walking and actions, RoutePlanner.Reachable) within MarkReachCm on its
        // own floor: the ground nearest a mark over a void can be a roof nobody reaches — 153_9's Objective over the pit (Morgana on the
        // crane) took the hall's roof 26 m up, "No route to Objective, 11 meters up" (Haru, 2026-11-06). None reachable: the mark at
        // its own place, "out of reach", on Joker's level when he is on its floor (no height from a roof).
        // With Joker on no island (mid-jump, a ladder, a pocket the map lacks) what he can get to cannot be told: the plain placement,
        // never "out of reach" for every mark (review, 2026-11-06). The route planner's own links (a beam's Slide / Jump too).
        var joker = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        bool reachKnown = !realWorld && walk.IslandOf(joker, 200f) >= 0;
        HashSet<int>? reachable = null;
        HashSet<int> Reach() => reachable ??= RoutePlanner.Reachable(walk, joker, EdgesFor(h, walk));
        foreach (var i in m.Icons)
        {
            if (!i.Shown || (realWorld && i.Floor != onFloor)) continue;
            var f = m.Floors[i.Floor];
            System.Numerics.Vector3? Nearest(float reach, Func<System.Numerics.Vector3, bool>? ok)
            {
                System.Numerics.Vector3? best = null; float bestD = float.MaxValue;
                for (float dx = -reach; dx <= reach; dx += 50f)
                    for (float dz = -reach; dz <= reach; dz += 50f)
                        foreach (var p in walk.OpenPointsAt(i.X + dx, i.Z + dz, f.Low, f.High))
                        {
                            float d = (p.X - i.X) * (p.X - i.X) + (p.Z - i.Z) * (p.Z - i.Z);
                            if (d < bestD && (ok == null || ok(p))) { bestD = d; best = p; }
                        }
                return best;
            }
            if (realWorld)
            {
                var at = (mine >= 0 ? Nearest(MarkReachCm, p => walk.IslandOf(p, 20f) == mine) : null) ?? Nearest(200f, null);
                if (at is { } b) list.Add(new Entry(i.Name, false, new() { (b.X, b.Y, b.Z) }));
                continue;
            }
            if (!reachKnown)
            {
                if (Nearest(200f, null) is { } plain) list.Add(new Entry(i.Name, false, new() { (plain.X, plain.Y, plain.Z) }, MarkFloor: (f.Low, f.High)));
                continue;
            }
            if (Nearest(MarkReachCm, p => Reach().Contains(walk.IslandOf(p, 20f))) is { } got)
                list.Add(new Entry(i.Name, false, new() { (got.X, got.Y, got.Z) }, MarkFloor: (f.Low, f.High)));
            else if (Nearest(200f, null) is { } near)
            {
                bool onItsFloor = h.Y >= f.Low && h.Y < f.High;
                list.Add(new Entry(i.Name, false, new() { onItsFloor ? (i.X, h.Y, i.Z) : (near.X, near.Y, near.Z) }, OutOfReach: true, MarkFloor: (f.Low, f.High)));
            }
        }
        return list;
    }

    // the minimap's WAY-OUT marks (the developers' sprite comments: 3 Entrance, 4 Safe Room, 24 / 25 Exit)
    private static readonly HashSet<int> WayOutMarks = new() { 3, 4, 24, 25 };
    private const float WayOutReachCm = 600f, WayOutListedCm = 1000f;

    /// <summary>A Palace's Exits + the minimap's way-out marks that no listed exit or door stands near (<see cref="WayOutListedCm"/>):
    /// the doors of a room whose data the mod could not place stay unknown, but the minimap draws their Safe Room / Exit mark —
    /// 30 such marks in 30 Palace fields (Haru, 2026-10-28: "I'm next to the saferoom door and it doesn't apear as door while the
    /// minimap shows a door"). A safe room's mark sits on the room itself, past its door: it is placed on the nearest open ground
    /// within <see cref="WayOutReachCm"/>, as an exit (routes, auto walk), named as the map names it.</summary>
    private static List<Entry> WithWayOutMarks(Here h, List<Entry> exits)
    {
        if (PalaceMap.For(h.Major, h.Minor, h.Div) is not { Placed: true, Marks: { } marks } m || MapFor(h) is not { } walk) return exits;
        foreach (var i in marks)
        {
            if (!WayOutMarks.Contains(i.Type) || !i.Shown) continue;
            bool Listed(Entry e) => e.Spots.Any(s => (s.X - i.X) * (s.X - i.X) + (s.Z - i.Z) * (s.Z - i.Z) < WayOutListedCm * WayOutListedCm);
            if (_present.Any(e => (e.IsExit || e.IsDoor) && Listed(e)) || exits.Any(Listed)) continue;
            var f = m.Floors[i.Floor];
            System.Numerics.Vector3? best = null; float bestD = float.MaxValue;
            for (float dx = -WayOutReachCm; dx <= WayOutReachCm; dx += 50f)
                for (float dz = -WayOutReachCm; dz <= WayOutReachCm; dz += 50f)
                    foreach (var p in walk.OpenPointsAt(i.X + dx, i.Z + dz, f.Low, f.High))
                    {
                        float d = (p.X - i.X) * (p.X - i.X) + (p.Z - i.Z) * (p.Z - i.Z);
                        if (d < bestD) { bestD = d; best = p; }
                    }
            if (best is { } b) exits.Add(new Entry(i.Name, true, new() { (b.X, b.Y, b.Z) }));
        }
        return exits;
    }

    /// <summary>The stairs of the room or corridor Joker stands in (<see cref="CorridorGuide.Stairs"/>, by RoomGuide's room
    /// cut): a flight's end in that space or within 2 m of its edge at its height (Haru, 2026-10-18: "only appear in the
    /// pathfinder in their rooms, so they don't make confusion when far"). None while the cut is not known yet.</summary>
    private static List<Entry> StairsList(Here h)
    {
        var set = CorridorGuide.Stairs;
        if (set.Major != h.Major || set.Minor != h.Minor) return new();
        if (RoomGuide.Map is not { } sp || sp.Major != h.Major || sp.Minor != h.Minor
            || sp.Walk.SpaceAt(sp.Rooms, new System.Numerics.Vector3(h.X, h.Y, h.Z)) is not { } mine) return new();
        bool Mine(System.Numerics.Vector3 s) => ReferenceEquals(sp.Walk.SpaceAt(sp.Rooms, s), mine) || WalkMap.InOrBeside(mine, s, 200f);
        return set.Spots.Select((s, i) => (s, i)).Where(p => Mine(p.s))
                  .Select(p => new Entry(set.Up[p.i] ? StairsUpName : StairsDownName, false, new() { (p.s.X, p.s.Y, p.s.Z) })).ToList();
    }

    /// <summary>The areas the game has not revealed yet ("Unexplored area"), each at the point of it the route walks to
    /// soonest; an area no walk reaches at its straight-nearest point (the list then routes it through climbs and jumps, or
    /// says "no walking route" — it no longer drops out: 2026-10-27).</summary>
    private static List<Entry> Unexplored(Here h)
    {
        var list = new List<Entry>();
        if (PalaceMap.For(h.Major, h.Minor, h.Div) is not { } m || MapFor(h) is not { } walk) return list;
        var field = walk.DistancesFrom(new System.Numerics.Vector3(h.X, h.Y, h.Z));
        // THE GAME'S OWN BLOCK (Haru, 2026-11-02: "when I walk to it sometime and it open the unexplored still there, it need me to walk on a spisifick bloock"). An area is revealed by
        // a hidden hit on its ground, and only there: East Building 3F's corridor has its block at its far corner, 13 m from where the row used to point. While the game's flag is
        // clear the row is that block, however far into the area he has walked.
        var blocks = Native.HitRecords.Read().Where(t => t.Sub == FieldTargets.SubTypeReveal && t.Zone.HasArea).ToList();
        var listed = new HashSet<uint>();
        foreach (var a in m.Areas)
        {
            if (Native.GameFlags.IsSet(a.Flag) == false && !listed.Contains(a.Flag))
            {
                Native.HitRecords.Hit? block = null;
                float blockD = float.MaxValue;
                foreach (var t in blocks)
                {
                    if (t.Flags[FieldTargets.RevealSlot] != a.Flag) continue;
                    var at = new System.Numerics.Vector3(t.Zone.Centre.X, t.Y, t.Zone.Centre.Y);
                    float d = field != null && walk.RouteDistance(field, at) is { } on ? on : 1e7f + System.Numerics.Vector2.Distance(t.Zone.Centre, new(h.X, h.Z));
                    if (d < blockD) (block, blockD) = (t, d);
                }
                // NO BLOCK, BUT A TRIGGER: a walk-in hit whose script reveals it (fog_triggers.py), while the game has it on. Kaneshiro's guard room lifts
                // only at its encounter's two triggers; ranked with the fog "a scene reveals", U sent Haru to a bag with it in the list (2026-11-11)
                if (block == null)
                    foreach (int hit in FieldTargets.FogTriggers($"F{h.Major:D3}_{h.Minor:D3}_{h.Div:D2}", a.Flag))
                    {
                        if (!Native.HitRecords.TryLive(hit, out var zone, out float y) || !zone.HasArea) continue;
                        var at = new System.Numerics.Vector3(zone.Centre.X, y, zone.Centre.Y);
                        float d = field != null && walk.RouteDistance(field, at) is { } on ? on : 1e7f + System.Numerics.Vector2.Distance(zone.Centre, new(h.X, h.Z));
                        if (d < blockD) (block, blockD) = (new Native.HitRecords.Hit(zone, y, 0, 0, 0, Array.Empty<uint>()), d);
                    }
                if (block is { } own)
                {
                    listed.Add(a.Flag);
                    list.Add(new Entry("Unexplored area", false, new() { (own.Zone.Centre.X, own.Y, own.Zone.Centre.Y) }, Reveal: own.Zone));
                    continue;
                }
            }
            if (!PalaceMap.Fogged(a.Flag) || listed.Contains(a.Flag)) continue;
            System.Numerics.Vector3? best = null, nearest = null; float bestD = float.MaxValue, nearestD = float.MaxValue;
            foreach (var p in PalaceMap.Samples(m, a, walk))
            {
                // no block of its own: never a point another area has already revealed (Haru: "it put it on an explored area")
                if (m.RevealedAt(p.X, p.Y, p.Z)) continue;
                if (field != null && walk.RouteDistance(field, p) is { } d && d < bestD) { bestD = d; best = p; }
                float s = (p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z);
                if (s < nearestD) { nearestD = s; nearest = p; }
            }
            if ((best ?? nearest) is { } b) list.Add(new Entry("Unexplored area", false, new() { (b.X, b.Y, b.Z) }));
        }
        return list;
    }

    /// <summary>A row's sound: the item tick on every row (Haru, 2026-09-28: a Shadow row had none), and on a Shadow or a
    /// treasure within <see cref="SpotSounds.SoundRange"/> also its own sound, once, from where it stands.</summary>
    private static void Sound(Entry e, Here h)
    {
        Audio.UiSounds.Item?.Play();
        SpotSound(e, h);
    }

    /// <summary>A Shadow or a treasure within <see cref="SpotSounds.SoundRange"/>: its sound, once, from where it stands (also on `\`).</summary>
    private static void SpotSound(Entry e, Here h)
    {
        if (_category == Cat.Player && MapCursor.IsOpen && e.Spots.Count > 0)
        {
            var me = e.Spots[0];
            SpotSounds.Target(SpotKind.You, 0, me.X, me.Y, me.Z, h.X, h.Y, h.Z);
            return;
        }
        if (e.WayOut && !IsStairs(e.Name))
        {
            var w = e.Spots[0];
            SpotSounds.Target(e.Colour != null ? SpotKind.WayNew : SpotKind.WayOut, 1, w.X, w.Y, w.Z, h.X, h.Y, h.Z);
            return;
        }
        // a flight's end: its own sound, up or down (Haru, 2026-11-01: "make a sound for stares up and down so it won't confuze")
        if (IsStairs(e.Name))
        {
            var s = e.Spots[0];
            if ((s.X - h.X) * (s.X - h.X) + (s.Z - h.Z) * (s.Z - h.Z) <= SpotSounds.SoundRange * SpotSounds.SoundRange)
                SpotSounds.Target(e.Name.StartsWith(StairsUpName) ? SpotKind.StairsUp : SpotKind.StairsDown, 1, s.X, s.Y, s.Z, h.X, h.Y, h.Z);
            return;
        }
        // a laser: its sound once, from the nearest point of its line (the Hazards list)
        if (e.HazardKey >= 0)
        {
            var b = e.Nearest(h);
            if ((b.X - h.X) * (b.X - h.X) + (b.Z - h.Z) * (b.Z - h.Z) <= SpotSounds.SoundRange * SpotSounds.SoundRange)
                SpotSounds.Target(e.HazardWall ? SpotKind.LaserWall : SpotKind.Laser, e.HazardKey, b.X, b.Y, b.Z, h.X, h.Y, h.Z);
            return;
        }
        if (e.ShadowSlot < 0 && e.LootId < 0 && e.NpcId < 0 && !e.Walker) return;
        var p = e.Spots[0];
        float dx = p.X - h.X, dz = p.Z - h.Z;
        if (dx * dx + dz * dz > SpotSounds.SoundRange * SpotSounds.SoundRange) return;
        if (e.LootId >= 0) SpotSounds.Target(e.Stamp ? SpotKind.Stamp : SpotKind.Loot, e.LootId, p.X, p.Y, p.Z, h.X, h.Y, h.Z);
        // a friend walking with him too, at their place as selected (a person's sound stays put) - by a key of its own: SpotSounds takes a key
        // below 0 for "no selection" and cut it at once
        else if (e.NpcId >= 0 || e.Walker) SpotSounds.Target(SpotKind.Npc, e.Walker ? WalkerSoundKey + (WalkerId - e.NpcId) : e.NpcId, p.X, p.Y, p.Z, h.X, h.Y, h.Z);
        else SpotSounds.Target(e.TreasureDemon ? SpotKind.TreasureDemon : SpotKind.Shadow, e.ShadowSlot, p.X, p.Y, p.Z, h.X, h.Y, h.Z);
    }

    /// <summary>The field's walk map with the doors known to be LOCKED closed (DoorStates → WalkMap.SetClosedDoors) —
    /// every list, route and walk asks for the map through here, so none of them goes through a locked door.</summary>
    private static List<Native.DoorModels.Door> _barred = new();
    private static List<BeamLine.Beam> _beamWalls = new();   // the lasers the game offers no way through: walls, as the barred doors are (RE §115)
    private static (int, int) _beamWallsOf;                  // their field: another's coordinates must never close this one's ground
    private static List<RoutePlanner.Edge> _beamSteps = new();   // a passable beam's Slide / Jump, both ways: route steps like a Climb (BeamLine.Crossings), for _beamWallsOf

    /// <summary>The story's walls still standing here: a Palace's scripted barriers (<see cref="Fences"/>: Kaneshiro's electric fences, until their power
    /// is cut), and Mementos' story walls (<see cref="MementosGates"/>), placed with the live floor's pieces: Backspace to the minimap's
    /// "Locked Door" put Joker inside Aiyatsbus' wall and he went down to an area the story had not opened (Haru, 2026-11-03).</summary>
    private static IEnumerable<BeamLine.Beam> StoryWalls(Here h)
    {
        // a Palace's scripted barriers still standing (Kaneshiro's electric fences: the auto walk railed Joker inside the vault's fence; Fences)
        var fences = Fences.Standing(h.Major, h.Minor, Native.GameFlags.IsSet);
        var floor = WalkMap.LiveFloor;
        if (!WalkMap.IsAssembled(h.Major) || floor.Major != h.Major || floor.Minor != h.Minor) return fences;
        return fences.Concat(MementosGates.Shut(h.Major, h.Minor, floor.Parts.Select(p => new MementosGates.Piece(p.ModelMajor, p.ModelMinor, p.Turns, p.X, p.Y, p.Z)), Native.GameFlags.IsSet));
    }
    private static long _barredAt;
    private const long BarredEveryMs = 200;

    /// <summary>THE FIELD'S LASERS in the log, once per field and again when one changes (a story flag turns them on): each with its key, what it is, its rectangle A B C D and its
    /// floor. A play log then shows what the walk map closed and what a route could cross (the laser rooms' "no walking route", Haru's log of 2026-11-04).</summary>
    private static void LogLasers(Here h, List<(int Key, BeamLine.Beam Beam)> live)
    {
        string sign = $"{h.Major}_{h.Minor}|" + string.Join(",", live.Select(l => $"{l.Key}:{l.Beam.State}"));
        if (sign == _lasersLogged) return;
        _lasersLogged = sign;
        if (live.Count == 0) return;
        static string P(System.Numerics.Vector2 v) => $"({v.X:F0}, {v.Y:F0})";
        LogDebug($"[Lasers] {h.Major}_{h.Minor}: {live.Count} on: " + string.Join("; ", live.Select(l =>
            $"{(l.Key >= Native.Beams.StripKey ? $"line {l.Key - Native.Beams.StripKey}" : $"beam {l.Key}")} {(l.Beam.State == BeamLine.Slide ? "slide" : l.Beam.State == BeamLine.Jump ? "jump" : "wall")} A{P(l.Beam.A)} B{P(l.Beam.B)} C{P(l.Beam.C)} D{P(l.Beam.D)} y {l.Beam.Y:F0}")));
    }
    private static string _lasersLogged = "";

    /// <summary>A DOOR A SCRIPT KEEPS SHUT (DoorLocks; Haru, 2026-11-14, 155_3's door 1602: "the mod sees it as unlocked while the game shows it locked"):
    /// its own procedure refuses now (navmesh\door_locks.txt: the story bits all as written; none = always) and the game's door list has it shut - its
    /// doorway closes as a locked one's does. The mod learns a lock from the refusal line only within 1.5 m of the door (DoorStates); Haru tried it
    /// from 1.6 m, and the route went on through it.</summary>
    private static bool ScriptLocked(Here h, Native.DoorModels.Door d)
        => !DoorLocks.OpenInGame(d.State) && FieldTargets.DoorLockTable().TryGetValue(($"F{h.Major:D3}_{h.Minor:D3}", d.ResId), out var bits)
           && DoorLocks.Refuses(bits, n => Native.GameFlags.IsSet(MementosGates.FullId(n))) == true;

    private static WalkMap? MapFor(Here h)
    {
        var map = WalkMap.For(h.Major, h.Minor);
        if (map == null || !Field.IsMetaverse(h.Major)) return map;
        // and those the game's own state says are barred: U walked into the Central Tower's iron bars again and again on the way to the Hidden Chamber (a player run from slot 3, 2026-11-02)
        long now = Environment.TickCount64;
        if (now - _barredAt >= BarredEveryMs || _beamWallsOf != (h.Major, h.Minor))
        {
            var lasers = Native.Beams.Live(h.Major, h.Minor);   // asked per row in places: the game's list not that often
            // once the game has shown its lasers, a beam with a way through is closed too and its Slide or Jump is a route step (BeamLine.Crossings); before, it
            // stays open floor and a walk ends in front of it with the player's own target named (WalkToShutDoor: no "Slide" before Morgana's scene)
            bool shown = Native.Beams.Shown;
            var steps = new List<RoutePlanner.Edge>();
            if (shown)
                foreach (var (_, b) in lasers.Where(l => l.Key < Native.Beams.StripKey && l.Beam.CanPass))
                    if (CheckPrompt.NameOf(BeamPromptKind, b.NameId) is { Length: > 0 } action)
                        foreach (var (from, to) in BeamLine.Crossings(b)) steps.Add(new RoutePlanner.Edge(action, from, to));
            // a TRAP camera that is on shuts the way when it sees him (FSCR0154_003_150): its spot is a wall, as a laser wall is (Native.Cameras)
            var trapSpots = Native.Cameras.Read().Where(c => c.On && c.Kind == Native.Cameras.Kind.Trap).Select(Native.Cameras.Square);
            (_barred, _beamWalls, _beamSteps, _beamWallsOf, _barredAt) = (Native.DoorModels.Read().Where(d => d.Barred || ScriptLocked(h, d)).ToList(),
                lasers.Where(l => l.Beam.State == BeamLine.Wall || (shown && l.Beam.CanPass)).Select(l => l.Beam).Concat(StoryWalls(h)).Concat(trapSpots).ToList(), steps, (h.Major, h.Minor), now);
            LogLasers(h, lasers);
        }
        var barred = _barred.Select(d => (Door: d, Way: DoorStates.DoorwayOf(h.Major, h.Minor, d))).ToList();   // once, not per spot (review)
        var locked = _present.Where(e => e.IsDoor)
            .SelectMany(e => e.Spots.Where(s => DoorStates.Of(h.Major, h.Minor, s.X, s.Z) == DoorStates.State.Locked
                                                || barred.Any(b => MathF.Abs(b.Way.X - s.X) < DoorSameCm && MathF.Abs(b.Way.Z - s.Z) < DoorSameCm
                                                                   && MathF.Abs(b.Door.At.Y - s.Y) < ZoneHeightCm))
                                    .Select(s => (new System.Numerics.Vector3(s.X, s.Y, s.Z), e.Facing.X, e.Facing.Z)))
            .ToList();
        map.SetClosedDoors(locked, _beamWalls);
        return map;
    }

    // How far Joker WALKS to each listed entry (cm), by the route's own rule — what the list is ordered by (the real world too).
    private static readonly Dictionary<Entry, float> _walk = new(ReferenceEqualityComparer.Instance);
    // The spot of an entry the walk was measured to (an entry can hold several): what the row points at and P / `\` /
    // Backspace go to — the straight-nearest one sent the route to a farther spot than the one counted (2026-10-27).
    private static readonly Dictionary<Entry, (float X, float Y, float Z)> _spot = new(ReferenceEqualityComparer.Instance);
    // An entry reached only through climbs / jumps: the actions on the way ("Climb", "Climb, Jump") — said on the row.
    private static readonly Dictionary<Entry, string> _via = new(ReferenceEqualityComparer.Instance);
    // Listed with no way to walk there at all (Haru, 2026-10-26: things that dropped out as he walked "only make us lost"):
    // the straight line, and the row says so.
    private static readonly HashSet<Entry> _noRoute = new(ReferenceEqualityComparer.Instance);
    // An entry planned to a place in its trigger, not to its own point (TriggerGoal): where the row's route length is measured to.
    private static readonly Dictionary<Entry, System.Numerics.Vector3> _planGoal = new(ReferenceEqualityComparer.Instance);
    // Listed with no walking route that a lowered drawbridge would give one (Drawbridges): the row and "No route to" say why.
    private static readonly HashSet<Entry> _bridgeUp = new(ReferenceEqualityComparer.Instance);
    private static WalkMap? _bridgeDown;          // the field with its raised drawbridges down (MarkBridgeUp), for _bridgeDownKey
    private static string _bridgeDownKey = "";

    /// <summary>
    /// WHY THERE IS NO WALKING ROUTE, WHEN A DRAWBRIDGE IS UP (<see cref="Drawbridges"/>; Haru, 2026-12-15): each row with no route is planned again on
    /// the field with its raised drawbridges down (<see cref="WalkMap.WithPoses"/>, the same closed doors and lasers; built once per field, poses and
    /// doors) - where that plan goes, the bridge is what stands in the way. Kamoshida's prison from April 17: "Door to Underground Prison 2F, ...,
    /// the drawbridge is up", where a player heard only "no walking route" (a player's log, 2026-12-13).
    /// </summary>
    private static void MarkBridgeUp(Here h, WalkMap map)
    {
        var live = WalkMap.LivePoses;
        var raised = RaisedBridges(h, live);
        if (raised.Count == 0) return;
        string key = $"{h.Major}_{h.Minor}|{live.Key}|{map.ClosedDoorsKey}";
        if (key != _bridgeDownKey)
        {
            var started = System.Diagnostics.Stopwatch.StartNew();
            // the key first: a build that throws is not tried again on every pass of the same poses (the review, 2026-12-15)
            (_bridgeDown, _bridgeDownKey) = (null, key);
            _bridgeDown = map.WithPoses(h.Major, h.Minor, Drawbridges.Lowered(live.AnimByRes, raised), live);
            Log($"[Nav] drawbridge up ({string.Join(", ", raised)}): the field with it down built in {started.ElapsedMilliseconds} ms");
        }
        if (_bridgeDown is not { } down) return;
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var edges = EdgesFor(h, down);
        foreach (var e in _noRoute)
        {
            if (LiftAway(e)) continue;
            var p = e.Nearest(h);
            if (RoutePlanner.Plan(down, from, new(p.X, p.Y, p.Z), edges) != null
                || TriggerGoal(down, e, p, h, from) is { } trigger && RoutePlanner.Plan(down, from, trigger, edges) != null)
                _bridgeUp.Add(e);
        }
    }

    /// <summary>
    /// THE LIST'S SECOND AIM, the one P and Backspace already take (RouteTo, WalkToEntry): an entry whose own point no walk or plan reaches is aimed at a
    /// place to stand in the game's trigger for it, where the prompt comes - where Joker stands in it from here (StandIn), else anywhere in it, for a plan
    /// through climbs and jumps (StandAnywhere). A door's own point can lie past its wall, on an island nothing reaches: on 151_11's balcony the list said
    /// "Door to Safe Room, no walking route" while Backspace would have gone via Climb, Jump Down (a player's log, 2026-12-13); a Pull Jaw's spot is inside
    /// its wall, its prompt 2 m out (152_1, Haru, 2026-12-15). A walk-in's spot is its place in the trigger already. Null: no other aim.
    /// </summary>
    private static System.Numerics.Vector3? TriggerGoal(WalkMap map, Entry e, (float X, float Y, float Z) p, Here h, System.Numerics.Vector3 from)
        => e.WalkInHit >= 0 || ZoneOf(e, p, h) is not { HasArea: true } area ? null : map.StandIn(area, from, p.Y) ?? map.StandAnywhere(area, p.Y);

    // ONE READ of the live hit records for a whole list pass (ByRoute asks ZoneOf for many rows); none outside a pass
    [ThreadStatic] private static List<Native.HitRecords.Hit>? _passHits;
    [ThreadStatic] private static bool _inPass;
    private static List<Native.HitRecords.Hit> HitsNow() => _inPass ? (_passHits ??= Native.HitRecords.Read()) : Native.HitRecords.Read();

    /// <summary>The spot of <paramref name="e"/> the list measured (the walk-nearest), else the straight-nearest.</summary>
    private static (float X, float Y, float Z) Target(Entry e, Here h) => _spot.TryGetValue(e, out var s) ? s : e.Nearest(h);

    private const int GrappleAction = 64, PullLeverAction = 15;
    // what the Third Eye shows on 151_3's right levers: the goat head and its ring all blue, a trail of blue marks to it (screenshots 2910 - 2913)
    private static string RightLeverWord => ModWords.Get("nav.fn.glowing_blue", ", glowing blue");
    // GrappleDownCm: 155_7's two scripted swings land 16.4 m under their anchors, on the floor across the room - at 15 m neither was a route step and the far
    // side said "no walking route" (Haru, 2026-11-14: "there is a grappling hook here that lets us go to the other side, but the mod doesn't count it"); the
    // deepest over the Palaces is 159_20's 19.8 m. 20 m: 7 more hooks land, the other 81 as before.
    private const float GrappleUpCm = 200f, GrappleDownCm = 2000f, GrappleNearCm = 60f, TwinFloorCm = 150f;

    /// <summary>A Grappling Hook spot's LANDING on the floor (FieldTargets.GrappleAnchors gives its x, z and the anchor's height):
    /// the highest open ground within <see cref="GrappleNearCm"/> of it from <see cref="GrappleDownCm"/> below the anchor to
    /// <see cref="GrappleUpCm"/> above — 151_5's swings land 6.5 m under their anchors, 151_6's onto a ledge 1.3 m over it.
    /// None there = no route edge (the spot stays listed).</summary>
    private static void ResolveGrapples(Here h)
    {
        var grapples = _targets.Where(t => t.TextId == GrappleAction && t.IsAction && !float.IsNaN(t.PairX) && !float.IsNaN(t.AnchorY)).ToList();
        if (grapples.Count == 0) return;
        // no walk map: no edge at all — a landing left at the anchor's height is a point in the air (review, 2026-10-28)
        if (WalkMap.For(h.Major, h.Minor) is not { } map) { foreach (var t in grapples) t.PairX = float.NaN; return; }
        int landed = 0;
        foreach (var t in grapples)
        {
            float anchorY = t.AnchorY;   // its own field: a second resolve does not take the floor found for the anchor
            // a two-way swing lands on the other zone's floor (FieldTargets.TwinLandings), not on a ledge over it
            bool twin = !float.IsNaN(t.LandFloorY);
            float low = twin ? t.LandFloorY - TwinFloorCm : anchorY - GrappleDownCm, high = twin ? t.LandFloorY + TwinFloorCm : anchorY + GrappleUpCm;
            System.Numerics.Vector3? best = null;
            for (float dx = -GrappleNearCm; dx <= GrappleNearCm; dx += 20f)
                for (float dz = -GrappleNearCm; dz <= GrappleNearCm; dz += 20f)
                    foreach (var p in map.OpenPointsAt(t.PairX + dx, t.PairZ + dz, low, high))
                        if (best is not { } b || p.Y > b.Y + 1f || MathF.Abs(p.Y - b.Y) <= 1f
                            && (p.X - t.PairX) * (p.X - t.PairX) + (p.Z - t.PairZ) * (p.Z - t.PairZ) < (b.X - t.PairX) * (b.X - t.PairX) + (b.Z - t.PairZ) * (b.Z - t.PairZ))
                            best = p;
            if (best is { } land) { (t.PairX, t.PairY, t.PairZ) = (land.X, land.Y, land.Z); landed++; }
            else t.PairX = float.NaN;
        }
        Log($"[Nav] grapple: {landed} of {grapples.Count} spots land on the walk map (route edges)");
    }

    /// <summary>ROUTES THROUGH ACTIONS (Haru, 2026-09-28: "roots also yes"): each end of a Palace climb / jump that the
    /// game offers an action at, and where it lands Joker (its pair's other end; RoutePlanner). A "Target" is only the
    /// landing of a jump down, a door no traversal.</summary>
    private static List<RoutePlanner.Edge> Edges()
        => _targets.Where(t => t.IsAction && !t.IsDoor && t.TextId > 1 && !float.IsNaN(t.PairX) && IsRealName(t.Name) && !NoBodyStands(t))
                   .Select(t => new RoutePlanner.Edge(t.Name, new(t.X, t.Y, t.Z), new(t.PairX, t.PairY, t.PairZ),
                       t.TextId == GrappleAction && !float.IsNaN(t.LookX) ? new(t.LookX, float.IsNaN(t.AnchorY) ? t.Y : t.AnchorY, t.LookZ) : null,
                       t.HitLanded ? t.Index : -1))   // a trigger-list climb / jump: walked into its live trigger (StepZone), as a warp
                   .Concat(WarpEdges()).ToList();

    /// <summary>THE MOVES INSIDE THE FIELD (navmesh\palace_warps.txt; Haru, 2026-11-04: "Painting" / "Warp"): Madarame's paintings and Sayuri warps, the gallery's
    /// picture jumps. Each one present now (its hit's flags, as the list's) is a step from a place to stand in its trigger to where its script lands Joker by the
    /// story flags NOW (the gallery's lever turns its paintings elsewhere; a Sayuri warp sends him back to the start until its part is done) — a flag that cannot
    /// be read gives no step. The step carries its hit: the walk goes into the live trigger, no ledge, no facing (RoutePlanner).</summary>
    private static IEnumerable<RoutePlanner.Edge> WarpEdges()
    {
        foreach (var t in _targets)
        {
            if (t.Warp is not { } warp || !t.FieldHit || !IsRealName(t.Name)) continue;
            if (!t.Flags.Where(FieldTargets.IsUsed).All(_flagValue.ContainsKey) || !IsPresent(t, _flagValue)) continue;
            // a press crossing's timer (T): the game's own test, its countdown shown and above 0 (GameTimer; a console's shift starts it)
            if (WarpRows.Landing(warp, f => Native.GameFlags.IsSet(f), LiftAt, () => Native.GameTimer.SecondsLeft() is > 0) is not { } land) continue;
            yield return new RoutePlanner.Edge(SpotName(t), warp.Stand, land, null, t.Index);
        }
    }

    /// <summary>Where a LIFT stands now (a ride row's <c>L7</c>, WarpRows): the laid-out model with that whole id (the field script's own
    /// FLD_OBJ_CNV_RESHND number), its node 0's place — the ride's FLD_MODEL_ADD_TRANSLATE carries it 73 m to the other station. Null when it is not
    /// found once (none, or two) or its nodes cannot be read. Free reads, the game's table asked at most every LiftEveryMs.</summary>
    private static System.Numerics.Vector3? LiftAt(int resId)
    {
        long now = Environment.TickCount64;
        if (now - _liftsAt >= LiftEveryMs)
        {
            _liftsAt = now;
            if (!Native.LayoutModels.TryGet(_lifts)) _lifts.Clear();
        }
        nint at = 0;
        int found = 0;
        foreach (var l in _lifts)
            if (l.ResId == resId) { found++; at = l.At; }
        if (found != 1 || Native.LayoutModels.ReadNodes(at, _liftNode) < 1) return null;
        return _liftNode[0];
    }
    /// <summary>A LIFT SWITCH WHILE ITS LIFT IS AWAY: the switch of a ride row (WarpRows' <c>L</c>) whose lift waits at the other station stands behind
    /// that station's barrier (156_4: placed objects 64013 / 64014, raised until the lift comes) - the game lets no one reach it, so its row says "no
    /// walking route" and a walk to it is refused, where the walk map (which leaves the barriers out: as walls they cut every plan across the ride) had
    /// a route that ended at the barrier. Only when the lift was read (unread: as before).</summary>
    private static bool LiftAway(Entry e)
    {
        foreach (var t in _targets)
        {
            if (t.Warp is not { } w || !t.FieldHit || !w.Cases.Any(c => c.Lift != 0)) continue;
            if (!e.Spots.Any(s => MathF.Abs(s.X - t.X) < LiftSwitchCm && MathF.Abs(s.Z - t.Z) < LiftSwitchCm)) continue;
            if (w.Cases.Where(c => c.Lift != 0).Any(c => LiftAt(c.Lift) == null)) continue;
            if (WarpRows.Landing(w, f => Native.GameFlags.IsSet(f), LiftAt, () => Native.GameTimer.SecondsLeft() is > 0) == null) return true;
        }
        return false;
    }
    private const float LiftSwitchCm = 100f;
    private static readonly List<Native.LayoutModels.Laid> _lifts = new();
    private static readonly System.Numerics.Vector3[] _liftNode = new System.Numerics.Vector3[1];
    private static long _liftsAt = -LiftEveryMs;
    private const long LiftEveryMs = 250;

    /// <summary>A spot's name in the list and in routes: a warp named by its file's word says its lit name while its light is lit — a Sayuri warp
    /// "Golden warp" once its stage's real painting is found (WarpRows.NameNow; Haru, 2026-11-05).</summary>
    // ── SWITCH PUZZLES (Haru, 2026-12-06; plan 2026-12-06-switch-puzzles.md, the words in SwitchPuzzle) ──────────────────────────

    /// <summary>An AIRLOCK of a switch puzzle: a move inside the field (palace_warps.txt) whose hit the game shows only by flags - a lever's
    /// (156_6's floats: 7996 / 7997 / 7998 in the presence slots, RE §132).</summary>
    private static bool IsGate(FieldTarget t) => t.Warp != null && t.FieldHit && IsRealName(t.Name) && !float.IsNaN(t.X) && t.Flags.Any(_switchFlags.Contains);

    /// <summary>The area's SWITCH FLAGS (Compose): its levers' (lever_colours.txt) and what its floats flip or set (gate_toggles.txt). A move counts as
    /// an airlock only when one of them gates it (review 32: "any lever + any flag-gated move" would have taken a lever-lowered ladder for one).</summary>
    private static HashSet<uint> _switchFlags = new();

    private static void ComposeSwitchArea(int major)
    {
        _switchFlags = _targets.Where(t => t.IsAction && t.TextId == PullLeverAction && t.LeverFlag >= 0).Select(t => MementosGates.FullId(t.LeverFlag))
            .Concat(_targets.SelectMany(t => t.Toggles).Select(x => MementosGates.FullId(x.Flag))).ToHashSet();
        _switchArea = Field.IsMetaverse(major) && _switchFlags.Count > 0 && _targets.Any(IsGate) && _targets.Any(t => t.IsAction && t.TextId == PullLeverAction);
    }

    /// <summary>A field whose airlocks levers switch: gated moves and a lever (Okumura's Transfer Lines).</summary>
    private static bool IsSwitchArea() => _switchArea;

    /// <summary>Where an airlock floats Joker (its row's first landing: a float's case is always "*").</summary>
    private static System.Numerics.Vector3? GateLanding(FieldTarget t) => t.Warp is { Cases.Length: > 0 } w ? w.Cases[0].Land : null;

    /// <summary>The airlocks working now, by hit (their flags answered and on).</summary>
    private static HashSet<int> PresentGates() => _targets.Where(t => IsGate(t) && GateOn(t) == true).Select(t => t.Index).ToHashSet();

    /// <summary>Whether an airlock works now: its flags as the list has them, a flag not answered yet read from memory (free); null when unreadable.</summary>
    private static bool? GateOn(FieldTarget t)
    {
        for (int s = 0; s < 6; s++)
        {
            uint f = t.Flags[s];
            if (!FieldTargets.IsUsed(f)) continue;
            bool? on = _flagValue.TryGetValue(f, out bool v) ? v : Native.GameFlags.IsSet(f);
            if (on is not bool b) return null;
            if (s < 3 ? !b : b) return false;
        }
        return true;
    }

    /// <summary>Every airlock of the area for the Puzzle list: the working ones as the field's own rows, the others "dimmed" - once their flags are answered.</summary>
    private static IEnumerable<Entry> GateEntries()
    {
        foreach (var t in _targets.Where(IsGate))
        {
            // its own row, or the row it merged into (the same stand AND landing: two airlocks sharing a stand stay two)
            var land = GateLanding(t);
            var present = _present.FirstOrDefault(e => e.GateHit == t.Index
                || e.GateHit >= 0 && e.Lands is { } l && land is { } gl && System.Numerics.Vector3.Distance(l, gl) < 100f
                   && e.Spots.Any(s => MathF.Abs(s.X - t.X) < 1f && MathF.Abs(s.Z - t.Z) < 1f && MathF.Abs(s.Y - t.Y) < 1f));
            if (present != null) { yield return present; continue; }
            if (GateOn(t) is not bool on) continue;   // unreadable now: the next list
            yield return new Entry(SpotName(t), false, new() { (t.X, t.Y, t.Z) }, Dimmed: !on, GateHit: t.Index, Lands: land);
        }
    }

    private static volatile bool _switchArea;          // the field composed last is a switch area (read by the scan pump)
    private static long _gateWatchAt;
    private const long GateWatchMs = 400;
    private static HashSet<int>? _gatesSeen;          // the airlocks working at the last look, in _gatesField
    private static (int, int, int) _gatesField = (-1, -1, -1);

    /// <summary>WHAT CHANGED (Haru: "when a one close or open the mod will say"; "some airlock when you move pass them they close and open another one"):
    /// on the Flow worker every <see cref="GateWatchMs"/> while Joker is free in a switch area - the airlocks' flags read from memory (free reads, the
    /// same bits BIT_CHK answers); a change from the last look is said by the airlocks' Puzzle numbers, nearest first - "Airlocks 3 and 7 open; 5 and 9
    /// dimmed." - whatever caused it (a lever, the green switch the game sets as he passes), and the list takes it at once. The first look in a field
    /// says nothing.</summary>
    private static void GateWatch(IFlowCaller f)
    {
        if (!Field.JokerCanMove() || Field.InAction() || !Field.TryGetCurrent(out int major, out int minor, out int div) || (major, minor, div) != _loaded
            || !IsSwitchArea()) return;
        var gates = _targets.Where(IsGate).ToList();
        var read = new Dictionary<uint, bool>(_flagValue);
        foreach (uint flag in gates.SelectMany(t => t.Flags).Where(FieldTargets.IsUsed).Distinct())
        {
            if (Native.GameFlags.IsSet(flag) is not bool on) return;   // unreadable now: the next look
            read[flag] = on;
        }
        var now = gates.Where(t => IsPresent(t, read)).Select(t => t.Index).ToHashSet();
        if (_gatesSeen is not { } before || _gatesField != (major, minor, div)) { (_gatesSeen, _gatesField) = (now, (major, minor, div)); return; }
        if (now.SetEquals(before)) return;
        _gatesSeen = now;
        foreach (var kv in read) _flagValue[kv.Key] = kv.Value;
        Compose(major, minor, div);
        var opened = now.Except(before).ToList();
        var dimmed = before.Except(now).ToList();
        if (!TryLocate(f, out var h)) return;
        var rows = GateRows(h);
        float Away(Entry e) => (e.Spots[0].X - h.X) * (e.Spots[0].X - h.X) + (e.Spots[0].Z - h.Z) * (e.Spots[0].Z - h.Z);
        List<int> Numbers(List<int> hits) => hits.Where(rows.ContainsKey).Select(hit => rows[hit]).OrderBy(Away).Select(e => e.Number).ToList();
        string name = rows.Values.FirstOrDefault()?.Name ?? "Airlock";
        if (SwitchPuzzle.ChangeLine(name, Numbers(opened), Numbers(dimmed)) is { } line) Speech.SayEventAsync(line);
        Log($"[Nav] switch puzzle: {opened.Count} airlocks on ({string.Join(",", opened)}), {dimmed.Count} off ({string.Join(",", dimmed)})");
    }

    /// <summary>A bookmark's airlock in a switch area, for the row that has one: its Puzzle number and whether it is off now.</summary>
    private static readonly Dictionary<Entry, (string Name, int Number, bool Dimmed)> _throughGate = new();

    /// <summary>THE BOOKMARK'S AIRLOCK (Haru: "on the bookmark it say by wich one to go to so a player can know"): for each mark, the route planned as if
    /// EVERY airlock worked, and the last airlock it floats through - the one that leads there. The puzzle stays the player's: which lever opens it is
    /// theirs to find. The Flow worker (MapFor).</summary>
    private static void FillThroughGates(Here h, List<Entry> marks)
    {
        _throughGate.Clear();
        if (!Field.IsMetaverse(h.Major) || !IsSwitchArea() || MapFor(h) is not { } map) return;
        var gateHits = _targets.Where(IsGate).Select(t => t.Index).ToHashSet();
        var edges = AllOpenEdges(h, map, gateHits);
        var present = PresentGates();
        Dictionary<int, Entry>? rows = null;
        foreach (var e in marks)
        {
            if (PlanAllOpen(h, map, e, edges) is not { } plan) continue;
            int hit = SwitchPuzzle.LastGate(plan.Select(s => s.Hit), gateHits);
            if (hit < 0) continue;
            rows ??= GateRows(h);
            if (rows.TryGetValue(hit, out var gate)) _throughGate[e] = (gate.Name, gate.Number, !present.Contains(hit));
        }
    }

    /// <summary>The route steps as if EVERY airlock of the area worked: the list's own steps without the airlocks, then each airlock to its landing.</summary>
    private static List<RoutePlanner.Edge> AllOpenEdges(Here h, WalkMap map, HashSet<int> gateHits)
    {
        var edges = EdgesFor(h, map).Where(e => !gateHits.Contains(e.Hit)).ToList();
        foreach (var t in _targets.Where(IsGate))
            if (GateLanding(t) is { } land) edges.Add(new RoutePlanner.Edge(SpotName(t), t.Warp!.Stand, land, null, t.Index));
        return edges;
    }

    /// <summary>A plan from Joker to the row with <paramref name="edges"/>; an OUT-OF-REACH mark stands at Joker's own height under the mark (MapMarks),
    /// off the walk map: then to the open ground nearest the mark on its own floor, as MapMarks looks for it (the first live run: "Objective, north
    /// west, 37 meters, out of reach", no airlock named).</summary>
    private static List<RoutePlanner.Step>? PlanAllOpen(Here h, WalkMap map, Entry e, IReadOnlyList<RoutePlanner.Edge> edges)
    {
        var p = Target(e, h);
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var plan = RoutePlanner.Plan(map, from, new(p.X, p.Y, p.Z), edges);
        if (plan != null || e.MarkFloor is not { } band) return plan;
        System.Numerics.Vector3? best = null;
        float bestD = float.MaxValue;
        for (float dx = -ThroughNearCm; dx <= ThroughNearCm; dx += 50f)
            for (float dz = -ThroughNearCm; dz <= ThroughNearCm; dz += 50f)
                foreach (var q in map.OpenPointsAt(p.X + dx, p.Z + dz, band.Low, band.High))
                {
                    float d = (q.X - p.X) * (q.X - p.X) + (q.Z - p.Z) * (q.Z - p.Z);
                    if (d < bestD) { bestD = d; best = q; }
                }
        return best is { } open ? RoutePlanner.Plan(map, from, open, edges) : null;
    }

    /// <summary>The area's airlock rows by hit, numbered as the Puzzle list numbers them.</summary>
    private static Dictionary<int, Entry> GateRows(Here h)
        => NumberedList(h, Cat.Puzzle).Where(r => r.GateHit >= 0).GroupBy(r => r.GateHit).ToDictionary(g => g.Key, g => g.First());

    /// <summary>WHAT KEEPS A ROW OUT OF REACH in a switch area (Haru, 2026-12-06: "Pull Lever 3, blue, ... no walking route" / "no route"): the FIRST airlock
    /// that is off now on the way planned as if every airlock worked - the one in the way now; null when that way needs none of them (or there is none).
    /// One plan, for the row being said or walked to.</summary>
    private static (string Name, int Number)? BlockingGate(Here h, Entry e)
    {
        if (!Field.IsMetaverse(h.Major) || !IsSwitchArea() || MapFor(h) is not { } map) return null;
        var gateHits = _targets.Where(IsGate).Select(t => t.Index).ToHashSet();
        if (PlanAllOpen(h, map, e, AllOpenEdges(h, map, gateHits)) is not { } plan) return null;
        var present = PresentGates();
        int hit = plan.Select(st => st.Hit).FirstOrDefault(x => x >= 0 && gateHits.Contains(x) && !present.Contains(x), -1);
        return hit >= 0 && GateRows(h).TryGetValue(hit, out var gate) ? (gate.Name, gate.Number) : null;
    }

    /// <summary>THE SWITCH ROUTE TO A LEVER (Haru, 2026-12-06: "can we make a way so a route can be made to the yellow button" - the levers only,
    /// choice A: the Objective and the rest keep their dimmed airlock): the fewest pulls and floats over the walk map's islands and every setting of
    /// the area's switch flags (the levers' own and what the green floats flip, gate_toggles.txt), each airlock working by its hit's flags, from
    /// where Joker stands and the flags now. Null outside a switch area, for a row that is no lever, or when no setting reaches it.</summary>
    private static List<SwitchPuzzle.Step>? SwitchSteps(Here h, Entry e)
    {
        if (!e.Lever || !Field.IsMetaverse(h.Major) || !IsSwitchArea() || MapFor(h) is not { } map) return null;
        var gates = _targets.Where(IsGate).ToList();
        var levers = _targets.Where(t => t.IsAction && t.TextId == PullLeverAction && t.LeverFlag >= 0).ToList();
        // the switch flags: the levers' and what the floats flip, each a bit
        var bits = levers.Select(t => MementosGates.FullId(t.LeverFlag)).Concat(gates.SelectMany(t => t.Toggles).Select(x => MementosGates.FullId(x.Flag)))
                         .Distinct().Select((flag, i) => (flag, i)).ToDictionary(x => x.flag, x => 1 << x.i);
        if (bits.Count == 0 || bits.Count > 8) return null;
        int state = 0;
        foreach (var (flag, bit) in bits)
        {
            if (Native.GameFlags.IsSet(flag) is not bool on) return null;
            if (on) state |= bit;
        }
        int Island(float x, float y, float z) => map.IslandOf(new System.Numerics.Vector3(x, y, z), SwitchIslandCm);
        var model = new List<SwitchPuzzle.Gate>();
        foreach (var t in gates)
        {
            if (GateLanding(t) is not { } land) continue;
            int on = 0, off = 0;
            bool fixedOk = true;
            for (int s = 0; s < 6; s++)
            {
                if (!FieldTargets.IsUsed(t.Flags[s])) continue;
                if (bits.TryGetValue(t.Flags[s], out int bit)) { if (s < 3) on |= bit; else off |= bit; continue; }
                if (Native.GameFlags.IsSet(t.Flags[s]) is not bool now || (s < 3 ? !now : now)) fixedOk = false;
            }
            int flips = 0, sets = 0;
            foreach (var (flag, cond, condOn, set) in t.Toggles)
            {
                // each branch by its condition now (06 to 07: it flips the green while 8002 is on, its first pass sets it); unreadable: effect unknown
                if (cond >= 0 && Native.GameFlags.IsSet(MementosGates.FullId(cond)) is not bool now) { fixedOk = false; continue; }
                if (cond >= 0 && Native.GameFlags.IsSet(MementosGates.FullId(cond)) != condOn) continue;
                if (!bits.TryGetValue(MementosGates.FullId(flag), out int bit)) continue;
                if (set) sets |= bit; else flips |= bit;
            }
            model.Add(new SwitchPuzzle.Gate(t.Index, Island(t.Warp!.Stand.X, t.Warp.Stand.Y, t.Warp.Stand.Z), Island(land.X, land.Y, land.Z), on, off, fixedOk, flips, sets));
        }
        // a lever by where Joker stands to pull it (its row's walk target): the hit itself stands at the wall, off the walk map (the first live run)
        var puzzleRows = NumberedList(h, Cat.Puzzle).Where(r => r.Lever).ToList();
        int LeverIsland(FieldTarget t)
        {
            var row = puzzleRows.FirstOrDefault(r => r.Spots.Any(s => MathF.Abs(s.X - t.X) < 1f && MathF.Abs(s.Z - t.Z) < 1f && MathF.Abs(s.Y - t.Y) < 1f));
            if (row != null) { var at = Target(row, h); int i = Island(at.X, at.Y, at.Z); if (i >= 0) return i; }
            return map.IslandOf(new System.Numerics.Vector3(t.X, t.Y, t.Z), SwitchLeverCm);
        }
        var leverModel = levers.Select(t => new SwitchPuzzle.Lever(t.Index, LeverIsland(t), bits[MementosGates.FullId(t.LeverFlag)])).ToList();
        // the ways that are always open: the climbs and jumps, the moves no flag gates
        var gateHits = gates.Select(t => t.Index).ToHashSet();
        var links = EdgesFor(h, map).Where(x => !gateHits.Contains(x.Hit))
                                    .Select(x => (Island(x.From.X, x.From.Y, x.From.Z), Island(x.To.X, x.To.Y, x.To.Z))).Where(x => x.Item1 >= 0 && x.Item2 >= 0).ToList();
        var p = Target(e, h);
        int start = Island(h.X, h.Y, h.Z), goal = Island(p.X, p.Y, p.Z);
        var route = start < 0 || goal < 0 ? null
            : SwitchPuzzle.Route(start, state, goal, model.Where(g => g.From >= 0 && g.To >= 0).ToList(), leverModel.Where(l => l.Island >= 0).ToList(), links);
        return route;
    }
    private const float SwitchIslandCm = 120f;   // how far from the walk map a stand, a landing or a lever may stand and still be on its island
    private const float SwitchLeverCm = 300f;    // a lever with no row to stand at: its hit, further from the walk map

    /// <summary>The row a switch route step names: a lever's row (by its target's place) or an airlock's (by its hit), as the Puzzle list numbers them.</summary>
    private static Entry? StepRow(Here h, SwitchPuzzle.Step step)
    {
        var puzzle = NumberedList(h, Cat.Puzzle);
        if (!step.IsLever) return puzzle.FirstOrDefault(r => r.GateHit == step.Id);
        var t = _targets.FirstOrDefault(x => x.Index == step.Id && x.IsAction && x.TextId == PullLeverAction);
        return t == null ? null : puzzle.FirstOrDefault(r => r.Lever && r.Spots.Any(s => MathF.Abs(s.X - t.X) < 1f && MathF.Abs(s.Z - t.Z) < 1f && MathF.Abs(s.Y - t.Y) < 1f));
    }

    /// <summary>"Pull Lever 3, Airlock 12 and Airlock 7" - the first four steps by their Puzzle labels, then "and N more".</summary>
    private static string SwitchWords(Here h, List<SwitchPuzzle.Step> steps)
    {
        var names = steps.Take(4).Select(st => StepRow(h, st) is { } r ? Label(r) : st.IsLever ? ModWords.Get("nav.fn.a_lever", "a lever") : ModWords.Get("nav.fn.an_airlock", "an airlock")).ToList();
        string list = names.Count <= 1 ? string.Concat(names) : string.Join(", ", names.Take(names.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + names[^1];
        return steps.Count > 4 ? ModWords.Fill("nav.fn.and_more_2", "{s1}, and {s2} more", ("s1", list), ("s2", steps.Count - 4)) : list;
    }

    /// <summary>The first step's row of the switch route to a lever that has no walking route now (Backspace and P go there first); null when the
    /// lever has a route, or none of the switches reaches it.</summary>
    private static Entry? SwitchFirst(Here h, Entry e, WalkMap map)
    {
        if (!e.Lever || !IsSwitchArea()) return null;
        var p = Target(e, h);
        if (RoutePlanner.Plan(map, new(h.X, h.Y, h.Z), new(p.X, p.Y, p.Z), EdgesFor(h, map)) != null) return null;   // a route as things stand
        return SwitchSteps(h, e) is { Count: > 0 } steps && StepRow(h, steps[0]) is { } first && KeyOf(first) != KeyOf(e) ? first : null;
    }

    /// <summary>"Airlock 12 is dimmed" for a row a dimmed airlock keeps out of reach (its first on the way, else the bookmark's own), else null.</summary>
    private static string? BlockedWords(Here h, Entry e)
        => BlockingGate(h, e) is { } block ? ModWords.Fill("nav.fn.is_dimmed", "{s1} is dimmed", ("s1", GateLabel(block)))
         : _throughGate.TryGetValue(e, out var g) && g.Dimmed ? ModWords.Fill("nav.fn.is_dimmed", "{s1} is dimmed", ("s1", GateLabel((g.Name, g.Number)))) : null;

    /// <summary>"Airlock 12" - with its number when it has one.</summary>
    private static string GateLabel((string Name, int Number) g) => g.Number > 0 ? $"{g.Name} {g.Number}" : g.Name;

    private const float ThroughNearCm = 200f;   // how far round a mark its open ground is looked for (MapMarks' own plain reach)

    /// <summary>", through Airlock 12, dimmed" for a bookmark that has its airlock (<see cref="FillThroughGates"/>), else nothing.</summary>
    private static string ThroughWords(Entry e)
        => _throughGate.TryGetValue(e, out var g)
            ? ModWords.Fill("nav.fn.through", ", through {s1}", ("s1", g.Number > 0 ? $"{g.Name} {g.Number}" : g.Name)) + (g.Dimmed ? ModWords.Get("nav.fn.dimmed", ", dimmed") : "")
            : "";

    /// <summary>", floats up to the north" for an airlock (its stand to its landing), else nothing.</summary>
    private static string FloatWords(Entry e)
    {
        if (e.GateHit < 0 || e.Lands is not { } land || e.Spots.Count == 0) return "";
        var s = e.Spots[0];
        float dx = land.X - s.X, dz = land.Z - s.Z;
        return ", " + SwitchPuzzle.Floats(dx * dx + dz * dz > 50f * 50f ? Compass.Toward(dx, dz) : null, land.Y - s.Y);
    }

    /// <summary>"No route to Objective." - and in a switch area the airlock that keeps it shut: "No route to Objective: Airlock 12 is dimmed."</summary>
    /// <summary>The drawbridges raised in his field now (their parts' res ids), by the live poses <paramref name="live"/>; none when those are another field's.</summary>
    private static List<int> RaisedBridges(Here h, WalkMap.PoseSet live)
        => live.Major != h.Major || live.Minor != h.Minor ? new List<int>()
         : Drawbridges.Raised(WalkMap.MovingIn(h.Major, h.Minor).Select(m => (m.ResId, m.ModelMajor, m.ModelMinor)), live.AnimByRes);

    // the drawbridge reason only while one is still up: _bridgeUp is the last list pass's, and a Backspace after the jaw lowered it said "the
    // drawbridge is up" for a route that failed for another reason (the review, 2026-12-15)
    private static string NoRouteLine(Here h, Entry e)
        => _bridgeUp.Contains(e) && RaisedBridges(h, WalkMap.LivePoses).Count > 0 ? ModWords.Fill("nav.fn.no_route_to_bridge", "No route to {s1}: the drawbridge is up.", ("s1", Label(e)))
         : BlockingGate(h, e) is { } block ? ModWords.Fill("nav.fn.no_route_to_is", "No route to {s1}: {s2} is dimmed.", ("s1", Label(e)), ("s2", GateLabel(block)))
         : _throughGate.TryGetValue(e, out var g) && g.Dimmed ? ModWords.Fill("nav.fn.no_route_to_is", "No route to {s1}: {s2} is dimmed.", ("s1", Label(e)), ("s2", GateLabel((g.Name, g.Number))))
         : ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", Label(e)));

    private static string SpotName(FieldTarget t)
    {
        if (t.Warp is { Lit: not null } warp && t.Name == warp.Word) return WarpRows.NameNow(warp, f => Native.GameFlags.IsSet(f));
        // A PAINTING one walks into: named by the painting it lands him in once he has been in that one (PaintingNames; Haru, 2026-11-28)
        if (t.Warp is { } into && t.Name == PaintingWord && PaintingNames.Here(_loaded.major, _loaded.minor, _loaded.div)
            && WarpRows.Landing(into, f => Native.GameFlags.IsSet(f), LiftAt) is { } land && WalkMap.For(_loaded.major, _loaded.minor) is { } map
            && PaintingNames.At(_loaded.major, _loaded.minor, _loaded.div, map, land) is { } painting && PaintingNames.Seen(_loaded.major, _loaded.minor, painting))
            return ModWords.Fill("nav.fn.painting_of", "{s1} painting", ("s1", painting));
        return t.Name;
    }
    private const string PaintingWord = "Painting";

    private static int _recompose;

    /// <summary>The list again at the next refresh, by a change only a poll sees (a painting entered for the first time: PaintingNames).</summary>
    internal static void RequestRecompose() => Interlocked.Exchange(ref _recompose, 1);

    /// <summary>How the auto walk takes a plan's first step: a warp into its live trigger, with no ledge to face (its landing can be anywhere in the field);
    /// a climb or jump across its ledge; a hook with its anchor in view.</summary>
    private static (float X, float Z)? StepFace(RoutePlanner.Step s) => s.Hit >= 0 ? null : (s.Face.X, s.Face.Y);
    private static PromptZone? StepZone(RoutePlanner.Step s)
        => s.Hit >= 0 ? (Native.HitRecords.TryLive(s.Hit, out var zone, out _) && zone.HasArea ? zone : null)
                      : s.Anchor is { } a ? PromptZone.Anchor(a.X, a.Y, a.Z) : null;

    /// <summary>A CLIMB OR JUMP NO BODY CAN TAKE: its room-model zone (<see cref="FieldTarget.ActionZone"/>) has nowhere Joker's body stands
    /// (<see cref="WalkMap.BodyStandsIn"/>) - the game never offers it, so it is neither listed nor a route step (Haru, 2026-11-14, 155_5: "there is a jump here
    /// the mod sees but there is no actual jump"). Asked of the field's shared walk map (its moving parts in their poses now), once per map; logged once.</summary>
    private static bool NoBodyStands(FieldTarget t)
    {
        if (t.ActionZone is not { } zone || _loaded.major < 0) return false;
        // only the map of the field he stands in: the walk map is one shared map, and asking another field's here (once per action) while the other
        // threads ask for his rebuilt it in turns until the game froze (2026-11-14). Not judged now: listed, as before the rule
        if (!Field.TryGetCurrent(out int major, out int minor, out _) || (major, minor) != (_loaded.major, _loaded.minor)
            || WalkMap.For(major, minor) is not { } map) return false;
        lock (_noBody)
        {
            if (!ReferenceEquals(map, _noBodyMap)) { _noBody.Clear(); _noBodyMap = map; }
            if (_noBody.TryGetValue(t, out bool dead)) return dead;
            // ... nor a Jump that lands where no body stands (its other end's zone)
            dead = !map.BodyStandsIn(zone, t.ActionZoneY) || t.LandingZone is { } land && !map.BodyStandsIn(land, t.LandingZoneY);
            _noBody[t] = dead;
            if (dead) Log($"[Nav] {t.Name} at ({t.X:F0}, {t.Y:F0}, {t.Z:F0}): no body stands in its zone or where it lands - not listed, no route step");
            return dead;
        }
    }
    private static readonly Dictionary<FieldTarget, bool> _noBody = new();
    private static WalkMap? _noBodyMap;

    /// <summary>The links a route may take: a Palace's climbs and jumps (<see cref="Edges"/>); in the real world the exits that
    /// move Joker THROUGH to another part of the same field (<see cref="ThroughEdges"/>: Shibuya's ticket gates).</summary>
    private static IReadOnlyList<RoutePlanner.Edge> EdgesFor(Here h, WalkMap map)
        => Field.IsMetaverse(h.Major) ? (_beamWallsOf == (h.Major, h.Minor) && _beamSteps.Count > 0 ? Edges().Concat(_beamSteps).ToList() : Edges()) : ThroughEdges(h, map);

    private static (int, int, int, WalkMap?, int, int) _throughKey;

    /// <summary>The GUIDED story event now (StoryWays): COUNT[16] / 100 while the game's flag 96 is on, else 0 - two plain reads.</summary>
    private static int StoryEvent() => StoryWays.EventOf(GameFlags.IsSet(GuidedDayFlag), GameFlags.Count(StoryCounter));
    private const uint GuidedDayFlag = 96;
    private const int StoryCounter = 16;

    private static string Stem(Here h) => $"F{h.Major:D3}_{h.Minor:D3}_{h.Div:D2}";
    private static List<RoutePlanner.Edge> _through = new();

    /// <summary>
    /// THROUGH-EXITS (Haru's night, 2026-10-26: Shibuya's underground walkway said "No walking route" eight times — the walkway is
    /// cut by the ticket gates, and the game moves Joker through one when he takes it: GATE_IN_HIKARIE translates his model 3 m,
    /// FHIT_001_002_00): an exit present now whose spot has open ground of two DIFFERENT islands on opposite sides (1.5 – 3.5 m
    /// out along an axis, at its height) links them both ways, named by the exit — routes, lists and walks go "via Go Inside
    /// Ticket Gate" as a Palace's go "via Jump". Built once per field division and walk map (the Flow worker only).
    /// </summary>
    private static List<RoutePlanner.Edge> ThroughEdges(Here h, WalkMap map)
    {
        int story = StoryEvent();
        var key = (h.Major, h.Minor, h.Div, map, _present.Count, story);   // spots join as their flags are answered; a guided day refuses ways
        if (_throughKey == key) return _through;
        var ways = FieldTargets.StoryWayTable();
        string stem = Stem(h);
        var edges = new List<RoutePlanner.Edge>();
        // only the hits whose own script moves Joker on in this field (navmesh\through_exits.txt): "Station Square" and "Central
        // Street" sit between two islands too, but they load another field (the first build linked them, 2026-10-27)
        var through = _targets.Where(t => t.IsThrough).ToList();
        foreach (var e in _present.Where(e => e.IsExit && !e.IsDoor && !e.IsNpc))
            foreach (var s in e.Spots)
            {
                if (through.FirstOrDefault(t => MathF.Abs(t.X - s.X) < 10f && MathF.Abs(t.Z - s.Z) < 10f) is not { } gate) continue;
                // a gate the game REFUSES on this guided day is no way through (the first school morning: the Inogami side's "Go Outside
                // Ticket Gate" says "I'm on the wrong side"; StoryWays)
                if (gate.FieldHit && ways.Refused(story, stem, gate.Index)) continue;
                System.Numerics.Vector3? Near(float x, float z)
                {
                    foreach (var p in map.OpenPointsAt(x, z, s.Y - 150f, s.Y + 150f)) return p;
                    return null;
                }
                System.Numerics.Vector3? Side(float dx, float dz)
                {
                    foreach (float d in new[] { 150f, 250f, 350f }) if (Near(s.X + dx * d, s.Z + dz * d) is { } p) return p;
                    return null;
                }
                // ONE way, as its script moves Joker (through_exits.txt): from the hit, where he stands for its prompt, to where
                // the push lands him. Linked both ways, the platform side's route out said "via Go Inside Ticket Gate" where the
                // game shows "Go Outside Ticket Gate" (review, live 2026-10-27).
                if (!float.IsNaN(gate.PushX))
                {
                    // the hit itself may stand in the gate's barrier (Go Inside's did: live): the ground just behind it, then
                    float len = MathF.Max(1f, MathF.Sqrt(gate.PushX * gate.PushX + gate.PushZ * gate.PushZ));
                    System.Numerics.Vector3? Behind()
                    {
                        foreach (float d in new[] { 0f, 50f, 100f, 150f })
                            if (Near(s.X - gate.PushX / len * d, s.Z - gate.PushZ / len * d) is { } p) return p;
                        return null;
                    }
                    if (Behind() is { } from && Near(s.X + gate.PushX, s.Z + gate.PushZ) is { } to
                        && map.IslandOf(from, 60f) is var fi and >= 0 && map.IslandOf(to, 60f) is var ti and >= 0 && fi != ti)
                        edges.Add(new RoutePlanner.Edge(e.Name, from, to, null, gate.FieldHit ? gate.Index : -1));   // its hit: the walk goes INTO the live trigger, where the game pushes
                    continue;
                }
                foreach (var (dx, dz) in new[] { (1f, 0f), (0f, 1f) })
                {
                    if (Side(dx, dz) is not { } a || Side(-dx, -dz) is not { } b) continue;
                    int ia = map.IslandOf(a, 60f), ib = map.IslandOf(b, 60f);
                    if (ia < 0 || ib < 0 || ia == ib) continue;
                    edges.Add(new RoutePlanner.Edge(e.Name, a, b, null, gate.FieldHit ? gate.Index : -1));
                    edges.Add(new RoutePlanner.Edge(e.Name, b, a, null, gate.FieldHit ? gate.Index : -1));
                }
            }
        if (edges.Count > 0) Log($"[Nav] field {h.Major}_{h.Minor} div {h.Div}: {edges.Count} through-exit way(s): " +
                                 string.Join(", ", edges.Select(x => x.Name).Distinct()));
        (_throughKey, _through) = (key, edges);
        return edges;
    }

    private static float Flat(System.Numerics.Vector3 a, System.Numerics.Vector3 b)
        => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>
    /// THE LIST BY THE ROUTE (Haru, 2026-10-26: "in the pathfinder the things show like 10 meter away but the route says 20 —
    /// we want to show the stuff in the pathfinder like the route so it comes cleaner"): every list, the real world's too, is
    /// ordered by how far the ROUTE walks to each entry (WalkMap.RouteDistance = FindPath's own goal), and says it. An entry
    /// a walk cannot reach is reached through climbs and jumps in a Palace — every category, not only the exits — marked
    /// "via Jump"; one with no way at all stays listed after the others by its straight line, "no walking route" (it used to
    /// DROP OUT and come back as Joker walked — "when I got a little far it disappeared … didn't show till I got really
    /// close", Haru; the 2026-09-28 rule listed only what he could walk to). A climb or jump that lands nowhere now is still
    /// left out (the game offers no prompt there). Fills <see cref="_walk"/>, <see cref="_spot"/>, <see cref="_via"/>,
    /// <see cref="_noRoute"/>; null with no walk map or no ground under Joker (then: straight distance).
    /// </summary>
    private static List<Entry>? ByRoute(Here h, List<Entry> items)
    {
        _passHits = null;
        _inPass = true;
        var timed = System.Diagnostics.Stopwatch.StartNew();
        try { return ByRouteIn(h, items); }
        finally
        {
            _inPass = false;
            _passHits = null;
            // the cost of a pass, its rows with no walk each asking for a trigger and a plan (the session review, 2026-12-15): logged when it shows
            if (timed.ElapsedMilliseconds >= SlowPassMs)
                LogDebug($"[Nav] list pass {timed.ElapsedMilliseconds} ms: {items.Count} rows, {_noRoute.Count} no route, {_bridgeUp.Count} behind a drawbridge");
        }
    }

    private const long SlowPassMs = 40;

    private static List<Entry>? ByRouteIn(Here h, List<Entry> items)
    {
        _walk.Clear();
        _spot.Clear();
        _via.Clear();
        _noRoute.Clear();
        _planGoal.Clear();
        _bridgeUp.Clear();
        if (MapFor(h) is not { } map || map.DistancesFrom(new System.Numerics.Vector3(h.X, h.Y, h.Z)) is not { } field) return null;
        bool palace = Field.IsMetaverse(h.Major);
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var kept = new List<Entry>(items.Count);
        // each row's trigger aim, asked once a pass: the walk's pass and the plan's take the same one (the session review, 2026-12-15)
        var triggers = new Dictionary<Entry, System.Numerics.Vector3?>(ReferenceEqualityComparer.Instance);
        System.Numerics.Vector3? Trigger(Entry e, (float X, float Y, float Z) p)
        {
            if (!triggers.TryGetValue(e, out var t)) triggers[e] = t = TriggerGoal(map, e, p, h, from);
            return t;
        }
        foreach (var e in items)
        {
            if (palace && e.IsAction && !e.IsDoor && LandsNowhere(map, e.Pair)) continue;
            kept.Add(e);
            if (palace && LiftAway(e)) continue;      // behind its station's barrier: no walking route
            float? best = null;
            foreach (var s in e.Spots)
                if (WalkTo(map, field, new(s.X, s.Y, s.Z), palace && e.IsAction && !e.IsDoor) is { } d && (best is null || d < best))
                { best = d; _spot[e] = s; }
            if (best is { } w) _walk[e] = w;
            // its own point out of a walk's reach - a Pull Jaw's spot inside its wall ("Pull Jaw 2, west, 2.5 meters, no walking route" while
            // Backspace walked to it: 152_1, Haru, 2026-12-15), a door's past it: the place in its trigger P and Backspace walk to (TriggerGoal)
            else if (Trigger(e, e.Nearest(h)) is { } stand && map.RouteDistance(field, stand) is { } toStand)
            { _walk[e] = toStand; _planGoal[e] = stand; }
        }
        // Through climbs and jumps (P, `\` and Backspace take the same plan): the walk to the first action, then straight
        // lines between the landings and the next spots — the order only; the row says the route's own length (Describe).
        if (kept.Any(e => !_walk.ContainsKey(e)) && EdgesFor(h, map) is { Count: > 0 } edges)
        {
            foreach (var e in kept.Where(e => !_walk.ContainsKey(e)))
            {
                var p = e.Nearest(h);
                var plan = RoutePlanner.Plan(map, from, new(p.X, p.Y, p.Z), edges);
                // its own point past its wall: where P and Backspace aim, in its trigger (TriggerGoal)
                if (plan is not { Count: > 1 } && Trigger(e, p) is { } trigger
                    && RoutePlanner.Plan(map, from, trigger, edges) is { Count: > 1 } toTrigger)
                { plan = toTrigger; _planGoal[e] = trigger; }
                if (plan is not { Count: > 1 }) continue;
                float walk = map.RouteDistance(field, plan[0].Goal) ?? 0f;
                for (int i = 1; i < plan.Count; i++) walk += Span(plan[i - 1]) + Flat(plan[i - 1].Land, plan[i].Goal);
                _walk[e] = walk;
                _spot[e] = p;
                _via[e] = ViaWords(plan.Where(st => st.Action != null).Select(st => st.Action!).ToList());
            }
        }
        foreach (var e in kept) if (!_walk.ContainsKey(e)) _noRoute.Add(e);
        if (palace && _noRoute.Count > 0)
            try { MarkBridgeUp(h, map); }
            catch (Exception ex) { LogError($"[Nav] the drawbridge check failed: {ex.GetType().Name}: {ex.Message}"); }
        float Straight(Entry e) { var p = e.Nearest(h); return (p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z); }
        return kept.Where(_walk.ContainsKey).OrderBy(e => _walk[e]).Concat(kept.Where(_noRoute.Contains).OrderBy(Straight)).ToList();
    }

    /// <summary>"Climb, Jump 4 times": the same action in a row said once with its count (the escape's stepping stones read
    /// "via Jump, Jump, Jump, Jump", 2026-10-27).</summary>
    internal static string ViaWords(IReadOnlyList<string> actions)
    {
        var parts = new List<string>();
        for (int i = 0; i < actions.Count; )
        {
            int j = i;
            while (j < actions.Count && actions[j] == actions[i]) j++;
            parts.Add(j - i == 1 ? actions[i] : ModWords.Fill("nav.fn.times", "{s1} {s2} times", ("s1", actions[i]), ("s2", j - i)));
            i = j;
        }
        return string.Join(", ", parts);
    }

    /// <summary>How far P's route walks to the entry the row describes (cm): the route itself (through its climbs and jumps,
    /// leg by leg, as `\` adds them up), so the row and "Route to …" say one number; null when there is none.</summary>
    private static float? RouteLength(WalkMap map, Here h, Entry e)
    {
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var p = Target(e, h);
        // the list aimed it at its trigger (TriggerGoal): the same aim, or the row's number and its route would come from two
        var goal = _planGoal.TryGetValue(e, out var trigger) ? trigger : new System.Numerics.Vector3(p.X, p.Y, p.Z);
        if (_via.ContainsKey(e) && RoutePlanner.Plan(map, from, goal, EdgesFor(h, map)) is { Count: > 1 } plan)
        {
            float walked = 0;
            var at = from;
            foreach (var step in plan)
            {
                if (map.PathLength(at, step.Goal) is not { } leg) return null;
                walked += leg + Span(step); at = step.Land;
            }
            return walked;
        }
        return map.PathLength(from, goal, AvoidOf(e));
    }

    /// <summary>A climb's or jump's own span, its spot to its landing (cm; 0 for the last step, a walk): a via row counts it —
    /// "Jump, west, 1.2 meters, via Jump" was the next stepping stone's jump 4 m away across the gap (the escape, 2026-10-27).</summary>
    private static float Span(RoutePlanner.Step step) => step.Action == null ? 0f : System.Numerics.Vector3.Distance(step.Goal, step.Land);

    /// <summary>A climb or jump that cannot be done NOW: it lands on MOVING collision (WalkMap.MovingCovers — a pose of a
    /// model the script moves) and the map has no ground there in the pose the game plays (RE_FINDINGS §82: the Castle Gate's
    /// shortcut climb while the shortcut is shut — the game raises no prompt). Landings off the map for other reasons are
    /// left as they were.</summary>
    internal static bool LandsNowhere(WalkMap map, System.Numerics.Vector3? landing)
        => landing is { } p && map.MovingCovers(p) && map.IslandOf(p, ActionReach) < 0;

    /// <summary>The walk rule for one spot. A climb's or a jump's spot stands on its own ground (1721 of 1736 within 25 cm:
    /// walktest --act-reach), and the game raises its prompt within about 70 cm (the casino's first jump): Joker's ground must
    /// come within <see cref="ActionReach"/> of it. The plain rule's 3 m took the jump just used, across the gap, for one
    /// 0.2 m away — its walk stopped at the edge with no prompt (the casino, 2026-10-19). A spot with no ground that close (a
    /// few over the walk map's holes) keeps the plain rule.</summary>
    internal static float? WalkTo(WalkMap map, WalkMap.DistanceField field, System.Numerics.Vector3 at, bool action)
        => !action ? map.RouteDistance(field, at)
           : map.RouteDistance(field, at, ActionReach) ?? (map.IslandOf(at, ActionReach) < 0 ? map.RouteDistance(field, at) : null);
    private const float ActionReach = 100f;   // cm

    /// <summary>The current category, NEAREST FIRST (Haru: "let's make it by distance" — P4G's
    /// other order, by name, can come back as a toggle). Distance is to the nearest spot of each
    /// entry, measured when the key is pressed — in a Palace the WALKING distance, and only what can be walked to;
    /// <see cref="_index"/> is set to the remembered selection's row in this order, or -1.</summary>
    private static List<Entry> CurrentList(Here h)
    {
        var list = ListFor(h, Current(Field.IsMetaverse(h.Major)));
        _index = list.FindIndex(e => KeyOf(e) == _selectedKey);
        // the chased one moved: his sides are other trigger lines now - the selection stays on him, his first row
        if (_index < 0 && _selectedKey.StartsWith("runner#", StringComparison.Ordinal) && _selectedKey.LastIndexOf('#') is var cut and > 7)   // lang: mod text
        {
            string who = _selectedKey[..(cut + 1)];
            _index = list.FindIndex(e => KeyOf(e).StartsWith(who, StringComparison.Ordinal));
            if (_index >= 0) { _selectedKey = KeyOf(list[_index]); _selected = list[_index]; }
        }
        return list;
    }

    /// <summary>A category's list as the keys read it (<see cref="CurrentList"/>'s order: <see cref="ByRoute"/>). Fills
    /// <see cref="_walk"/> / <see cref="_spot"/> / <see cref="_via"/> / <see cref="_noRoute"/> for THIS category: the one
    /// computed last is the one they describe.</summary>
    private static List<Entry> ListFor(Here h, Cat cat)
    {
        float Distance(Entry e) { var p = e.Nearest(h); return (p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z); }
        // numbered BEFORE the fog (a door keeps its number as the map clears), but after what is never listed now: a climb or jump
        // that lands nowhere in the pose the game plays (ByRoute's own rule) — the Castle Gate read "Climb 1" alone and "Jump Down
        // 1, 6, 4, 2" (check-run 2026-10-28)
        var all = NumberedList(h, cat);
        // A PALACE lists only what its minimap has revealed, the map growing as Joker explores — as Mementos lists only the pieces he
        // knows (Haru, 2026-10-25: "in normal palices we don't filter like mementos the explored and unexplored wich is bad, we
        // want to be like mementos only show what the game show and when exploreing show the map bit by bit"). Unexplored lists
        // the hidden areas themselves; the Shadows keep the minimap's own rule; Bookmarks are the game's marks.
        if (cat is not (Cat.Unexplored or Cat.Shadows or Cat.Marks or Cat.Player) && !(cat == Cat.Puzzle && IsSwitchArea())
            && Field.IsMetaverse(h.Major) && !MementosFloor.IsGenerated(h.Major, h.Minor)
            && !ModSettings.GetBool(TestNoFogKey, false) && PalaceMap.For(h.Major, h.Minor, h.Div) is { } map)
        {
            int before = all.Count;
            // what lies in the room or corridor he stands in shows: he is in it. The minimap draws no duct, so a duct's far end fell under the fog of the room
            // beneath it (153_3's crawl to the control room: "Emerge 2" hidden all the way through; Haru, 2026-11-04: "the mod didn't show the exit for it")
            var mine = RoomGuide.Space(h.Major, h.Minor, h.Div, Places)?.Room;
            bool InMine((float X, float Y, float Z) p) => mine != null && WalkMap.InOrBeside(mine, new System.Numerics.Vector3(p.X, p.Y, p.Z), RoomThingCm);
            all = all.Select(e => e with { Spots = e.Spots.Where(p => (map.Shows(p.X, p.Y, p.Z) || InMine(p)) && !(cat == Cat.Exits && SafeRoomUnmarked(h, map, p))).ToList() }).Where(e => e.Spots.Count > 0).ToList();
            if (all.Count < before) LogDebug($"[Nav] fog hides {before - all.Count} of {before} in {cat}");
        }
        // Shadows by the ROUTE too, as every list (Haru, 2026-11-25: the list said 13 meters, targeting 93 - "I think the route we didn't apply it for
        // the shadows yet"): nearest by walking first, the walk said; one on a ledge or behind a wall with no way stays listed after them,
        // "no walking route" (it was the straight line, like the minimap's dots)
        var sorted = ByRoute(h, all) ?? all.OrderBy(Distance).ToList();
        if (cat == Cat.Marks) FillThroughGates(h, sorted);
        return cat == Cat.Palace ? sorted.OrderBy(e => e.Hops).ToList()
             // the codes' own order, start to finish; the levers after them, nearest by the route first
             // a switch area's airlocks after its levers (Haru: "the buttons first ... then the airlock below them")
             : cat == Cat.Puzzle ? sorted.OrderBy(e => e.PuzzleRow >= 0 ? DigitRows.Order(FieldTargets.DigitRowTable()[e.PuzzleRow]) : e.GateHit >= 0 ? int.MaxValue : int.MaxValue - 1).ToList()
             : sorted;
    }

    /// <summary>A door to a safe room the game's map does not mark yet: Exits waits for the mark (Haru, 2026-11-02: "only show the safe rooms are show and in this area"). Every Safe Room mark
    /// hangs on a flag of its own, set by a hidden block near the door (RE_FINDINGS §112), so the door can be in sight first; Doors still lists it. Its mark is the nearest on the field's
    /// sheet: within 8 m for 31 of the 33 doors, 20 and 24 m for the other two. No such mark on the sheet: the fog's word stands.</summary>
    private static bool SafeRoomUnmarked(Here h, PalaceMap.Map map, (float X, float Y, float Z) at)
    {
        _palaceDoors ??= FieldTargets.PalaceExits();
        if (!PalaceGraph.LeadsToSafeRoom(_palaceDoors, h.Major, h.Minor, at.X, at.Z, SafeRoomMinorOf)) return false;
        return map.Marks?.Where(i => i.Type == SafeRoomMark).MinBy(i => (i.X - at.X) * (i.X - at.X) + (i.Z - at.Z) * (i.Z - at.Z)) is { Shown: false };
    }
    private const int SafeRoomMark = 4;   // WayOutMarks' "Safe Room"

    /// <summary>A category's things of one name numbered (<see cref="SameNames"/>; Haru, 2026-10-28: "put numbers for them …
    /// listen 1 2 etc") — by where each stands, a person by the file's placement (people shuffle about), a Shadow by its slot.</summary>
    private static List<Entry> Numbered(List<Entry> all)
    {
        var items = new List<SameNames.Item>(all.Count);
        foreach (var e in all)
        {
            var p = e.Spots.Count > 0 ? e.Spots[0] : default;
            int placed = e.NpcId >= 0 ? _npcSpots.FindIndex(s => s.FbnId == e.NpcId) : -1;
            if (placed >= 0) p = (_npcSpots[placed].X, _npcSpots[placed].Y, _npcSpots[placed].Z);
            items.Add(new(BaseName(e.Name), p.X, p.Z, e.ShadowSlot));
        }
        int[] numbers = SameNames.Numbers(items);
        return all.Select((e, i) => numbers[i] == e.Number ? e : e with { Number = numbers[i] }).ToList();
    }

    /// <summary>The entry as its category numbers it — "Near …" picks among them all.</summary>
    private static Entry AsListed(Here h, Entry e)
    {
        if (e.ShadowSlot >= 0) return e;
        string key = KeyOf(e);
        return NumberedList(h, ListedCat(h, e)).FirstOrDefault(x => KeyOf(x) == key) ?? e;
    }

    /// <summary>The category a list row of the field's own belongs to (not a Shadow's, a mark's or a room's view).</summary>
    private static Cat ListedCat(Here h, Entry e)
    {
        bool metaverse = Field.IsMetaverse(h.Major);
        return e.Story ? Cat.Marks : e.PuzzleRow >= 0 || metaverse && (e.Lever || e.GateHit >= 0 && IsSwitchArea()) ? Cat.Puzzle : e.IsNpc ? Cat.Npcs : e.IsExit ? Cat.Exits : e.IsPlace ? Cat.Places : metaverse && e.IsDoor ? Cat.Doors
             : metaverse && e.IsAction ? Cat.Actions : Cat.Interactables;
    }

    /// <summary>A category numbered: all of it but what is never listed now — a climb or jump that lands nowhere in the pose the
    /// game plays (ByRoute's own rule).</summary>
    private static List<Entry> NumberedList(Here h, Cat cat)
    {
        var unsorted = Unsorted(h, cat);
        if (Field.IsMetaverse(h.Major) && MapFor(h) is { } walk)
            unsorted = unsorted.Where(e => !(e.IsAction && !e.IsDoor && LandsNowhere(walk, e.Pair))).ToList();
        // each thing keeps the number its own category gave it; Puzzle numbers its levers (a pedestal's label is its row's, DigitRowWatch)
        return cat is Cat.Room or Cat.Palace ? unsorted : Numbered(unsorted);
    }

    /// <summary>What is SAID for the entry's name: with its number ("Door 2") — after the name's first part when it has a
    /// qualifier: "Hiding spot 5, face east" (it read "Hiding spot, face east 5", counted per facing; check-run 2026-10-28). The
    /// plain name stays what the auto walk matches against the game's prompt.</summary>
    private static string Label(Entry e)
    {
        // a pedestal of a code row: "Blue 2, on" by its light now (DigitRows); its row's check, the game's name and the row as the lights read
        if (e.PuzzleRow >= 0 && e.PuzzleRow < FieldTargets.DigitRowTable().Count && FieldTargets.DigitRowTable()[e.PuzzleRow] is var row)
            return DigitRowWatch.Label(row, e.Name);   // by the pedestals' lights now (the game's own animation)
        // the mod's own names in the game's language as they are SAID (NavNames); the English stays the entry's own
        if (e.Number <= 0 || e.Name.Length == 0) return NavNames.Say(e.Name);
        string head = BaseName(e.Name);
        return $"{NavNames.Say(head)} {e.Number}{NavNames.SayTail(e.Name[head.Length..])}";
    }

    /// <summary>A name's first part, before its first ", ": the things numbered together ("Hiding spot, face east" and "Hiding
    /// spot, face north" are both Hiding spots).</summary>
    private static string BaseName(string name) => name.IndexOf(", ", StringComparison.Ordinal) is var i and > 0 ? name[..i] : name;

    /// <param name="from">The map cursor's spot (the scanner inside it): the way, the distance and the height from there; null: from Joker.</param>
    private static string Describe(Entry e, Here h, int index, int count, Here? from = null)
    {
        var p = Target(e, h);
        var o = from ?? h;
        float straight = MathF.Sqrt((p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z)) / 100f;   // world unit = cm
        // the route's own length (one route a key press), else the list's walk, else the straight line; from the cursor its own route
        float metres = from != null ? (MapFor(h) is { } fm && RouteLength(fm, o, e) is { } fromRoute ? fromRoute / 100f : straight)
                     : _walk.ContainsKey(e) && MapFor(h) is { } map && RouteLength(map, h, e) is { } route ? route / 100f
                     : _walk.TryGetValue(e, out float walk) ? walk / 100f : straight;
        string distance = ModWords.Meters(metres, metres < 10 ? "F1" : "F0");
        string direction = straight < 0.5f ? ModWords.Get("nav.rail.here", "here") : Compass.Toward(p.X - o.X, p.Z - o.Z);
        // (the list's "via" is Joker's way: from the cursor only what holds anywhere)
        string via = e.OutOfReach ? ModWords.Get("nav.fn.out_of_reach", ", out of reach") : from != null ? "" : _via.TryGetValue(e, out var actions) ? ModWords.Fill("nav.fn.via", ", via {s1}", ("s1", actions)) : _noRoute.Contains(e) ? (_bridgeUp.Contains(e) ? ModWords.Get("nav.fn.drawbridge_up", ", the drawbridge is up") : ModWords.Get("nav.fn.no_walking_route", ", no walking route")) : "";
        // the game's own map draws a SEALED DOOR there (minimap mark 12, shown by its story flag): the escape's "headin'
        // backwards" Iron Bars (152_2, 2026-10-27) — a dead end the game turns you back from
        if (Sealed(h, e)) via = ModWords.Get("nav.fn.sealed", ", sealed") + via;
        if (e.Off) via = ModWords.Get("nav.fn.off", ", off") + via;   // a camera switched off or between its blinks (Native.Cameras)
        // a switch area: what keeps a row with no route out of reach - the first dimmed airlock on its way (Haru, 2026-12-06)
        if (from == null && e.Lever && _noRoute.Contains(e) && SwitchSteps(h, e) is { Count: > 0 } steps) via = ModWords.Fill("nav.fn.via", ", via {s1}", ("s1", SwitchWords(h, steps)));
        else if (from == null && (e.OutOfReach || _noRoute.Contains(e)) && BlockingGate(h, e) is { } block
            && !(_throughGate.TryGetValue(e, out var through) && through.Dimmed && through.Number == block.Number)) via += ModWords.Fill("nav.fn.is_dimmed_2", ", {s1} is dimmed", ("s1", GateLabel(block)));
        // a Shadow: is it looking Joker's way (Haru, 2026-10-17: "like p4g")
        string looks = e.ShadowSlot >= 0 && ShadowFacing.Words(p.X, p.Z, e.Facing.X, e.Facing.Z, h.X, h.Z) is { } w ? $", {w}" : "";
        // and what the GAME says it makes of him (Haru, 2026-11-25: "if the shadow is suspicious in the wording"): its own states, 5 / 6
        // suspicious, 4 / 19 chasing (RE_FINDINGS 138)
        if (e.ShadowSlot >= 0) looks += ShadowStateWord(e.ShadowSlot);
        // U's area row stands in no list the player can walk: no "1 of 12"
        return $"{Spoken(e, h, p)}{ThroughWords(e)}, {direction}, {distance}{Height(o, p)}{FloatWords(e)}{looks}{via}{(e.Goal != null || index < 0 ? "" : $", {ModWords.Of(index + 1, count)}")}";
    }

    /// <summary>", suspicious" (the game's states 5, 6), ", chasing" (4, 19) or nothing, read live for the Shadow in <paramref name="slot"/>.</summary>
    private static string ShadowStateWord(int slot)
    {
        var symbols = new List<Shadows.Symbol>();
        if (!Shadows.TryGet(symbols) || symbols.FindIndex(s => s.Slot == slot) is not (int i and >= 0)) return "";
        return ChaseWatch.Chasing(symbols[i].State) ? ModWords.Get("nav.fn.chasing", ", chasing") : symbols[i].State is 5 or 6 ? ModWords.Get("nav.fn.suspicious", ", suspicious") : "";
    }

    /// <summary>The entry is a thing a Sealed Door mark (type 12) the minimap shows now seals (<see cref="SealedBy"/>).</summary>
    private static bool Sealed(Here h, Entry e)
        => Field.IsMetaverse(h.Major) && PalaceMap.For(h.Major, h.Minor, h.Div) is { } m
           && m.Icons.Any(i => i.Type == 12 && i.Shown && SealedBy(i.X, i.Z).Any(owned => SameThing(owned, e)));

    /// <summary>What a Sealed Door mark at (x, z) seals (MarkRules.Sealed): of the field's own spots, the one nearest it within
    /// <see cref="SealedCm"/> and its namesakes there — not a person, a door (it says "Locked" itself) or an action (a jump
    /// beside the bars still works) or a story spot (no thing to seal: "Story spot, sealed" took the mark's place; the evening review,
    /// 2026-11-15); a chest or a Shadow is never in this list (review, 2026-10-27: "Chest, sealed").</summary>
    private static List<Entry> SealedBy(float x, float z)
    {
        var near = _present.Select(e => (e, s: e.Spots.MinBy(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z)))).ToList();
        var owned = MarkRules.Sealed((x, z), near.Select(n => (n.s.X, n.s.Z, !n.e.IsNpc && !n.e.IsDoor && !n.e.IsAction && !n.e.Story, n.e.Name)).ToList(), SealedCm);
        return near.Where((n, i) => owned[i]).Select(n => n.e).ToList();
    }

    /// <summary>One thing, though a list may hold a copy with fewer spots (the fog's filter).</summary>
    private static bool SameThing(Entry a, Entry b)
        => a.Name == b.Name && a.Spots.Any(s => b.Spots.Any(t => MathF.Abs(s.X - t.X) < 1f && MathF.Abs(s.Z - t.Z) < 1f));
    private const float SealedCm = 300f;
    private const string SealedMark = "Sealed Door";   // PalaceMap's name for mark 12

    /// <summary>An entry's spoken name: a Palace door says what the mod has learned of it FIRST (Haru, 2026-09-28: "mark
    /// them in the pathfinder, e.g. open door, locked door") — "Open door", "Locked door to Underground Prison", plain
    /// "Door" when not tried yet (DoorStates). With its number (<see cref="Label"/>); a pair already heard says so after its
    /// name: "Listen 2, heard" (Claude's idea, Haru 2026-10-28: yes).</summary>
    private static string Spoken(Entry e, Here h, (float X, float Y, float Z) p)
    {
        string name = Label(e);
        if (e.Colour != null) name = ModWords.Fill("nav.fn.colour_name", "{s1} {s2}", ("s1", NavNames.Say(e.Colour)), ("s2", name));
        if (e.Heard) name += ModWords.Get("nav.fn.heard", ", heard");
        if (e.Tag != null) name += $", {NavNames.Say(e.Tag)}";   // a lever's colour (Haru: "Pull Lever 2, blue")
        // ... and its switch now (Haru: "if they are pressed or not"): the flag its script keeps
        if (e.LeverFlag >= 0 && Native.GameFlags.IsSet(MementosGates.FullId(e.LeverFlag)) is bool pulled) name += pulled ? ModWords.Get("nav.fn.pulled", ", pulled") : ModWords.Get("nav.fn.not_pulled", ", not pulled");
        if (e.Dimmed) name += ModWords.Get("nav.fn.dimmed", ", dimmed");          // an airlock its levers keep off now
        // THE RIGHT LEVERS while the Third Eye is held (Haru, 2026-11-15: "let's make it only with third eye"): what the eye shows a sighted player in
        // Kamoshida's lever rooms, where Morgana sends him to it; the pair comes from the game's scripts (navmesh\right_levers.txt)
        if (e.RightLever && Field.ThirdEyeHeld()) name += RightLeverWord;
        if (!e.IsDoor || name.Length == 0) return name;
        // "Open door" in English; each language places the word its own way ("Porte ouverte")
        string named = GameLanguage.Code == "EN" ? char.ToLowerInvariant(name[0]) + name[1..] : name;   // lang: id
        return DoorStates.Of(h.Major, h.Minor, p.X, p.Z) switch
        {
            DoorStates.State.Passed => ModWords.Fill("nav.fn.open_door", "Open {s1}", ("s1", named)),
            DoorStates.State.Locked => ModWords.Fill("nav.fn.locked_door", "Locked {s1}", ("s1", named)),
            _ => name,
        };
    }

    /// <summary>
    /// ", above" / ", below" when the thing stands on another level (Disco / WotR: past 1.5 m) — a Palace ledge, a
    /// balcony, the station's upper floor. The distance above stays flat, so without this "north, 3 meters" can be a
    /// floor up. Compared FLOOR to floor: a trigger's centre floats up to ~1.2 m over its floor (RE_FINDINGS §57a),
    /// so the target is first put on the walk map's ground under it; Joker's position is his feet.
    /// </summary>
    private static string Height(Here h, (float X, float Y, float Z) p)
    {
        float y = p.Y;
        if (MapFor(h) is { } map && map.TrySnap(new System.Numerics.Vector3(p.X, p.Y, p.Z), out var node))
            y = map.CentreOfNode(node).Y;
        float dy = y - h.Y;
        return dy > HeightStep ? ModWords.Get("nav.fn.above", ", above") : dy < -HeightStep ? ModWords.Get("nav.fn.below", ", below") : "";
    }
    private const float HeightStep = 150f;   // cm

    /// <param name="jump">Shift + [ / ]: to the list's first (dir &lt; 0) or last entry.</param>
    private static void Step(IFlowCaller f, int dir, bool jump = false)
    {
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: false);
        RefreshNpcs(h);
        if (_category == Cat.Palace) (_category, _selectedKey) = (Cat.Exits, "");   // U's area row is in no list to step through: the entry keys go on in Exits
        var list = CurrentList(h);
        if (list.Count == 0)
        {
            var cat = Current(Field.IsMetaverse(h.Major));
            Speech.SayAsync(NoneLine(cat));
            return;
        }
        // No wrap-around (Haru): the ends of a list are landmarks, so stop on them.
        int was = _index;
        _index = jump ? (dir < 0 ? 0 : list.Count - 1)
            : _index < 0 ? (dir > 0 ? 0 : list.Count - 1) : Math.Clamp(_index + dir, 0, list.Count - 1);
        // an entry with the very key of the one left (a true duplicate) is stepped over: the selection finds the first of
        // them again and ] would stay put
        if (!jump && was >= 0)
            while (_index != was && KeyOf(list[_index]) == KeyOf(list[was]) && _index + dir >= 0 && _index + dir < list.Count) _index += dir;
        // duplicates running to the list's end: back where it was, so the end of list sound plays (review minor, 10-28)
        if (was >= 0 && _index != was && KeyOf(list[_index]) == KeyOf(list[was])) _index = was;
        _selectedKey = KeyOf(list[_index]);
        _selected = list[_index];
        // pressed past the end: the END OF LIST sound, not the step's (Haru, 2026-10-18); the entry is read again
        // in the map cursor (Haru, 2026-11-25: "I don't want to make it jump to the target, let's make it like the normal scanner"): the row heard and
        // said from the CURSOR; P puts its beacon on (CursorGuide), P twice takes the cursor there. The Player row is its name and Joker's knocks.
        var ear = EarOf(h);
        if (was >= 0 && was == _index) { Audio.UiSounds.Edge?.Play(); SpotSound(list[_index], ear); }
        else Sound(list[_index], ear);
        Speech.SayAsync(MapCursor.IsOpen ? CursorLine(list[_index], h, ear, _index, list.Count) : Describe(list[_index], h, _index, list.Count));
    }

    /// <summary>A row in the map cursor's scanner: as any row, from the cursor - the Player row too, its way and distance (Haru, 2026-11-25: "joker is appearing
    /// but not with like 6 meters like the others"), "Joker, here." with the cursor on him.</summary>
    private static string CursorLine(Entry e, Here h, Here ear, int index, int count)
    {
        if (_category == Cat.Player && (h.X - ear.X) * (h.X - ear.X) + (h.Z - ear.Z) * (h.Z - ear.Z) < HereCm * HereCm && MathF.Abs(h.Y - ear.Y) < HereCm)
            return ModWords.Fill("nav.fn.here", "{s1}, here.", ("s1", e.Name));
        return Describe(e, h, index, count, ear);
    }

    /// <summary>Where the scanner is heard and measured from: Joker, or the map cursor while it is open.</summary>
    private static Here EarOf(Here h) => MapCursor.IsOpen && Ear.Cursor is { } c ? h with { X = c.X, Y = c.Y, Z = c.Z } : h;

    /// <summary>P IN THE MAP CURSOR (Haru, 2026-11-25: "let's make it like the normal scanner with beacon route etc, but double P in it will jump you to the
    /// target"): the selected row's beacon, its route from the CURSOR (RouteGuide follows the cursor, north up, and ends with it); on the row it guides
    /// already, off; P twice quickly, the cursor goes to the row (the Player row: back on Joker, his knocks).</summary>
    /// <param name="pressedAt">When P was pressed: a double press is timed there, not when the job runs behind a slow one (review, 2026-11-25).</param>
    internal static void CursorGuide(long pressedAt)
    {
        if (!Flow.TryPost(f =>
        {
            bool twice = pressedAt - _lastCursorP < HuntDoubleMs;
            _lastCursorP = pressedAt;
            if (!MapCursor.IsOpen || Ear.Cursor is not { } c || !TryLocate(f, out var h)) return;
            Rebuild(f, h, force: false);
            var list = CurrentList(h);
            if (_index < 0 || _index >= list.Count) { Speech.SayAsync(ModWords.Get("nav.fn.nothing_selected", "Nothing selected.")); return; }
            var e = list[_index];
            if (twice)
            {
                _lastCursorP = 0;
                if (_guide.ForCursor) _guide.Stop(null);
                CursorTo(e, h);
                Speech.SayAsync(_category == Cat.Player ? ModWords.Get("nav.fn.on_you", "On you.") : ModWords.Fill("nav.fn.at", "At {s1}.", ("s1", Label(e))));
                return;
            }
            if (_guide.ForCursor && _guidedKey == KeyOf(e)) { _guide.Stop(ModWords.Get("nav.fn.beacon_off", "Beacon off.")); return; }
            _palaceGoal = null;   // the cursor's route is no Palace row's door-to-door guidance (a hunt lets go by itself: ShadowHunt, ForCursor)
            StartGuide(f, eyeOnly: false, from: h with { X = c.X, Y = c.Y, Z = c.Z });
        })) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy."));
    }
    private static long _lastCursorP;

    private static void Category(IFlowCaller f, int dir)
    {
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: true);   // a deliberate key press is the moment to ask the flags again
        RefreshNpcs(h);
        // Categories WRAP (entries do not — Haru). A category with NOTHING in it right now is skipped, in the Palaces and the
        // real world alike (Haru, 2026-09-28: "hide … any category that doesn't have a thing") — counted by the list the keys
        // would read (a Palace's walk rule included), so "N P Cs, 0" or "Treasures, 0" is never offered.
        bool metaverse = Field.IsMetaverse(h.Major);
        var order = Order(metaverse);
        int at = Array.IndexOf(order, Current(metaverse));
        if (at < 0) at = Array.IndexOf(order, Cat.Exits) + (dir > 0 ? 0 : 1);   // on U's area row, which is in no category: on from Exits
        List<Entry>? list = null;
        for (int tries = 0; tries < order.Length && list == null; tries++)
        {
            at = ((at + dir) % order.Length + order.Length) % order.Length;
            var candidate = ListFor(h, order[at]);
            if (candidate.Count > 0) { _category = order[at]; list = candidate; }
        }
        if (list == null) { Speech.SayAsync(ModWords.Get("nav.fn.nothing_here", "Nothing here.")); return; }
        Land(list, h);
    }

    /// <summary>A category LANDS ON ITS FIRST ENTRY, said with it (Haru, 2026-10-17: "when you move in any category let's make it stop at the first item in
    /// the list as well"): the category's sound, the name and count, the nearest entry. - / = and the number keys alike.</summary>
    private static void Land(List<Entry> list, Here h)
    {
        _index = 0;
        _selectedKey = KeyOf(list[0]);
        _selected = list[0];
        Audio.UiSounds.Category?.Play();   // categories LOOP: no end-of-list sound (Haru, 2026-10-18)
        bool cursor = MapCursor.IsOpen;
        var ear = EarOf(h);
        SpotSound(list[0], ear);             // the flip alone, no item tick on top of it (Haru, 2026-10-18: "the item and the category sound play together")
        Speech.SayAsync(ModWords.Fill("nav.rail.category_line", "{s1}, {s2}. {s3}", ("s1", CategoryName(_category)), ("s2", list.Count),
            ("s3", cursor ? CursorLine(list[0], h, ear, 0, list.Count) : Describe(list[0], h, 0, list.Count))));
    }

    private const int VkDigit0 = 0x30;   // the number keys above the letters: 0x30 + the digit

    /// <summary>THE NUMBERS' CATEGORIES, by digit 0 - 9 (Haru, 2026-12-06): "the most important category should be first" - Shadows, Doors, chests; Exits on 9,
    /// Bookmarks on 0; the same number the same thing in a Palace and Mementos wherever both have it (Mementos: Items on 2, Doors last on 8; no hiding spots,
    /// so its 4 says so). The real world its OWN, short ("we want in the real world to have its numbers so make it shorter and only exit at 9"): 1 Places,
    /// 2 N P Cs, 3 Interactables, 9 Exits, 0 Bookmarks; 4 - 8 have none there (null: "No category on 4."). Left on - / = only: a Palace's Stairs, Hazards,
    /// Puzzle and N P Cs.</summary>
    private static readonly Cat?[] PalaceDigits = { Cat.Marks, Cat.Shadows, Cat.Doors, Cat.Treasures, Cat.Hiding, Cat.Actions, Cat.Unexplored, Cat.Interactables, Cat.Room, Cat.Exits };
    private static readonly Cat?[] MementosDigits = { Cat.Marks, Cat.Shadows, Cat.Items, Cat.Treasures, Cat.Hiding, Cat.Actions, Cat.Unexplored, Cat.Interactables, Cat.Doors, Cat.Exits };
    private static readonly Cat?[] OverworldDigits = { Cat.Marks, Cat.Places, Cat.Npcs, Cat.Interactables, null, null, null, null, null, Cat.Exits };

    /// <summary>A number key: its category's nearest entry, said as - / = say it; the same number again (the scanner already in that category), the next
    /// entry as ] - stopping on the last with the end-of-list sound. A category that is empty now, or that this world has not: "No ... here.", the
    /// scanner left where it was.</summary>
    private static void DigitJump(IFlowCaller f, int digit)
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out int div)) return;
        if (DigitsFor(major, minor)[digit] is not Cat cat) { Speech.SayAsync(ModWords.Fill("nav.fn.no_category_on", "No category on {s1}.", ("s1", digit))); return; }
        // the same number again: the scanner in that very category, its list loaded in THIS field - else a selection left from another place
        // stepped on unannounced (review 29: a Palace's Interactables row still "selected" in the real world)
        if (_index >= 0 && _category == cat && (major, minor, div) == _loaded) { Step(f, +1); return; }
        if (!TryLocate(f, out var h)) return;
        // the field may have changed since the free read (a load): its own table
        if (DigitsFor(h.Major, h.Minor)[digit] is not Cat now) { Speech.SayAsync(ModWords.Fill("nav.fn.no_category_on", "No category on {s1}.", ("s1", digit))); return; }
        cat = now;
        Rebuild(f, h, force: true);   // a deliberate key press is the moment to ask the flags again, as - / =
        RefreshNpcs(h);
        bool metaverse = Field.IsMetaverse(h.Major);
        var list = Holds(Order(metaverse), cat) ? ListFor(h, cat) : new List<Entry>();
        if (list.Count == 0) { Speech.SayAsync(NoneLine(cat)); return; }
        _category = cat;
        Land(list, h);
    }

    private static Cat?[] DigitsFor(int major, int minor)
        => !Field.IsMetaverse(major) ? OverworldDigits : MementosFloor.IsGenerated(major, minor) ? MementosDigits : PalaceDigits;

    /// <summary>What an empty category says (the entry keys and the number keys alike).</summary>
    private static string NoneLine(Cat cat) => cat == Cat.Shadows ? ModWords.Get("nav.fn.no_shadows_near", "No Shadows near.") : ModWords.Fill("nav.fn.no_here", "No {s1} here.", ("s1", GameLanguage.Code == "EN" ? CategoryName(cat).ToLowerInvariant() : CategoryName(cat)));   // lang: id

    /// <summary>The TELEPORT (Shift + Backspace, here and from the map cursor) is for Claude's tests: hidden — off unless
    /// "teleport_key" is true in mod_settings.json; no menu row (Haru's list, 2026-09-28: "remove or hide the teleport").</summary>
    internal const string TeleportKey = "teleport_key";
    private const string TestNoFogKey = "test_no_fog";   // a sweep's switch, in mod_settings.json by hand: every row of a field no save has explored
    internal static bool TeleportOn => ModSettings.GetBool(TeleportKey, false);

    private static void GoToEntry(IFlowCaller f)
    {
        if (!TeleportOn) return;
        _drive.Stop(null);   // a drive would plan again from the new place and drive on to its old target (review, 2026-11-10)
        _walker.Stop(null);  // and so would a walk, the input held (review, 2026-11-14)
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: false);
        var list = CurrentList(h);
        if (_index < 0 || _index >= list.Count) { Speech.SayAsync(ModWords.Get("nav.fn.nothing_selected", "Nothing selected.")); return; }

        var e = list[_index];
        var t = Target(e, h);
        var at = new System.Numerics.Vector3(t.X, t.Y, t.Z);
        // where the prompt comes, in the game's trigger, on the widest ground it holds - not the thing's own point: a Pull Jaw's is a pocket
        // behind its bust that nothing walks out of (Haru, 2026-12-15: teleported to Pull Jaw 2, every row said "no walking route" until the
        // pull moved him out). A walk-in's spot is its place in the trigger already.
        if (e.WalkInHit < 0 && MapFor(h) is { } map && ZoneOf(e, t, h) is { HasArea: true } zone && map.StandAnywhere(zone, t.Y, widest: true, near: new(t.X, t.Z)) is { } stand) at = stand;
        var p = OffWalls(h, at);
        f.FLD_MODEL_SET_TRANSLATE(h.Pc, p.X, p.Y, p.Z, 0); Flow.Settle();
        Log($"[Nav] teleport to '{Label(e)}' ({p.X:F1}, {p.Y:F1}, {p.Z:F1}) from ({h.X:F1}, {h.Y:F1}, {h.Z:F1})");
        Speech.SayAsync(ModWords.Fill("nav.fn.at", "At {s1}.", ("s1", Label(e))));
    }

    /// <summary>Say the selected entry again, with its direction and distance from HERE (P4G's key).</summary>
    private static void ReadEntry(IFlowCaller f)
    {
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: false);
        RefreshNpcs(h);
        var list = CurrentList(h);
        if (_index < 0 || _index >= list.Count) { Speech.SayAsync(ModWords.Get("nav.fn.nothing_selected", "Nothing selected.")); return; }

        // The name, then the way there leg by leg, then how far in all (Haru, 2026-09-22).
        var e = list[_index];
        var p = Target(e, h);
        SpotSound(e, h);
        string? way = MapFor(h) is { } map ? RouteGuide.Directions(map, new(h.X, h.Y, h.Z), new(p.X, p.Y, p.Z), EdgesFor(h, map), AvoidOf(e)) : null;
        Speech.SayAsync(way != null ? ModWords.Fill("nav.fn.name_way", "{s1}. {s2}", ("s1", Spoken(e, h, p)), ("s2", way)) : Describe(list[_index], h, _index, list.Count));
    }

    private const float ApproachCm = 80f;   // how far past a traversal spot, toward its other end, the walk aims
    private const float HereCm = 150f;      // a target this near (and at this height) is where Joker stands: "<name>, here."

    private const float ZoneSameCm = 10f, DoorZoneCm = 350f, ZoneHeightCm = 200f, DoorRingCm = 150f;

    /// <summary>THE GAME'S OWN TRIGGER FOR AN ENTRY (<see cref="PromptZone"/>, <see cref="Native.HitRecords"/>), read at the key press. A hit of the field's files
    /// has its record exactly there; a loot piece joins by its taken flag (the record stands in front of the object); a room-model door by
    /// the door hit nearest it, if it is still active (a door once opened has none, and a walk to the door itself is right); a person with no
    /// record of their own a ring before them, a chest its near radius. Null when nothing says: a climb or a hiding spot has its own rule;
    /// the walk then goes as before.</summary>
    private static PromptZone? ZoneOf(Entry e, (float X, float Y, float Z) p, Here h)
    {
        if (e.Reveal is { } block) return block;
        if (e.Look is { } anchor) return e.Hook ? PromptZone.Anchor(anchor.X, e.HookY, anchor.Z) : PromptZone.Toward(anchor.X, anchor.Z);
        if (e.Face != null || e.ShadowSlot >= 0 || e.Stamp) return null;
        if (e.Chest) return PromptZone.AChest(p.X, p.Z);
        // a WALK-IN way on fires as he walks into its trigger, whose centre can lie past a wall: 153_12's way to 153_3 is centred on a ramp behind a barrier
        // the zone reaches 75 cm past (2026-11-04). Its own live record, by its index.
        if (e.WalkInHit >= 0 && Native.HitRecords.TryLive(e.WalkInHit, out var walkIn, out _) && walkIn.HasArea) return walkIn;
        var hits = HitsNow();
        static bool Active(Native.HitRecords.Hit t)
        {
            for (int s = 0; s < t.Flags.Length; s++)
            {
                if (!FieldTargets.IsUsed(t.Flags[s])) continue;
                if (Native.GameFlags.IsSet(t.Flags[s]) is not bool on || (s < 3 ? !on : on)) return false;
            }
            return true;
        }
        float Off(Native.HitRecords.Hit t) => System.Numerics.Vector2.Distance(t.Zone.Centre, new(p.X, p.Z));
        bool Level(Native.HitRecords.Hit t) => MathF.Abs(t.Y - p.Y) < ZoneHeightCm;
        var usable = hits.Where(t => t.Zone.HasArea && t.Prompt == LootSpots.PromptLoot && Level(t)).ToList();
        // the entry's OWN record, exactly at its place, of any named prompt kind (not 0, the nameless walk-ins): 156_11's Elevator is kind 3 (text 153);
        // kind 2 alone sent every walk to it where the body fits, 2.4 m short of its trigger inside the car (Haru's friend's save, 2026-11-26)
        // ... and for a PERSON never a door's or way's own trigger (sub-type 11): Caroline stands on the Velvet Room door's (F001_003_00 hit 18, 3 cm off),
        // the walk took the door's zone, aimed at its centre - her body - and pushed into her past the game's "Go to, Velvet Room" until it gave up as
        // stuck (Haru, 2026-11-28). Over every real-world field's people, the only four on another trigger are the wardens at the four Velvet Room doors
        foreach (var t in hits.Where(t => t.Zone.HasArea && t.Prompt != 0 && Level(t) && Off(t) < ZoneSameCm && !(e.IsNpc && t.Sub == FieldTargets.SubTypePlace)).OrderBy(Off))
            if (Active(t)) return t.Zone;
        if (e.LootId >= 0 && LootSpots.For(h.Major, h.Minor, h.Div).FirstOrDefault(l => l.ObjectId == e.LootId) is { } loot)
            foreach (var t in usable.Where(t => t.Sub == LootSpots.SubTypeLoot && t.Flags[LootSpots.TakenSlot] == loot.Flags[LootSpots.TakenSlot]).OrderBy(Off))
                return t.Zone;
        if (e.IsDoor)
            foreach (var t in usable.Where(t => Off(t) < DoorZoneCm && (t.Sub == FieldTargets.SubTypePlace || (t.Sub == FieldTargets.SubTypeAction && FieldTargets.DoorActions.Contains(t.TextId)))).OrderBy(Off))
                if (Active(t)) return t.Zone;
        // A door with no active hit: a ring before it, not in it. The rail into its model had the game push him 76 - 101 cm out, a way nothing chooses (17 walks in the sweeps); the
        // door test wants it ahead within reach (FUN_1410A60A0).
        if (e.IsDoor) return PromptZone.Around(p.X, p.Z, DoorRingCm);
        if (!e.IsNpc) return null;
        return _liveNpcs.TryGetValue(e.NpcId, out var person)
            ? PromptZone.Around(p.X, p.Z, person.TalkRadius, person.Forward, person.ViewDegrees, person.InnerRadius)
            : PromptZone.Around(p.X, p.Z);
    }

    /// <summary>A SHUT DOOR ON THE WAY (<see cref="DoorLine"/>): the walk goes to it and ends there, in its trigger and turned to it; the game's prompt comes, the player opens it and
    /// the next press goes on. An INFRARED LASER on the way (<see cref="BeamLine"/>) ends the walk too, a meter short and turned across it, and the game's Slide or Jump comes. False when
    /// neither lies on the way.</summary>
    /// <summary>THE SHUT DOOR'S OWN BODY as a no-stop test (plan 2026-11-13-door-leaves): the live door at <paramref name="at"/>, shut, matched to its
    /// laid-out pose in navmesh\door_leaves.bin by id and place (<see cref="DoorMatch"/>) - no stop within a body's clearance of it. The walk map leaves
    /// a shut door out (its pose would wall the doorway), so a stop was chosen as if it were not there: 1.0 m from Kaneshiro's bank door's middle,
    /// inside its body, and behind 151_19's door; the rail went into the body, the stick walk was held by it. Null: no shut door there, or none in
    /// the data - the stop as before.</summary>
    private static Func<float, float, bool>? ShutDoorBody(Here h, (float X, float Y, float Z) at)
    {
        var data = WalkMap.DoorsIn(h.Major, h.Minor);
        if (data.Count == 0) return null;
        // EVERY shut door near the goal, not only the target's: the fourth Palace's corridor stands a shut door model ("DoorDummy13", 155_25) 1.9 m
        // beside the Safe Room's door, unlisted, and the rail's stop for "Door to Safe Room 1" put Joker inside it (Haru, 2026-11-13)
        var segs = new List<(float AX, float AZ, float BX, float BZ)>();
        var said = new List<string>();
        foreach (var d in Native.DoorModels.Read())
        {
            if (!d.Shut || MathF.Abs(d.At.X - at.X) > NearDoorCm || MathF.Abs(d.At.Z - at.Z) > NearDoorCm || MathF.Abs(d.At.Y - at.Y) > ZoneHeightCm) continue;
            var live = new DoorMatch.LiveDoor(d.ResId, d.At.X, d.At.Z, d.State);
            foreach (var m in data)
            {
                if (!m.Poses.TryGetValue(MovingPose.LaidOut, out var laid) || laid.Length == 0) continue;
                float midX = (laid.Min(v => v.X) + laid.Max(v => v.X)) / 2f, midZ = (laid.Min(v => v.Z) + laid.Max(v => v.Z)) / 2f;
                if (!DoorMatch.Same(m.ResId, midX, midZ, live)) continue;
                var body = DoorMatch.BodySegments(laid, d.At.Y);
                if (body.Count > 0) { segs.AddRange(body); said.Add($"{m.ResId} at ({d.At.X:F0}, {d.At.Z:F0})"); }
                break;
            }
        }
        if (segs.Count == 0) return null;
        Log($"[AutoWalk] shut door bodies near the goal: {string.Join("; ", said)} - no stop within {DoorMatch.BodyClearCm:F0} cm of them");
        return (x, z) => DoorMatch.TooClose(segs, x, z, DoorMatch.BodyClearCm);
    }
    private const float NearDoorCm = 600f;

    private static bool WalkToShutDoor(WalkMap map, Here h, System.Numerics.Vector3 goal, string goalName)
    {
        if (!Field.IsMetaverse(h.Major)) return false;
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var doors = new List<(Entry Row, (float X, float Y, float Z) Spot, DoorLine.Shut Line)>();
        // each at its DOORWAY (DoorStates.LiveDoorways) and across its own width (Haru's walks into 153_7's door 1603, 2026-11-28); shut = 0 or 10, as
        // DoorModels.Shut and ShutDoorBody have it (a door playing nothing, -1, tells nothing); each to its NEAREST scanner door (review)
        foreach (var d in DoorStates.LiveDoorways(h.Major, h.Minor))
        {
            if (d.State is not (0 or 10)) continue;
            var way = new System.Numerics.Vector3(d.X, d.Y, d.Z);
            (Entry Row, (float X, float Y, float Z) Spot)? nearest = null;
            float nearestD = float.MaxValue;
            foreach (var e in _present)
            {
                if (!e.IsDoor) continue;
                var at = e.Spots.MinBy(s => (s.X - d.X) * (s.X - d.X) + (s.Z - d.Z) * (s.Z - d.Z));
                if (MathF.Abs(at.X - d.X) > DoorSameCm || MathF.Abs(at.Z - d.Z) > DoorSameCm || MathF.Abs(at.Y - d.Y) > ZoneHeightCm) continue;
                float dist = (at.X - d.X) * (at.X - d.X) + (at.Z - d.Z) * (at.Z - d.Z);
                if (dist < nearestD) (nearest, nearestD) = ((e, at), dist);
            }
            if (nearest is { } n) doors.Add((n.Row, n.Spot, new DoorLine.Shut(way, n.Row.Facing.X, n.Row.Facing.Z, d.HalfWidth)));
        }
        var beams = Native.Beams.Read();
        // the moving parts (MovingCollision) not found live yet: the walk map leaves them out, open (MovingLine — a tester went through 153_7's
        // closed shutters, 2026-11-09)
        var live = WalkMap.LivePoses;
        bool ours = live.Major == h.Major && live.Minor == h.Minor;
        var unknown = new List<MovingLine.Box>();
        foreach (var m in WalkMap.MovingIn(h.Major, h.Minor))
            if (!ours || !live.AnimByRes.ContainsKey(m.ResId)) unknown.AddRange(MovingLine.Boxes(m.ResId, m.Poses.Values));
        // KANESHIRO'S CAMERAS: a light on the way ends the walk a meter short of it — one that is on, or one that turns off and on (it may be on as he
        // crosses) — once the game has shown its cameras: before its lesson a camera at 0 is one the story has not switched on, not one between
        // blinks (Haru's save: -1 or 0 before it, 1 after); not one he stands in (he walks out of it). A trap camera that is on is a wall in the walk
        // map already (MapFor). The night of 2026-11-11
        bool cameraShown = Native.Cameras.Shown;
        var lights = Native.Cameras.Read()
            .Where(c => (c.On && c.Kind == Native.Cameras.Kind.Plain) || (cameraShown && c.Live && c.Kind == Native.Cameras.Kind.Blink))
            .Where(c => System.Numerics.Vector2.Distance(c.Spot, new(from.X, from.Z)) > c.Radius)
            .Select(Native.Cameras.Box).ToList();
        // A KICK DOWN not kicked yet (KickParts): the walk map has its part as kicked; a way across it ends at the Kick Down, as at a shut door
        var kicks = new List<(MovingLine.Box Box, FieldTarget Hit)>();
        foreach (var kick in KickParts.In(FieldTargets.KickTable(), h.Major, h.Minor))
        {
            if (Native.GameFlags.IsSet(MementosGates.FullId(kick.Bit)) != false) continue;
            var hit = _targets.FirstOrDefault(t => t.FieldHit && t.Index == kick.Hit && kick.Stem == $"F{h.Major:D3}_{h.Minor:D3}_{h.Div:D2}");
            var kickPart = WalkMap.MovingIn(h.Major, h.Minor).FirstOrDefault(m => m.ResId == kick.Res);
            if (hit == null || kickPart == null || !kickPart.Poses.TryGetValue(kick.Anim, out var kicked)) continue;
            kicks.AddRange(MovingLine.Boxes(kick.Res, new[] { kicked }).Select(b => (b, hit)));
        }
        if ((doors.Count == 0 && !beams.Any(b => b.CanPass) && unknown.Count == 0 && lights.Count == 0 && kicks.Count == 0) || map.FindPath(from, goal) is not { Count: > 0 } path) return false;
        var beam = BeamLine.First(from, path, beams);
        // a door before the beam comes first: only the path up to the beam is asked about
        var upTo = beam is { } cut ? path.Take(cut.WholeLegs).Append(cut.Stop).ToList() : path;
        int crossed = DoorLine.FirstCrossed(from, upTo, doors.Select(d => d.Line).ToList());
        // such a part before the door (or with no door on the way): the walk ends a meter short of it, where the room is loaded and the next walk
        // plans with its real pose
        if (MovingLine.First(from, upTo, unknown) is { } part
            && (crossed < 0 || part.Along < MovingLine.AlongTo(from, upTo, new(doors[crossed].Spot.X, doors[crossed].Spot.Y, doors[crossed].Spot.Z))))
        {
            Log($"[AutoWalk] a moving part of unknown state on the way (res {part.Res}), {part.Along / 100f:F1} m on: the walk ends at ({part.Stop.X:F0}, {part.Stop.Z:F0})");
            if (System.Numerics.Vector2.Distance(new(from.X, from.Z), new(part.Stop.X, part.Stop.Z)) < UnknownHereCm)
                Speech.SayAsync(ModWords.Get("nav.fn.the_way_ahead_is", "The way ahead is not known yet."));
            else if (_walker.Start(map, goalName, from, part.Stop, h.Pc, (h.Major, h.Minor, h.Div), null, goalName) == StickWalker.Started.NoRoute)
                Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", goalName)));
            return true;
        }
        if (MovingLine.First(from, upTo, kicks.Select(k => k.Box).ToList()) is { } across
            && (crossed < 0 || across.Along < MovingLine.AlongTo(from, upTo, new(doors[crossed].Spot.X, doors[crossed].Spot.Y, doors[crossed].Spot.Z))))
        {
            var kickHit = kicks.First(k => k.Box.Res == across.Res).Hit;
            var kickRow = _present.FirstOrDefault(e => e.Spots.Any(s => MathF.Abs(s.X - kickHit.X) < 1f && MathF.Abs(s.Z - kickHit.Z) < 1f && MathF.Abs(s.Y - kickHit.Y) < 1f));
            var kickSpot = (kickHit.X, kickHit.Y, kickHit.Z);
            string kickName = kickRow != null ? Label(kickRow) : kickHit.Name;
            Log($"[AutoWalk] a Kick Down on the way (part {across.Res}), {across.Along / 100f:F1} m on: the walk ends at it, ({kickHit.X:F0}, {kickHit.Z:F0})");
            if (_walker.Start(map, kickHit.Name, from, new(kickHit.X, kickHit.Y, kickHit.Z), h.Pc, (h.Major, h.Minor, h.Div), null, kickName,
                    kickRow != null ? ZoneOf(kickRow, kickSpot, h) : null) == StickWalker.Started.NoRoute)
                Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", kickName)));
            return true;
        }
        if (MovingLine.First(from, upTo, lights) is { } light
            && (crossed < 0 || light.Along < MovingLine.AlongTo(from, upTo, new(doors[crossed].Spot.X, doors[crossed].Spot.Y, doors[crossed].Spot.Z))))
        {
            // named only once the game has shown its cameras (its scene in 154_3); before, the player's own target, as for a laser
            string said = cameraShown ? CameraName : goalName;
            Log($"[AutoWalk] a camera's light on the way (row {light.Res - Native.Cameras.Key}), {light.Along / 100f:F1} m on: the walk ends at ({light.Stop.X:F0}, {light.Stop.Z:F0})");
            if (System.Numerics.Vector2.Distance(new(from.X, from.Z), new(light.Stop.X, light.Stop.Z)) < UnknownHereCm)
                Speech.SayAsync(ModWords.Fill("nav.fn.ahead", "{s1} ahead.", ("s1", said)));
            else if (_walker.Start(map, said, from, light.Stop, h.Pc, (h.Major, h.Minor, h.Div), null, said) == StickWalker.Started.NoRoute)
                Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", said)));
            return true;
        }
        if (crossed < 0)
        {
            if (beam is not { } next) return false;
            string action = CheckPrompt.NameOf(BeamPromptKind, beams[next.Index].NameId);
            // the walk still ends short of it, but says the player's own target until the game's laser scene has shown them: "Walking to Slide" came two seconds
            // before Morgana's "Hold on, Joker!" (the log of 2026-11-03 evening, review)
            string said = Native.Beams.Shown ? action : goalName;
            Log($"[AutoWalk] a beam on the way, at ({beams[next.Index].Middle.X:F0}, {beams[next.Index].Middle.Y:F0}), state {beams[next.Index].State}: the walk ends at ({next.Stop.X:F0}, {next.Stop.Z:F0})");
            if (_walker.Start(map, action, from, next.Stop, h.Pc, (h.Major, h.Minor, h.Div), (next.Way.X, next.Way.Y), said) == StickWalker.Started.NoRoute)
                Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", said)));
            return true;
        }
        var (row, spot, _) = doors[crossed];
        var zone = ZoneOf(row, spot, h);
        // Never through it, also from right in front of it: "he stands there and no prompt, so it is not shut for him" let the rail through while the prompt was a moment away, and into
        // the library before its scene (Haru, 2026-11-02: "if there is a door or jump etc the autpo walk stop you at them").
        Log($"[AutoWalk] a shut door on the way, at ({spot.X:F0}, {spot.Z:F0}): the walk ends there");
        // no way to the door itself: said, and no walk. The caller's own walk would go straight through it
        if (_walker.Start(map, row.Name, from, new(spot.X, spot.Y, spot.Z), h.Pc, (h.Major, h.Minor, h.Div), null, Label(row), zone, ShutDoorBody(h, spot),
                          shutDoor: new(spot.X, spot.Y, spot.Z)) == StickWalker.Started.NoRoute)
            Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", Label(row))));
        return true;
    }
    // a scanner door to the game's: 1.5 m - Kamoshida's castle (152_1) lists its 15 doors at their prompts, 1.1 m before the frames (the door audit over
    // every Palace, 2026-11-28: 41 rows unmatched at 1 m, 18 at 1.5 m, those with no door model near)
    private const float DoorSameCm = 150f, UnknownHereCm = 50f;

    /// <summary>IN MEMENTOS' CAR the drive takes the walk's place (<see cref="AutoDrive"/>): the game drives the car by a stick the mod holds. True when
    /// it did, or said why not; false out of the car.</summary>
    private static bool DriveIfInCar(WalkMap map, Here h, string name, string said, System.Numerics.Vector3 goal)
    {
        if (MementosFloor.For(h.Major, h.Minor) is not { InCar: true }) return false;
        _walker.Stop(null);
        // the CAR's position: the dungeon code's player in the car (the scanner's handle may stay Joker's, riding inside)
        var from = Field.TryGetDungeonPosition(out float x, out float y, out float z) ? new System.Numerics.Vector3(x, y, z) : new System.Numerics.Vector3(h.X, h.Y, h.Z);
        if (!_drive.Start(map, name, said, from, goal, (h.Major, h.Minor, h.Div))) Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", said)));
        return true;
    }
    private const int BeamPromptKind = 4;   // the game's action prompts: CheckPrompt, FLDACTIONNAME

    /// <summary>Auto-walk to the selected entry along our own route; the same key stops it.</summary>
    private static void WalkToEntry(IFlowCaller f)
    {
        if (_drive.Active) { _drive.Stop(ModWords.Get("nav.fn.auto_drive_stopped", "Auto drive stopped.")); return; }
        if (_walker.Active) { _walker.Stop(ModWords.Get("nav.fn.auto_walk_stopped", "Auto walk stopped.")); return; }
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: false);
        var list = CurrentList(h);
        if (_index < 0 || _index >= list.Count) { Speech.SayAsync(ModWords.Get("nav.fn.nothing_selected", "Nothing selected.")); return; }
        WalkToRow(h, list[_index], 0);
    }

    /// <summary>THE WALK ON THROUGH A TICKET GATE (Haru, 2026-11-15: "continue walking is good thing"): a walk to a row past a gate walks to the gate,
    /// the game carries Joker through it, and the walk goes on to that row by itself from where he is set down (StickWalker's continuation, run once
    /// the game has moved him; up to <see cref="MaxWalksOn"/> gates in a row). The row is found again in ITS OWN category - by its key, else (a person
    /// who moved: the key holds a place) by its name; not found, the walk ends and says so. The review, 2026-11-15: looked up in the category open
    /// NOW, a - / = press during the walk ended it after the gate with only a log line.</summary>
    private static void WalkOn(IFlowCaller f, string key, string name, string label, Cat cat, int depth)
    {
        if (_walker.Active || _drive.Active || !Field.JokerCanMove()) return;   // the player's own walk, a scene: theirs
        if (!TryLocate(f, out var h)) { Speech.SayEventAsync(ModWords.Fill("nav.fn.through_the_gate_no", "Through the gate. {s1}: no position to walk on from.", ("s1", label))); return; }
        Rebuild(f, h, force: false);
        // the category open now first (a bookmark, This room: views of their own), then the row's own
        var open = Current(Field.IsMetaverse(h.Major));
        Entry? row = null;
        foreach (var c in open == cat ? new[] { cat } : new[] { open, cat })
        {
            var list = ListFor(h, c);
            row = list.FirstOrDefault(x => KeyOf(x) == key) ?? list.FirstOrDefault(x => x.Name == name);
            if (row == null) continue;
            if (c == open) _index = list.IndexOf(row);
            _selectedKey = KeyOf(row);
            _selected = row;
            break;
        }
        if (row == null)
        {
            Log($"[Nav] the walk on through the gate: '{key}' is no longer in {open} or {cat}");
            Speech.SayEventAsync(ModWords.Fill("nav.fn.through_the_gate_is", "Through the gate. {s1} is not in the list here.", ("s1", label)));
            return;
        }
        WalkToRow(h, row, depth);
    }
    private const int MaxWalksOn = 3;

    private static void WalkToRow(Here h, Entry e, int depth)
    {
        var walkMap = MapFor(h);
        if (walkMap == null) { Speech.SayAsync(ModWords.Get("nav.fn.no_walk_map_for", "No walk map for this area yet.")); return; }
        if (Field.IsMetaverse(h.Major) && LiftAway(e)) { Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", Label(e)))); return; }
        // the walk's own line first ("Walking to Pull Lever 3, 6 meters."), then why, queued
        if (depth == 0 && SwitchFirst(h, e, walkMap) is { } first) { WalkToRow(h, first, depth + 1); if (_walker.Active) Speech.SayEventAsync(ModWords.Fill("nav.fn.on_the_way_to", "On the way to {s1}.", ("s1", Label(e)))); return; }
        _guide.Stop();                                   // one kind of guidance at a time
        _palaceGoal = null;
        var p = Target(e, h);
        // A climb / jump / drop: the game raises its prompt only against the ledge, facing across it (measured at the
        // Castle Gate: 54 cm past the spot's centre) — so aim a little past the spot toward the other end; the walk map
        // stops the route at the last open cell before the ledge, and Joker is turned that way on arrival.
        var goal = new System.Numerics.Vector3(p.X, p.Y, p.Z);
        if (DriveIfInCar(walkMap, h, e.Name, Label(e), goal)) return;
        var facing = e.Face;
        // a Slide or Jump laser: its two spots stand either side of the beam (HazardList); up to the beam and turned across it, where the game offers the action
        if (e.HazardKey >= 0 && !e.HazardWall && e.Spots.Count == 2)
        {
            var across = new System.Numerics.Vector2((e.Spots[0].X + e.Spots[1].X) * 0.5f - p.X, (e.Spots[0].Z + e.Spots[1].Z) * 0.5f - p.Z);
            if (across.LengthSquared() > 1f) { across = System.Numerics.Vector2.Normalize(across); facing = (across.X, across.Y); }
        }
        if (facing is { } face) goal = walkMap.ToLedge(goal, face.X, face.Z, ApproachCm);
        // the game's trigger for it on ANOTHER island: the route goes to the trigger, where the prompt is. 153_2's Art Piece 3 is stolen from its east side,
        // past two lasers; planned to the painting itself, the walk ended 2.4 m from it on the west side, no prompt (2026-11-04)
        var zone = ZoneOf(e, p, h);
        // a WALK-IN's spot is its place to stand in the trigger already (palace_links.txt): the island nearest the zone's centre is the ramp behind 153_12's
        // barrier, and the walk said "No route to 2nd Exhibition Room" where the list routed it via Slide, Jump (2026-11-04)
        var planGoal = facing == null && e.WalkInHit < 0 && zone is { HasArea: true } far && walkMap.StandIn(far, new(h.X, h.Y, h.Z), p.Y) == null
            ? walkMap.StandAnywhere(far, p.Y) ?? goal : goal;
        // Only through a climb / jump: walk to the FIRST action of the plan and face across it; after it, Backspace again.
        var through = RoutePlanner.Plan(walkMap, new(h.X, h.Y, h.Z), planGoal, EdgesFor(h, walkMap));
        // no plan to that place in the trigger (StandAnywhere's pick: no way to it through the actions): the plan to the thing itself, as the list and P
        // make it - Haru on 155_3's raised floor, 2026-11-14: the list said "via Jump 2 times, Jump Down 2 times" to Blue 1, P guided, Backspace said
        // "No route to Blue 1"; down on its floor the walk went into the trigger as before
        if (through is not { Count: > 0 } && planGoal != goal) through = RoutePlanner.Plan(walkMap, new(h.X, h.Y, h.Z), goal, EdgesFor(h, walkMap));
        if (WalkToShutDoor(walkMap, h, through is { Count: > 1 } ? through[0].Goal : goal, Label(e))) return;
        if (through is { Count: > 1 } plan)
        {
            // the real world's only route steps are its ticket gates (ThroughEdges): once the game has moved him through, on to this row (WalkOn)
            string key = KeyOf(e), name = e.Name, label = Label(e);
            Cat cat = ListedCat(h, e);
            Action? then = !Field.IsMetaverse(h.Major) && depth < MaxWalksOn ? () => Flow.TryPost(f2 => WalkOn(f2, key, name, label, cat, depth + 1)) : null;
            if (_walker.Start(walkMap, plan[0].Action!, new(h.X, h.Y, h.Z), plan[0].Goal, h.Pc, (h.Major, h.Minor, h.Div), StepFace(plan[0]), zone: StepZone(plan[0]),
                              then: then) == StickWalker.Started.NoRoute)
                Speech.SayAsync(NoRouteLine(h, e));
            return;
        }
        if (_walker.Start(walkMap, e.Name, new(h.X, h.Y, h.Z), goal, h.Pc, (h.Major, h.Minor, h.Div), facing, Label(e), zone,
                          ShutDoorBody(h, (p.X, p.Y, p.Z)), AvoidOf(e)) == StickWalker.Started.NoRoute)
            Speech.SayAsync(NoRouteLine(h, e));
    }

    // P OFF means off for the Third Eye too (Haru, 2026-09-28: "when you stop a beacon in the p it'll stop as well in third
    // eye"): the entry whose guidance P turned off is not guided again by holding the Third Eye — until another entry is
    // selected or P starts guidance again.
    private static string _guidanceOffKey = "";
    // the entry the running route leads to ("" = a point: the map cursor's)
    private static string _guidedKey = "";

    /// <summary>Third Eye held with no route running: start one to the selected entry (unless P turned guidance off for it).
    /// Joker must still be free when the job runs (the caller checked it, but a scene can start before the worker gets to it).</summary>
    internal static void RequestGuideToSelection()
        => Flow.TryPost(f => { if (Field.JokerCanMove() && !_guide.Active && (_selectedKey == "" || _selectedKey != _guidanceOffKey)) StartGuide(f, eyeOnly: true); });

    /// <summary>Route + beacon to the selected entry; the player does the walking.</summary>
    private static void GuideToEntry(IFlowCaller f)
    {
        // P TWICE QUICKLY on a Shadow row, its beacon on from the first: the HUNT (ShadowHunt) - the camera along the route to it. A slower
        // second P still turns the beacon off (and the hunt with it); every other row is as before.
        long now = Environment.TickCount64;
        bool twice = now - _lastGuideP < HuntDoubleMs;
        _lastGuideP = now;
        if (twice && !_hunt.Active && _guide.Active && _guide.ShadowSlot >= 0 && _selectedKey != "" && _selectedKey == _guidedKey)
        {
            _lastGuideP = 0;
            StartHunt(f);
            return;
        }
        // the beacon was ON this Shadow already: the first P turned it off - the second, quickly, puts it back and targets (review, 2026-11-25:
        // it took P P P, Haru's log of 11-24 night shows such triples). The route's own line is not said: "Targeting ..." says it all.
        if (twice && !_hunt.Active && !_guide.Active && _selectedKey != "" && _selectedKey == _shadowBeaconOffKey)
        {
            _lastGuideP = 0;
            _shadowBeaconOffKey = "";
            _guidanceOffKey = "";
            StartGuide(f, eyeOnly: false, quiet: true);
            if (_guide.Active && _guide.ShadowSlot >= 0) StartHunt(f);
            return;
        }
        _shadowBeaconOffKey = _guide.Active && _guide.ShadowSlot >= 0 && _selectedKey == _guidedKey ? _selectedKey : "";
        // A beacon on and ANOTHER entry selected: P moves the route there (Haru, 2026-10-18: "when you put a beacon on something
        // then move to another and press p the route change not stop"); on the same entry P turns it off. Moving the selection
        // alone never moves the beacon.
        if (_guide.Active && _selectedKey != "" && _selectedKey != _guidedKey) { _guidanceOffKey = ""; StartGuide(f, eyeOnly: false); return; }
        if (_guide.Active) { _guidanceOffKey = _selectedKey; _palaceGoal = null; _guide.Stop(ModWords.Get("nav.fn.beacon_off", "Beacon off.")); return; }   // Haru: better than "Guidance off"
        _guidanceOffKey = "";
        StartGuide(f, eyeOnly: false);
    }

    /// <summary>O: THE NEAREST SHADOW, as P on it (Haru, 2026-11-25: "one O to target the shadow and double for the follow target"): O once - the
    /// Shadows list, nearest by the walking route, selected on its first row, the row said and its beacon put on ("Shadow 2, north, 9 meters,
    /// facing away, 1 of 3."); O twice quickly - targeting it ("Targeting Shadow 2. Faces away." or "Shadow 2 too far, 34 meters."); none
    /// listed: "No Shadows near."; O while targeting: "Target off." (the beacon with it).</summary>
    private static void TargetNearest(IFlowCaller f)
    {
        long now = Environment.TickCount64;
        bool twice = now - _lastO < HuntDoubleMs;
        _lastO = now;
        if (!TryLocate(f, out var h)) return;
        if (!Field.IsMetaverse(h.Major) || !Holds(Order(true), Cat.Shadows)) { Speech.SayAsync(ModWords.Get("nav.fn.no_shadows_here", "No Shadows here.")); return; }
        if (_hunt.Active) { _lastO = 0; _guidanceOffKey = _selectedKey; _palaceGoal = null; _guide.Stop(ModWords.Get("nav.fn.target_off", "Target off.")); return; }
        // the second O: the Shadow the first one put the beacon on
        if (twice && _guide.Active && _guide.ShadowSlot >= 0 && _selectedKey != "" && _selectedKey == _guidedKey) { _lastO = 0; StartHunt(f); return; }
        Rebuild(f, h, force: false);
        var list = ListFor(h, Cat.Shadows);
        if (list.Count == 0) { Speech.SayAsync(ModWords.Get("nav.fn.no_shadows_near", "No Shadows near.")); return; }
        _category = Cat.Shadows;
        _selectedKey = KeyOf(list[0]);
        _selected = list[0];
        _index = 0;
        _guidanceOffKey = "";
        Speech.SayAsync(Describe(list[0], h, 0, list.Count));   // as the list says a row
        StartGuide(f, eyeOnly: false, quiet: true);
    }
    private const int VkO = 0x4F;
    private static long _lastO;

    /// <summary>The hunt on the selected Shadow row, whose beacon the first P started.</summary>
    private static void StartHunt(IFlowCaller f)
    {
        if (!TryLocate(f, out var h)) return;
        var list = CurrentList(h);
        if (_index < 0 || _index >= list.Count || list[_index].ShadowSlot < 0 || list[_index].ShadowSlot != _guide.ShadowSlot) return;
        _hunt.Start(list[_index].ShadowSlot, Label(list[_index]), (h.Major, h.Minor, h.Div));
    }

    /// <param name="eyeOnly">Started by holding Third Eye: silent when there is nothing to guide to (Third
    /// Eye is also just a game feature), and the route ends when the eye is released — no beacon
    /// afterwards (Haru, 2026-09-23).</param>
    /// <param name="quiet">The caller says the line itself (Where next).</param>
    /// <param name="from">The map cursor's spot: the route starts there and guides the CURSOR (RouteGuide.ForCursor); null: Joker's route.</param>
    private static void StartGuide(IFlowCaller f, bool eyeOnly, bool quiet = false, Here? from = null)
    {
        _walker.Stop(null);
        _drive.Stop(null);
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: false);
        var list = CurrentList(h);
        if (_index < 0 || _index >= list.Count) { if (!eyeOnly) Speech.SayAsync(ModWords.Get("nav.fn.nothing_selected", "Nothing selected.")); return; }

        var walkMap = MapFor(h);   // one map per field: every division and floor
        if (walkMap == null) { if (!eyeOnly) Speech.SayAsync(ModWords.Get("nav.fn.no_walk_map_for", "No walk map for this area yet.")); return; }

        var e = list[_index];
        // a lift switch behind its barrier while the lift waits at the other station: no route, as the list and Backspace say (review, 2026-11-25)
        if (Field.IsMetaverse(h.Major) && LiftAway(e)) { if (!eyeOnly) Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", Label(e)))); return; }
        // a lever with no route now: the route to the first step of its switch route, then why (Haru's choice A, 2026-12-06)
        string? onTheWay = null;
        if (from == null && SwitchFirst(h, e, walkMap) is { } firstStep) { onTheWay = ModWords.Fill("nav.fn.on_the_way_to", "On the way to {s1}.", ("s1", Label(e))); e = firstStep; }
        var p = Target(e, h);
        var zone = ZoneOf(e, p, h);
        var o = from ?? h;   // where the route starts: Joker, or the map cursor
        // Joker stands AT it already: the route has nothing to go through, and "No route to Pull Lever 1." was said 25 cm from the
        // lever with its prompt up (Haru, 2026-10-28: "the mod keep saying no route but I'm at it") — as the auto walk says it.
        // With a known trigger "at it" means in the trigger: 1.5 m from a shelf can be outside its zone, and the route then goes the last steps.
        bool here = zone is { HasArea: true } own
            ? own.Reaches(o.X, o.Z) && MathF.Abs(p.Y - o.Y) < HereCm
            : (p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z) < HereCm * HereCm && MathF.Abs(p.Y - o.Y) < HereCm;
        if (here)
        {
            if (!eyeOnly && !quiet) Speech.SayAsync(ModWords.Fill("nav.fn.here", "{s1}, here.", ("s1", Label(e))));
            if (zone is { } z0 && from == null) _guide.TurnWhenStopped(z0, h.Pc);
            return;
        }
        // the route ends where the game raises the prompt: in the trigger, which is often not where the thing stands
        var to = new System.Numerics.Vector3(p.X, p.Y, p.Z);
        if (zone is { HasArea: true } area)
        {
            if (walkMap.StandIn(area, new(o.X, o.Y, o.Z), p.Y) is { } stand) to = stand;
            // a walk-in's spot is its place to stand in the trigger already, through actions too (WalkToEntry's rule)
            else if (e.WalkInHit >= 0 && RoutePlanner.Plan(walkMap, new(o.X, o.Y, o.Z), to, EdgesFor(h, walkMap)) is { Count: > 1 }) { }
            // on ANOTHER island, reached through actions: the route leads to the trigger, not to the thing on the wrong side of its wall (WalkToEntry's rule)
            else if (walkMap.StandAnywhere(area, p.Y) is { } trigger
                     && RoutePlanner.Plan(walkMap, new(o.X, o.Y, o.Z), trigger, EdgesFor(h, walkMap)) is { Count: > 1 }) to = trigger;
            else zone = PromptZone.Toward(area.Centre.X, area.Centre.Y);   // no stop fits in it: the route ends by distance, as it always did, and only faces it
        }
        var started = System.Diagnostics.Stopwatch.StartNew();
        // In a Palace EVERY target may be reached through climbs / jumps — not only the exits listed "via": a Shadow below
        // a ledge said "No route" while a Jump Down 5 m away led to it (Haru, 2026-10-17).
        _guidedKey = KeyOf(e);
        if (!eyeOnly && from == null) (_palaceGoal, _palaceLoads) = (e.Goal, SaveLoadMenu.LoadOpenings);   // a Palace row: guided on from door to door (ContinuePalace)
        // a Palace row says its place and the door's words, not its counts: "Route to Central Hall, 2 meters."
        bool ok = _guide.Start(walkMap, e.Goal != null ? BaseName(e.Name) : Label(e), new(o.X, o.Y, o.Z), to, h.Pc, (h.Major, h.Minor, h.Div), eyeOnly,
                               EdgesFor(h, walkMap), e.ShadowSlot, quiet, zone, UnexploredDone(e, h, to), AvoidOf(e), forCursor: from != null,
                               blocked: from == null ? BlockedWords(h, e) : null);
        Log($"[Nav] route{(from != null ? " for the map cursor" : "")} to '{Label(e)}' from ({o.X:F0}, {o.Y:F0}, {o.Z:F0}) to ({p.X:F0}, {p.Y:F0}, {p.Z:F0}): {(ok ? "found" : "NONE")} in {started.ElapsedMilliseconds} ms");
        if (!ok && !eyeOnly) Speech.SayAsync(NoRouteLine(h, e));
        else if (ok && !eyeOnly && onTheWay != null) Speech.SayEventAsync(onTheWay);
    }

    /// <summary>A MEMENTOS unexplored area is reached when the piece it stands on is explored: the car is fast and its road may pass 3 m from the point, and the
    /// route then led him back to an area the map already showed (Haru, 2026-11-03). Null for anything else.</summary>
    private static Func<bool>? UnexploredDone(Entry e, Here h, System.Numerics.Vector3 to)
    {
        if (e.Name != UnexploredName || !MementosFloor.IsGenerated(h.Major, h.Minor)) return null;
        // only a point ON the unexplored piece: a way a chained door or a weak wall shuts is led up to, inside the explored piece (MementosFloor.Openings),
        // and arrives by its distance — tested against its own piece it arrived at once, and the player was never led to the door (review, 2026-11-03)
        if (MementosFloor.Now is not { } now) return null;
        int start = MementosFloor.PieceAt(now.Pieces, now.Half, to.X, to.Z);
        if (start < 0 || now.Explored.Contains(start)) return null;
        var (major, minor) = (h.Major, h.Minor);
        return () => MementosFloor.Now is { } s && s.Major == major && s.Minor == minor
                     && MementosFloor.PieceAt(s.Pieces, s.Half, to.X, to.Z) is int piece && piece >= 0 && s.Explored.Contains(piece);
    }
    private const string UnexploredName = "Unexplored area";

    // ── to a POINT (the map cursor, MapCursor): the same route, beacon, walk and teleport as an entry's ───────────────

    /// <summary>P from the map cursor: route + beacon to a point; the player walks.</summary>
    internal static void GuideToPoint(string name, System.Numerics.Vector3 p)
        => Post(f =>
        {
            _walker.Stop(null);
            _drive.Stop(null);
            if (!TryLocate(f, out var h) || MapFor(h) is not { } walkMap) { Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", name))); return; }
            // on a listed thing: guided to it as the scanner's P is (its row selected)
            Rebuild(f, h, force: false);
            if (RowAt(h, p) is { } row)
            {
                (_category, _index, _selectedKey, _guidanceOffKey) = (row.Cat, row.Index, KeyOf(row.Row), "");
                Log($"[Nav] the map cursor's P on '{Label(row.Row)}' ({row.Cat}): guided to the row");
                StartGuide(f, eyeOnly: false);
                return;
            }
            _guidanceOffKey = "";
            _guidedKey = "";
            _palaceGoal = null;
            bool ok = _guide.Start(walkMap, name, new(h.X, h.Y, h.Z), p, h.Pc, (h.Major, h.Minor, h.Div), false, EdgesFor(h, walkMap));
            Log($"[Nav] route to '{name}' ({p.X:F0}, {p.Y:F0}, {p.Z:F0}): {(ok ? "found" : "NONE")}");
            if (!ok) Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", name)));
        });

    /// <summary>Backspace from the map cursor: auto-walk to a point (through the first climb or jump on the way, as for an entry).</summary>
    internal static void WalkToPoint(string name, System.Numerics.Vector3 p)
        => WhenFree(() => Post(f =>
        {
            if (!TryLocate(f, out var h) || MapFor(h) is not { } walkMap) { Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", name))); return; }
            // on a listed thing: walked to its PROMPT as the scanner's Backspace does (its trigger, the facing it wants, a ledge's lip)
            Rebuild(f, h, force: false);
            if (RowAt(h, p) is { } row)
            {
                (_category, _index, _selectedKey) = (row.Cat, row.Index, KeyOf(row.Row));
                // the row as its own category's list has it NOW: RowAt read every category and the route data (_spot, _via) are the last one's - a row
                // with spots on two sides would be walked to its straight-nearest one (review, 2026-11-25)
                var own = CurrentList(h).FirstOrDefault(x => KeyOf(x) == _selectedKey) ?? row.Row;
                Log($"[Nav] the map cursor's Backspace on '{Label(own)}' ({row.Cat}): walked to the row");
                WalkToRow(h, own, 0);
                return;
            }
            _guide.Stop();
            _palaceGoal = null;
            if (DriveIfInCar(walkMap, h, name, name, p)) return;
            var through = RoutePlanner.Plan(walkMap, new(h.X, h.Y, h.Z), p, EdgesFor(h, walkMap));
            if (WalkToShutDoor(walkMap, h, through is { Count: > 1 } ? through[0].Goal : p, name)) return;
            if (through is { Count: > 1 } plan)
            {
                if (_walker.Start(walkMap, plan[0].Action!, new(h.X, h.Y, h.Z), plan[0].Goal, h.Pc, (h.Major, h.Minor, h.Div), StepFace(plan[0]), zone: StepZone(plan[0])) == StickWalker.Started.NoRoute)
                    Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", name)));
                return;
            }
            if (_walker.Start(walkMap, name, new(h.X, h.Y, h.Z), p, h.Pc, (h.Major, h.Minor, h.Div), null) == StickWalker.Started.NoRoute)
                Speech.SayAsync(ModWords.Fill("nav.fn.no_route_to", "No route to {s1}.", ("s1", name)));
        }));

    /// <summary>Shift + Backspace from the map cursor: the test teleport.</summary>
    internal static void TeleportToPoint(string name, System.Numerics.Vector3 p)
        => Post(f =>
        {
            if (!TeleportOn) return;
            _drive.Stop(null);
            if (!TryLocate(f, out var h)) return;
            p = OffWalls(h, p);
            f.FLD_MODEL_SET_TRANSLATE(h.Pc, p.X, p.Y, p.Z, 0); Flow.Settle();
            Log($"[Nav] teleport to '{name}' ({p.X:F1}, {p.Y:F1}, {p.Z:F1}) from ({h.X:F1}, {h.Y:F1}, {h.Z:F1})");
            Speech.SayAsync(ModWords.Fill("nav.fn.at", "At {s1}.", ("s1", name)));
        });

    /// <summary>Where the test teleport puts Joker for <paramref name="p"/>: the end of the walk to it, a body width off walls
    /// (WalkMap.SafeStop), or the nearest such ground (SafeNear) — placed inside a wall he was pushed through it (151_7, 2026-10-28).
    /// Flow worker only (MapFor).</summary>
    private static System.Numerics.Vector3 OffWalls(Here h, System.Numerics.Vector3 p)
    {
        if (MapFor(h) is not { } map) return p;
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        if (map.FindPath(from, p) is { Count: > 0 } corners) return map.SafeStop(corners.Count > 1 ? corners[^2] : from, corners[^1]);
        return map.SafeNear(p);
    }

    private static void Post(Action<IFlowCaller> job) { if (!Flow.TryPost(job)) Speech.SayAsync(ModWords.Get("nav.fn.busy", "Busy.")); }

    /// <summary>
    /// A WALK ASKED FOR WHILE AN ACTION PLAYS waits for it to end (a player, 2026-11-06: "crash when they do fast actions" — Backspace
    /// a second after a Climb; the log ends with "Walking to Jump, 9.7 meters" and Windows recorded nothing, as Haru's own vanish
    /// 4 s after a walk to 153_8's Climb, 2026-11-05). Joker counts as free through a climb, a jump or the hook's swing
    /// (<see cref="Field.InAction"/>), and the rail started then: live, the climb and the rail fought and he stopped 131 cm off
    /// the walk's end. Now the press is held until he stands free and is planned from where he landed — the player keeps
    /// pressing as fast as they like. One at a time; the same key again while it waits takes it back.
    /// </summary>
    private static int _walkWaiting;   // 1 = a walk waits for the action to end, 2 = taken back
    private const long WalkWaitMaxMs = 10000, WalkSettleMs = 100;

    private static void WhenFree(Action start)
    {
        // a walk running: the press stops it at once — stopping is never a danger (the evening review, minor 1)
        if (_walker.Active || _drive.Active) { start(); return; }
        if (Volatile.Read(ref _walkWaiting) == 1)
        {
            // taken back only while the action still plays; just after it the waiting walk is a moment from starting (minor 2)
            if (Field.InAction()) { Volatile.Write(ref _walkWaiting, 2); Speech.SayAsync(ModWords.Get("nav.fn.auto_walk_stopped", "Auto walk stopped.")); }
            return;
        }
        if (!Field.InAction()) { start(); return; }
        if (Interlocked.CompareExchange(ref _walkWaiting, 1, 0) != 0) return;
        Log("[AutoWalk] asked for while an action plays: it starts once Joker stands free");
        new Thread(() =>
        {
            try
            {
                long until = Environment.TickCount64 + WalkWaitMaxMs;
                while (Field.InAction() && Environment.TickCount64 < until && Volatile.Read(ref _walkWaiting) == 1) Thread.Sleep(50);
                Thread.Sleep((int)WalkSettleMs);
                if (Volatile.Read(ref _walkWaiting) == 1 && !Field.InAction() && Field.JokerCanMove()) start();
            }
            catch (Exception ex) { LogError($"[AutoWalk] the wait for the action failed: {ex.GetType().Name}: {ex.Message}"); }
            finally { Volatile.Write(ref _walkWaiting, 0); }
        }) { IsBackground = true, Name = "P5RAccess.WalkAfterAction" }.Start();
    }

    // ── WHERE NEXT (Haru, 2026-11-01: "unlike p4 here you need to walk around the plaice to find your way") ─────────────────────

    /// <summary>
    /// One key that answers it: the game's Objective mark when this map draws one and it can be reached; else the nearest ground the
    /// game's own map has not revealed; else a door not yet tried, behind which something new lies; else a treasure still there; else a
    /// known area with unrevealed ground; else, while this map still has fog no walk reaches, a climb or a jump. Nothing left: says so and
    /// guides nowhere (a way out here sent Haru back and forth through one door, 2026-11-01); Mementos' way on is the escalator. The
    /// row is selected and guided, as if found in its list and P pressed. What he has reached is never offered again in this visit: he
    /// asked for the next thing. Only the game's data: no walkthrough, and nothing under the fog named.
    /// </summary>
    private const string VelvetRoomName = "Velvet Room", GetOutOfTheCar = "Get Out of the Car", DistortedPainting = "Distorted Painting", VaultWall = "Vault Wall";

    private static void WhereNext(IFlowCaller f)
    {
        if (!TryLocate(f, out var h)) return;
        Rebuild(f, h, force: true);
        RefreshNpcs(h);
        if (MapFor(h) == null) { Speech.SayAsync(ModWords.Get("nav.fn.no_walk_map_for", "No walk map for this area yet.")); return; }
        // A LIST STILL BEING ASKED: a spot whose story flag has no answer yet is out of the list, and U answered without it — a second after the vault room
        // loaded, "Nothing new here. Next area: Laundering Office", the PIN panel 5 m away (Haru's log, 2026-11-11). U answers once the last flag is in (ScanStep).
        if (!_targets.SelectMany(t => t.Flags).Where(FieldTargets.IsUsed).All(_flagValue.ContainsKey))
        {
            (_wherePending, _wherePendingAt) = ((h.Major, h.Minor, h.Div), Environment.TickCount64);
            Log("[Where] the list's story flags are still being asked: U answers once they are");
            return;
        }
        _wherePending = null;
        var order = Order(Field.IsMetaverse(h.Major));
        _palaceDoors ??= FieldTargets.PalaceExits();
        ForgetWhereNext(h);
        // where he was sent last and has got to: done, the next press goes on
        if (_whereLast != "" && (_whereAt.X - h.X) * (_whereAt.X - h.X) + (_whereAt.Z - h.Z) * (_whereAt.Z - h.Z) < WhereReachedCm * WhereReachedCm && MathF.Abs(_whereAt.Y - h.Y) < WhereFloorCm)
            _whereDone.Add(_whereLast);
        // as near as walking gets him: a target past a wall from the route's end stays 3 m off, and U named it for ever (the same roof walk)
        else if (_whereLast != "" && MapFor(h) is { } walked && walked.DistancesFrom(new(h.X, h.Y, h.Z)) is { } left
                 && walked.RouteDistance(left, new(_whereAt.X, _whereAt.Y, _whereAt.Z)) is < WhereEndCm)
            _whereDone.Add(_whereLast);
        NoteTurnedBack(h);
        bool fogHere = false, mementos = MementosFloor.IsGenerated(h.Major, h.Minor);
        (Cat Cat, Func<Entry, bool> Take)[] steps =
        {
            (Cat.Marks, e => e.Name == ObjectiveMark || e.Name == "Target" || e.Story),   // a story spot: the scene that takes the story on; lang: mod text
            (Cat.Unexplored, e => e.Reveal != null || mementos),   // a Mementos opening has no block: going in is what shows it
            // a hook that lands on ground still unrevealed: the Annex's corridor is closed by a scene ("See anything that could help us zip by here?") and the hook is the way on
            (Cat.Actions, e => e.Hook && e.Pair is { } lands && PalaceMap.For(h.Major, h.Minor, h.Div) is { } fog && fog.Hidden(lands.X, lands.Y, lands.Z)),
            (Cat.Doors, e => DoorStates.Of(h.Major, h.Minor, e.Nearest(h).X, e.Nearest(h).Z) == DoorStates.State.Unknown
                             && !e.Spots.Any(s => FileDoorAt(s) is var f && PalaceGraph.NothingNewBehind(_palaceDoors, h.Major, h.Minor, f.X, f.Z, SeenAll, SafeRoomMinorOf))
                             && !BothSidesRevealed(e, h)),
            (Cat.Treasures, _ => true),
            // what there is to examine: a Palace's puzzles hang on it. With the library's books and its Goat Decoration out of the steps, the way on was a barred door, over and
            // over (a player run from slot 3, 2026-11-02). Not in the real world: there it is every shop shelf. Not in Mementos: Jose and the weak walls.
            // not a Distorted Painting: eleven in a row in one room, each only a remark (Haru, 2026-11-04: "so spammy … no need to interact with them");
            // not a Vault Wall: Kaneshiro's vault has 64 (Haru, 2026-11-11: "they are same as the paintings in madurame palice no need for them for now")
            (Cat.Interactables, e => Field.IsMetaverse(h.Major) && !mementos && !e.Name.StartsWith(DistortedPainting, StringComparison.Ordinal)
                                     && !e.Name.StartsWith(VaultWall, StringComparison.Ordinal)),
            // a lever: the Central Hall's gates, the Tower's bars ("There's gotta be a contraption somewhere"). It is named once, as the rest: pulling it is the player's choice
            (Cat.Puzzle, e => e.Lever),
            // fog with no block of its own in this field: a scene or another field reveals it. Worth a walk only when nothing else is left
            (Cat.Unexplored, e => e.Reveal == null),
            // nothing left on this map: a known area with ground still unrevealed, by the door that starts the way, unless he has been
            // there and found none of it walkable (two such fields sent him back and forth)
            (Cat.Palace, e => e.Name.Contains(" unexplored") && e.Goal is { } g && !_whereAreas.Contains(g)),   // lang: mod text
            // a climb or a jump he can walk to: where only those lead on (the Museum Entrance; live, 2026-11-01)
            // not out of the car while there is fog to drive to: reached a moment ago, an area counted as done until the map caught up, and U said "Get Out of the Car" in the middle of a floor (a player run, the night of 2026-11-03)
            (Cat.Actions, e => fogHere && !(mementos && e.Name.StartsWith(GetOutOfTheCar))),
            (Cat.Exits, e => e.Name is "Escalator down" or "Head Down" or "Enter Mementos"),   // a rest area in Mementos said "Nothing new here" with its way down 26 m off (2026-11-02); the entrance's gate
        };
        foreach (var (cat, take) in steps)
        {
            if (!Holds(order, cat)) continue;
            var list = ListFor(h, cat);
            if (cat == Cat.Unexplored) fogHere = list.Count > 0;
            // never the Velvet Room: it is no way on. At Mementos' entrance it was all U ever named, with the gate 4 m off (the night of 2026-11-03)
            int i = list.FindIndex(e => e.Name != VelvetRoomName && take(e) && !_noRoute.Contains(e) && !WhereSpent(e, h) && !TurnedBackOnTheWay(e, h));
            // THE AREA IT CHOSE, until he gets there. Read afresh at every door, the Central Hall said the Annex (through East Building 2F) and East Building 2F said West
            // Building 1F (back through the Central Hall), round and round (a player run from slot 3, 2026-11-02).
            if (cat == Cat.Palace && _whereGoal is { } going)
            {
                int on = list.FindIndex(e => e.Goal == going && !_noRoute.Contains(e) && !TurnedBackOnTheWay(e, h));
                if (on >= 0) i = on;
            }
            if (i < 0)
            {
                if (cat == Cat.Unexplored && list.All(e => _noRoute.Contains(e) || WhereSpent(e, h))) _whereAreas.Add((h.Major, h.Minor));
                continue;
            }
            if (cat == Cat.Palace) _whereGoal = list[i].Goal;
            (_category, _index, _selectedKey) = (cat, i, KeyOf(list[i]));
            (_whereLast, _whereAt, _wherePressed) = (_selectedKey, Target(list[i], h), new System.Numerics.Vector3(h.X, h.Y, h.Z));
            if (list[i].Pair is { } lands) _whereHops.Add((_whereAt.X, _whereAt.Z, lands.X, lands.Z));
            Audio.UiSounds.Category?.Play();
            SpotSound(list[i], h);
            string line = Describe(list[i], h, i, list.Count);
            Speech.SayAsync(cat == Cat.Palace ? ModWords.Fill("nav.fn.nothing_new_here_next", "Nothing new here. Next area: {s1}", ("s1", line)) : ModWords.Fill("nav.fn.next", "Next: {s1}", ("s1", line)));
            _guidanceOffKey = "";
            StartGuide(f, eyeOnly: false, quiet: true);
            return;
        }
        // a safe room has nothing to find, and its door is the way on: said even when he stands at it (Slot 3 loads right there)
        if (h.Minor >= SafeRoomMinorOf && ListFor(h, Cat.Doors) is { Count: > 0 } way)
        {
            (_category, _index, _selectedKey) = (Cat.Doors, 0, KeyOf(way[0]));
            Audio.UiSounds.Category?.Play();
            Speech.SayAsync(ModWords.Fill("nav.fn.next", "Next: {s1}", ("s1", Describe(way[0], h, 0, way.Count))));
            _guidanceOffKey = "";
            StartGuide(f, eyeOnly: false, quiet: true);
            return;
        }
        Speech.SayAsync(ModWords.Get("nav.fn.nothing_new_here", "Nothing new here."));
        ForgetDone();   // the next press starts over: a thing that said no may say yes now
        _whereBars.Clear();
    }

    // What Where next has sent him to and he has reached, this visit to the field; the fields he reached for their fog and could not walk
    // to any of it, until a save is loaded.
    // Per field, across leaving and coming back: forgotten at each door, the Central Tower's lift made a circle of Stairs Down, the Gears and the lever (a player run from slot 3, 2026-11-02).
    // All of it goes when the goal changes, a save is loaded or U has run out.
    private static readonly Dictionary<(int, int, int), HashSet<string>> _whereDoneIn = new();
    private static HashSet<string> _whereDone = new();
    private static readonly List<(float FromX, float FromZ, float ToX, float ToZ)> _whereHops = new();   // the climbs and jumps it has sent him to
    private static readonly HashSet<(int, int)> _whereAreas = new();
    private static (int, int, int) _whereField = (-1, -1, -1);
    private static (int Major, int Minor)? _whereGoal;
    private static int _whereGoals;
    private static int _whereLoads;
    private static string _whereLast = "";
    private static (float X, float Y, float Z) _whereAt;
    private const float WhereReachedCm = 300f, WhereFloorCm = 200f, WhereEndCm = 150f;

    private static void ForgetWhereNext(Here h)
    {
        if ((h.Major, h.Minor, h.Div) != _whereField)
        {
            if (_whereLast != "" && (h.Major, h.Minor) != (_whereField.Item1, _whereField.Item2)) _whereDone.Add(_whereLast);   // he left: by it (the Central Tower's Stairs Down was never "reached", and came up again at every return), or he chose otherwise
            _whereField = (h.Major, h.Minor, h.Div);
            if (!_whereDoneIn.TryGetValue(_whereField, out var done)) _whereDoneIn[_whereField] = done = new();
            _whereDone = done;
            _whereHops.Clear();
            _whereBars.Clear();
            _whereLast = "";
        }
        if (SaveLoadMenu.LoadOpenings != _whereLoads) { _whereLoads = SaveLoadMenu.LoadOpenings; _whereAreas.Clear(); ForgetDone(); _whereHops.Clear(); _whereBars.Clear(); _whereLast = ""; _whereGoal = null; }
        if (_whereGoal == (h.Major, h.Minor)) _whereGoal = null;
        // a new goal from the game: what was tried may answer differently now (the Goat Decoration, with the medal in hand)
        if (DayChange.GoalsSeen != _whereGoals) { _whereGoals = DayChange.GoalsSeen; ForgetDone(); _whereBars.Clear(); _whereLast = ""; }
    }

    private static void ForgetDone()
    {
        foreach (var done in _whereDoneIn.Values) done.Clear();
    }

    // WHERE THE GAME TURNED HIM BACK. A scene closes a way the walk map has no idea of (the Annex's corridor: Morgana's line, and he stands 3 m back); U sent him into it again and
    // again (a player run from slot 3, 2026-11-02). What lies through that place is not offered until the goal changes, he leaves the map or U has run out.
    private static readonly List<System.Numerics.Vector3> _whereBars = new();
    private static readonly List<WalkMap.DistanceField> _whereBarFields = new();
    private static Field.HeldMove? _whereMoved;
    private static System.Numerics.Vector3 _wherePressed;
    private const float TurnedBackCm = 150f, BarWidthCm = 500f;

    /// <summary>Since the last press the game moved him on this map, away from where U had sent him: that place is closed. Farther on foot as well as in a line: a jump can land him
    /// farther off in a line and be the way.</summary>
    private static void NoteTurnedBack(Here h)
    {
        _whereBarFields.Clear();
        if (MapFor(h) is not { } map) return;
        if (Field.LastHeldMove is { } m && !ReferenceEquals(m, _whereMoved))
        {
            _whereMoved = m;
            var goal = new System.Numerics.Vector3(_whereAt.X, _whereAt.Y, _whereAt.Z);
            // on his way there, still the thing U named: a jump of his own elsewhere is no bar (the review, 2026-11-02)
            if (_whereLast != "" && _selectedKey == _whereLast && (m.Major, m.Minor) == (h.Major, h.Minor)
                && System.Numerics.Vector3.Distance(m.From, goal) < System.Numerics.Vector3.Distance(_wherePressed, goal)
                && System.Numerics.Vector3.Distance(m.To, goal) >= System.Numerics.Vector3.Distance(m.From, goal) + TurnedBackCm
                && map.DistancesFrom(m.To) is { } back && map.RouteDistance(back, goal) is { } fromBack && map.RouteDistance(back, m.From) is { } there
                && fromBack >= there)   // the way from where he stands still passes the place
            {
                _whereBars.Add(m.From);
                Log($"[Where] the game turned him back at ({m.From.X:F0}, {m.From.Z:F0}), on the way to '{_whereLast}': not offered through there");
            }
        }
        // once per press: the map keeps only its last field, and asked row by row it made this one again for every row
        foreach (var bar in _whereBars)
            if (map.DistancesFrom(bar) is { } from) _whereBarFields.Add(from);
    }

    /// <summary>The way on foot to this row passes where the game turned him back: from here to the row is about as long as from here to that place and on to the row.</summary>
    private static bool TurnedBackOnTheWay(Entry e, Here h)
    {
        if (_whereBars.Count == 0 || MapFor(h) is not { } map) return false;
        var p = e.Nearest(h);
        var goal = new System.Numerics.Vector3(p.X, p.Y, p.Z);
        var from = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        if (map.DistancesFrom(from) is not { } here) return false;
        // reached through a hook or a climb: the last leg on foot is the one that can pass the place (the Annex: back over the hook, and into Morgana's line again)
        if (map.RouteDistance(here, goal) is not { } direct)
        {
            if (RoutePlanner.Plan(map, from, goal, EdgesFor(h, map)) is not { Count: > 1 } plan || map.DistancesFrom(plan[^2].Land) is not { } landed
                || map.RouteDistance(landed, goal) is not { } last) return false;
            (here, direct) = (landed, last);
        }
        for (int i = 0; i < _whereBarFields.Count; i++)
            if (i < _whereBars.Count && map.RouteDistance(here, _whereBars[i]) is { } toBar && map.RouteDistance(_whereBarFields[i], goal) is { } onward && toBar + onward <= direct + BarWidthCm) return true;
        return false;
    }

    /// <summary>Reached already, or he stands at it now: he asked for the next thing.</summary>
    private static bool WhereSpent(Entry e, Here h)
    {
        string key = KeyOf(e);
        if (_whereDone.Contains(key)) return true;
        var p = Target(e, h);
        // the way back down the climb it just sent him up: the top's jump is a row like any other (the review, 2026-11-01)
        static bool Close(float ax, float az, float bx, float bz) => (ax - bx) * (ax - bx) + (az - bz) * (az - bz) < WhereReachedCm * WhereReachedCm;
        if (e.Pair is { } back && _whereHops.Any(c => Close(p.X, p.Z, c.ToX, c.ToZ) && Close(back.X, back.Z, c.FromX, c.FromZ))) return true;
        if ((p.X - h.X) * (p.X - h.X) + (p.Z - h.Z) * (p.Z - h.Z) >= HereCm * HereCm || MathF.Abs(p.Y - h.Y) >= WhereFloorCm) return false;
        _whereDone.Add(key);
        return true;
    }

    /// <summary>The game's map has revealed the ground on both sides of this door: nothing new lies behind it, whether the mod saw him go
    /// through or not (DoorStates knows only this session: a finished Palace's doors were each offered once after a load).</summary>
    private static bool BothSidesRevealed(Entry e, Here h)
    {
        if (e.Facing is { X: 0f, Z: 0f } || PalaceMap.For(h.Major, h.Minor, h.Div) is not { } m) return false;
        var s = e.Spots[0];
        return !m.Hidden(s.X + e.Facing.X * DoorSideCm, s.Y, s.Z + e.Facing.Z * DoorSideCm) && !m.Hidden(s.X - e.Facing.X * DoorSideCm, s.Y, s.Z - e.Facing.Z * DoorSideCm);
    }
    private const float DoorSideCm = 250f;

    /// <summary>Nothing of a field is left to find behind a door to it: he has seen some of it (the rest is the Palace row's), or it has no
    /// map to reveal.</summary>
    private static bool SeenAll(int major, int minor)
        => PalaceMap.For(major, minor, 0) is not { } m || !m.Areas.Any() || m.Areas.Any(a => !PalaceMap.Fogged(a.Flag));

    // ── THIS ROOM ─────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>The ways out of the space Joker stands in, with what lies in it: treasures, actions, people, things to examine,
    /// each as its own category numbers it and with what it does there. Empty off the room cut (the category is then skipped).</summary>
    private static List<Entry> ThisRoom(Here h)
    {
        var list = new List<Entry>();
        if (RoomGuide.Space(h.Major, h.Minor, h.Div, Places) is not { } space) return list;
        foreach (var (at, what, unexplored) in RoomGuide.WaysOut(space, h.Y))
        {
            string name = PalaceGraph.WayName(what);
            bool door = name.StartsWith("Door");   // lang: mod text
            list.Add(new Entry(name, door && name.Length > 4, new() { (at.X, at.Y, at.Z) }, IsDoor: door, WayOut: true, Colour: unexplored ? "Unexplored" : null));
        }
        bool In((float X, float Y, float Z) s) => WalkMap.InOrBeside(space.Room, new System.Numerics.Vector3(s.X, s.Y, s.Z), RoomThingCm);
        foreach (var cat in new[] { Cat.Treasures, Cat.Actions, Cat.Npcs, Cat.Interactables, Cat.Puzzle })
            list.AddRange(NumberedList(h, cat).Where(e => e.Spots.Any(In)).Select(e => e with { Spots = e.Spots.Where(In).ToList() }));
        return list;
    }
    private const float RoomThingCm = 100f;

    // U's way to a known area, door to door. No category since 2026-11-02 (Haru: "there is no need for it").
    // ── THE PALACE LIST ───────────────────────────────────────────────────────────────────────────────────────────────

    private static List<PalaceGraph.Door>? _palaceDoors;
    private static (int Major, int Minor)? _palaceGoal;   // P on a Palace row: guided on after each door
    private static int _palaceLoads;

    /// <summary>He has seen something of it: its map shows a revealed area (the game's own flags).</summary>
    private static bool FieldKnown(int major, int minor)
        => PalaceMap.For(major, minor, 0) is { } m && m.Areas.Any(a => !PalaceMap.Fogged(a.Flag));

    private static string PlaceName(Here h, int major, int minor)
    {
        string? place = FieldNames.PlaceOf(major, minor);
        if (place != null && place == FieldNames.PlaceOf(h.Major, h.Minor) && PalaceMap.Title(major, minor) is { } level) return level;
        return place ?? "";
    }

    /// <summary>Every field he may hear about, at the door here that begins the way, nearest door first: "West Building 1F, 2 doors
    /// away, unexplored, 2 treasures". The nearest safe room comes first, the rest by how many doors. Never from a safe room: its
    /// way out is named by the game when he goes (RoomSpots).</summary>
    private static List<Entry> PalaceList(Here h)
    {
        _palaceDoors ??= FieldTargets.PalaceExits();
        // among this field's doors, the one he can walk to first, then through climbs and jumps, the straight line last: the
        // Castle Gate's nearest way to the Central Hall is a shortcut on a ledge no route reaches (live, 2026-11-01)
        var map = MapFor(h);
        var here = new System.Numerics.Vector3(h.X, h.Y, h.Z);
        var flood = map?.DistancesFrom(here);
        var edges = map != null ? EdgesFor(h, map) : null;
        float Cost(PalaceGraph.Door d)
        {
            var at = new System.Numerics.Vector3(d.X, d.Y, d.Z);
            if (map != null && flood != null && map.RouteDistance(flood, at) is { } walk) return walk;
            // a way on whose spot stands on ground the map cuts off by a crack: the vault's Elevator (154_5, the link to 154_10) is a 32 m² platform with a 40 cm
            // gap round it, so it never started a way and U had no last step (Haru, 2026-11-11: "lastly the elvater when it open"). The game's own trigger for it
            // decides, as a walk to it stands: a place in the trigger on his island (WalkMap.StandIn). A blind step-off search crossed walls (the review, 2026-11-11)
            // Not a DOOR: with no live hit ZoneOf gives a door a 150 cm ring round its spot, which crosses a thin wall — a sealed or locked door
            // ranked as walkable (the second review, 2026-11-11). And only where the spot itself stands on ground.
            if (map != null && flood != null && map.IslandOf(at, SpotOnGroundCm) >= 0 && _present.FirstOrDefault(e => e.IsExit && !e.IsDoor
                    && e.Spots.Any(s => (s.X - d.X) * (s.X - d.X) + (s.Z - d.Z) * (s.Z - d.Z) < SameLinkCm * SameLinkCm)) is { } link
                && ZoneOf(link, link.Nearest(h), h) is { HasArea: true } trigger && map.StandIn(trigger, here, d.Y) is { } stand
                && map.RouteDistance(flood, stand) is { } inTrigger)
                return inTrigger;
            float straight = (d.X - h.X) * (d.X - h.X) + (d.Z - h.Z) * (d.Z - h.Z);
            return map != null && RoutePlanner.Plan(map, here, at, edges!) is { Count: > 0 } ? 1e7f + MathF.Sqrt(straight) : 2e7f + MathF.Sqrt(straight);
        }
        // what he can reach now starts the way; the door's other side goes on by the offline reach of its field
        var start = _palaceDoors.Where(d => d.FromMajor == h.Major && d.FromMinor == h.Minor).Select(d => (d, c: Cost(d))).Where(x => x.c < 2e7f).OrderBy(x => x.c).Select(x => x.d).ToList();
        var list = new List<Entry>();
        if (map != null) NoteDoorsAsFound(h, map, edges!);
        var ways = PalaceGraph.From(h.Major, h.Minor, start, _palaceDoors, DoorReachesAsFound, FieldKnown);
        // two fields of one name are told apart by the map's own titles: Underground Prison 1F and 2F
        var twice = ways.GroupBy(w => PlaceName(h, w.Major, w.Minor)).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var w in ways)
        {
            if (w.Minor >= SafeRoomMinorOf) continue;   // nothing to find in one
            string place = PlaceName(h, w.Major, w.Minor);
            if (place.Length == 0) continue;
            if (twice.Contains(place) && PalaceMap.Title(w.Major, w.Minor) is { Length: > 0 } title) place = title;
            var parts = new List<string> { place };
            if (w.Hops > 1) parts.Add(ModWords.Fill("nav.fn.doors_away", "{s1} doors away", ("s1", w.Hops)));
            if (PalaceMap.For(w.Major, w.Minor, 0) is { } m)
            {
                // no count of areas: the map's pieces, 29 where the field's own Unexplored list reads 8 (some lie on no ground of it)
                if (m.Areas.Any(a => PalaceMap.Fogged(a.Flag))) parts.Add(ModWords.Get("nav.fn.unexplored", "unexplored"));
                // only what the map draws, as the scanner lists: a count of what lies under the fog is a spoiler
                int loot = LootSpots.For(w.Major, w.Minor, 0).Where(LootSpots.Available).Count(l => m.Shows(l.X, l.Y, l.Z))
                         + ChestSpots.For(w.Major, w.Minor, 0).Where(ChestSpots.Closed).Count(c => m.Shows(c.X, c.Y, c.Z));
                if (loot > 0) parts.Add(loot == 1 ? ModWords.Get("nav.fn.1_treasure", "1 treasure") : ModWords.Fill("nav.fn.treasures", "{s1} treasures", ("s1", loot)));
            }
            list.Add(new Entry(string.Join(", ", parts), false, new() { (w.First.X, w.First.Y, w.First.Z) }, Goal: (w.Major, w.Minor), Hops: w.Hops));
        }
        return list;
    }
    private const int SafeRoomMinorOf = 51;
    private const float SameLinkCm = 100f, SpotOnGroundCm = 40f;

    // WHAT A FIELD'S DOORS REACH, WITH ITS GATES AS HE FOUND THEM. palace_door_reach.txt is made with the moving models laid out; the Central Hall's two portcullises (res 1642, 1643) are down
    // in the game, the east wing is cut off, and the table still walked through it: "West Building 1F, 2 doors away" sent him through the door into it, and from there "3 doors away" sent him
    // back, round and round (a player run from slot 3, 2026-11-02). A field he has stood in answers for itself until a save is loaded, and again when its poses change as he stands there.
    private static readonly Dictionary<(int Major, int Minor), Dictionary<(int X, int Z), HashSet<(int X, int Z)>>> _doorsAsFound = new();
    private static WalkMap? _doorsFoundOn;
    private static string _doorsFoundKey = "";
    private static int _doorsFoundLoads;

    private static void NoteDoorsAsFound(Here h, WalkMap map, IReadOnlyList<RoutePlanner.Edge> edges)
    {
        if (SaveLoadMenu.LoadOpenings != _doorsFoundLoads) { _doorsFoundLoads = SaveLoadMenu.LoadOpenings; _doorsAsFound.Clear(); _doorsFoundOn = null; }
        if (ReferenceEquals(map, _doorsFoundOn) && map.ClosedDoorsKey == _doorsFoundKey) return;
        (_doorsFoundOn, _doorsFoundKey) = (map, map.ClosedDoorsKey);
        var mine = _palaceDoors!.Where(d => d.FromMajor == h.Major && d.FromMinor == h.Minor).Select(d => new System.Numerics.Vector3(d.X, d.Y, d.Z)).ToList();
        var found = new Dictionary<(int, int), HashSet<(int, int)>>();
        var planned = new Dictionary<(int, int), bool>();   // one plan per pair of islands, not per pair of doors
        foreach (var a in mine)
        {
            var to = new HashSet<(int, int)>();
            int ia = map.IslandOf(a);
            foreach (var b in mine)
            {
                if (a == b) continue;
                int ib = map.IslandOf(b);
                if (!planned.TryGetValue((ia, ib), out bool reaches))
                    planned[(ia, ib)] = reaches = (ia >= 0 && ia == ib) || RoutePlanner.Plan(map, a, b, edges) != null;
                if (reaches) to.Add(DoorKey(b.X, b.Z));
            }
            found[DoorKey(a.X, a.Z)] = to;
        }
        _doorsAsFound[(h.Major, h.Minor)] = found;
    }

    private static (int, int) DoorKey(float x, float z) => ((int)MathF.Round(x), (int)MathF.Round(z));

    private static bool DoorReachesAsFound(PalaceGraph.Door a, PalaceGraph.Door b)
        => _doorsAsFound.TryGetValue((a.FromMajor, a.FromMinor), out var found) && found.TryGetValue(DoorKey(a.X, a.Z), out var to)
            ? to.Contains(DoorKey(b.X, b.Z))
            : FieldTargets.DoorReaches(a, b);

    /// <summary>A new field on the way to a Palace row: there, or on to the next door by itself (P keeps guiding until he arrives).</summary>
    private static void ContinuePalace(IFlowCaller f, Here h, (int Major, int Minor) goal)
    {
        if ((h.Major, h.Minor) == goal) { _palaceGoal = null; Speech.SayEventAsync(ModWords.Get("nav.fn.you_are_there", "You are there.")); return; }
        var list = ListFor(h, Cat.Palace);
        int i = list.FindIndex(e => e.Goal == goal);
        if (i < 0 || _noRoute.Contains(list[i])) { _palaceGoal = null; Speech.SayEventAsync(ModWords.Get("nav.fn.the_way_on_is", "The way on is not known from here.")); return; }
        (_category, _index, _selectedKey) = (Cat.Palace, i, KeyOf(list[i]));
        Speech.SayEventAsync(ModWords.Fill("nav.fn.next", "Next: {s1}", ("s1", Describe(list[i], h, i, list.Count))));
        _guidanceOffKey = "";
        StartGuide(f, eyeOnly: false, quiet: true);
    }
}
