using System.Collections.Concurrent;
using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The MAP CURSOR (Haru, 2026-10-18: "the navigation cursor, which will help us a lot to discover the places"; plan
/// database\plans\2026-10-18-map-cursor.md). G opens it in a Palace field — only the map Joker is in; the game is NOT paused
/// ("so you can do it in a hide spot or in safe place"), Joker holds still while it is open (InputBlock: the game sees no key).
///   I J K L          one meter north / west / south / east (see THE TOP-DOWN CURSOR below), FOLLOWING THE FLOOR (WalkMap.CursorStep: slides along slanted
///                    walls, rides down the middle of a narrow way and round its bends while the key is held; stops at a fork);
///                    held, it repeats
///   Shift + I J K L  by room: in a room through the way out on that side into the space beyond; in a corridor on along it
///                    to the next room, junction, dead end or something there
///   comma            where it is from Joker; slash its room in full; backslash what is here again
///   Home             back on Joker; P the scanner's beacon from the cursor (twice: there), Shift + P guide Joker there, Backspace walk
///                    there (on a listed thing: to its prompt), Shift + Backspace teleport (each but P closes it); M the bookmark;
///                    - = [ ] the scanner inside it (FieldNavigator)
///   G or Escape      close
/// Each move: a tick under you (higher when it is higher than Joker), the bump when it cannot go; then what
/// it reached — a new room or corridor (RoomGuide's line, seen from the cursor), a junction or dead end in a corridor
/// (CorridorRules), "Unexplored." in fog (nothing more there: the minimap's own rule), and what lies within 1.2 m that was not
/// said at the last stop: "You.", treasures, Shadows, doors and exits, climbs and jumps, stairs, hiding spots ("Hiding spot,
/// face south."), objects by name. Haru: "hear everything in that place hiding place furniture shadow etc … if we stop at the
/// one player in says the player". Closes itself on a battle, a field change, a scene or a talk (never on the game merely
/// losing focus). Key presses speak at once (they interrupt); nothing here writes the game.
/// THE TOP-DOWN CURSOR (Haru, 2026-11-25: "we already have the mod cursor, so can we improve it so it can bring this feeling of the top down, then
/// the player can learn the places"; "always north"; "in general we want the cursor to be the map version for a blind player"; plan
/// database\plans\2026-11-25-topdown-cursor.md; Haru, the same day: "I think it's better than the old one" - the camera-faced cursor and G over the
/// minimap's drawing were taken out, M's map screen stays): the player IS the cursor -
///   NORTH UP: I north, L east, K south, J west, whatever the game's camera does; a key held beside the pressed one makes the diagonal (I with L
///                    held: north east), as the pad's right stick pushed between two ways (CursorCompass)
///   THE EAR moves with it (Ear): the wall sounds, the opening winds and the spot sounds are heard at the cursor, north ahead - its walls, its doors,
///                    the things within 10 m taking turns - and Joker's own knock from where he stands; the step's tick is under you
///   a SHUT door stops it as a wall does ("Door, closed."): the walk map leaves a door's shut pose out (its open poses are in), the live door list
///                    says which are shut now (the walk's own rule); a Slide or Jump laser is crossed as a climb is, and the lasers it reaches are said
/// MEMENTOS (a generated floor; Haru, 2026-10-23: "make it work better with mementos …", then "same as the normal one but it
/// read bigger area"): I J K L walk the normal cursor's way up to 5 m a press, saying a new piece as they enter it — its shape by
/// its ways out ("Bend: west, south."), an escalator, and what lies on it (items, flowers, stamps, chests, chained doors, weak
/// walls, Jose, the car, Shadows, "You."), or only "Unexplored." (and no further) — and what lies within 6 m, with its way and
/// distance. Shift + I J K L jump a whole piece (32 m) along the track.
/// </summary>
internal sealed class MapCursor
{
    internal const string TickFile = "mapCursor.wav";
    internal const float TickGain = 0.5f;
    // its sound on opening and closing (Haru, 2026-10-18: "make a sound for it when it turn on and off"; placeholders)
    internal static readonly OneShot? OnSound = OneShot.Load("mapCursorOn.wav", 0.5f, ModSound.MapCursor);
    internal static readonly OneShot? OffSound = OneShot.Load("mapCursorOff.wav", 0.5f, ModSound.MapCursor);

    private const float NearCm = 120f, AwayCm = 250f, SameNameCm = 500f, HeightCm = 200f, ObjectNearCm = 100f;
    private const int RunMaxSteps = 60, NoRepeat = 44100 * 60;
    private const string Name = "map cursor";

    /// <summary>Open now (the key thread and the other sounds read it).</summary>
    internal static volatile bool IsOpen;

    private readonly BlockingCollection<Action> _jobs = new(new ConcurrentQueue<Action>());
    private readonly BeaconVoice _tick, _bump;
    private long _soundEnds;

    // ── the cursor (its worker thread only) ──
    private int _major = -1, _minor = -1, _div = -1;
    private WalkMap? _map;
    private Vector3 _atSpot;
    /// <summary>Where the cursor is - also the EAR: every field sound is heard there while it is open (<see cref="Ear"/>).</summary>
    private Vector3 _at
    {
        get => _atSpot;
        set { _atSpot = value; if (IsOpen) Ear.MoveTo(value, InFog(value)); }
    }
    private Vector2 _lastKey, _heading;
    private Vector2 _saidTurn;   // the way the turn words last said (CursorWords.TopDownTurn)
    private Vector2 _blockedKey; private Vector3 _blockedAt;   // the last blocked step (one bump per hold)

    /// <summary>A key's way, NORTH UP: <paramref name="turnDeg"/> as a compass bearing (I 0, L 90, K 180, J -90), a key held beside it or the pad's
    /// right stick between two ways making the diagonal (<see cref="CursorCompass"/>).</summary>
    private Vector2 Way(float turnDeg)
    {
        static bool Down(int vk) => (GetAsyncKeyState(Input.KeyLayout.Vk(vk)) & 0x8000) != 0;
        // the stick's own angle only for a press the stick made: the key itself down on the keyboard is the keyboard's (review)
        int vk = turnDeg switch { 0f => Hotkeys.VkI, 90f => Hotkeys.VkL, 180f => Hotkeys.VkK, _ => Hotkeys.VkJ };
        (float, float)? stick = !Down(vk) && Input.PadState.TryGet(out _, out _, out float rx, out float ry)
                                && rx * rx + ry * ry >= CursorCompass.StickMin * CursorCompass.StickMin ? (rx, ry) : null;
        return CursorCompass.Way(turnDeg, Down(Hotkeys.VkI), Down(Hotkeys.VkK), Down(Hotkeys.VkJ), Down(Hotkeys.VkL), stick);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    // I and L held together both fire and repeat: ONE diagonal step per repeat (the second within DiagonalMs is the same press), one room move a press
    // (the step's and the room move's each their own: a Shift diagonal just after a step is no repeat of it - review)
    private Vector2 _lastDiagonal, _lastRoomDiagonal;
    private long _lastDiagonalAt, _lastRoomDiagonalAt;
    private const int DiagonalMs = 120, DiagonalRoomMs = 350;

    /// <summary>A cursor key's step. Two keys are never pressed at the same instant: on a FRESH press of one of the four ways the top-down cursor waits
    /// <see cref="ChordMs"/> for the other key of a diagonal (live: J then I stepped west, then north west), then takes the way the keys held say;
    /// a held key's repeats do not wait.</summary>
    private void StepKey(float turnDeg)
    {
        var key = Way(turnDeg);
        // (not while the same key repeats - moving or held into a wall: review, every repeat into a wall waited)
        if (!CursorCompass.IsDiagonal(key) && _lastKey != key) { Thread.Sleep(ChordMs); key = Way(turnDeg); }
        Step(key);
    }

    /// <summary>Shift's room move, the same wait for a diagonal (every one is a fresh press).</summary>
    private void RoomKey(float turnDeg)
    {
        var key = Way(turnDeg);
        if (!CursorCompass.IsDiagonal(key)) { Thread.Sleep(ChordMs); key = Way(turnDeg); }
        ByRoom(key);
    }
    private const int ChordMs = 70;

    private bool SameDiagonal(Vector2 key, int withinMs, ref Vector2 last, ref long at)
    {
        if (!CursorCompass.IsDiagonal(key)) return false;
        long now = Environment.TickCount64;
        if (key == last && now - at < withinMs) return true;
        (last, at) = (key, now);
        return false;
    }
    private bool _lastMoved;
    private WalkMap.Room? _space;
    private bool _inFog;
    private WalkMap.StreetMap? _streets;
    private List<CorridorRules.StairSpot> _stairs = new();
    private readonly Dictionary<int, float> _regionHeight = new();
    private int _region = -1;
    private readonly Dictionary<string, Vector3> _near = new();   // what was said, until the cursor is AwayCm from it
    private string _lastObject = "";
    private bool _newPlace;   // the last Arrive reached a new room, corridor, junction or the fog
    /// <summary>A real-world field OUTSIDE: streets and crossings (ZoneTracker's names), not rooms — the room cut makes one
    /// piece of a town (no pinches between its streets).</summary>
    private bool _outdoors;
    private Vector3 _lastObjectAt;

    internal MapCursor()
    {
        _tick = new BeaconVoice(NavAudio.Format, BeaconVoice.TryLoadMono(TickFile, out var t) ? t : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
        _bump = new BeaconVoice(NavAudio.Format, BeaconVoice.TryLoadMono("bump3.wav", out var b) ? b : Array.Empty<float>());
        _inst = this;
        NavAudio.AddInput(_tick);   // once, at startup
        NavAudio.AddInput(_bump);
        Hotkeys.Register("map cursor", Hotkeys.VkG, () => Post(Toggle, always: true), mode: Hotkeys.KeyMode.Both);
        // NORTH UP (Haru, 2026-11-25: "always north"): I north, K south, J west, L east, whatever the camera does (Way)
        Key("cursor ahead", Hotkeys.VkI, () => StepKey(0), shift: false, repeat: true);
        Key("cursor left", Hotkeys.VkJ, () => StepKey(-90), shift: false, repeat: true);
        Key("cursor behind", Hotkeys.VkK, () => StepKey(180), shift: false, repeat: true);
        Key("cursor right", Hotkeys.VkL, () => StepKey(90), shift: false, repeat: true);
        Key("cursor room ahead", Hotkeys.VkI, () => RoomKey(0), shift: true);
        Key("cursor room left", Hotkeys.VkJ, () => RoomKey(-90), shift: true);
        Key("cursor room behind", Hotkeys.VkK, () => RoomKey(180), shift: true);
        Key("cursor room right", Hotkeys.VkL, () => RoomKey(90), shift: true);
        Key("cursor where", Hotkeys.VkComma, Where);
        Key("cursor room line", Hotkeys.VkSlash, () => RoomLine(), shift: false);
        Key("cursor here", Hotkeys.VkBackslash, Here);
        Key("cursor home", Hotkeys.VkHome, Home);
        Key("cursor bookmark", VkM, Bookmark, shift: false);
        // P: the scanner's row, its beacon from the cursor; twice: the cursor there (Haru, 2026-11-25). Shift + P: Joker guided to the cursor, as P was.
        // (the press's own time goes with it: a double P is timed at the keys, the job may wait behind a slow one)
        Hotkeys.Register("cursor beacon", Hotkeys.VkP, () => { long at = Environment.TickCount64; Post(() => FieldNavigator.CursorGuide(at), always: true); },
                         false, mode: Hotkeys.KeyMode.Map, ctrl: false);   // Ctrl + P = the history
        Key("cursor guide", Hotkeys.VkP, () => Leave(FieldNavigator.GuideToPoint), shift: true, ctrl: false);
        Key("cursor walk", Hotkeys.VkBackspace, () => Leave(FieldNavigator.WalkToPoint), shift: false);
        Key("cursor teleport", Hotkeys.VkBackspace, () => Leave(FieldNavigator.TeleportToPoint), shift: true);
        Key("cursor close", Hotkeys.VkEscape, () => Close(ModWords.Get("nav.cur.map_cursor_closed", "Map cursor closed.")));
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.MapCursor" }.Start();
    }

    private static MapCursor? _inst;
    private const int VkM = 0x4D;

    /// <summary>THE SCANNER INSIDE THE CURSOR picked a row (FieldNavigator; Haru, 2026-11-25): the cursor goes to it - on the floor nearest its spot - and
    /// its own sounds play around it there; what lies there is known, not said (the row's line said it). The Player row brings it back onto Joker: his
    /// knocks, once.</summary>
    internal static void JumpTo(Vector3 p, bool you)
    {
        if (_inst is { } c) c.Post(() => c.Jump(p, you), always: true);
    }

    private void Jump(Vector3 p, bool you)
    {
        if (!IsOpen || _map == null) return;
        // on the floor nearest it (a thing in a wall, a Shadow off the map: farther out), else where it is
        _at = _map.TrySnap(p, out var node, 6) || _map.TrySnap(p, out node, 25) ? _map.CentreOfNode(node) : p;
        (_lastMoved, _blockedKey, _heading, _lastKey) = (false, default, default, default);
        _inFog = InFog(_at);
        _near.Clear();
        if (MementosFloor.IsGenerated(_major, _minor) && MementosFloor.For(_major, _minor) is { } floor)
        {
            _mPiece = MementosFloor.PieceAt(floor.Pieces, floor.Half, _at.X, _at.Z);
            _mNear.Clear();
            NearThings(floor, _mPiece);
        }
        else
        {
            foreach (var th in Things()) _near[th.Key] = th.At;
            if (!_outdoors) _space = SpaceAt(out _);
            _region = -1;
            RegionId();
        }
        Tick();
        if (you) MenuSounds.You?.Play();
        LogDebug($"[MapCursor] to a scanner row at ({_at.X:F0}, {_at.Y:F0}, {_at.Z:F0}){(you ? ", on Joker" : "")}");
    }

    /// <summary>M: THE BOOKMARK at the cursor (Haru, 2026-11-25: "we can press M to mark a place in it like the map cursor to put a bookmark, but we only
    /// can put one"): the map screen's own (CustomBookmarks: one at a time, a new one replaces it, forgotten when Joker leaves the area; the scanner's
    /// Bookmarks list it, P routes there), named by the nearest thing within 4 m; M on it takes it away.</summary>
    private void Bookmark()
    {
        if (!IsOpen || _map == null) return;
        if (CustomBookmarks.For(_major, _minor, _div).FirstOrDefault() is { } on && MathF.Abs(on.Y - _at.Y) < HeightCm
            && Flat(new Vector3(on.X, on.Y, on.Z), _at) <= BookmarkCm)
        {
            CustomBookmarks.Clear();
            Speech.SayAsync(ModWords.Get("nav.cur.bookmark_removed", "Bookmark removed."));
            return;
        }
        string? by = Things(ByCm).Where(t => t.Key is not ("you" or "bookmark")).OrderBy(t => Flat(t.At, _at))
                                  .Select(t => t.Text.Split(',')[0].TrimEnd('.')).FirstOrDefault();
        bool unreached = Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)
                         && _map.PathLength(new Vector3(x, y, z), _at) == null;
        CustomBookmarks.Set(new CustomBookmarks.Mark(_major, _minor, _div, _at.X, _at.Y, _at.Z, by != null ? $"Bookmark, by {by}" : "Bookmark"));   // lang: mod text (a name the code compares: NavNames says it)
        _near["bookmark"] = _at;
        string said = by != null ? ModWords.Fill("nav.cur.bookmark_set_by", "Bookmark set, by {s1}.", ("s1", by)) : ModWords.Get("nav.cur.bookmark_set", "Bookmark set.");
        Speech.SayAsync(unreached ? ModWords.Fill("nav.cur.no_walking_route_there", "{s1} No walking route there from you.", ("s1", said)) : said);
    }
    private const float BookmarkCm = 150f, ByCm = 400f;

    private void Key(string name, int vk, Action job, bool? shift = null, bool repeat = false, bool? ctrl = null)
        => Hotkeys.Register(name, vk, () => Post(job, always: !repeat), shift, mode: Hotkeys.KeyMode.Map, repeat: repeat, ctrl: ctrl);

    /// <summary>From the key thread: queue the job. Only a STEP is dropped while three wait (a held key must not lag behind);
    /// G, Escape, Home, P and the rest always get through (review, 2026-10-18: a close pressed during a fast hold was lost).</summary>
    private void Post(Action job, bool always) { if (always || _jobs.Count < 3) _jobs.Add(job); }

    private void Run()
    {
        while (true)
        {
            try
            {
                if (_jobs.TryTake(out var job, 100)) { RefreshMap(); job(); }
                Watch();
            }
            catch (Exception ex)
            {
                LogError($"[MapCursor] {ex.GetType().Name}: {ex.Message}");
                try { Close(ModWords.Get("nav.cur.map_cursor_closed", "Map cursor closed.")); } catch { /* the release itself cannot throw; the speech is best effort */ }
                Thread.Sleep(500);
            }
        }
    }

    /// <summary>THE MAP AS IT IS NOW, before each key's job (Haru, 2026-11-25: "the shutters in Kaneshiro's palace the cursor can't walk past them even
    /// if they are open"). A moving part's new pose builds a new walk map (WalkMap.BuildAside serves the old one until it is ready); the cursor took
    /// its map once on opening and kept it - opened a moment after the vault's rings turned (154_5: the map with them at 0, live -20 / 30 / 40), it
    /// was blocked by rings that were no longer there, forty presses, while the same spot opened again later walked straight through. What it knew
    /// of the old map's rooms and streets is taken anew, silently (no room said again for it).</summary>
    private void RefreshMap()
    {
        if (!IsOpen || _map == null || WalkMap.For(_major, _minor) is not { } now || ReferenceEquals(now, _map)) return;
        _map = now;
        (_streets, _region) = (null, -1);
        _stairs.Clear(); _regionHeight.Clear();
        if (!MementosFloor.IsGenerated(_major, _minor))
        {
            if (!_outdoors) _space = SpaceAt(out _);
            RegionId();
        }
        LogDebug("[MapCursor] the walk map changed (a moving part's new pose): taken anew");
    }

    // ── open / close ─────────────────────────────────────────────────────────────────────

    private void Toggle()
    {
        if (IsOpen) { Close(ModWords.Get("nav.cur.map_cursor_closed", "Map cursor closed.")); return; }
        if (MapScreen.IsOpen) return;   // M's map screen has the keys
        Open();
    }

    private void Open()
    {
        // anywhere (Haru's list, 2026-10-18: the real world too); Mementos has no walk map yet
        if (!Field.TryGetCurrent(out int major, out int minor, out int div)) return;
        if (!Field.JokerCanMove()) return;
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z))
        { FieldNavigator.RequestRefresh(); Speech.SayAsync(ModWords.Get("nav.cur.map_cursor_not_ready", "Map cursor not ready, try again.")); return; }
        if (WalkMap.For(major, minor) is not { } map) { Speech.SayAsync(ModWords.Get("nav.cur.no_walk_map_here", "No walk map here.")); return; }
        (_major, _minor, _div, _map) = (major, minor, div, map);
        _outdoors = !ZoneTracker.UsesRooms(map, major, minor, div, FieldNavigator.Places, new Vector3(x, y, z));   // streets
        _at = new Vector3(x, y, z);
        (_lastMoved, _heading, _lastKey) = (false, default, default);
        _near.Clear(); _region = -1; _streets = null; _stairs.Clear(); _regionHeight.Clear(); _lastObject = "";
        // Everything that can fail (the room cut can take half a second) runs BEFORE the game's keys are taken: a throw here
        // once left the cursor "open" — the game blind, nothing said (review, 2026-10-18).
        try
        {
            // what is around Joker now is known: only what the cursor reaches next is said (a Mementos floor goes by pieces)
            _mNear.Clear(); _mPiece = -1;
            if (MementosFloor.IsGenerated(major, minor) && MementosFloor.For(major, minor) is { } floor)
            {
                _mPiece = MementosFloor.PieceAt(floor.Pieces, floor.Half, _at.X, _at.Z);
                NearThings(floor, _mPiece);   // what is around Joker is known: only what the cursor reaches next is said
            }
            else
            {
                _space = SpaceAt(out _); _inFog = InFog(_at);
                foreach (var th in Things()) _near[th.Key] = th.At;
                RegionId();   // the street / region Joker stands in is known too (live: the first step said his own street)
            }
        }
        catch (Exception ex) { LogError($"[MapCursor] open failed: {ex.GetType().Name}: {ex.Message}"); Speech.SayAsync(ModWords.Get("nav.cur.map_cursor_not_ready", "Map cursor not ready, try again.")); return; }
        IsOpen = true;
        Ear.MoveTo(_at, InFog(_at));   // the player is the cursor: the field's sounds are heard here from now on
        Hotkeys.MapMode = true;
        InputBlock.Block(InputBlock.MapCursor);
        OnSound?.Play();
        Speech.SayAsync(ModWords.Get("nav.cur.map_cursor_north_up", "Map cursor, north up."));
        Log($"[MapCursor] open in {major}_{minor} div {div} at ({x:F0}, {y:F0}, {z:F0})");
    }

    private void Close(string? say)
    {
        if (!IsOpen) return;
        IsOpen = false;
        Ear.BackToJoker();   // the sounds are Joker's again (every way of closing comes here)
        Hotkeys.MapMode = false;
        InputBlock.Release(InputBlock.MapCursor);
        // the field's walk map and its rooms / streets are not kept alive past the cursor (40–80 MB in Mementos: full review,
        // 2026-10-26); Open takes them fresh
        (_map, _streets, _space) = (null, null, null);
        OffSound?.Play();
        if (say != null) Speech.SayAsync(say);
        Log($"[MapCursor] closed{(say == null ? " (by the game)" : "")}");
    }

    /// <summary>Every 100 ms: the sounds' end, and the game taking over — a battle, another field, a scene or a talk (with the
    /// game in front); the game merely losing focus keeps it open.</summary>
    private void Watch()
    {
        if (_soundEnds != 0 && Environment.TickCount64 >= _soundEnds) { _tick.Playing = _bump.Playing = false; _soundEnds = 0; NavAudio.SetWant(this, false); }
        if (!IsOpen) return;
        bool sameField = Field.TryGetCurrent(out int major, out int minor, out _) && major == _major && minor == _minor;
        if (BattleState.InBattle || !sameField || GameHasFocus() && !Field.JokerCanMove()) Close(null);
    }

    // ── moves ────────────────────────────────────────────────────────────────────────────

    private void Step(Vector2 key)
    {
        if (SameDiagonal(key, DiagonalMs, ref _lastDiagonal, ref _lastDiagonalAt)) return;
        if (MementosFloor.IsGenerated(_major, _minor)) StepAlong(key);
        else StepMeter(key);
    }

    private void StepMeter(Vector2 key)
    {
        if (!IsOpen || _map == null) return;
        Vector2? follow = _lastMoved && _lastKey == key ? _heading : null;
        var m = _map.CursorStep(_at, key.X, key.Y, follow);
        _lastKey = key;
        // a SHUT door on the step stops it as a wall does (Haru, 2026-11-25: "you can't move past walls and closed doors"); blocked, the door just
        // ahead is named (a barred door is a wall in the walk map already)
        string? shut = m.Moved ? ShutDoorOn(_at, m.To) : ShutDoorOn(_at, Ahead(key, ShutProbeCm));
        string? stop = shut != null ? ModWords.Fill("nav.cur.closed", "{s1}, closed.", ("s1", shut)) : null;
        // a LASER on the step, read from the game's own list (the walk map has them closed only once the field's lists were built after they lit:
        // live, 153_2, the cursor walked past a Slide laser's end): one with a way through is crossed pushing across it; else it stops the cursor
        if (m.Moved && shut == null && LaserOn(_at, m.To) is { } laser)
        {
            if (CrossLaser(key)) return;
            stop = LaserName(laser) + ".";
        }
        if (!m.Moved || stop != null)
        {
            _lastMoved = false;
            if (stop == null && TryCross(key)) return;
            // held into a wall: ONE bump, not one every 0.15 s (live, the courtyard: eleven in a row)
            bool again = _blockedKey == key && Vector3.DistanceSquared(_blockedAt, _at) < 1f;
            (_blockedKey, _blockedAt) = (key, _at);
            if (!again) { Bump(key); if (stop != null) Speech.SayAsync(stop); }
            LogDebug($"[MapCursor] blocked {Compass.Toward(key.X, key.Y)} at ({_at.X:F0}, {_at.Z:F0}){(stop != null ? $" by {stop}" : "")}"); return;
        }
        _at = m.To; _heading = m.Heading; _lastMoved = true; _blockedKey = default;
        Tick();
        var parts = Arrive();
        // the turns: north up, against the PRESSED way (a slide along a wall says nothing: CursorWords.TopDownTurn)
        if (follow == null) _saidTurn = key;
        else if (CursorWords.TopDownTurn(key, ref _saidTurn, m.Heading) is { } turn) parts.Add(turn);
        // a held key steps every 0.15 s: a step that reached no new place QUEUES its words, so a room's line is not cut by the
        // hiding spot two steps on (live, 2026-10-18); a new place, and every fresh press, speaks at once
        if (follow != null && !_newPlace) { if (parts.Count > 0) Speech.SayEventAsync(string.Join(" ", parts)); }
        else Say(parts);
    }

    /// <summary>Shift: in a room or a corridor piece through its way out on that side; else (a passage, or a corridor with no
    /// way out that side — live: a T-shaped corridor's door east sat 2 m off the cursor's line) on along the way to the next
    /// room, junction, dead end or something there (at most <see cref="RunMaxSteps"/> steps).</summary>
    private void ByRoom(Vector2 key)
    {
        if (SameDiagonal(key, DiagonalRoomMs, ref _lastRoomDiagonal, ref _lastRoomDiagonalAt)) return;
        if (MementosFloor.IsGenerated(_major, _minor)) { StepPiece(key); return; }   // Mementos: Shift = a whole piece
        if (!IsOpen || _map == null) return;
        WalkMap.RoomMap? rooms = null;
        var space = _outdoors ? null : SpaceAt(out rooms);
        if (space != null && rooms != null && !space.Passage)
        {
            // a way out through a SHUT door is no way out: a room says so, a corridor runs on along itself (live, 153_2: Shift north and west in a
            // corridor both took the opening of the shut door off its junction)
            string? shutWay = null;
            if (_map.CursorThrough(rooms, space, _at, key, out var via) is { } p && (shutWay = ShutDoorOn(_at, p, via?.At)) == null)
            {
                _at = p; _lastMoved = false;
                Tick();
                var parts = Arrive();
                // a passage with no line of its own (stairs, a pocket by a door): what the way is (offline, 195 of 1,309)
                if (parts.Count == 0 && via != null)
                    parts.Add(via.RiseCm >= 100f ? ModWords.Get("nav.cur.stairs_up", "Stairs up.") : via.RiseCm <= -100f ? ModWords.Get("nav.cur.stairs_down", "Stairs down.") : ModWords.Get("nav.cur.a_passage", "A passage."));
                Say(parts);
                return;
            }
            if (!space.Corridor)
            {
                if (shutWay != null) { Bump(key); Speech.SayAsync(ModWords.Fill("nav.cur.closed", "{s1}, closed.", ("s1", shutWay))); return; }
                if (TryCross(key)) return;
                Bump(key); Speech.SayAsync(ModWords.Fill("nav.cur.no_way_out", "No way out {s1}.", ("s1", Compass.Toward(key.X, key.Y)))); return;
            }
        }
        int startRegion = RegionId(), regionBefore = _region;
        Vector2? follow = null;
        string why = "60 steps";
        bool moved = false, blocked = false;
        string? shutDoor = null, laserLine = null;
        for (int n = 0; n < RunMaxSteps; n++)
        {
            var m = _map.CursorStep(_at, key.X, key.Y, follow);
            if (!m.Moved) { blocked = true; why = "blocked"; shutDoor = ShutDoorOn(_at, Ahead(key, ShutProbeCm)); break; }
            if (ShutDoorOn(_at, m.To) is { } door) { blocked = true; why = "a shut door"; shutDoor = door; break; }
            if (LaserOn(_at, m.To) is { } laser) { blocked = true; why = "a laser"; laserLine = LaserName(laser) + "."; break; }
            _at = m.To; follow = m.Heading; moved = true;
            if (!_outdoors && SpaceAt(out _) is { } now && !ReferenceEquals(now, space) && !(now.Passage && !now.Describable)) break;   // another room or corridor
            // (streets: no rooms — live, the first build stopped every street run after one meter on the room cut)
            if (InFog(_at) != _inFog) break;
            if (RegionId() is int r && r != startRegion && (_outdoors && r >= 0 || Region(r)?.Kind == WalkMap.RegionKind.Crossing)) { why = $"region {r}"; break; }   // outdoors: the next street or crossing
            if (Things().Any(t => t.Important && !_near.ContainsKey(t.Key))) { why = "a thing"; break; }
        }
        if (!moved)
        {
            if (shutDoor != null) { Bump(key); Speech.SayAsync(ModWords.Fill("nav.cur.closed", "{s1}, closed.", ("s1", shutDoor))); return; }
            if (TryCross(key)) return;
            Bump(key); Speech.SayAsync(laserLine ?? ModWords.Fill("nav.cur.no_way", "No way {s1}.", ("s1", Compass.Toward(key.X, key.Y)))); return;
        }
        (_lastKey, _heading, _lastMoved, _saidTurn) = (key, follow ?? key, true, key);
        // the run asked for the region at every step: Arrive must compare with where it STARTED, or the street reached is
        // never said (live, Shibuya: a 21 m run named no street)
        _region = regionBefore;
        Tick();
        LogDebug($"[MapCursor] run {Compass.Toward(key.X, key.Y)} stopped: {why}");
        var said = Arrive();
        if (shutDoor != null) said.Add(ModWords.Fill("nav.cur.closed", "{s1}, closed.", ("s1", shutDoor)));
        else if (laserLine != null) { if (!said.Contains(laserLine)) said.Add(laserLine); }
        // stopped at a wall with nothing new there (live: Shift north in a corridor running south and west moved 90 cm, silent)
        else if (said.Count == 0 && blocked) said.Add(ModWords.Fill("nav.cur.no_way_on", "No way on {s1}.", ("s1", Compass.Toward(key.X, key.Y))));
        Say(said);
    }

    /// <summary>ACROSS A CLIMB OR A JUMP (Haru's list, 2026-10-18: the cursor stayed on the floor it could walk to): blocked,
    /// with an action spot within <see cref="CrossReachCm"/> whose other end lies the way of the key (within 75 degrees,
    /// flat; a climb straight up takes any key) — the cursor goes over to that end and says the action, then what it reached
    /// (the landing's own spot, the way back, is not said).</summary>
    private bool TryCross(Vector2 key)
    {
        var set = FieldNavigator.ActionEdges;
        if (_map == null) return false;
        if (set.Major != _major || set.Minor != _minor) return CrossLaser(key);
        RoutePlanner.Edge? best = null;
        float bestD = CrossReachCm;
        foreach (var e in set.Edges)
        {
            if (MathF.Abs(e.From.Y - _at.Y) > HeightCm) continue;
            float d = Flat(e.From, _at);
            if (d > bestD) continue;
            var dir = new Vector2(e.To.X - e.From.X, e.To.Z - e.From.Z);
            if (dir.LengthSquared() > 400f && WalkMap.AngleDeg(dir, key) > 75f) continue;
            (best, bestD) = (e, d);
        }
        if (best == null || !_map.TrySnap(best.To, out var node, 6)) return CrossLaser(key);
        _at = _map.CentreOfNode(node);
        _lastMoved = false;
        var places = FieldNavigator.Places;
        if (places.Major == _major && places.Minor == _minor)
            foreach (var p in places.Spots.Where(p => Flat(new Vector3(p.X, p.Y, p.Z), best.To) < 80f))
                _near[$"place {p.Name} {p.X:F0},{p.Z:F0}"] = new Vector3(p.X, p.Y, p.Z);
        Tick();
        var parts = new List<string> { NavNames.Say(best.Name) + "." };
        parts.AddRange(Arrive());
        Say(parts);
        LogDebug($"[MapCursor] across '{best.Name}' to ({_at.X:F0}, {_at.Y:F0}, {_at.Z:F0})");
        return true;
    }
    private const float CrossReachCm = 150f;

    /// <summary>ACROSS A SLIDE OR JUMP LASER, once the game has shown them (the beam is closed in the walk map): blocked within
    /// <see cref="CrossReachCm"/> of one and pushing across it - anywhere along its length - the cursor goes a meter past its far side and says it
    /// (<see cref="BeamLine.Across"/>). A Laser wall stops it, as a wall does.</summary>
    private bool CrossLaser(Vector2 key)
    {
        if (_map == null) return false;
        var here = new Vector2(_at.X, _at.Z);
        foreach (var (k, b) in Hazards().Beams.OrderBy(l => BeamLine.RectDistance(l.Beam, here)))
        {
            if (MathF.Abs(b.Y - _at.Y) > HeightCm || BeamLine.Across(b, here, key, CrossReachCm) is not { } past
                || !_map.TrySnap(new Vector3(past.X, b.Y, past.Y), out var node, 6)) continue;
            _at = _map.CentreOfNode(node);
            _lastMoved = false;
            _near[$"laser {k}"] = _at;   // said here, not again by what the cursor reached
            Tick();
            var parts = new List<string> { LaserName(b) + "." };
            parts.AddRange(Arrive());
            Say(parts);
            LogDebug($"[MapCursor] across laser {k} to ({_at.X:F0}, {_at.Y:F0}, {_at.Z:F0})");
            return true;
        }
        return false;
    }

    private void Home()
    {
        if (!IsOpen) return;
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)) return;
        _at = new Vector3(x, y, z); _lastMoved = false; _space = null; _near.Clear(); _region = -1;
        if (MementosFloor.IsGenerated(_major, _minor) && MementosFloor.For(_major, _minor) is { } floor && _map != null
            && MementosFloor.PieceAt(floor.Pieces, floor.Half, x, z) is var piece and >= 0)
        {
            _mPiece = piece; _mNear.Clear(); NearThings(floor, piece);
            Tick();
            Speech.SayAsync(MementosFloor.PieceLine(_map, floor, piece, you: false));
            return;
        }
        Tick();
        var parts = Arrive();
        parts.RemoveAll(s => s == ModWords.Get("nav.cur.you", "You."));
        parts.Insert(0, ModWords.Get("nav.cur.on_you", "On you."));
        Say(parts);
    }

    private void Leave(Action<string, Vector3> go)
    {
        if (!IsOpen) return;
        var p = _at;
        Close(null);
        go(Name, p);
    }

    // ── what is said ─────────────────────────────────────────────────────────────────────

    /// <summary>What the cursor reached: fog, a new space, a junction, the things near it not said at the last stop.</summary>
    private List<string> Arrive()
    {
        var parts = new List<string>();
        _newPlace = false;
        bool fog = InFog(_at);
        if (fog != _inFog)
        {
            _inFog = fog;
            if (fog) { parts.Add(ModWords.Get("nav.cur.unexplored", "Unexplored.")); _newPlace = true; }
            else _space = null;   // out of the fog: say where it is again
        }
        if (fog) { LogDebug($"[MapCursor] ({_at.X:F0}, {_at.Y:F0}, {_at.Z:F0}) in fog"); return parts; }
        if (_outdoors)
        {
            int before = _region;
            if (RegionId() is int rid && rid >= 0 && rid != before && Region(rid) is { Name.Length: > 0 } street)
            { parts.Add((street.Said.Length > 0 ? street.Said : street.Name) + "."); _newPlace = true; }
        }
        WalkMap.RoomMap? rooms = null;
        var space = _outdoors ? null : SpaceAt(out rooms);
        if (space != null && rooms != null && !ReferenceEquals(space, _space) && !(space.Passage && !space.Describable))
        {
            _space = space;
            string line = SpaceLine(space, rooms, full: false);
            if (line != ModWords.Get("nav.room.corridor", "Corridor.")) { parts.Add(line); _newPlace = true; }
        }
        if (_outdoors) { }
        else if (space == null || space.Corridor || space.Passage) { if (RegionLine() is { } r) { parts.Add(r); _newPlace = true; } }
        else RegionId();   // keep the region current inside rooms (their crossings are not places)
        // forget what the cursor has left; say what it has reached
        foreach (var k in _near.Where(kv => Flat(kv.Value, _at) > AwayCm).Select(kv => kv.Key).ToList()) _near.Remove(k);
        foreach (var th in Things().OrderBy(t => t.Order))
        {
            if (_near.ContainsKey(th.Key)) continue;
            _near[th.Key] = th.At;
            if (th.Order == 3)   // an object: a row of chairs is one "Chair"
            {
                if (th.Text == _lastObject && Flat(_lastObjectAt, _at) < SameNameCm) continue;
                (_lastObject, _lastObjectAt) = (th.Text, _at);
            }
            parts.Add(th.Text);
        }
        LogDebug($"[MapCursor] ({_at.X:F0}, {_at.Y:F0}, {_at.Z:F0}): {string.Join(" ", parts)}");
        return parts;
    }

    private void Where()
    {
        if (!IsOpen || _map == null || !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)) return;
        // the route P would walk there, its own length (the scanner says the same since 2026-10-27); never less than the straight
        // line (live: "19 meters east of you, 18 meters to walk")
        float? walk = _map.PathLength(new Vector3(x, y, z), _at);
        float flat = MathF.Sqrt((_at.X - x) * (_at.X - x) + (_at.Z - z) * (_at.Z - z));
        if (walk is { } w && w < flat) walk = flat;
        Speech.SayAsync(CursorWords.Where(_at.X - x, _at.Z - z, _at.Y - y, walk));
    }

    private void RoomLine()
    {
        if (!IsOpen) return;
        if (_outdoors && _map != null)
        {
            Speech.SayAsync(ZoneTracker.StreetLine(_map, _major, _minor, _div, _at, _at) ?? ModWords.Get("nav.cur.no_street_here", "No street here."));
            return;
        }
        if (InFog(_at)) { Speech.SayAsync(ModWords.Get("nav.cur.unexplored", "Unexplored.")); return; }
        var space = SpaceAt(out var rooms);
        Speech.SayAsync(space != null && rooms != null && !(space.Passage && !space.Describable) ? SpaceLine(space, rooms, full: true)
                        : space != null ? ModWords.Get("nav.cur.in_a_doorway", "In a doorway.") : ModWords.Get("nav.cur.no_room_here", "No room here."));
    }

    /// <summary>Backslash: where the cursor is and everything near it, again.</summary>
    private void Here()
    {
        if (!IsOpen) return;
        if (MementosFloor.IsGenerated(_major, _minor) && MementosFloor.For(_major, _minor) is { } floor && _map != null
            && MementosFloor.PieceAt(floor.Pieces, floor.Half, _at.X, _at.Z) is var piece and >= 0)
        { Speech.SayAsync(MementosFloor.PieceLine(_map, floor, piece, you: true)); return; }
        if (InFog(_at)) { Speech.SayAsync(ModWords.Get("nav.cur.unexplored", "Unexplored.")); return; }
        var parts = new List<string>();
        if (_outdoors) { RegionId(); if (Region(_region) is { Name.Length: > 0 } st) parts.Add((st.Said.Length > 0 ? st.Said : st.Name) + "."); }
        WalkMap.RoomMap? rooms = null;
        var space = _outdoors ? null : SpaceAt(out rooms);
        if (space != null && rooms != null && !(space.Passage && !space.Describable)) parts.Add(SpaceLine(space, rooms, full: false));
        parts.AddRange(Things().OrderBy(t => t.Order).Select(t => t.Text).Distinct());
        Say(parts.Count > 0 ? parts : new List<string> { ModWords.Get("nav.cur.nothing_here", "Nothing here.") });
    }

    private static void Say(List<string> parts) { if (parts.Count > 0) Speech.SayAsync(string.Join(" ", parts)); }

    // ── Mementos: along the track, and piece by piece ─────────────────────────────────────

    // Haru, 2026-10-23: "make the G cursor same as the normal one but it read bigger area so moveing can be smootehr" — a press
    // walks the normal cursor's way (following the track round its bends) up to 5 m, stops on entering a piece to say it, and
    // says what lies within 6 m of it with its way and distance, once until the cursor is 10 m from it
    private const int AlongSteps = 5;
    private const float AlongNearCm = 600f, AlongAwayCm = 1000f;
    private readonly Dictionary<string, Vector3> _mNear = new();
    private int _mPiece = -1;

    private void StepAlong(Vector2 key)
    {
        if (!IsOpen || _map == null || MementosFloor.For(_major, _minor) is not { } s) return;
        int before = MementosFloor.PieceAt(s.Pieces, s.Half, _at.X, _at.Z);
        bool held = _lastMoved && _lastKey == key;
        Vector2? follow = held ? _heading : null;
        var (at, heading, moved) = (_at, _heading, false);
        for (int n = 0; n < AlongSteps; n++)
        {
            var m = _map.CursorStep(at, key.X, key.Y, follow);
            if (!m.Moved) break;
            int piece = MementosFloor.PieceAt(s.Pieces, s.Half, m.To.X, m.To.Z);
            // not on past the first piece Joker has not been on (Haru: "we don't want to show unexplore area")
            if (piece != before && before >= 0 && piece >= 0 && !s.Explored.Contains(before) && !s.Explored.Contains(piece)) break;
            (at, heading, follow, moved) = (m.To, m.Heading, m.Heading, true);
            if (piece != before) break;   // a new piece: stop at its edge and say it
        }
        _lastKey = key;
        if (!moved)
        {
            _lastMoved = false;
            bool again = _blockedKey == key && Vector3.DistanceSquared(_blockedAt, _at) < 1f;
            (_blockedKey, _blockedAt) = (key, _at);
            if (!again) Bump(key);
            return;
        }
        (_at, _heading, _lastMoved, _blockedKey) = (at, heading, true, default);
        Tick();
        var parts = new List<string>();
        int now = MementosFloor.PieceAt(s.Pieces, s.Half, _at.X, _at.Z);
        bool newPiece = now >= 0 && now != _mPiece;
        if (newPiece) { _mPiece = now; parts.Add(MementosFloor.PieceLine(_map, s, now, you: true)); }
        var near = NearThings(s, now);
        if (!newPiece) parts.AddRange(near);
        if (held && !newPiece) { if (parts.Count > 0) Speech.SayEventAsync(string.Join(" ", parts)); }
        else Say(parts);
    }

    /// <summary>What lies within <see cref="AlongNearCm"/> of the cursor on a piece Joker has been on, not said since the cursor
    /// came near it: "Flower, 4 meters north." — each one marked as said (also when the piece line just said it).</summary>
    private List<string> NearThings(MementosFloor.State s, int piece)
    {
        foreach (var k in _mNear.Where(n => Flat(n.Value, _at) > AlongAwayCm).Select(n => n.Key).ToList()) _mNear.Remove(k);
        var said = new List<string>();
        if (piece < 0 || !s.Explored.Contains(piece)) return said;
        var things = new List<(string Key, string Name, Vector3 At)>();
        foreach (var (p, i) in s.Pickups.Select((p, i) => (p, i)).Where(t => !t.p.Taken))
            things.Add(($"pickup {i}", MementosFloor.PickupName(p.Kind), new Vector3(p.X, p.Y, p.Z)));
        foreach (var g in s.ClosedGates) things.Add(($"door {g.X:F0},{g.Z:F0}", MementosFloor.DoorName, g));
        foreach (var w in s.WeakWalls) things.Add(($"wall {w.X:F0},{w.Z:F0}", MementosFloor.WeakWallName, w));
        foreach (var (down, e) in MementosFloor.Escalators(s)) things.Add(($"escalator {e.X:F0},{e.Z:F0}", down ? "Escalator down" : "Escalator up", e));
        if (s.Jose is { } jose && MementosFloor.JoseName() is { } jn) things.Add(("jose", jn, jose));
        if (!s.InCar && s.Car is { } car) things.Add(("car", ModWords.Get("nav.cur.car", "Car"), car));
        var shadows = new List<Shadows.Symbol>();
        if (Shadows.TryGet(shadows))
            foreach (var sh in shadows) things.Add(($"shadow {sh.Slot}", Describe.ShadowLooks.Name(sh), new Vector3(sh.X, sh.Y, sh.Z)));
        foreach (var t in things.Where(t => Flat(t.At, _at) <= AlongNearCm).OrderBy(t => Flat(t.At, _at)))
        {
            if (_mNear.ContainsKey(t.Key)) continue;
            _mNear[t.Key] = t.At;
            float d = Flat(t.At, _at);
            said.Add(d < 100f ? ModWords.Fill("nav.fn.here", "{s1}, here.", ("s1", NavNames.Say(t.Name)))
                    : ModWords.Fill("nav.cur.thing_at", "{s1}, {s2} {s3}.", ("s1", NavNames.Say(t.Name)), ("s2", ModWords.Meters(MathF.Round(d / 100f), "F0")), ("s3", Compass.Toward(t.At.X - _at.X, t.At.Z - _at.Z))));
        }
        return said;
    }

    private Vector2 _pieceKey;
    private long _pieceAt;
    private const int PieceHoldMs = 450;   // a held key repeats every 0.15 s: one piece per press, not three

    /// <summary>To the next piece the way of the key (its axis on the grid), if the road crosses this piece's side that way.</summary>
    private void StepPiece(Vector2 key)
    {
        if (!IsOpen || _map == null || MementosFloor.For(_major, _minor) is not { } s) return;
        long now = Environment.TickCount64;
        if (key == _pieceKey && now - _pieceAt < PieceHoldMs) return;
        (_pieceKey, _pieceAt) = (key, now);
        int here = MementosFloor.PieceAt(s.Pieces, s.Half, _at.X, _at.Z);
        if (here < 0) { StepMeter(key); return; }
        // not past the first piece Joker has not been on (Haru: "we don't want to show unexplore area")
        if (!s.Explored.Contains(here)) { Bump(key); Speech.SayAsync(ModWords.Get("nav.cur.unexplored", "Unexplored.")); return; }
        // the key's way on the grid: north 0, east 1, south 2, west 3
        int side = MathF.Abs(key.X) >= MathF.Abs(key.Y) ? (key.X > 0 ? 1 : 3) : (key.Y < 0 ? 0 : 2);
        var (sx, sz) = MementosFloor.Side(side);
        string way = Compass.Say(MementosFloor.SideNames[side]);
        var p = s.Pieces[here];
        int next = MementosFloor.PieceAt(s.Pieces, s.Half, p.X + sx * s.Half * 2f, p.Z + sz * s.Half * 2f);
        if (next < 0 || !MementosFloor.Ways(_map, s, here)[side])
        {
            Bump(new Vector2(sx, sz));
            Speech.SayAsync(next < 0 ? ModWords.Fill("nav.cur.no_track", "No track {s1}.", ("s1", way)) : ModWords.Fill("nav.cur.no_way", "No way {s1}.", ("s1", way)));
            return;
        }
        var to = s.Pieces[next];
        _at = MementosFloor.RoadNear(_map, to) ?? new Vector3(to.X, to.Y, to.Z);
        _lastMoved = false;
        Tick();
        _mPiece = next;
        Speech.SayAsync(MementosFloor.PieceLine(_map, s, next, you: true));
        LogDebug($"[MapCursor] piece {here} -> {next} {way} (F{to.ModelMajor:D3}_{to.ModelMinor:D3})");
    }

    private string SpaceLine(WalkMap.Room space, WalkMap.RoomMap rooms, bool full)
    {
        var places = FieldNavigator.Places;
        bool mine = places.Major == _major && places.Minor == _minor;
        var doors = mine ? places.Spots.Where(s => s.IsDoor || s.IsExit).Select(s => (At: new Vector3(s.X, s.Y, s.Z), s.Name)).ToArray() : Array.Empty<(Vector3, string)>();
        var actions = mine ? places.Spots.Where(s => s.IsAction && !s.IsDoor && !s.IsExit).Select(s => (At: new Vector3(s.X, s.Y, s.Z), s.Name)).ToArray() : Array.Empty<(Vector3, string)>();
        var stairs = _stairs.Select(s => (s.At, s.Up)).ToArray();
        return RoomGuide.LineFor(new RoomGuide.Here(_major, _minor, _div, space, doors, stairs, actions, rooms), _at.X, _at.Y, _at.Z, full);
    }

    /// <summary>A junction / dead end / stairs line on entering a street region (CorridorGuide's words), or null.</summary>
    private string? RegionLine()
    {
        int before = _region;
        int id = RegionId();
        if (id < 0 || id == before || _streets == null || _map == null || Region(id) is not { } region) return null;
        var map = _map;
        return CorridorRules.Line(map, _streets, region, _at, wallsOn: false, r => Height(map, r), _stairs);
    }

    /// <summary>The street region under the cursor (keeping the island's street map while it stays on that island: asking
    /// for one from a cell its regions leave out builds a new map — CorridorGuide's trap); -1 off the map.</summary>
    private int RegionId()
    {
        if (_map == null) return -1;
        var r = _streets != null ? _map.RegionAt(_streets, _at) : null;
        // outdoors ZoneTracker's named streets; indoors and in a Palace CorridorGuide's (the same cache key — two keys for one
        // island would rebuild each other's map)
        if (r == null && (_outdoors ? ZoneTracker.StreetsAt(_map, _major, _minor, _div, FieldNavigator.Places, _at)
                                                                 : _map.Streets(_at, false, Array.Empty<WalkMap.Landmark>())) is { } sm
            && !ReferenceEquals(sm, _streets))
        {
            _streets = sm;
            _regionHeight.Clear();
            var map = _map;
            _stairs = CorridorRules.StairSpots(map, sm, reg => Height(map, reg));
            r = _map.RegionAt(sm, _at);
        }
        _region = r?.Id ?? -1;
        return _region;
    }

    private WalkMap.Region? Region(int id) => id < 0 ? null : _streets?.Regions.FirstOrDefault(r => r.Id == id);

    private float Height(WalkMap map, WalkMap.Region r) => _regionHeight.TryGetValue(r.Id, out float h) ? h : _regionHeight[r.Id] = map.AverageHeight(r);

    private WalkMap.Room? SpaceAt(out WalkMap.RoomMap? rooms)
    {
        rooms = null;
        if (_map == null) return null;
        var places = FieldNavigator.Places;
        var doors = places.Major == _major && places.Minor == _minor
            ? places.Spots.Where(s => s.IsDoor || s.IsExit).Select(s => new Vector3(s.X, s.Y, s.Z)).ToArray() : Array.Empty<Vector3>();
        rooms = _map.Rooms(_at, doors);
        return rooms == null ? null : _map.SpaceAt(rooms, _at);
    }

    private bool InFog(Vector3 p)
        => PalaceMap.For(_major, _minor, _div) is { } pm && pm.AreaAt(p.X, p.Y, p.Z) is { } a && PalaceMap.Fogged(a.Flag);

    private readonly record struct Thing(string Key, string Text, Vector3 At, bool Important, int Order);

    /// <summary>Everything within <see cref="NearCm"/> of the cursor at its height: Joker, treasures, Shadows, the field's
    /// named spots (doors, exits, climbs …), stairs (order 1); hiding spots (2); objects by name (3).</summary>
    private List<Thing> Things(float reach = NearCm)
    {
        var list = new List<Thing>();
        bool Near(float x, float y, float z) => MathF.Abs(y - _at.Y) < HeightCm && Flat(new Vector3(x, y, z), _at) <= reach;
        float objectReach = reach == NearCm ? ObjectNearCm : reach;
        foreach (var b in CustomBookmarks.For(_major, _minor, _div))
            if (Near(b.X, b.Y, b.Z)) list.Add(new("bookmark", ModWords.Get("nav.cur.bookmark", "Bookmark."), new(b.X, b.Y, b.Z), true, 1));
        if (Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float jx, out float jy, out float jz) && Near(jx, jy, jz))
            list.Add(new("you", ModWords.Get("nav.cur.you", "You."), new(jx, jy, jz), false, 0));
        foreach (var l in LootSpots.For(_major, _minor, _div).Where(LootSpots.Available))
            if (Near(l.X, l.Y, l.Z)) list.Add(new($"loot {l.Name} {l.X:F0},{l.Z:F0}", l.Name + ".", new(l.X, l.Y, l.Z), true, 1));
        foreach (var c in ChestSpots.For(_major, _minor, _div).Where(ChestSpots.Closed))
            if (Near(c.X, c.Y, c.Z)) list.Add(new($"chest {c.Index}", c.Name + ".", new(c.X, c.Y, c.Z), true, 1));
        var shadows = new List<Shadows.Symbol>();
        if (Shadows.TryGet(shadows))
            foreach (var s in shadows)
                if (Near(s.X, s.Y, s.Z)) list.Add(new($"shadow {s.Slot}", Describe.ShadowLooks.Name(s) + ".", new(s.X, s.Y, s.Z), true, 1));
        // the hazards once the game has shown them (Haru, 2026-11-25: "things on the cursor get read like sofa, door, laser"): a laser by the nearest
        // point of its line, a camera by its spot of light - the Hazards list's names
        var (beams, cameras) = Hazards();
        foreach (var (key, b) in beams)
        {
            // by its rectangle's edge: the walk map closes it with a margin, so its middle line lies farther than NearCm from where the cursor stops
            var here = new Vector2(_at.X, _at.Z);
            if (MathF.Abs(b.Y - _at.Y) >= HeightCm || BeamLine.RectDistance(b, here) > NearCm) continue;
            var p = BeamLine.NearestOnCentre(b, here);
            list.Add(new($"laser {key}", LaserName(b) + ".", new(p.X, b.Y, p.Y), true, 1));
        }
        foreach (var c in cameras)
        {
            var p = Native.Cameras.Nearest(c, new Vector2(_at.X, _at.Z));
            if (Near(p.X, c.Y, p.Y)) list.Add(new($"camera {c.Row}", c.On ? $"{FieldNavigator.CameraName}." : ModWords.Fill("nav.cur.off", "{s1}, off.", ("s1", FieldNavigator.CameraName)), new(p.X, c.Y, p.Y), true, 1));
        }
        var places = FieldNavigator.Places;
        if (places.Major == _major && places.Minor == _minor)
            foreach (var p in places.Spots)
                if (Near(p.X, p.Y, p.Z)) list.Add(new($"place {p.Name} {p.X:F0},{p.Z:F0}", NavNames.Say(p.Name) + ".", new(p.X, p.Y, p.Z), true, 1));
        foreach (var s in _stairs)
            if (Near(s.At.X, s.At.Y, s.At.Z)) list.Add(new($"stairs {s.At.X:F0},{s.At.Z:F0}", s.Up ? ModWords.Get("nav.cur.stairs_up", "Stairs up.") : ModWords.Get("nav.cur.stairs_down", "Stairs down."), s.At, true, 1));
        foreach (var cv in CoverSpots.For(_major, _minor, _div))
        {
            var at = Near(cv.A.X, cv.A.Y, cv.A.Z) ? cv.A : !cv.Point && Near(cv.B.X, cv.B.Y, cv.B.Z) ? cv.B : (Vector3?)null;
            if (at is { } a)
                list.Add(new($"cover {cv.Index}", CoverWords.Face(cv.Facing) is { } w ? ModWords.Fill("nav.cur.hiding_spot_face", "Hiding spot, face {s1}.", ("s1", w)) : ModWords.Get("nav.cur.hiding_spot", "Hiding spot."), a, false, 2));
        }
        if (NearbyObjects.For($"F{_major:D3}_{_minor:D3}", out var objs))
            for (int i = 0; i < objs.Length; i++)
            {
                var o = objs[i];
                if (_at.Y + 180f < o.Y0 || _at.Y - 50f > o.Y1) continue;   // another floor
                float dx = MathF.Max(0f, MathF.Max(o.X0 - _at.X, _at.X - o.X1)), dz = MathF.Max(0f, MathF.Max(o.Z0 - _at.Z, _at.Z - o.Z1));
                if (dx * dx + dz * dz <= objectReach * objectReach)
                    list.Add(new($"object {i}", NavNames.Say(o.Name) + ".", new((o.X0 + o.X1) / 2f, _at.Y, (o.Z0 + o.Z1) / 2f), false, 3));
            }
        return list;
    }

    private static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>The point <paramref name="cm"/> on from the cursor the way of a key, at its height.</summary>
    private Vector3 Ahead(Vector2 key, float cm) => new(_at.X + key.X * cm, _at.Y, _at.Z + key.Y * cm);
    private const float ShutProbeCm = 150f;

    // ── shut doors (Haru, 2026-11-25: "you can't move past walls and closed doors while you move the cursor") ──────────────
    // A Palace door's SHUT pose is not in the walk map (its open poses are: Haru, 2026-11-13), so the floor runs on through it. The cursor stops at a
    // door the game shows shut now (Native.DoorModels), matched to its row of the field's list for its name and facing - the walk's own rule
    // (FieldNavigator.WalkToShutDoor, DoorLine). Read again every ShutReadMs.
    private List<(string Name, DoorLine.Shut Line)> _shut = new();
    private (int, int) _shutField = (-1, -1);
    private long _shutAt;
    private const long ShutReadMs = 300;
    private const float ShutSameCm = 100f, ShutHeightCm = 200f;

    /// <summary>The name of the shut door the way from <paramref name="from"/> (through <paramref name="through"/>, if given) to <paramref name="to"/>
    /// crosses, or null (none, the real world, Mementos).</summary>
    private string? ShutDoorOn(Vector3 from, Vector3 to, Vector3? through = null)
    {
        if (!Field.IsMetaverse(_major) || MementosFloor.IsGenerated(_major, _minor)) return null;
        long now = Environment.TickCount64;
        if (_shutField != (_major, _minor) || now - _shutAt >= ShutReadMs)
        {
            (_shutField, _shutAt) = ((_major, _minor), now);
            var places = FieldNavigator.Places;
            var doors = places.Major == _major && places.Minor == _minor ? places.Spots.Where(s => s.IsDoor).ToArray() : Array.Empty<FieldNavigator.Place>();
            var shut = new List<(string, DoorLine.Shut)>();
            foreach (var d in Native.DoorModels.Read())
            {
                if (!d.Shut) continue;
                var row = doors.Where(s => MathF.Abs(s.X - d.At.X) <= ShutSameCm && MathF.Abs(s.Z - d.At.Z) <= ShutSameCm && MathF.Abs(s.Y - d.At.Y) <= ShutHeightCm)
                               .OrderBy(s => (s.X - d.At.X) * (s.X - d.At.X) + (s.Z - d.At.Z) * (s.Z - d.At.Z)).ToList();
                if (row.Count > 0) shut.Add((row[0].Name, new DoorLine.Shut(d.At, row[0].NX, row[0].NZ)));
            }
            _shut = shut;
        }
        if (_shut.Count == 0) return null;
        var corners = through is { } t ? new[] { t, to } : new[] { to };
        int i = DoorLine.FirstCrossed(from, corners, _shut.Select(s => s.Line).ToList());
        return i >= 0 ? _shut[i].Name : null;
    }

    /// <summary>The live laser the step from <paramref name="from"/> to <paramref name="to"/> runs into (within <see cref="LaserMarginCm"/> of its
    /// rectangle, on its floor), or null.</summary>
    private BeamLine.Beam? LaserOn(Vector3 from, Vector3 to)
    {
        foreach (var (_, b) in Hazards().Beams)
            if (MathF.Abs(b.Y - _at.Y) < HeightCm && BeamLine.Enters(b, new Vector2(from.X, from.Z), new Vector2(to.X, to.Z), LaserMarginCm)) return b;
        return null;
    }
    private const float LaserMarginCm = 50f;   // a body's width round it, as the walk map closes one (WalkMap.SetClosedDoors)

    private static string LaserName(BeamLine.Beam b)
        => b.State switch { BeamLine.Slide => FieldNavigator.SlideLaserName, BeamLine.Jump => FieldNavigator.JumpLaserName, _ => FieldNavigator.LaserWallName };

    // ── the hazards (a Palace, once the game has shown them: Native.Beams.Shown, Native.Cameras.Shown), read again every HazardReadMs ──
    private List<(int Key, BeamLine.Beam Beam)> _beams = new();
    private List<Native.Cameras.Camera> _cameras = new();
    private (int, int) _hazardsField = (-1, -1);
    private long _hazardsAt;
    private const long HazardReadMs = 300;

    private (List<(int Key, BeamLine.Beam Beam)> Beams, List<Native.Cameras.Camera> Cameras) Hazards()
    {
        if (!Field.IsMetaverse(_major) || MementosFloor.IsGenerated(_major, _minor)) return (new(), new());
        long now = Environment.TickCount64;
        if (_hazardsField != (_major, _minor) || now - _hazardsAt >= HazardReadMs)
        {
            (_hazardsField, _hazardsAt) = ((_major, _minor), now);
            _beams = Native.Beams.Shown ? Native.Beams.Live(_major, _minor) : new();
            _cameras = Native.Cameras.Shown ? Native.Cameras.Read().Where(c => c.Live).ToList() : new();
        }
        return (_beams, _cameras);
    }

    // ── sounds ───────────────────────────────────────────────────────────────────────────

    /// <summary>The step's tick: the player IS the cursor, so it is under them, never farther or nearer; higher when it stands higher than Joker.</summary>
    private void Tick()
    {
        if (SoundSettings.Gain(ModSound.MapCursor) <= 0f) return;
        float up = Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out _, out float jy, out _) ? _at.Y - jy : 0f;
        Play(_tick, TickGain * SoundSettings.Gain(ModSound.MapCursor), 0f, 0f, Math.Clamp(MathF.Pow(2f, up / 800f), 0.7f, 1.6f));
    }

    /// <summary>It cannot go that way: the bump sound from that side.</summary>
    private void Bump(Vector2 key)
    {
        if (SoundSettings.Gain(ModSound.Bump) <= 0f) return;
        // from the way pushed, north up (the frame its every sound is in)
        var (az, _) = Bearing.Of(Bearing.NorthYaw, key.X * 100f, 0f, key.Y * 100f);
        Play(_bump, WallBump.Gain * SoundSettings.Gain(ModSound.Bump), az, 0f, 1f);
    }

    private void Play(BeaconVoice v, float gain, float az, float el, float rate)
    {
        v.Place(gain, az, el, rate);
        v.GapFrames = NoRepeat;
        v.Playing = true;
        v.Restart();
        _soundEnds = Environment.TickCount64 + (long)(v.Frames * 1000L / NavAudio.Format.SampleRate / rate) + 150;
        NavAudio.SetWant(this, true);
    }
}
