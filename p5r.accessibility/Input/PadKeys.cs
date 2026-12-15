using p5r.accessibility.Components;
using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Input;

/// <summary>
/// CONTROLLER SUPPORT — the mod's keys from a pad, by Haru's map (2026-10-26; plan <c>database\plans\2026-10-26-controller-
/// support.md</c>). A chord PRESSES the mod's own keyboard key inside the mod (<see cref="Hotkeys.Press"/>): the same bindings
/// fire with the same rules, so LT + X is the scanner's read in the field and "read here" in the map cursor, LT + the right
/// stick the camera (Shift + I J K L) in the field and a room's step in the cursor. Nothing is injected anywhere.
///
/// Outside battle the TRIGGERS hold a layer — LT (or both: Haru, "both tregers work like the lt, so if a player run while
/// holding the third eye the navagtion keys will work"): d-pad up / down = entries, left / right = categories, Y guide, X read,
/// B this room, L3 auto walk, RB the nearest Shadow (O: once its beacon, twice targeting), right stick the camera — A stays the GAME'S in the field (Haru, 2026-10-28: "free lt + A so we can
/// do the actions while we hold lt"); RT: A where am I (the Phan-Site poll when it is up), Y the date and time (from LT + A; Y is
/// the game's Menu, so RT is let go to open the menu while running), R3
/// the map cursor, d-pad down voice mode, up the last line, left / right the history, B the wall sounds, X STOP SPEAKING (the
/// pad's own: the keyboard's screen reader stops on Ctrl). LT + RT + Start = the mod menu (<see cref="MenuChord"/>). The
/// triggers still reach the game (the Third Eye, Dash); what a chord takes is hidden from the game by
/// <see cref="InputBlock"/> through <see cref="Take"/>, on the game's own read. In a menu with a mod panel offered the right
/// stick is I J K L; in the map cursor its steps (B closes it). In BATTLE the triggers, View and Start are the game's: the right
/// stick = I J K L (the battle panels), R3 click = whose turn (O), L3 click = the battle's goals (.; Haru, 2026-12-06), both clicks = F2.
/// BOTH TRIGGERS ARE LAYERS IN BATTLE (Haru, 2026-12-06): LT - the d-pad right, down, left, up = the party's 1 to 4, A = 5 (Futaba's SP),
/// X / B = ; / ' (the detail they say); RT - its speech chords, anywhere in the battle now (they were only while a dialogue was up, the
/// All-Out played or the results showed: Haru, 2026-10-28 / 11-04), and LB = Y (the member whose turn it is, described); LT + RT + Start the
/// mod menu, in battle too. The game never sees a trigger held: let go with no chord, it gets one press of it then (LT Order, RT Baton
/// Pass; <see cref="BattleTrigger"/>).
/// On the game's MAP SCREEN (MapScreen; plan 2026-10-27-map-grid): the right stick is the cursor's (taken from the game), Y its
/// zoom (Tab; the game zooms with Y too); the chords as in the G cursor (LT + A home, RT + A where, LT + X here, LT + L3 the
/// bookmark).
/// </summary>
internal static class PadKeys
{
    // XINPUT_GAMEPAD buttons
    private const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, StartButton = 0x0010, BackButton = 0x0020,
                         L3 = 0x0040, R3 = 0x0080, LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
    private const ushort DPad = Up | Down | Left | Right, Thumbs = L3 | R3;
    // what each layer takes from the game: only its own chords' buttons (review, 2026-10-26: RT is Dash — running, L3 stays the
    // game's, and the right stick its camera; Y, the game's Menu, is RT's date since 2026-10-28)
    // LT + A is a chord only in the map cursor and on the map screen (Home): in the field A is the game's, Joker's action
    private const ushort LtChords = DPad | B | X | Y | L3 | R3 | RB, RtChords = DPad | A | B | X | Y | R3 | L3 | LB | RB;   // LT + RB: the nearest Shadow (O)
    private const byte TriggerOn = 45, TriggerHold = 20;            // P4G's hysteresis
    private const int StickOn = 19660, StickOff = 11468;            // 0.6 / 0.35 of full
    private const int RepeatDelayMs = 400, RepeatEveryMs = 150;     // as the keyboard's

    private const int VkI = 0x49, VkJ = 0x4A, VkK = 0x4B, VkL = 0x4C, VkO = 0x4F, VkQuote = 0xDE;

    // Where the player is, for the hook (published by the thread; a frame or two stale at a change)
    private const int CtxOff = 0, CtxOutside = 1, CtxPanel = 2, CtxBattle = 3, CtxBattleTalk = 4;
    // DARTS (the player's aim or its Challenge Guide): RT is the game's AIM — RT's layer took the throw's button while it was held (Haru,
    // 2026-11-11: "the key for the game in controlor is Rt and when I hold it I can't hit with the controlor"); LT's layer stays (the target)
    private const int CtxDarts = 5;
    // a battle with a dialogue up: RT's speech chords (Haru, 2026-10-28: "in battle if speach on screen make the speach histroy
    // with rt … work as well because rt is free at that moment") — what they take while RT is held
    private const ushort RtTalkChords = DPad | X;
    // the triggers' battle layers (Haru, 2026-12-06): what each takes while it is held
    private const ushort BattleLtChords = DPad | A | X | B, BattleRtChords = RtTalkChords | LB, BothChords = StartButton | BackButton;
    private const int Vk1 = 0x31, VkSemicolon = 0xBA;
    private static int _context;

    // Each pad's trigger layer, decided on the game's read (the hiding and the chords agree on it)
    private static readonly int[] _lt = new int[4], _rt = new int[4];

    /// <summary>LT + RT + Start held: the mod menu's F1 (<see cref="ModMenu"/> reads it with F1).</summary>
    internal static volatile bool MenuChord;

    private static Thread? _thread;
    private static uint _usersLogged;

    internal static void Start()
    {
        if (_thread != null) return;
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PadKeys" };
        _thread.Start();
    }

    // ── on the game's pad read (InputBlock's XInputGetState hook): cheap, no allocation, no memory reads ──────────────────

    /// <summary>The REAL right trigger held on any pad the game reads (the game's Dash: the stick walk's run for a pad player). Only a pad read in
    /// the last half second: a pad gone with RT held kept every walk dashing (review, 2026-11-14).</summary>
    internal static bool RightTriggerHeld
    {
        get
        {
            uint users = InputBlock.PadsRead;
            for (int i = 0; i < 4; i++) if ((users & (1u << i)) != 0 && _rt[i] != 0) return true;
            return false;
        }
    }

    /// <summary>The triggers of pad <paramref name="user"/> as just read — every read, the mod menu and the map cursor too.</summary>
    internal static void Triggers(uint user, byte lt, byte rt)
    {
        _lt[user] = lt >= TriggerOn || (_lt[user] != 0 && lt >= TriggerHold) ? 1 : 0;
        _rt[user] = rt >= TriggerOn || (_rt[user] != 0 && rt >= TriggerHold) ? 1 : 0;
    }

    /// <summary>What the game must not see of pad <paramref name="user"/> now: buttons, and the right stick
    /// (<paramref name="stick"/>).</summary>
    internal static ushort Take(uint user, out bool stick)
    {
        stick = false;
        // the name screen's keyboard box: the whole pad is the letter picker's (NamePicker)
        if (Components.NamePicker.BoxOpen) { stick = true; return Components.NamePicker.OkLit ? (ushort)(0xFFFF & ~B) : (ushort)0xFFFF; }   // the box's lit OK: B is the game's Back
        if (Components.NamePicker.OkUp) return StartButton;   // on OK, Start confirms (the picker presses A for it)
        int ctx = Volatile.Read(ref _context);
        if (ctx is CtxBattle or CtxBattleTalk)
        {
            stick = true;
            bool lt = _lt[user] != 0, rt = _rt[user] != 0;
            // both triggers keep Start (Rush) and View (Showtime) from the game: LT + RT + Start opens the mod menu, in battle too
            return (ushort)(Thumbs | (lt ? BattleLtChords : 0) | (rt ? BattleRtChords : 0) | (lt && rt ? BothChords : 0));
        }
        if (ctx == CtxOff) return 0;
        bool l = _lt[user] != 0, r = _rt[user] != 0;
        // both triggers keep Start and Back from the game: LT + RT + Start opens the mod menu (review, 2026-11-11)
        if (ctx == CtxDarts) { stick = l; return l ? (ushort)(LtChords | (r ? StartButton | BackButton : 0)) : (ushort)0; }
        if (l) { stick = true; return (ushort)(LtChords | (Hotkeys.MapMode ? A : 0) | (r ? StartButton | BackButton : 0)); }   // LT, or both: LT's layer
        stick = ctx == CtxPanel;                                // RT's layer has no stick: running keeps the game's camera
        return r ? RtChords : (ushort)0;
    }

    // THE TRIGGERS in BATTLE: hidden from the game while held; let go with no chord of a layer, the game gets one press of it (LT Order,
    // RT Baton Pass). Index = user * 2 + (0 LT, 1 RT).
    private const int TapMs = 100;
    private static readonly bool[] _trBattle = new bool[8], _trWas = new bool[8], _trChorded = new bool[8];
    private static readonly long[] _trTapUntil = new long[8];

    /// <summary>On the game's read of pad <paramref name="user"/> (after <see cref="Triggers"/>; the game reads XInput from its one main thread, so
    /// these arrays have one writer): in a battle the triggers the game sees
    /// (<paramref name="triggers"/> = the state's LT byte, RT the next) - 0 while held or resting, full for <see cref="TapMs"/> after a
    /// release that pressed no chord of either layer. A trigger already held as the battle begins (the Third Eye, Dash) gives no press
    /// when let go.</summary>
    internal static unsafe void BattleTrigger(uint user, ushort raw, byte* triggers)
    {
        bool battle = Volatile.Read(ref _context) is CtxBattle or CtxBattleTalk;
        bool lt = _lt[user] != 0, rt = _rt[user] != 0;
        // a chord of either layer: neither trigger held now gives a press when let go
        bool chord = lt && (raw & BattleLtChords) != 0 || rt && (raw & BattleRtChords) != 0 || lt && rt && (raw & BothChords) != 0;
        long now = Environment.TickCount64;
        for (int t = 0; t < 2; t++)
        {
            int i = (int)user * 2 + t;
            bool held = t == 0 ? lt : rt;
            if (!battle)
            {
                (_trBattle[i], _trWas[i], _trChorded[i], _trTapUntil[i]) = (false, held, false, 0);
                continue;
            }
            if (!_trBattle[i]) (_trBattle[i], _trChorded[i]) = (true, held);   // held from before the battle: no press on its release
            if (held && chord) _trChorded[i] = true;
            if (_trWas[i] && !held)
            {
                if (!_trChorded[i]) _trTapUntil[i] = now + TapMs;
                _trChorded[i] = false;
            }
            _trWas[i] = held;
            triggers[t] = now < _trTapUntil[i] ? (byte)255 : (byte)0;
        }
    }

    // ── the chords ───────────────────────────────────────────────────────────────────────────────────────────────────────

    private static void Poll()
    {
        ushort was = 0;
        int dir = -1;                    // the right stick's direction held (0 up, 1 down, 2 left, 3 right), -1 none
        long dirRepeatAt = long.MaxValue;
        (int vk, bool shift)? dirKey = null;
        bool thumbChord = false;
        while (true)
        {
            Thread.Sleep(10);
            try
            {
                if (!GameHasFocus() || !InputBlock.TryGetPad(out ushort buttons, out int rx, out int ry, out uint users))
                {
                    MenuChord = false;
                    Volatile.Write(ref _context, CtxOff);
                    was = 0; dir = -1; dirKey = null; thumbChord = false;
                    continue;
                }
                if (users != _usersLogged) { _usersLogged = users; LogDebug($"[PadKeys] pads read by the game: users 0x{users:X}"); }
                bool battle = BattleState.InBattle;
                bool l = false, r = false;
                for (int u = 0; u < 4; u++)
                    if ((users & (1u << u)) != 0) { l |= _lt[u] != 0; r |= _rt[u] != 0; }
                // the game's map screen with the cursor on it: the right stick is the cursor's, not the game's (as a panel's)
                // RT is free in a battle while a dialogue is up, the All-Out plays (its brawl and finish) and on the result pages:
                // its speech chords work there (Haru, 2026-10-28 and 2026-11-04)
                bool talk = battle && (DialogueReader.DialogueOnScreen || Components.Battle.BattleHoldUp.AllOutPlaying
                    || Components.Battle.BattleResults.Up);
                int ctx = ModMenu.IsOpen ? CtxOff : battle ? (talk ? CtxBattleTalk : CtxBattle)
                    : Components.Darts.Active ? CtxDarts
                    : MapScreen.IsOpen || !Hotkeys.MapMode && !Field.CouldMove && MenuPanel.Offered ? CtxPanel : CtxOutside;
                Volatile.Write(ref _context, ctx);
                MenuChord = l && r && (buttons & StartButton) != 0;   // in battle too (Haru, 2026-12-06)

                ushort pressed = (ushort)(buttons & ~was);
                ushort released = (ushort)(was & ~buttons);
                was = buttons;
                // the mod menu reads the pad itself: no chord acts under it (RT + A's poll and RT + X's silence did — review)
                if (ModMenu.IsOpen) { dir = Direction(rx, ry, dir); dirKey = null; thumbChord = false; continue; }

                if (battle)
                {
                    Battle(buttons, pressed, released, ref thumbChord);
                    if (l && pressed != 0) BattleLayer(pressed);
                    else if (r && pressed != 0) Speaking(pressed);   // anywhere in the battle (Haru, 2026-12-06)
                    // Y: the member whose turn it is, as in the field - RT's own button, also with LT held (review 25: it was hidden from neither)
                    if (r && (pressed & LB) != 0) Key(Components.Describe.DescribeKeys.VkY);
                }
                else if (pressed != 0) Buttons(pressed, l, r && ctx != CtxDarts);   // in darts RT is the game's aim

                // the right stick: a direction is one press (a binding that repeats repeats while it is held)
                int now = Direction(rx, ry, dir);
                if (now != dir)
                {
                    dir = now;
                    dirKey = now < 0 ? null : StickKey(now, battle, l, r, ctx);
                    dirRepeatAt = dirKey is { } k && Hotkeys.Press(k.vk, k.shift, ctrl: false)
                        ? Environment.TickCount64 + RepeatDelayMs : long.MaxValue;
                }
                else if (dirKey is { } k && Environment.TickCount64 >= dirRepeatAt)
                {
                    Hotkeys.Press(k.vk, k.shift, ctrl: false);
                    dirRepeatAt = Environment.TickCount64 + RepeatEveryMs;
                }
            }
            catch (Exception ex)
            {
                LogError($"[PadKeys] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>Outside battle: the LT layer (both triggers too), the RT layer, and the map cursor's B.</summary>
    private static void Buttons(ushort pressed, bool l, bool r)
    {
        if (l)
        {
            if ((pressed & Up) != 0) Key(Hotkeys.VkLeftBracket);           // the previous entry
            if ((pressed & Down) != 0) Key(Hotkeys.VkRightBracket);        // the next entry
            if ((pressed & Left) != 0) Key(Hotkeys.VkMinus);               // the previous category
            if ((pressed & Right) != 0) Key(Hotkeys.VkEquals);             // the next category
            if ((pressed & Y) != 0) Key(Hotkeys.VkP);                      // the guide beacon
            if ((pressed & X) != 0) Key(Hotkeys.VkBackslash);              // the selected entry and its way
            // with the map cursor or the map screen open, Home: back to you (Haru, 2026-10-26: "yeah do that"); the field's A is the game's
            if ((pressed & A) != 0 && Hotkeys.MapMode) Key(Hotkeys.VkHome);
            if ((pressed & B) != 0) Key(Hotkeys.VkSlash);                  // this room
            if ((pressed & L3) != 0) Key(Hotkeys.VkBackspace);             // auto walk
            if ((pressed & R3) != 0) Key(Hotkeys.VkU);                     // where next
            if ((pressed & RB) != 0) Key(VkO);                             // the nearest Shadow: once its beacon, twice targeting (Haru, 2026-11-25)
        }
        else if (r)
        {
            if ((pressed & A) != 0)
            {
                // where am I — or the Phan-Site poll while it is drawn (Shift + comma's rule); the cursor's own "where" in its mode
                if (!Hotkeys.MapMode && PhanSitePoll.OnScreen) PhanSitePoll.Read();
                else Key(Hotkeys.VkComma);
            }
            if ((pressed & Y) != 0) Key(Hotkeys.VkPeriod);                 // the date, the time of day and the weather
            if ((pressed & R3) != 0) Key(Hotkeys.VkG);                     // the map cursor
            if ((pressed & L3) != 0) Key(Hotkeys.VkF2);                    // the screen's keys (KeyHelp; Haru, 2026-11-25: "rt + l3")
            if ((pressed & B) != 0) Key(Hotkeys.VkPeriod, shift: true);    // the wall sounds
            // the describe keys (Haru, 2026-11-27, swapped the same day): RT + LB = Y, what is in front of you (the person talking, the
            // selected Shadow, the place; in battle the member whose turn it is), RT + RB = Ctrl + Y, the place; RB is the game's Map - let
            // go of RT to open it, as Y / Menu
            if ((pressed & LB) != 0) Key(Components.Describe.DescribeKeys.VkY);
            if ((pressed & RB) != 0) Key(Components.Describe.DescribeKeys.VkY, ctrl: true);
            Speaking(pressed);
        }
        else if (Hotkeys.MapMode)
        {
            if ((pressed & B) != 0) Key(Hotkeys.VkEscape);   // closes the map cursor
            // the map screen's zoom: Y is the game's own map zoom ("Menu + Map Zoom"), as Tab — the game still gets it
            if (MapScreen.IsOpen && (pressed & Y) != 0) Key(Hotkeys.VkTab);
        }
    }

    /// <summary>RT's speech chords — outside battle, and in a battle while a dialogue is up: d-pad down voice mode, up the last
    /// line, left / right the history, X stop speaking.</summary>
    private static void Speaking(ushort pressed)
    {
        if ((pressed & Down) != 0) Key(Hotkeys.VkSlash, shift: true);  // voice mode
        if ((pressed & Up) != 0) Key(Hotkeys.VkP, ctrl: true);         // the last line again
        if ((pressed & Left) != 0) Key(Hotkeys.VkLeftBracket, ctrl: true);   // older in the history
        if ((pressed & Right) != 0) Key(Hotkeys.VkRightBracket, ctrl: true); // newer
        if ((pressed & X) != 0) Speech.Silence();                      // stop speaking
    }

    /// <summary>LT's battle layer: the d-pad right, down, left, up = the party's 1 to 4, A = 5, X / B = ; / ' (the detail).</summary>
    private static void BattleLayer(ushort pressed)
    {
        if ((pressed & Right) != 0) Key(Vk1);
        if ((pressed & Down) != 0) Key(Vk1 + 1);
        if ((pressed & Left) != 0) Key(Vk1 + 2);
        if ((pressed & Up) != 0) Key(Vk1 + 3);
        if ((pressed & A) != 0) Key(Vk1 + 4);
        if ((pressed & X) != 0) Key(VkSemicolon);
        if ((pressed & B) != 0) Key(VkQuote);
    }

    /// <summary>In battle: R3 = whose turn, L3 = the battle's goals (.) — each on its release, unless both were down: then F2 once.</summary>
    private static void Battle(ushort buttons, ushort pressed, ushort released, ref bool thumbChord)
    {
        if ((buttons & Thumbs) == Thumbs && (pressed & Thumbs) != 0) { thumbChord = true; Key(Hotkeys.VkF2); }
        if (!thumbChord)
        {
            if ((released & R3) != 0) Key(VkO);
            if ((released & L3) != 0) Key(Hotkeys.VkPeriod);   // the goals (Haru, 2026-12-06: "for left controller click let it read the goals")
        }
        if ((buttons & Thumbs) == 0) thumbChord = false;
    }

    /// <summary>The key a right-stick direction presses: Shift + I J K L with LT outside battle (the camera; the cursor's room
    /// steps), plain I J K L in the map cursor, a menu's panel and battle; none in the field without LT.</summary>
    private static (int vk, bool shift)? StickKey(int dir, bool battle, bool l, bool r, int ctx)
    {
        int vk = dir switch { 0 => VkI, 1 => VkK, 2 => VkJ, _ => VkL };
        if (battle) return (vk, false);
        // DARTS (the player's aim or guide): up / down the info rows, with RT's aim held too; left / right are the game's turn of
        // the oval, the game's alone (Haru, 2026-11-11: "IJKL / right steck to read the info")
        if (ctx == CtxDarts && !l) return dir <= 1 ? (vk, false) : null;
        if (l) return (vk, true);
        if (r) return null;
        return Hotkeys.MapMode || !Field.CouldMove ? (vk, false) : null;
    }

    /// <summary>The stick's direction with hysteresis: a held one stays until the stick is back under <see cref="StickOff"/>.</summary>
    private static int Direction(int rx, int ry, int held)
    {
        int ax = Math.Abs(rx), ay = Math.Abs(ry);
        if (held >= 0 && Math.Max(ax, ay) >= StickOff) return held;
        if (Math.Max(ax, ay) < StickOn) return -1;
        return ay >= ax ? (ry > 0 ? 0 : 1) : (rx < 0 ? 2 : 3);
    }

    private static void Key(int vk, bool shift = false, bool ctrl = false) => Hotkeys.Press(vk, shift, ctrl);
}
