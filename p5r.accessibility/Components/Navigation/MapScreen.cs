using System.Collections.Concurrent;
using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE MAP SCREEN READABLE (Haru, 2026-10-26: "we can press M to open the map menu … make the G cursor work there, so it stops
/// the cursor at you and you can move it to all the mini map that is shown in it … stop at unexplored areas, show doors, locked
/// doors and everything … and we can put Backspace on a place in the minimap and we'll get a custom bookmark"; plan
/// database\plans\2026-10-27-overnight-navigation.md item 3). When the game's map screen opens in a Palace (M: the minimap
/// task's big map, <see cref="MapState"/>; the destination list beside it in a safe-room area is FieldMap's) a cursor STARTS BY
/// ITSELF on Joker ("let it start by default") and goes over the game's own DRAWING of the page and floor shown — Q / E turn the
/// pages (<see cref="MapDrawing"/>: RMAP_&lt;sheet&gt;_&lt;floor&gt;, north up — checked against the screen), AS THE MAP IS DRAWN:
///   I J K L          a meter up (north) / left (west) / down (south) / right (east) the map; held, it repeats; it slides along
///                    a slanted wall, crosses a door, a climb or a jump the way of the key, and stops at the fog
///   Shift + I J K L  on that way until it reaches something (a mark, a door, the fog, a wall)
///   Home             back on Joker; comma where it is from him (and how far P's route walks); backslash what is here
///   Backspace        a BOOKMARK here (<see cref="CustomBookmarks"/>; the scanner's Bookmarks list it, P routes to it); on one,
///                    Backspace again takes it away
/// It names what the map shows: Joker ("You."), the map's marks (chests, Will Seeds, safe rooms, locked and sealed doors, stairs,
/// the objective …), the doors (with what the mod learned of them: open / locked, where they lead), the stairs, the bookmarks, and
/// "Unexplored" where the fog begins. Passable = the drawing's floor and doors, and its white lines only where the walk map has
/// ground (a flight of stairs is drawn in white stripes). The game keeps its own keys (the list, confirm, close, zoom): only the
/// cursor's are taken from it (InputBlock.TakeKeys). A page of ANOTHER area (another sheet): its drawing and marks only — no walk
/// map there (white lines are walls), no doors' names, no bookmarks. The map screen in a safe room (no sheet of its own): no
/// cursor. On a generated MEMENTOS floor it goes by squares of a quarter piece over the walk map, Shift a whole piece
/// (<see cref="OpenMementos"/>).
/// THE GRID (Haru, 2026-10-27: "make the cursor bigger in the map when you move in it to make it easyer to draw the map in your
/// mind"; plan database\plans\2026-10-27-map-grid.md): the cursor opens on SQUARES sized to the map (<see cref="MapGrid"/>:
/// about 20 across it, 1 – 10 m) — I J K L a square north / west / south / east, over walls too, saying everything in it (its
/// floor by where it leads, the room it enters, every mark, door and stair in it); the fog and the map's edge stop it. Tab (the
/// game's own map zoom) zooms IN to the meter walker above and out again.
/// </summary>
internal sealed class MapScreen
{
    /// <summary>Open now (Hotkeys.MapMode is set with it: the field's keys wait).</summary>
    internal static volatile bool IsOpen;

    // DIK codes of the cursor's keys, taken from the game while it is open: I, J, K, L, Home, comma, backslash, Backspace
    private static readonly int[] TakenDiks = { 0x17, 0x24, 0x25, 0x26, 0xC7, 0x33, 0x2B, 0x0E };
    private const float StepCm = 100f, NearCm = 120f, AwayCm = 250f, CrossReachCm = 150f, BookmarkCm = 150f;
    private const int GlideMax = 80, NoRepeat = 44100 * 60;

    private readonly BlockingCollection<Action> _jobs = new(new ConcurrentQueue<Action>());
    private readonly BeaconVoice _tick, _bump, _wall;
    private long _soundEnds;

    // ── the cursor (its worker thread only) ──
    private int _major = -1, _minor = -1, _div = -1, _floor;
    private PalaceMap.Map? _pm;
    private MapDrawing? _draw;
    private WalkMap? _walk;
    private float _px, _py, _y;            // the cursor on the drawing (pixels) and the floor's height there
    private float _low, _high;             // the floor's height band
    private readonly Dictionary<string, Vector2> _near = new();   // said, until the cursor is AwayCm from it (world x, z)
    private Vector2 _blockedKey; private Vector2 _blockedAt;
    private Vector2 _lastKey; private long _lastStepAt;
    private long _pollAt;
    private int _gone;                     // polls in a row that found no map screen
    private bool _blind;                   // the page shown cannot be read: the keys say so and do nothing
    private (int, int) _turning = (-1, -1);   // a page / floor read once, not yet twice
    private (int, int, int, int, int) _failed = (-1, -1, -1, -1, -1);   // the field, page and floor an opening failed on
    private bool _threw;                                                  // an exception closed it: not again until the map goes
    // the fog's flags as read once for this page: the game stands still while its map is up, and a room's flood asks for
    // every pixel (a flag read is 1 – 3 ReadProcessMemory calls: a large hall held the worker for seconds — review, 2026-10-27)
    private readonly Dictionary<uint, bool?> _fog = new();
    private static readonly Dictionary<(int, int, int), MapDrawing?> _drawings = new();
    // the grid: zoomed in = the meter walker; a square's side in pixels; the grid's origin (a square's middle: the corner of
    // what the page draws); the room the grid named last (its pixels: a square inside it names it no more)
    private bool _zoomed;
    private float _sq = 1f, _gx, _gy;
    private HashSet<int>? _roomPixels;

    internal MapScreen()
    {
        _tick = new BeaconVoice(NavAudio.Format, BeaconVoice.TryLoadMono(MapCursor.TickFile, out var t) ? t : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
        _bump = new BeaconVoice(NavAudio.Format, BeaconVoice.TryLoadMono("bump3.wav", out var b) ? b : Array.Empty<float>());
        // a square with no floor in it (placeholder: the softer bump)
        _wall = new BeaconVoice(NavAudio.Format, BeaconVoice.TryLoadMono("bump2.wav", out var w) ? w : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
        NavAudio.AddInput(_tick);
        NavAudio.AddInput(_bump);
        NavAudio.AddInput(_wall);
        // AS THE MAP IS DRAWN (Haru, 2026-10-26: "up down left and right so it come clean, I think it's north south east west")
        Key("map screen north", Hotkeys.VkI, () => Step(new Vector2(0, -1)), shift: false, repeat: true);
        Key("map screen west", Hotkeys.VkJ, () => Step(new Vector2(-1, 0)), shift: false, repeat: true);
        Key("map screen south", Hotkeys.VkK, () => Step(new Vector2(0, 1)), shift: false, repeat: true);
        Key("map screen east", Hotkeys.VkL, () => Step(new Vector2(1, 0)), shift: false, repeat: true);
        Key("map screen room north", Hotkeys.VkI, () => Shifted(new Vector2(0, -1)), shift: true);
        Key("map screen room west", Hotkeys.VkJ, () => Shifted(new Vector2(-1, 0)), shift: true);
        Key("map screen room south", Hotkeys.VkK, () => Shifted(new Vector2(0, 1)), shift: true);
        Key("map screen room east", Hotkeys.VkL, () => Shifted(new Vector2(1, 0)), shift: true);
        // the game's own map zoom key: the game zooms its picture, the cursor its steps (not taken from the game)
        Key("map screen zoom", Hotkeys.VkTab, Zoom, shift: false);
        Key("map screen home", Hotkeys.VkHome, Home);
        Key("map screen where", Hotkeys.VkComma, Where);
        Key("map screen here", Hotkeys.VkBackslash, Here);
        Key("map screen bookmark", Hotkeys.VkBackspace, Bookmark, shift: false);
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.MapScreen" }.Start();
    }

    /// <summary>Map mode keys (the field's wait while it is set); they do nothing unless THIS cursor is open — the G cursor
    /// shares the mode and the keys, and its own do nothing while it is closed.</summary>
    private void Key(string name, int vk, Action job, bool? shift = null, bool repeat = false)
        => Hotkeys.Register(name, vk, () => { if (IsOpen && (!repeat || _jobs.Count < 3)) _jobs.Add(job); }, shift, mode: Hotkeys.KeyMode.Map, repeat: repeat, ctrl: false);

    // the opening line, held until the map's own line is queued (FieldMap.ListIntroAt), or OpenWaitMs where the game shows no
    // list; a key pressed before drops it (the player has moved on)
    private string? _openLine;
    private long _openAt;
    private const long OpenWaitMs = 1500;

    private void SayOpening(string line) => (_openLine, _openAt) = (line, Environment.TickCount64);

    private void Run()
    {
        while (true)
        {
            try
            {
                if (_jobs.TryTake(out var job, 100)) { _openLine = null; job(); }
                // the map's line may come a poll before the cursor opens: one queued within the second before counts
                if (_openLine != null && (FieldMap.ListIntroAt >= _openAt - 1000 || Environment.TickCount64 - _openAt > OpenWaitMs))
                {
                    Speech.SayEventAsync(_openLine);
                    _openLine = null;
                }
                Watch();
            }
            catch (Exception ex)
            {
                LogError($"[MapScreen] {ex.GetType().Name}: {ex.Message}");
                _threw = true;   // not opened again until this map goes: a job or an opening that always throws looped (review)
                try { Close(); } catch { /* the release itself cannot throw */ }
                Thread.Sleep(500);
            }
        }
    }

    // ── open / close: the game's map screen ─────────────────────────────────────────────

    // Joker's own field (the map opened there) and its map; the page and floor the screen shows now
    private int _ownMajor = -1, _ownMinor = -1, _ownDiv = -1;
    private PalaceMap.Map? _ownPm;
    private int _page = -1, _pageFloor = -1;
    private bool _own;                     // the page is drawn on Joker's own sheet: his field's coordinates, walk map, doors

    /// <summary>The big map's state in the minimap task (road map(FLD) work, RE_FINDINGS §64i): + 0x158 = 2 while the area map
    /// is up, 3 the fast-travel map (the destination list beside it: the Castle Gate, a safe room's area), 0 the minimap; + 0xE8 the
    /// PAGE (Q / E, or the destination chosen in the list), + 0x1F4 its FLOOR — found by diffs around opening, closing and Q / E in
    /// the Central Hall, 2026-10-27.</summary>
    private static unsafe bool MapState(out int page, out int floor)
    {
        page = floor = -1;
        nint rm = TaskRegistry.WorkOf(TaskRegistry.FindNode("road map(FLD)"));
        int mode = 0, p = 0, f = 0;
        if (rm == 0 || !TryReadRaw(rm + 0x158, &mode, 4) || mode is not (2 or 3)) return false;
        if (!TryReadRaw(rm + 0xE8, &p, 4) || !TryReadRaw(rm + 0x1F4, &f, 4) || p is < 0 or >= 24 || f is < 0 or >= 8) return false;
        (page, floor) = (p, f);
        return true;
    }

    /// <summary>Every 100 ms (the game's state every 200): the map screen up or gone, and the page it shows.</summary>
    private void Watch()
    {
        if (_soundEnds != 0 && Environment.TickCount64 >= _soundEnds) { _tick.Playing = _bump.Playing = _wall.Playing = false; _soundEnds = 0; NavAudio.SetWant(this, false); }
        long now = Environment.TickCount64;
        if (now - _pollAt < 200) return;
        _pollAt = now;
        // the bookmark lives in one field: forgotten once Joker can move in another (a battle or a load's half-read field
        // must not take it)
        if (CustomBookmarks.Current != null && !BattleState.InBattle && Field.JokerCanMove() && Field.TryGetCurrent(out int fm, out int fn, out int fd))
            CustomBookmarks.Forget(fm, fn, fd);
        // MEMENTOS: its map on a floor is the task at_dng_r_menu (FieldMap reads its list); the Palace's runs in the minimap task
        bool held = !Field.JokerCanMove(), mementos = held && TaskRegistry.FindNode("at_dng_r_menu") != 0;
        int page = -1, floor = -1;
        bool map = !mementos && held && MapState(out page, out floor);
        bool street = !mementos && !map && held && StreetMapUp();
        if (IsOpen)
        {
            bool still = _mm != null ? mementos : _street ? street : map;
            // gone at two polls in a row (a page turned in the list read as no map for one poll: live, 2026-10-27)
            if (BattleState.InBattle || !still && ++_gone >= 2) { Close(); return; }
            if (!still) return;
            _gone = 0;
            if (_mm != null || _street) return;   // a Mementos floor, the real world: one page
            // a new page counts once two polls read it (the page read 6 → 7 → 6 within a second once, 6 s after opening,
            // and the cursor went back to Joker: live, 2026-10-27)
            if (page == _page && floor == _pageFloor) _turning = (-1, -1);
            else if (_turning != (page, floor)) _turning = (page, floor);
            else { _turning = (-1, -1); SetPage(page, floor, opening: false); }
            return;
        }
        if (!map && !mementos && !street) { _failed = (-1, -1, -1, -1, -1); _threw = false; return; }
        if (MapCursor.IsOpen || !GameHasFocus() || _threw) return;
        if (mementos) OpenMementos(); else if (street) OpenStreet(); else Open(page, floor);
    }

    // ── MEMENTOS: the floor's map by SQUARES of a quarter piece (Haru, 2026-10-27: "I want the cursor to work with mementos with
    // normal step and pease by pease with shift IJKL") ─────────────────────────────────────────────────────────────────────
    // A generated floor has no drawing to read (no RMAP sheet: it is laid out anew on every visit, RE_FINDINGS §101), so the
    // grid's samples are the walk map's ground a meter apart on the pieces Joker has been on (the others are the fog), north up:
    // I J K L a square (8 m, four to a piece, laid with the pieces) north / west / south / east, worded as a Palace's square
    // (MapGrid) with what lies on it; Shift + I J K L a whole piece that way, said as the G cursor says a piece
    // (MementosFloor.PieceLine: its shape, escalator, what lies on it, the chained doors on its sides); Tab the G cursor's meter
    // walk along the track. It stops before a piece Joker has not been on ("Unexplored.").

    private MementosFloor.State? _mm;      // the floor while its map is open (null: a Palace's page)
    private int _mPiece = -1;              // the piece under the cursor
    private Vector2 _mAt;                  // the cursor (world x, z): its square's middle; zoomed in, the walker's place
    private float _mSq = 800f;             // a square's side (cm): a quarter piece
    private Vector2 _mOrigin;              // a square's middle the grid is laid from (a corner square of the first piece)
    private Vector3 _mWalk;                // zoomed in: the walker on the ground
    private Vector2 _mHeading;
    private bool _mMoved;
    private const float MSample = 100f;    // the walk map sampled a meter apart

    private void OpenMementos()
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || !MementosFloor.IsGenerated(major, minor)) return;
        if (_failed == (major, minor, div, -2, -2)) return;
        if (MementosFloor.For(major, minor) is not { Pieces.Count: > 0 } s || WalkMap.For(major, minor) is not { } walk
            || !Field.TryGetDungeonPosition(out float x, out _, out float z))
        { _failed = (major, minor, div, -2, -2); return; }
        int piece = MementosFloor.PieceAt(s.Pieces, s.Half, x, z);
        if (piece < 0) piece = Enumerable.Range(0, s.Pieces.Count).MinBy(i => Flat(s.Pieces[i].X, s.Pieces[i].Z, x, z));
        (_major, _minor, _div, _mm, _walk, _mPiece, _own) = (major, minor, div, s, walk, piece, true);
        (_blind, _gone, _zoomed) = (false, 0, false);
        _mSq = s.Half / 2f;
        _mOrigin = new Vector2(s.Pieces[0].X - s.Half + _mSq / 2f, s.Pieces[0].Z - s.Half + _mSq / 2f);
        _mAt = MSnap(new Vector2(x, z));
        _near.Clear(); _blockedKey = default; _lastKey = default;
        IsOpen = true;
        Hotkeys.MapMode = true;
        InputBlock.TakeKeys(TakenDiks);
        // after the map's own line (FieldMap: "Go to a higher area, 1 of 3 …")
        SayOpening(ModWords.Fill("nav.map.map_cursor_on_you", "Map. Cursor on you. {s1}", ("s1", MementosFloor.PieceLine(walk, s, piece, you: false))));
        Log($"[MapScreen] Mementos {major}_{minor}: {s.Pieces.Count} pieces, {s.Explored.Count} explored, cursor on piece {piece}, squares of {_mSq / 100f:F0} m");
    }

    /// <summary>The middle of the square holding (x, z).</summary>
    private Vector2 MSnap(Vector2 p)
        => new(_mOrigin.X + MathF.Round((p.X - _mOrigin.X) / _mSq) * _mSq, _mOrigin.Y + MathF.Round((p.Y - _mOrigin.Y) / _mSq) * _mSq);

    /// <summary>The square round <paramref name="mid"/>, sampled a meter apart: floor = the walk map's ground on a piece Joker
    /// has been on (its height band, as MementosFloor.Ways tests the road), drawn = on a piece, hidden = on one he has not.</summary>
    private MapGrid.Square MSquare(Vector2 mid)
    {
        var s = _mm!;
        var walk = _walk!;
        int n = Math.Max(1, (int)MathF.Round(_mSq / MSample));
        float ox = mid.X - _mSq / 2f, oz = mid.Y - _mSq / 2f;
        int Piece(int i, int j) => MementosFloor.PieceAt(s.Pieces, s.Half, ox + (i + 0.5f) * MSample, oz + (j + 0.5f) * MSample);
        bool Floor(int i, int j)
        {
            int k = Piece(i, j);
            if (k < 0 || !s.Explored.Contains(k)) return false;
            var p = s.Pieces[k];
            return walk.OpenPointsAt(ox + (i + 0.5f) * MSample, oz + (j + 0.5f) * MSample, p.Y - 800f, p.Y + 1200f).Any();
        }
        return MapGrid.Read(0, 0, n, Floor, (i, j) => Piece(i, j) >= 0, (i, j) => Piece(i, j) is var k && k >= 0 && !s.Explored.Contains(k), (_, _) => false);
    }

    /// <summary>A square the way of the key: over the track's walls too, not onto a piece Joker has not been on nor off the
    /// floor's pieces.</summary>
    private void MGridStep(Vector2 key, bool held)
    {
        var to = _mAt + key * _mSq;
        var sq = MSquare(to);
        if (MapGrid.Empty(sq) || MapGrid.Unexplored(sq))
        {
            bool again = held && _blockedKey == key && Vector2.DistanceSquared(_blockedAt, _mAt) < 1f;
            (_blockedKey, _blockedAt) = (key, _mAt);
            if (!again) { Bump(key); Speech.SayAsync(MapGrid.Empty(sq) ? ModWords.Get("nav.map.edge_of_the_map", "Edge of the map.") : ModWords.Get("nav.map.unexplored", "Unexplored.")); }
            return;
        }
        _blockedKey = default;
        _mAt = to;
        if (MementosFloor.PieceAt(_mm!.Pieces, _mm.Half, to.X, to.Y) is var k and >= 0) _mPiece = k;
        Tick(wall: sq.Parts.Count == 0);
        Say(MSquareWords(sq), held: false);
    }

    /// <summary>The square's floor by where it leads, then what lies in it ("2 Items, Shadow, You."; <paramref name="you"/>
    /// false: not Joker).</summary>
    private List<string> MSquareWords(MapGrid.Square sq, bool you = true)
    {
        var parts = new List<string> { MapGrid.Words(sq) };
        float half = _mSq / 2f;
        var names = MThings().Where(t => (you || t.Key != "you") && MathF.Abs(t.At.X - _mAt.X) <= half && MathF.Abs(t.At.Y - _mAt.Y) <= half)   // lang: mod text
                             .OrderBy(t => t.Key == "you").Select(t => t.Text).ToList();   // lang: mod text
        if (names.Count > 0)
            parts.Add(string.Join(", ", names.GroupBy(n => n).Select(g => MementosFloor.CountOf(g.Count(), g.Key))) + ".");
        return parts;
    }

    /// <summary>What lies on the floor (MapCursor.NearThings' sources): Joker (in the car too), the pickups not taken, the chained
    /// doors still shut, the weak walls, the escalators, Jose, the car, the Shadows.</summary>
    private List<Thing> MThings()
    {
        var s = _mm!;
        var list = new List<Thing>();
        if (Field.TryGetDungeonPosition(out float jx, out _, out float jz)) list.Add(new("you", ModWords.Get("nav.map.you", "You"), new(jx, jz)));
        foreach (var (p, i) in s.Pickups.Select((p, i) => (p, i)).Where(t => !t.p.Taken))
            list.Add(new($"pickup {i}", MementosFloor.PickupName(p.Kind), new(p.X, p.Z)));
        foreach (var g in s.ClosedGates) list.Add(new($"door {g.X:F0},{g.Z:F0}", MementosFloor.DoorName, new(g.X, g.Z)));
        foreach (var w in s.WeakWalls) list.Add(new($"wall {w.X:F0},{w.Z:F0}", MementosFloor.WeakWallName, new(w.X, w.Z)));
        foreach (var (down, e) in MementosFloor.Escalators(s))
            list.Add(new($"escalator {e.X:F0},{e.Z:F0}", down ? ModWords.Get("nav.map.escalator_down", "Escalator down") : ModWords.Get("nav.map.escalator_up", "Escalator up"), new(e.X, e.Z)));
        if (s.Jose is { } jose && MementosFloor.JoseName() is { } jn) list.Add(new("jose", jn, new(jose.X, jose.Z)));
        if (!s.InCar && s.Car is { } car) list.Add(new("car", ModWords.Get("nav.map.car", "Car"), new(car.X, car.Z)));
        foreach (var b in CustomBookmarks.For(_major, _minor, _div)) list.Add(new("bookmark", ModWords.Get("nav.map.bookmark", "Bookmark"), new(b.X, b.Z)));
        var shadows = new List<Shadows.Symbol>();
        if (Shadows.TryGet(shadows))
            foreach (var sh in shadows) list.Add(new($"shadow {sh.Slot}", Describe.ShadowLooks.Name(sh), new(sh.X, sh.Z)));
        return list;
    }

    /// <summary>Zoomed in: the G cursor's meter walk along the track (WalkMap.CursorStep, round its bends while the key is held),
    /// not onto a piece Joker has not been on; it names what it comes within 1.2 m of.</summary>
    private void MWalk(Vector2 key, bool held)
    {
        var s = _mm!;
        Vector2? follow = held && _mMoved ? _mHeading : null;
        var m = _walk!.CursorStep(_mWalk, key.X, key.Y, follow);
        int piece = m.Moved ? MementosFloor.PieceAt(s.Pieces, s.Half, m.To.X, m.To.Z) : -1;
        if (piece < 0 || !s.Explored.Contains(piece))
        {
            _mMoved = false;
            bool again = held && _blockedKey == key;
            _blockedKey = key;
            if (!again) { Bump(key); if (m.Moved) Speech.SayAsync(ModWords.Get("nav.map.unexplored", "Unexplored.")); }
            return;
        }
        _blockedKey = default;
        (_mWalk, _mHeading, _mMoved, _mPiece, _mAt) = (m.To, m.Heading, true, piece, new Vector2(m.To.X, m.To.Z));
        Tick();
        foreach (var k in _near.Where(kv => Vector2.Distance(kv.Value, _mAt) > AwayCm).Select(kv => kv.Key).ToList()) _near.Remove(k);
        var parts = new List<string>();
        foreach (var t in MThings().Where(t => Vector2.Distance(t.At, _mAt) <= NearCm))
        {
            if (_near.ContainsKey(t.Key)) continue;
            _near[t.Key] = t.At;
            parts.Add(t.Text + ".");
        }
        Say(parts, held);
    }

    /// <summary>Shift: a whole piece that way, the cursor keeping its place in it (four squares) — zoomed in, onto the road
    /// near its middle — said as the G cursor says a piece. Not onto a piece Joker has not been on, nor off the floor.</summary>
    private void MovePiece(Vector2 key)
    {
        var s = _mm!;
        var p = s.Pieces[_mPiece];
        int next = MementosFloor.PieceAt(s.Pieces, s.Half, p.X + key.X * s.Half * 2f, p.Z + key.Y * s.Half * 2f);
        if (next < 0 || !s.Explored.Contains(next))
        {
            Bump(key);
            Speech.SayAsync(next < 0 ? ModWords.Fill("nav.map.no_map", "No map {s1}.", ("s1", Compass.Toward(key.X, key.Y))) : ModWords.Get("nav.map.unexplored", "Unexplored."));
            return;
        }
        var to = s.Pieces[next];
        if (_zoomed)
        {
            _mWalk = MementosFloor.RoadNear(_walk!, to) ?? new Vector3(to.X, to.Y, to.Z);
            (_mAt, _mMoved) = (new Vector2(_mWalk.X, _mWalk.Z), false);
            _near.Clear();
        }
        else _mAt += new Vector2(to.X - p.X, to.Z - p.Z);
        _mPiece = next;
        Tick();
        Speech.SayAsync(MementosFloor.PieceLine(_walk!, s, next, you: true));
    }

    /// <summary>The walk map's ground in the cursor's square nearest its middle (rings of 50 cm), or null.</summary>
    private Vector3? MGround()
    {
        var p = _mm!.Pieces[_mPiece];
        for (float r = 0; r <= _mSq / 2f; r += 50f)
            foreach (var (dx, dz) in new[] { (0f, 0f), (r, 0f), (-r, 0f), (0f, r), (0f, -r), (r, r), (-r, r), (r, -r), (-r, -r) })
                foreach (var g in _walk!.OpenPointsAt(_mAt.X + dx, _mAt.Y + dz, p.Y - 800f, p.Y + 1200f)) return g;
        return null;
    }

    /// <summary>Tab on a Mementos floor: in, the walker from the square's ground nearest its middle; out, the square it is on.</summary>
    private void MZoom()
    {
        (_blockedKey, _lastKey) = (default, default);
        if (!_zoomed)
        {
            if (MGround() is not { } start) { Speech.SayAsync(ModWords.Get("nav.map.no_track_in_this", "No track in this square to zoom in on.")); return; }
            (_mWalk, _mAt, _mMoved, _zoomed) = (start, new Vector2(start.X, start.Z), false, true);
            _near.Clear();
            foreach (var t in MThings().Where(t => Vector2.Distance(t.At, _mAt) <= NearCm)) _near[t.Key] = t.At;
            Speech.SayAsync(ModWords.Get("nav.map.zoomed_in", "Zoomed in."));
            return;
        }
        _zoomed = false;
        _mAt = MSnap(_mAt);
        Speech.SayAsync(ModWords.Get("nav.map.zoomed_out", "Zoomed out. ") + string.Join(" ", MSquareWords(MSquare(_mAt))));
    }

    /// <summary>"3 squares north and 1 square east of you." — counted from Joker's square (in the car too): a walk on foot does
    /// not reach the car's road ("14 meters north west of you, no walking route" was said of his own piece, live 2026-10-27).</summary>
    private string MWhere(Vector2 me)
    {
        var mine = MSnap(me);
        var at = _zoomed ? MSnap(_mAt) : _mAt;
        int east = (int)MathF.Round((at.X - mine.X) / _mSq), north = (int)MathF.Round((mine.Y - at.Y) / _mSq);
        string Count(int k, string way) => ModWords.Plural("nav.map.squares", Math.Abs(k), "{n} square {s1}", "{n} squares {s1}")
            .Replace("{n}", Math.Abs(k).ToString()).Replace("{s1}", Compass.Say(way));   // lang: id (slots)
        var parts = new List<string>();
        if (north != 0) parts.Add(Count(north, north > 0 ? "north" : "south"));
        if (east != 0) parts.Add(Count(east, east > 0 ? "east" : "west"));
        return parts.Count == 0 ? ModWords.Get("nav.map.on_you", "On you.")
            : ModWords.Fill("nav.map.of_you", "{s1} of you.", ("s1", string.Join(ModWords.Get("nav.fn.and", " and "), parts)));
    }

    /// <summary>Joker's piece on the floor (in the car too), or -1.</summary>
    private int JokerPiece(out Vector3 at)
    {
        at = default;
        if (_mm is not { } s || !Field.TryGetDungeonPosition(out float x, out float y, out float z)) return -1;
        at = new Vector3(x, y, z);
        return MementosFloor.PieceAt(s.Pieces, s.Half, x, z);
    }

    private void Open(int page, int floor)
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out int div) || !Field.IsMetaverse(major) || MementosFloor.IsGenerated(major, minor)) return;
        if (_failed == (major, minor, div, page, floor)) return;   // tried: once, not every poll while the map stays up
        if (PalaceMap.For(major, minor, div) is not { } pm) return;   // a safe room: no sheet of its own
        (_ownMajor, _ownMinor, _ownDiv, _ownPm) = (major, minor, div, pm);
        if (!SetPage(page, floor, opening: true)) { _ownPm = null; _failed = (major, minor, div, page, floor); return; }
        _gone = 0;   // a close by two missed polls left it at 2: one blip then closed the next opening (review, 2026-10-27)
        _zoomed = false;
        IsOpen = true;
        Hotkeys.MapMode = true;
        InputBlock.TakeKeys(TakenDiks);
    }

    /// <summary>The cursor onto the page the screen shows: on Joker when it is his floor of his own sheet, else at the page's safe
    /// room, entrance or exit mark, else the middle of what it draws. False when the page cannot be read.
    /// A PAGE draws every sheet floor that carries its title ("Old Castle 2F" = floors 1 and 2 of sheet 151_2 and floor 0 of 151_3,
    /// each at its own place on the screen): the cursor goes over ONE of them — Joker's own sheet when it holds the page at the
    /// floor the game names (+ 0x1F4: on "Old Castle 2F" from the Central Hall, 1 = 151_2's floor 1), else the page's own group.</summary>
    private bool SetPage(int page, int floor, bool opening)
    {
        (_page, _pageFloor) = (page, floor);
        if (_ownPm is not { } own) return false;
        var pg = PalaceMap.PageAt(page, own.Group);
        if (pg == null) return Unread(opening, "", $"page {page} floor {floor}: unknown");
        PalaceMap.Map? pm;
        bool mine = floor < own.Floors.Length && own.Floors[floor].Page == pg.Elem;
        if (mine) pm = own;
        else
        {
            pm = PalaceMap.For(pg.Major, pg.Minor, pg.Div);
            if (pm != null && !(floor < pm.Floors.Length && pm.Floors[floor].Page == pg.Elem))
                floor = Array.FindIndex(pm.Floors, f => f.Page == pg.Elem);
        }
        if (pm == null || floor < 0) return Unread(opening, pg.Title, $"page {page} ({pg.Title}): no floor of it");
        if (floor >= pm.Floors.Length || Drawing(pm, floor) is not { } draw)
            return Unread(opening, pg.Title, $"page {page} ({pg.Title}): no drawing for sheet {pm.Sheet.Major}_{pm.Sheet.Minor} floor {floor}");
        // where the cursor starts, before anything is switched: a page that cannot be read leaves no half-switched cursor
        var (low, high) = (pm.Floors[floor].Low, pm.Floors[floor].High);
        float cy = float.IsNegativeInfinity(low) ? high - 200f : float.IsPositiveInfinity(high) ? low + 200f : (low + high) / 2f;
        (float X, float Y) at;
        string where;
        if (mine && Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z) && pm.FloorOf(y) == floor)
        {
            at = pm.Pixel(x, z);
            cy = y;
            where = ModWords.Get("nav.map.cursor_on_you", "Cursor on you.");
        }
        else if ((pm.Marks ?? Array.Empty<PalaceMap.Icon>()).Where(m => m.Floor == floor && m.Shown && m.Type is 4 or 3 or 24 or 25)
                 .OrderBy(m => m.Type == 4 ? 0 : 1).FirstOrDefault() is { } start)
        {
            at = pm.Pixel(start.X, start.Z);
            where = ModWords.Fill("nav.map.cursor_at_the", "Cursor at the {s1}.", ("s1", start.Name.ToLowerInvariant()));
        }
        else if (Middle(draw) is { } mid)
        {
            at = mid;
            where = ModWords.Get("nav.map.cursor_in_the_middle", "Cursor in the middle.");
        }
        else return Unread(opening, pg.Title, $"page {page} ({pg.Title}): nothing drawn");
        Arm(pm, draw, floor, at, cy, mine);
        string title = pg.Title.Length > 0 ? pg.Title : pm.Floors[floor].Title;
        // opening: after the map's own line where it has one (FieldMap: "Palace map. Castle Gate, 1 of 8 …"); a page turned
        // with Q / E: at once — but a page the GAME turns to follow the travel list's row queues behind that row: said at once it
        // cut the destination's name (Haru, 2026-10-28: "the cursor intruckt the speach from reading all the name")
        string line = opening ? ModWords.Fill("nav.map.map_title", "Map, {s1}. {s2}", ("s1", title), ("s2", where)) : $"{title}. {where}";
        if (opening) SayOpening(line); else if (FieldMap.ListUp) Speech.SayEventAsync(line); else Speech.SayAsync(line);
        Log($"[MapScreen] page {page} floor {floor} ({title}): field {_major}_{_minor} div {_div}, sheet {pm.Sheet.Major}_{pm.Sheet.Minor}, own {_own}, " +
            $"{draw.Width}x{draw.Height} px, cursor at ({_px:F0}, {_py:F0}), squares of {MathF.Round(_sq * pm.Scale / 100f):F0} m");
        return true;
    }

    /// <summary>The cursor onto a sheet floor's drawing at <paramref name="at"/> (pixels; <paramref name="cy"/> its height):
    /// <paramref name="mine"/> = Joker's own sheet (his field's coordinates, walk map, doors' names), and the grid laid from there.</summary>
    private void Arm(PalaceMap.Map pm, MapDrawing draw, int floor, (float X, float Y) at, float cy, bool mine)
    {
        (_own, _placeless) = (mine, false);
        (_major, _minor, _div) = _own ? (_ownMajor, _ownMinor, _ownDiv) : (pm.Major, pm.Minor, pm.Div);
        (_pm, _draw, _floor) = (pm, draw, floor);
        _walk = _own ? WalkMap.For(_ownMajor, _ownMinor) : null;
        (_low, _high, _y, _px, _py) = (pm.Floors[floor].Low, pm.Floors[floor].High, cy, at.X, at.Y);
        _near.Clear(); _blockedKey = default; _lastKey = default; _fog.Clear();
        _blind = false;
        // the grid: squares sized to what this page draws, laid from its corner — the same squares at every opening (from where
        // Joker stood, a place read "Floor" once and walls the next time: Haru, 2026-10-27) — the cursor on the square it starts in
        var bb = draw.DrawnBounds();
        float longest = bb is { } b ? Math.Max(b.MaxX - b.MinX, b.MaxY - b.MinY) + 1 : 0;
        _sq = MapGrid.SquareMeters(longest * pm.Scale) * 100f / pm.Scale;
        (_gx, _gy) = bb is { } c ? MapGrid.Origin(c.MinX, c.MinY, _sq) : (at.X, at.Y);
        _roomPixels = null;
        Snap();
        foreach (var th in Things()) _near[th.Key] = th.At;   // what is where it starts is known: only what it reaches is said
    }

    // ── the REAL WORLD (Haru, 2026-10-27: "I want the cusror to work in real world maps"): M there opens the fast-travel list
    // (fld_r1_menu) beside a drawing of the street or building Joker is in — road map + 0x158 = 3, no page (+ 0xE8 = -1); the
    // drawing is the field's own minimap sheet (Shujin's rooftop, screenshot 2490). No fog there.

    private bool _street;                  // open over a real-world field's drawing (no pages)
    private bool _placeless;               // ... whose origin is a stand-in: Joker's place on it is not known

    /// <summary>The big map is up outside the Metaverse (the real world's fast-travel map, or an area map there).</summary>
    private static unsafe bool StreetMapUp()
    {
        nint rm = TaskRegistry.WorkOf(TaskRegistry.FindNode("road map(FLD)"));
        int mode = 0;
        if (rm == 0 || !TryReadRaw(rm + 0x158, &mode, 4) || mode is not (2 or 3)) return false;
        return Field.TryGetCurrent(out int major, out _, out _) && !Field.IsMetaverse(major);
    }

    /// <summary>The cursor on Joker over his own field's sheet, the floor he is on: the real world's map. False — and "No map
    /// here." once, after the map's own line — where the game draws none (Shujin's classroom).</summary>
    private bool OpenStreet()
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out int div)) return false;
        if (_failed == (major, minor, div, -3, -3)) return false;
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)) return false;
        _failed = (major, minor, div, -3, -3);   // once per opening: cleared when the map goes
        if (PalaceMap.For(major, minor, div, realWorld: true) is not { Floors.Length: > 0 } pm || pm.FloorOf(y) is var floor && Drawing(pm, floor) is not { } draw)
        {
            SayOpening(ModWords.Get("nav.map.no_map_here", "No map here."));
            Log($"[MapScreen] real world {major}_{minor} div {div}: no drawing");
            return false;
        }
        // a row whose origin is a stand-in (PalaceMap.Map.Placed: Shujin's rooftop): the drawing alone, from its middle — no
        // "You", no doors' names, no routes, no bookmark (their world places cannot be put on it)
        var mid = pm.Placed ? null : Middle(draw);
        if (!pm.Placed && mid == null) { SayOpening(ModWords.Get("nav.map.no_map_here", "No map here.")); return false; }
        // only now the real world's: set before that return it outlived the failed opening, and the next Palace map had no fog
        // and closed itself (review, 2026-10-27)
        (_ownMajor, _ownMinor, _ownDiv, _ownPm, _street) = (major, minor, div, pm, true);
        if (mid is { } m) { Arm(pm, draw, floor, m, y, mine: false); _placeless = true; }
        else Arm(pm, draw, floor, pm.Pixel(x, z), y, mine: true);
        (_gone, _zoomed) = (0, false);
        IsOpen = true;
        Hotkeys.MapMode = true;
        InputBlock.TakeKeys(TakenDiks);
        // after the map's own line (FieldMap: "Map. Shujin Academy, Rooftop. …"); the place by name — the real world's sheets
        // carry no floor titles, and with no list up (April, before fast travel) the line alone was "Cursor on you."
        string place = FieldNames.PlaceOf(major, minor, div) is { Length: > 0 } p ? ModWords.Fill("nav.map.map_place", "Map, {s1}. ", ("s1", p)) : ModWords.Get("nav.map.map", "Map. ");
        SayOpening(place + (_placeless ? ModWords.Get("nav.map.cursor_in_the_middle_2", "Cursor in the middle. Your place on this map is not known.") : ModWords.Get("nav.map.cursor_on_you", "Cursor on you.")));
        Log($"[MapScreen] real world {major}_{minor} div {div}: sheet {pm.Sheet.Major}_{pm.Sheet.Minor} floor {floor} ({pm.Floors[floor].Title}), " +
            $"{draw.Width}x{draw.Height} px, cursor at ({_px:F0}, {_py:F0}), squares of {MathF.Round(_sq * pm.Scale / 100f):F0} m");
        return true;
    }

    /// <summary>The page shown cannot be read (no floor of it, no drawing): on opening nothing opens; a page turned to, the keys
    /// say so until the next one (review, 2026-10-27: they went on over the page before, silently).</summary>
    private bool Unread(bool opening, string title, string why)
    {
        if (!opening)
        {
            _blind = true;
            Speech.SayAsync(title.Length > 0 ? ModWords.Fill("nav.map.no_cursor_on_this", "{s1}. No cursor on this page.", ("s1", title)) : ModWords.Get("nav.map.no_cursor_on_this_2", "No cursor on this page."));
        }
        Log($"[MapScreen] {why}");
        return false;
    }

    /// <summary>A key's job may run: the map is open on a page the cursor can read.</summary>
    private bool Ready()
    {
        if (!IsOpen || _draw == null && _mm == null) return false;
        if (_blind) { Speech.SayAsync(ModWords.Get("nav.map.no_cursor_on_this_2", "No cursor on this page.")); return false; }
        return true;
    }

    /// <summary>The floor pixel nearest the middle of everything the drawing draws (a page with no start mark).</summary>
    private static (float, float)? Middle(MapDrawing d)
    {
        long sx = 0, sy = 0, n = 0;
        for (int y = 0; y < d.Height; y += 4)
            for (int x = 0; x < d.Width; x += 4)
                if (d.At(x, y) == MapDrawing.Floor) { sx += x; sy += y; n++; }
        if (n == 0) return null;
        int cx = (int)(sx / n), cy = (int)(sy / n);
        for (int r = 0; r < Math.Max(d.Width, d.Height); r += 2)
            for (int y = cy - r; y <= cy + r; y += 2)
                for (int x = cx - r; x <= cx + r; x += 2)
                    if (d.At(x, y) == MapDrawing.Floor) return (x + 0.5f, y + 0.5f);
        return null;
    }

    private void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        _openLine = null;
        Hotkeys.MapMode = false;
        InputBlock.TakeKeys(null);
        _walk = null; _pm = null; _draw = null; _ownPm = null; _blind = false; _mm = null; _mPiece = -1; _street = _placeless = false;
        (_page, _pageFloor) = (-1, -1);
        Log("[MapScreen] closed");
    }

    private static MapDrawing? Drawing(PalaceMap.Map pm, int floor)
    {
        var key = (pm.Sheet.Major, pm.Sheet.Minor, floor);
        lock (_drawings)
        {
            if (_drawings.TryGetValue(key, out var d)) return d;
            string path = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "PANEL", "ROADMAP", $"RMAP_{pm.Sheet.Major:D3}_{pm.Sheet.Minor}_{floor}.DDS");
            try { d = File.Exists(path) ? MapDrawing.FromDds(File.ReadAllBytes(path)) : null; }
            catch (Exception ex) { LogError($"[MapScreen] {Path.GetFileName(path)}: {ex.Message}"); d = null; }
            if (_drawings.Count > 6) _drawings.Clear();   // a few sheets at most (4 MB each at 2048 px)
            return _drawings[key] = d;
        }
    }

    // ── the drawing ─────────────────────────────────────────────────────────────────────

    private (float X, float Z) WorldAt(float px, float py) => _pm!.World(px, py);

    /// <summary>The walk map has ground on this floor at the pixel (within a cell): a drawn white line there is a flight of
    /// stairs or a ramp, not a wall.</summary>
    private bool Ground(float wx, float wz)
    {
        if (_walk == null) return false;
        foreach (var p in _walk.OpenPointsAt(wx, wz, _low, _high)) { _y = p.Y; return true; }
        return false;
    }

    /// <summary>The walk map's open ground on this floor nearest the point, within 2 m (rings of 50 cm), or null — where a route
    /// or a bookmark can go.</summary>
    private Vector3? GroundNear(float wx, float wz)
    {
        if (_walk == null) return null;
        for (float r = 0; r <= 200f; r += 50f)
            foreach (var (dx, dz) in new[] { (0f, 0f), (r, 0f), (-r, 0f), (0f, r), (0f, -r), (r, r), (-r, r), (r, -r), (-r, -r) })
                foreach (var p in _walk.OpenPointsAt(wx + dx, wz + dz, _low, _high)) return p;
        return null;
    }

    /// <summary>Under the fog (PalaceMap.Map.Hidden's rule) by the flags as read once for this page (<see cref="_fog"/>).</summary>
    private bool Hidden(float wx, float wz)
    {
        if (_street || _pm!.AreaAt(wx, _y, wz) is not { } a) return false;   // the real world has no fog
        if (!_fog.TryGetValue(a.Flag, out bool? set)) _fog[a.Flag] = set = !PalaceMap.Fogged(a.Flag);
        return set == false;
    }

    /// <summary>The map draws it (not under the fog; a door in a revealed corridor's mouth shows: PalaceMap.Map.Shows) — what the
    /// cursor names beside it may lie behind a wall in a room the map still hides (review, 2026-10-27).</summary>
    private bool Shows(float x, float y, float z) => _street || _pm!.Shows(x, y, z);

    private bool Passable(int px, int py)
    {
        byte c = _draw!.At(px, py);
        if (c == MapDrawing.Outside) return false;
        var (wx, wz) = WorldAt(px + 0.5f, py + 0.5f);
        if (c == MapDrawing.Line && !Ground(wx, wz)) return false;
        return !Hidden(wx, wz);
    }

    // ── moves ───────────────────────────────────────────────────────────────────────────

    private void Step(Vector2 key)
    {
        if (!Ready()) return;
        long now = Environment.TickCount64;
        bool held = key == _lastKey && now - _lastStepAt < 400;
        (_lastKey, _lastStepAt) = (key, now);
        if (_mm != null) { if (_zoomed) MWalk(key, held); else MGridStep(key, held); return; }
        if (!_zoomed) { GridStep(key, held); return; }
        var parts = new List<string>();
        if (!Move(key, parts, out bool door))
        {
            if (TryCross(key, parts)) { Tick(); Say(parts, held); return; }
            bool again = _blockedKey == key && Vector2.DistanceSquared(_blockedAt, new(_px, _py)) < 1f;
            (_blockedKey, _blockedAt) = (key, new(_px, _py));
            if (!again)
            {
                Bump(key);
                if (FogAhead(key)) Speech.SayAsync(ModWords.Get("nav.map.unexplored", "Unexplored."));
            }
            return;
        }
        _blockedKey = default;
        Tick();
        if (door && !parts.Any(p => p.Contains("oor"))) parts.Insert(0, "Door.");   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
        Say(parts, held);
    }

    // ── the grid (zoomed out) ───────────────────────────────────────────────────────────

    /// <summary>A square the way of the key: over walls too (they are said), not into the fog or past the map's edge — then the
    /// bump and why, once while the key is held. Every square says everything in it, each time (a finger on a raised map).</summary>
    private void GridStep(Vector2 key, bool held)
    {
        float nx = _px + key.X * _sq, ny = _py + key.Y * _sq;
        var sq = ReadSquare(nx, ny);
        if (MapGrid.Empty(sq) || MapGrid.Unexplored(sq))
        {
            bool again = held && _blockedKey == key && Vector2.DistanceSquared(_blockedAt, new(_px, _py)) < 1f;
            (_blockedKey, _blockedAt) = (key, new(_px, _py));
            if (!again) { Bump(key); Speech.SayAsync(MapGrid.Empty(sq) ? ModWords.Get("nav.map.edge_of_the_map", "Edge of the map.") : ModWords.Get("nav.map.unexplored", "Unexplored.")); }
            return;
        }
        _blockedKey = default;
        (_px, _py) = (nx, ny);
        Tick(wall: sq.Parts.Count == 0);
        // a held key's squares cut each other (the newest square counts; its sound came first): queued, a sweep lagged behind
        Say(SquareWords(sq, full: false), held: false);
    }

    /// <summary>The square of <see cref="_sq"/> pixels round (<paramref name="cx"/>, <paramref name="cy"/>): floor = what the
    /// cursor can walk ON THE MAP (shown, a stair's stripes where the walk map has ground), drawn, under the fog; a door = a
    /// drawn door's middle in it (<see cref="DoorsIn"/>).</summary>
    private MapGrid.Square ReadSquare(float cx, float cy)
    {
        var (x0, n) = MapGrid.Span(cx, _sq);
        int y0 = MapGrid.Span(cy, _sq).X0;
        var d = _draw!;
        var sq = MapGrid.Read(x0, y0, n, Passable, (x, y) => d.At(x, y) != MapDrawing.Outside,
            (x, y) => { var (wx, wz) = WorldAt(x + 0.5f, y + 0.5f); return Hidden(wx, wz); }, (_, _) => false);
        return sq with { Door = DoorsIn(cx, cy).Any() };
    }

    /// <summary>The drawn doors whose middle lies in the square round (<paramref name="cx"/>, <paramref name="cy"/>), not
    /// under the fog: a wide door is said in one square, not in every square it touches (the Castle Gate's three front doors:
    /// "Floor. Door." nine squares running, live 2026-10-27).</summary>
    private IEnumerable<(float X, float Y)> DoorsIn(float cx, float cy)
    {
        int kx = MapGrid.SquareOf(cx, _gx, _sq), ky = MapGrid.SquareOf(cy, _gy, _sq);
        foreach (var m in _draw!.DoorMiddles())
            if (MapGrid.SquareOf(m.X, _gx, _sq) == kx && MapGrid.SquareOf(m.Y, _gy, _sq) == ky)
            {
                var (wx, wz) = WorldAt(m.X, m.Y);
                if (!Hidden(wx, wz)) yield return m;
            }
    }

    /// <summary>The square's words: its floor by where it leads, the room it enters (once: not again while the squares stay in
    /// that room — <paramref name="full"/>: the whole room line, always; none in the real world, whose drawings draw no doors
    /// between rooms: "Room, about 38 by 70 meters." was Shujin's whole floor, live 2026-10-27), everything in it, and a door
    /// the map draws there that no named door stands at.</summary>
    private List<string> SquareWords(MapGrid.Square sq, bool full)
    {
        // most of it under the fog: its shown floor is too little to word — "Wall. Partly unexplored." was said there for
        // ground not yet explored (review, 2026-10-27); the arrow keys never move onto such a square, other keys can land on it
        if (MapGrid.Unexplored(sq)) return new() { ModWords.Get("nav.map.unexplored", "Unexplored.") };
        var parts = new List<string> { MapGrid.Words(sq) };
        if (!_street && (full ? sq.Parts.Count > 0 : MapGrid.RoomLike(sq)) && FloorPoint(room: true) is { } f)
        {
            int fx = (int)MathF.Floor(f.X), fy = (int)MathF.Floor(f.Y);
            if (full || _roomPixels == null || !_roomPixels.Contains(fy * _draw!.Width + fx))
                if (_draw!.RoomAt(fx, fy, InRoom, RoomMax, out var pixels) is { } room)
                {
                    _roomPixels = pixels;
                    parts.Add(full ? RoomLine(room, pixels, out _) : RoomSize(room));
                }
        }
        var things = Things(SquareHalfCm, square: true);
        parts.AddRange(things.Select(t => t.Text).Distinct());
        // a named door beside the drawn one is that door (the scanner's door stands a little off the drawn bar's middle)
        if (sq.Door && !things.Any(t => t.Key.StartsWith("door"))   // lang: mod text
            && DoorsIn(_px, _py).Any(m => { var (wx, wz) = WorldAt(m.X, m.Y); return DoorNear(wx, wz) == null; }))
            parts.Add(ModWords.Get("nav.map.door", "Door."));
        return parts;
    }

    /// <summary>Half a square, in cm (a thing within it, either way, is in the square).</summary>
    private float SquareHalfCm => _sq * _pm!.Scale / 2f;

    /// <summary>The square's floor pixel nearest its middle (a room's floor first, <paramref name="room"/>: only that), where a
    /// route, a bookmark or the walker starts; null when the square has none. Zoomed in: the cursor itself.</summary>
    private (float X, float Y)? FloorPoint(bool room = false)
    {
        if (_zoomed) return (_px, _py);
        int half = (int)(_sq / 2f), cx = (int)MathF.Floor(_px), cy = (int)MathF.Floor(_py);
        (float X, float Y)? best = null;
        float bestD = float.MaxValue;
        bool bestRoom = false;
        for (int y = cy - half; y <= cy + half; y++)
            for (int x = cx - half; x <= cx + half; x++)
            {
                if (!Passable(x, y)) continue;
                bool inRoom = InRoom(x, y);
                if (room && !inRoom) continue;
                float d = (x + 0.5f - _px) * (x + 0.5f - _px) + (y + 0.5f - _py) * (y + 0.5f - _py);
                if (inRoom == bestRoom ? d >= bestD : !inRoom) continue;
                (best, bestD, bestRoom) = ((x + 0.5f, y + 0.5f), d, inRoom);
            }
        return best;
    }

    /// <summary>The cursor onto the middle of the square it is in.</summary>
    private void Snap() => (_px, _py) = MapGrid.SnapTo(_px, _py, _gx, _gy, _sq);

    /// <summary>Shift + I J K L: through the nearest door that way (<see cref="ThroughDoor"/>); on the grid from the square's
    /// room floor nearest its middle (the middle may lie in a wall), and the cursor then stands on the square it came into —
    /// or, nothing passed, where it was.</summary>
    private void Shifted(Vector2 key)
    {
        if (_mm != null) { if (Ready()) MovePiece(key); return; }   // Mementos: a whole piece
        if (_zoomed || _draw == null) { ThroughDoor(key); return; }
        var was = (_px, _py);
        if (FloorPoint(room: true) is { } f) (_px, _py) = f;
        var from = (_px, _py);
        ThroughDoor(key);
        if (!IsOpen || _draw == null) return;
        if ((_px, _py) == from) (_px, _py) = was;
        else Snap();
    }

    /// <summary>Tab: zoom in to the meter walker (from the square's floor nearest its middle) or out to the squares (the square
    /// the cursor is in, said).</summary>
    private void Zoom()
    {
        if (!Ready()) return;
        if (_mm != null) { MZoom(); return; }
        (_blockedKey, _lastKey) = (default, default);
        if (!_zoomed)
        {
            if (FloorPoint() is { } f) (_px, _py) = f;
            _zoomed = true;
            _near.Clear();
            foreach (var th in Things()) _near[th.Key] = th.At;   // what is here is known: only what it reaches is said
            Speech.SayAsync(ModWords.Get("nav.map.zoomed_in", "Zoomed in."));
            return;
        }
        _zoomed = false;
        Snap();
        Speech.SayAsync(ModWords.Get("nav.map.zoomed_out", "Zoomed out. ") + string.Join(" ", SquareWords(ReadSquare(_px, _py), full: false)));
    }

    // ── rooms: the drawing's floor bounded by its walls and doors ──────────────────────────

    private const int RoomMax = 400_000;   // pixels: a room past this is "a large area" (2048 px sheets, 15.6 cm a pixel)

    /// <summary>Inside a room: drawn floor the map shows (fog and doors bound it; a stair's white stripes too — plain steps
    /// cross those).</summary>
    private bool InRoom(int px, int py)
    {
        if (_draw!.At(px, py) != MapDrawing.Floor) return false;
        var (wx, wz) = WorldAt(px + 0.5f, py + 0.5f);
        return !Hidden(wx, wz);
    }

    /// <summary>"Room, about 12 by 8 meters. 3 doors: north, east, south west. In it: Chest, Safe Room." — <paramref name="inIt"/>
    /// the marks it names, which the line's caller does not say again ("In it: Safe Room. Safe Room.", live 2026-10-27).</summary>
    private string RoomLine(MapDrawing.Room room, HashSet<int> pixels, out List<string> inIt)
    {
        var parts = new List<string> { RoomSize(room) };
        var ways = room.Doors.Where(d => _draw!.Through(d, InRoom, pixels, 40f) != null).Select(d => Compass.Toward(d.X - room.CenterX, d.Y - room.CenterY)).ToList();
        if (ways.Count > 0) parts.Add(ways.Count == 1 ? ModWords.Fill("nav.map.one_door", "One door: {s1}.", ("s1", ways[0])) : ModWords.Fill("nav.map.n_doors", "{s1} doors: {s2}.", ("s1", ways.Count), ("s2", string.Join(", ", ways))));
        var pm = _pm!;
        var marks = (pm.Marks ?? Array.Empty<PalaceMap.Icon>()).Where(m => m.Floor == _floor && m.Shown)
            .Where(m => { var (px, py) = pm.Pixel(m.X, m.Z); return pixels.Contains((int)py * _draw!.Width + (int)px); })
            .Select(m => m.Name).Distinct().ToList();
        if (marks.Count > 0) parts.Add(ModWords.Fill("nav.room.in_it", "In it: {s1}.", ("s1", string.Join(", ", marks))));
        inIt = marks;
        return string.Join(" ", parts);
    }

    /// <summary>"Room, about 12 meters east to west and 8 north to south." / "Corridor, about 19 meters east to west." / "A
    /// large area." (MapGrid.SizeWords: the map's own directions, as its squares go).</summary>
    private string RoomSize(MapDrawing.Room room)
    {
        if (room.Capped) return ModWords.Get("nav.map.a_large_area", "A large area.");
        float s = _pm!.Scale / 100f;
        return MapGrid.SizeWords((room.MaxX - room.MinX + 1) * s, (room.MaxY - room.MinY + 1) * s);
    }

    /// <summary>Shift: through the nearest door of this room that way (within 60 degrees of the key, from the cursor), into the room
    /// beyond, said with the door and the room; with no door that way, on that way until something (<see cref="Glide"/>).</summary>
    private void ThroughDoor(Vector2 key)
    {
        if (!Ready()) return;
        var room = _draw!.RoomAt((int)MathF.Floor(_px), (int)MathF.Floor(_py), InRoom, RoomMax, out var pixels);
        if (room == null) { Glide(key); return; }
        foreach (var door in room.Doors.OrderBy(d => (d.X - _px) * (d.X - _px) + (d.Y - _py) * (d.Y - _py)))
        {
            var to = new Vector2(door.X - _px, door.Y - _py);
            var way = to.LengthSquared() < 25f ? new Vector2(door.OutX, door.OutY) : to;
            if (WalkMap.AngleDeg(way, key) > 60f) continue;
            if (_draw.Through(door, InRoom, pixels, 40f) is not { } at) continue;
            var (dx, dz) = WorldAt(door.X, door.Y);
            (_px, _py) = at;
            var parts = new List<string> { DoorNear(dx, dz) is { } named ? named + "." : ModWords.Get("nav.map.door", "Door.") };
            var next = _draw.RoomAt((int)MathF.Floor(_px), (int)MathF.Floor(_py), InRoom, RoomMax, out var nextPixels);
            var inIt = new List<string>();
            if (next != null && !_street) parts.Add(RoomLine(next, nextPixels, out inIt));
            foreach (var th in Things())
                if (!_near.ContainsKey(th.Key) && !th.Key.StartsWith("door"))   // lang: mod text
                {
                    _near[th.Key] = th.At;
                    if (!(th.Key.StartsWith("mark") && inIt.Contains(th.Text.TrimEnd('.')))) parts.Add(th.Text);   // lang: mod text
                }
            Tick();
            Say(parts, held: false);
            return;
        }
        Glide(key);
    }

    /// <summary>The scanner's door within 3 m of a drawn door, as the scanner says it (its own field only).</summary>
    private string? DoorNear(float wx, float wz)
    {
        var places = FieldNavigator.Places;
        if (!_own || places.Major != _major || places.Minor != _minor) return null;
        return places.Spots.Where(p => (p.IsDoor || p.IsExit) && p.Y >= _low && p.Y < _high && Flat(p.X, p.Z, wx, wz) <= 300f && Shows(p.X, p.Y, p.Z))
                     .OrderBy(p => Flat(p.X, p.Z, wx, wz)).Select(p => DoorName(p)).FirstOrDefault();
    }

    /// <summary>On that way, a meter a step, until something is said, a door is crossed, or it can go no further.</summary>
    private void Glide(Vector2 key)
    {
        if (!IsOpen || _draw == null) return;
        var parts = new List<string>();
        int steps = 0;
        bool door = false;
        for (; steps < GlideMax; steps++)
        {
            if (!Move(key, parts, out door)) { if (steps == 0 && TryCross(key, parts)) steps = 1; break; }
            if (parts.Count > 0 || door) break;
        }
        if (steps == 0)
        {
            Bump(key);
            Speech.SayAsync(FogAhead(key) ? ModWords.Get("nav.map.unexplored", "Unexplored.") : ModWords.Fill("nav.map.no_way", "No way {s1}.", ("s1", Compass.Toward(key.X, key.Y))));
            return;
        }
        Tick();
        if (door && !parts.Any(p => p.Contains("oor"))) parts.Insert(0, "Door.");   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
        if (parts.Count == 0) parts.Add(steps >= GlideMax ? ModWords.Fill("nav.map.meters", "{s1} meters.", ("s1", steps)) : ModWords.Fill("nav.map.meters_then_a_wall", "{s1} meters, then a wall.", ("s1", steps)));
        Say(parts, held: false);
    }

    /// <summary>One meter the way of the key (sliding 45 degrees along a slanted wall when the straight way is shut); false when
    /// it cannot move. Adds what it reached to <paramref name="parts"/>.</summary>
    private bool Move(Vector2 key, List<string> parts, out bool door)
    {
        float len = StepCm / _pm!.Scale;
        var best = MapDrawing.Walk(_px, _py, key.X, key.Y, len, Passable, _draw!);
        if (best.Moved < len * 0.4f)
        {
            var perp = new Vector2(-key.Y, key.X);
            foreach (var side in new[] { perp, -perp })
            {
                var d = Vector2.Normalize(key + side);
                var w = MapDrawing.Walk(_px, _py, d.X, d.Y, len, Passable, _draw!);
                if (w.Moved > best.Moved + 1f) best = w;
            }
        }
        door = best.Door;
        if (best.Moved < 1.5f) return false;
        (_px, _py) = (best.X, best.Y);
        parts.AddRange(Arrive());
        return true;
    }

    /// <summary>The fog begins the way of the key (the next meter lies in an area the map has not revealed).</summary>
    private bool FogAhead(Vector2 key)
    {
        float len = StepCm / _pm!.Scale;
        var (wx, wz) = WorldAt(_px + key.X * len, _py + key.Y * len);
        return Hidden(wx, wz);
    }

    /// <summary>Blocked, with a climb or a jump within <see cref="CrossReachCm"/> landing the way of the key on this floor (the
    /// G cursor's rule): over to its other end, said by the action's name.</summary>
    private bool TryCross(Vector2 key, List<string> parts)
    {
        var set = FieldNavigator.ActionEdges;
        if (set.Major != _major || set.Minor != _minor) return false;
        var (wx, wz) = WorldAt(_px, _py);
        RoutePlanner.Edge? best = null;
        float bestD = CrossReachCm;
        foreach (var e in set.Edges)
        {
            if (e.From.Y < _low || e.From.Y >= _high || e.To.Y < _low || e.To.Y >= _high) continue;
            float d = MathF.Sqrt((e.From.X - wx) * (e.From.X - wx) + (e.From.Z - wz) * (e.From.Z - wz));
            if (d > bestD) continue;
            var dir = new Vector2(e.To.X - e.From.X, e.To.Z - e.From.Z);
            if (dir.LengthSquared() > 400f && WalkMap.AngleDeg(dir, key) > 75f) continue;
            (best, bestD) = (e, d);
        }
        if (best == null) return false;
        (_px, _py) = _pm!.Pixel(best.To.X, best.To.Z);
        _y = best.To.Y;
        _near[$"cross {best.To.X:F0},{best.To.Z:F0}"] = new Vector2(best.To.X, best.To.Z);
        parts.Add(NavNames.Say(best.Name) + ".");
        parts.AddRange(Arrive());
        return true;
    }

    private void Home()
    {
        if (!Ready()) return;
        if (_mm != null)
        {
            if (JokerPiece(out var me) is var mine and >= 0) _mPiece = mine;
            if (me == default) return;
            if (_zoomed) (_mWalk, _mAt, _mMoved) = (me, new Vector2(me.X, me.Z), false);
            else _mAt = MSnap(new Vector2(me.X, me.Z));
            _near.Clear();
            Tick();
            if (_zoomed) { Speech.SayAsync(ModWords.Get("nav.map.on_you", "On you.")); return; }
            Speech.SayAsync(ModWords.Fill("nav.map.on_you_then", "On you. {s1}", ("s1", string.Join(" ", MSquareWords(MSquare(_mAt), you: false)))));
            return;
        }
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)) return;
        // Joker on another page: another sheet has other coordinates, another floor another height (review, 2026-10-27)
        if (!_own || _pm!.FloorOf(y) != _floor) { Speech.SayAsync(OffPage(y)); return; }
        (_px, _py) = _pm.Pixel(x, z);
        _y = y;
        _near.Clear();
        foreach (var th in Things()) _near[th.Key] = th.At;
        Tick();
        if (_zoomed) { Speech.SayAsync(ModWords.Get("nav.map.on_you", "On you.")); return; }
        Snap();
        var words = SquareWords(ReadSquare(_px, _py), full: false);
        words.Remove(ModWords.Get("nav.map.you_2", "You."));
        Speech.SayAsync(ModWords.Fill("nav.map.on_you_then", "On you. {s1}", ("s1", string.Join(" ", words))));
    }

    /// <summary>"You are on Old Castle 1F." — Joker's own floor's title, when the page shown is not his.</summary>
    private string OffPage(float y)
    {
        if (_placeless) return ModWords.Get("nav.map.your_place_on_this", "Your place on this map is not known.");
        var own = _ownPm;
        string title = own != null && own.Floors.Length > 0 ? own.Floors[own.FloorOf(y)].Title : "";
        return title.Length > 0 ? ModWords.Fill("nav.map.you_are_on", "You are on {s1}.", ("s1", title)) : ModWords.Get("nav.map.you_are_not_on", "You are not on this page.");
    }

    private void Where()
    {
        if (!Ready()) return;
        if (_mm != null)
        {
            // in the map's own squares, from Joker's (in the car too)
            JokerPiece(out var me);
            if (me == default) return;
            Speech.SayAsync(MWhere(new Vector2(me.X, me.Z)));
            return;
        }
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)) return;
        if (!_own) { Speech.SayAsync(OffPage(y)); return; }   // another sheet: its coordinates are not Joker's field's
        var (cx, cy) = FloorPoint() ?? (_px, _py);   // a square: from its floor nearest its middle
        var (wx, wz) = WorldAt(cx, cy);
        var ground = GroundNear(wx, wz);
        float? walk = ground is { } g ? _walk!.PathLength(new Vector3(x, y, z), g) : null;
        float flat = MathF.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z));
        if (walk is { } w && w < flat) walk = flat;
        // the height of the ground under the cursor, not its floor's middle: Old Castle 1F from 2F said "2 levels down" (live,
        // 2026-10-27); CursorWords says "On you." only on Joker's own level;
        // no ground of this field there (a shared sheet's other part): the floors between, as levels
        float dy = ground is { } gy ? gy.Y - y : (_floor - _pm!.FloorOf(y)) * CursorWords.LevelCm;
        Speech.SayAsync(CursorWords.Where(wx - x, wz - z, dy, walk));
    }

    /// <summary>Backslash: what is here, said again — or "Nothing here."</summary>
    private void Here()
    {
        if (!Ready()) return;
        if (_mm != null)
        {
            // the square (zoomed in: the one the walker is on), then its whole piece
            var mid = _zoomed ? MSnap(_mAt) : _mAt;
            var (was, words) = (_mAt, new List<string>());
            _mAt = mid;
            words.AddRange(MSquareWords(MSquare(mid)));
            _mAt = was;
            words.Add(ModWords.Fill("nav.map.piece", "Piece: {s1}", ("s1", MementosFloor.PieceLine(_walk!, _mm, _mPiece, you: false))));
            Speech.SayAsync(string.Join(" ", words));
            return;
        }
        if (!_zoomed)
        {
            var sq = ReadSquare(_px, _py);
            var all = SquareWords(sq, full: true);
            if (sq.Hidden > 0 && !MapGrid.Unexplored(sq)) all.Insert(1, ModWords.Get("nav.map.partly_unexplored", "Partly unexplored."));
            Speech.SayAsync(string.Join(" ", all));
            return;
        }
        var (wx, wz) = WorldAt(_px, _py);
        var things = Things();
        var parts = things.Select(t => t.Text).Distinct().ToList();
        if (!_street && _draw!.RoomAt((int)MathF.Floor(_px), (int)MathF.Floor(_py), InRoom, RoomMax, out var pixels) is { } room)
        {
            string line = RoomLine(room, pixels, out var inIt);
            parts.RemoveAll(t => inIt.Contains(t.TrimEnd('.')) && things.Any(th => th.Text == t && th.Key.StartsWith("mark")));   // lang: mod text
            parts.Insert(0, line);
        }
        if (Hidden(wx, wz)) parts.Insert(0, ModWords.Get("nav.map.unexplored", "Unexplored."));
        Speech.SayAsync(parts.Count > 0 ? string.Join(" ", parts) : ModWords.Get("nav.map.nothing_here", "Nothing here."));
    }

    /// <summary>Backspace: THE bookmark here, on this field's ground (any other is gone: one at a time) — or, on it already
    /// (in the cursor's square; zoomed in, within 1.5 m), take it away.</summary>
    private void Bookmark()
    {
        if (!Ready()) return;
        if (_mm != null) { MBookmark(); return; }
        if (_placeless) { Speech.SayAsync(OffPage(0f)); return; }
        var (mx, mz) = WorldAt(_px, _py);
        float half = _zoomed ? 0f : SquareHalfCm;
        if (CustomBookmarks.For(_major, _minor, _div).FirstOrDefault() is { } on && on.Y >= _low && on.Y < _high
            && (_zoomed ? Flat(on.X, on.Z, mx, mz) <= BookmarkCm : MathF.Abs(on.X - mx) <= half && MathF.Abs(on.Z - mz) <= half))
        {
            CustomBookmarks.Clear();
            Speech.SayAsync(ModWords.Get("nav.map.bookmark_removed", "Bookmark removed."));
            return;
        }
        if (!_own) { Speech.SayAsync(ModWords.Get("nav.map.bookmarks_go_on_the", "Bookmarks go on the map of the area you are in.")); return; }
        var (cx, cy) = FloorPoint() ?? (_px, _py);   // a square: on its floor nearest its middle
        var (wx, wz) = WorldAt(cx, cy);
        // on this field's ground (a sheet is shared: what lies in another field's part has other coordinates)
        if (GroundNear(wx, wz) is not { } g) { Speech.SayAsync(NoGround()); return; }
        // by the nearest thing the map names within 4 m: "Bookmark, by Locked Door"
        var by = Things(400f).Where(t => t.Key != "you" && !t.Key.StartsWith("bookmark")).OrderBy(t => Flat(t.At.X, t.At.Y, wx, wz)).FirstOrDefault();   // lang: mod text
        // ground Joker cannot walk to, said now, not when P finds no way (the Castle Gate's strip outside the gate, live 2026-10-27)
        bool unreached = Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)
                         && _walk!.PathLength(new Vector3(x, y, z), g) == null;
        SetBookmark(g, by.Text is { Length: > 0 } ? by.Text.TrimEnd('.') : null, unreached ? ModWords.Get("nav.map.no_walking_route_there", "No walking route there from you.") : null);
    }

    /// <summary>"No ground of West Building 1F here." — the square lies in another area's part of a shared drawing (Old Castle
    /// 1F draws several), or on drawn floor the walk map has no ground for.</summary>
    private string NoGround()
        => FieldNames.PlaceOf(_ownMajor, _ownMinor, _ownDiv) is { Length: > 0 } place ? ModWords.Fill("nav.map.no_ground_of_here", "No ground of {s1} here.", ("s1", place)) : ModWords.Get("nav.map.no_ground_of_the", "No ground of the area you are in here.");

    /// <summary>Backspace on a Mementos floor: on the walk map's ground in the square (zoomed in, under the walker), named by
    /// what lies within 4 m.</summary>
    private void MBookmark()
    {
        float half = _zoomed ? 0f : _mSq / 2f;
        if (CustomBookmarks.For(_major, _minor, _div).FirstOrDefault() is { } on
            && (_zoomed ? Vector2.Distance(new(on.X, on.Z), _mAt) <= BookmarkCm : MathF.Abs(on.X - _mAt.X) <= half && MathF.Abs(on.Z - _mAt.Y) <= half))
        {
            CustomBookmarks.Clear();
            Speech.SayAsync(ModWords.Get("nav.map.bookmark_removed", "Bookmark removed."));
            return;
        }
        if ((_zoomed ? _mWalk : MGround()) is not { } g || g == default) { Speech.SayAsync(ModWords.Get("nav.map.no_track_in_this_2", "No track in this square.")); return; }
        var by = MThings().Where(t => t.Key is not ("you" or "bookmark") && Vector2.Distance(t.At, new(g.X, g.Z)) <= 400f)
                          .OrderBy(t => Vector2.Distance(t.At, new(g.X, g.Z))).FirstOrDefault();
        SetBookmark(g, by.Text is { Length: > 0 } ? by.Text : null, null);
    }

    private void SetBookmark(Vector3 g, string? by, string? note)
    {
        string name = by != null ? $"Bookmark, by {by}" : "Bookmark";   // lang: mod text (a name the code compares: NavNames says it)
        CustomBookmarks.Set(new CustomBookmarks.Mark(_major, _minor, _div, g.X, g.Y, g.Z, name));
        _near["bookmark"] = new Vector2(g.X, g.Z);
        string said = by != null ? ModWords.Fill("nav.map.bookmark_set_by", "Bookmark set, by {s1}.", ("s1", by)) : ModWords.Get("nav.map.bookmark_set", "Bookmark set.");
        Speech.SayAsync(note != null ? $"{said} {note}" : said);
    }

    // ── what is said ────────────────────────────────────────────────────────────────────

    private readonly record struct Thing(string Key, string Text, Vector2 At);

    /// <summary>What the cursor reached, not said since it was last near: Joker, the map's marks, doors, stairs, bookmarks.</summary>
    private List<string> Arrive()
    {
        var (wx, wz) = WorldAt(_px, _py);
        foreach (var k in _near.Where(kv => Flat(kv.Value.X, kv.Value.Y, wx, wz) > AwayCm).Select(kv => kv.Key).ToList()) _near.Remove(k);
        var parts = new List<string>();
        foreach (var th in Things())
        {
            if (_near.ContainsKey(th.Key)) continue;
            _near[th.Key] = th.At;
            parts.Add(th.Text);
        }
        LogDebug($"[MapScreen] ({_px:F0}, {_py:F0}) = ({wx:F0}, {_y:F0}, {wz:F0}): {string.Join(" ", parts)}");
        return parts;
    }

    /// <summary>Everything the map shows within <paramref name="reach"/> of the cursor on this floor — not what lies under its
    /// fog (Joker and the player's own bookmarks always); <paramref name="square"/>: within it either way (the grid's square).</summary>
    private List<Thing> Things(float reach = NearCm, bool square = false)
    {
        var list = new List<Thing>();
        if (_pm == null) return list;
        var (wx, wz) = WorldAt(_px, _py);
        bool Near(float x, float z) => square ? MathF.Abs(x - wx) <= reach && MathF.Abs(z - wz) <= reach : Flat(x, z, wx, wz) <= reach;
        bool OnFloor(float y) => y >= _low && y < _high;
        if (_own && Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float jx, out float jy, out float jz) && OnFloor(jy) && Near(jx, jz))
            list.Add(new("you", ModWords.Get("nav.map.you_2", "You."), new(jx, jz)));
        var places = FieldNavigator.Places;
        var stairs = CorridorGuide.Stairs;
        foreach (var m in _pm.Marks ?? Array.Empty<PalaceMap.Icon>())
            if (m.Floor == _floor && Near(m.X, m.Z) && m.Shown && Shows(m.X, _y, m.Z) && !SaidOtherwise(m, places, stairs))
                list.Add(new($"mark {m.Type} {m.X:F0},{m.Z:F0}", NavNames.Say(m.Name) + ".", new(m.X, m.Z)));
        if (_placeless) return list;   // the field's own world places cannot be put on this drawing
        if (places.Major == _major && places.Minor == _minor)
            foreach (var p in places.Spots)
                if ((p.IsDoor || p.IsExit) && OnFloor(p.Y) && Near(p.X, p.Z) && Shows(p.X, p.Y, p.Z))
                    list.Add(new($"door {p.X:F0},{p.Z:F0}", DoorName(p) + ".", new(p.X, p.Z)));
        if (stairs.Major == _major && stairs.Minor == _minor)
            for (int i = 0; i < stairs.Spots.Length; i++)
                if (OnFloor(stairs.Spots[i].Y) && Near(stairs.Spots[i].X, stairs.Spots[i].Z) && Shows(stairs.Spots[i].X, stairs.Spots[i].Y, stairs.Spots[i].Z))
                    list.Add(new($"stairs {stairs.Spots[i].X:F0},{stairs.Spots[i].Z:F0}", stairs.Up[i] ? ModWords.Get("nav.map.stairs_up", "Stairs up.") : ModWords.Get("nav.map.stairs_down", "Stairs down."), new(stairs.Spots[i].X, stairs.Spots[i].Z)));
        // plain: what it stands by is said beside it ("Infiltration Spot. Bookmark, by Infiltration Spot.", live 2026-10-27)
        foreach (var b in CustomBookmarks.For(_major, _minor, _div))
            if (OnFloor(b.Y) && Near(b.X, b.Z)) list.Add(new("bookmark", ModWords.Get("nav.map.bookmark_2", "Bookmark."), new(b.X, b.Z)));
        return list;
    }

    /// <summary>A door, exit or stairs mark the scanner's own door, exit or stairs stands beside (within 4 m, its rule for door
    /// marks): said by that one alone — "Locked Door. Locked door to West Building 1F." was one door (review, 2026-10-27).</summary>
    private bool SaidOtherwise(PalaceMap.Icon m, FieldNavigator.PlaceSet places, CorridorGuide.StairSet stairs)
    {
        const float SameCm = 400f;
        if (m.Type is 10 or 11 or 24 or 25)
            return places.Major == _major && places.Minor == _minor
                   && places.Spots.Any(p => (p.IsDoor || p.IsExit) && p.Y >= _low && p.Y < _high && Flat(p.X, p.Z, m.X, m.Z) <= SameCm);
        if (m.Type is 29 or 30)
            return stairs.Major == _major && stairs.Minor == _minor
                   && stairs.Spots.Any(p => p.Y >= _low && p.Y < _high && Flat(p.X, p.Z, m.X, m.Z) <= SameCm);
        return false;
    }

    /// <summary>A door as the scanner says it: what the mod learned of it first ("Open door", "Locked door to Underground
    /// Prison", plain "Door to …" when not tried yet — DoorStates).</summary>
    private string DoorName(FieldNavigator.Place p)
    {
        string name = NavNames.Say(p.Name.Length > 0 ? p.Name : "Door");   // said in the game's language
        string named = GameLanguage.Code == "EN" ? char.ToLowerInvariant(name[0]) + name[1..] : name;   // lang: id
        return DoorStates.Of(_major, _minor, p.X, p.Z) switch
        {
            DoorStates.State.Passed => ModWords.Fill("nav.fn.open_door", "Open {s1}", ("s1", named)),
            DoorStates.State.Locked => ModWords.Fill("nav.fn.locked_door", "Locked {s1}", ("s1", named)),
            _ => name,
        };
    }

    private static float Flat(float ax, float az, float bx, float bz) => MathF.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

    /// <summary>A held key's steps queue their words (a mark two meters on must not cut the one just reached); a press speaks.</summary>
    private static void Say(List<string> parts, bool held)
    {
        if (parts.Count == 0) return;
        if (held) Speech.SayEventAsync(string.Join(" ", parts)); else Speech.SayAsync(string.Join(" ", parts));
    }

    // ── sounds (the G cursor's: a tick from where the cursor is, heard from Joker; the bump from the side it cannot go) ──

    /// <param name="wall">A grid square with no floor in it: its own sound.</param>
    private void Tick(bool wall = false)
    {
        if (SoundSettings.Gain(ModSound.MapCursor) <= 0f) return;
        float x, z;
        if (_mm != null ? !Field.TryGetDungeonPosition(out x, out _, out z) : !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out x, out _, out z)) return;
        var (wx, wz) = _mm != null ? (_mAt.X, _mAt.Y) : WorldAt(_px, _py);
        float dx = wx - x, dz = wz - z, dist = MathF.Sqrt(dx * dx + dz * dz);
        // the map is drawn north up: the sound turns with the map, not with the camera — north ahead
        float az = dist < 50f || !_own ? 0f : MathF.Atan2(dx, -dz) * 180f / MathF.PI;   // another sheet: no place against Joker
        float gain = MapCursor.TickGain * SoundSettings.Gain(ModSound.MapCursor) * MathF.Max(0.12f, 1f / (1f + dist / 700f));
        Play(wall ? _wall : _tick, gain, az, 0f, 1f);
    }

    private void Bump(Vector2 key)
    {
        if (SoundSettings.Gain(ModSound.Bump) <= 0f) return;
        Play(_bump, WallBump.Gain * SoundSettings.Gain(ModSound.Bump), MathF.Atan2(key.X, -key.Y) * 180f / MathF.PI, 0f, 1f);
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
