using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Input;

/// <summary>
/// Keeps the GAME blind while the mod menu is open: it sees no key and no pad button, so nothing moves
/// underneath (Haru, 2026-09-27). The mod itself keeps reading the keyboard with GetAsyncKeyState, which
/// these hooks do not touch, and reads the pad through <see cref="PadButtons"/>.
///
/// P5R's input, from its import table: the keyboard through DirectInput 8 (<c>DirectInput8Create</c>, no
/// raw input, no GetAsyncKeyState), pads through <c>xinput1_4</c> ordinal 2 = XInputGetState (Haru plays
/// an Xbox pad with Steam Input off). So two hooks, both on the system DLLs' own functions:
///   - IDirectInputDevice8::GetDeviceState (vtable slot 9), found the P4G way: a throwaway keyboard
///     device of our own gives the SHARED vtable, no race with the game. Only 256-byte reads (the
///     keyboard's DIK table) are touched. (GetDeviceData, buffered input, was watched on the first
///     build: never called from boot to the field and the camp menu — RE_FINDINGS §52 — so not hooked.)
///   - XInputGetState: the real buttons are copied out for the menu, then the whole pad (buttons,
///     triggers, sticks) is zeroed for the game.
///
/// ⚠ P4G's lesson: a key still held when the menu CLOSES must stay hidden until it is released — the
/// tail of the closing Escape once closed the game's pause menu underneath. So on the game's first read
/// after closing, everything down is marked hidden, and each stays hidden until it is let go. Marking
/// at that first read (not on the menu's thread) also covers a press the game has not read yet.
/// </summary>
internal static unsafe class InputBlock
{
    /// <summary>True while the mod menu or the map cursor is open (<see cref="_owners"/>).</summary>
    private static volatile bool _blocking;
    /// <summary>Who blocks: <see cref="Menu"/>, <see cref="MapCursor"/> (bits). The game sees its keys again only when both let go.</summary>
    private static int _owners;
    internal const int Menu = 1, MapCursor = 2, Wizard = 4, AutoWalk = 8, AutoDrive = 16;

    private static long _playerMovedAt;
    private static volatile int[]? _moveDiks;
    /// <summary>When the player last moved by their own hand (a movement key newly down, the real left stick newly past its dead zone)
    /// while a walk or a drive held the input — Environment.TickCount64, 0 = never (<see cref="PlayerMove"/>). The walk ends on a newer one.</summary>
    internal static long PlayerMovedAt => Volatile.Read(ref _playerMovedAt);
    /// <summary>The game's movement keys as DirectInput codes, every key bound to the four move actions (set as a walk or drive starts).</summary>
    internal static void SetMoveKeys(int[] diks) => _moveDiks = diks;
    private static int _closing;                 // 1 = the keyboard's next read marks what is down
    private static int _padClosing;              // bit per pad user: its next read marks what is down
    private static long _walkBlockedAt;          // when a walk or a drive took the input (Environment.TickCount64)
    private static int _movesBack;               // 1 = the closing read gives the movement keys and Shift back (PlayerMove.GivenBack)
    private static readonly bool[] _stickArmed = new bool[4];   // per pad: the left stick has rested since its last push (PlayerMove.StickMove)

    private static readonly bool[] _keyHidden = new bool[256];
    private const int DikLeftShift = 0x2A, DikRightShift = 0x36;
    private static readonly int[] CameraDiks = { 0x17, 0x24, 0x25, 0x26 };   // DIK_I, DIK_J, DIK_K, DIK_L
    private static int _keysHidden;              // how many entries of _keyHidden are set
    private static readonly ushort[] _padHidden = new ushort[4];
    private static readonly ushort[] _padRaw = new ushort[4];
    private static readonly long[] _padSeenAt = new long[4];
    private static readonly int[] _padRx = new int[4], _padRy = new int[4];   // the REAL right stick (PadKeys)
    private static readonly bool[] _stickHidden = new bool[4];                 // the right stick kept from the game until centred
    private const int StickCentre = 8000;
    private const int LeftDeadZone = 7849, RightDeadZone = 8689, TriggerThreshold = 30;   // XInput's own (XINPUT_GAMEPAD_*)
    private static long _padUsedAt, _keysUsedAt;
    private static readonly ulong[] _lastKeyWords = new ulong[32];   // the keyboard's last read (down bits), the game's thread
    private static readonly ushort[] _padLastButtons = new ushort[4];
    private static readonly int[] _padLastOut = new int[4];           // triggers / sticks past their dead zones at the last read

    /// <summary>When the player last used the PAD (a button, a stick past its dead zone, a trigger) and the KEYBOARD (any key the
    /// game read), Environment.TickCount64; 0 = not yet — for <see cref="Native.KeyBindings.PadInUse"/>.</summary>
    internal static long PadUsedAt => Volatile.Read(ref _padUsedAt);
    internal static long KeysUsedAt => Volatile.Read(ref _keysUsedAt);

    // when each key (DirectInput code) and each pad button (XINPUT_GAMEPAD's bit) last went DOWN, as the game read it: which key a change
    // followed (the dialogue's Auto: said only after the game's own Auto key - Haru, 2026-11-24: "we want to read it when the player change it")
    private static readonly long[] _keyDownAt = new long[256];
    private static readonly long[] _padButtonAt = new long[16];

    /// <summary>When the key <paramref name="dik"/> last went down as the game read it (Environment.TickCount64; 0 = not since the start).</summary>
    internal static long KeyDownAt(int dik) => (uint)dik < 256 ? Volatile.Read(ref _keyDownAt[dik]) : 0;

    /// <summary>When any of the pad buttons in <paramref name="xinputMask"/> last went down, on any pad (0 = none since the start).</summary>
    internal static long PadDownAt(ushort xinputMask)
    {
        long last = 0;
        for (int b = 0; b < 16; b++)
            if ((xinputMask & (1 << b)) != 0) last = Math.Max(last, Volatile.Read(ref _padButtonAt[b]));
        return last;
    }

    /// <summary>Set around the mod's OWN XInputGetState calls (<see cref="PadState"/>): they pass the hook untouched.</summary>
    [ThreadStatic] internal static bool ModRead;

    internal static void Block(int owner)
    {
        lock (_ownerLock)
        {
            if ((owner & (AutoWalk | AutoDrive)) != 0 && (_owners & (AutoWalk | AutoDrive)) == 0) _walkBlockedAt = Environment.TickCount64;
            _owners |= owner;
            _blocking = true;
            Interlocked.Exchange(ref _movesBack, 0);
        }
    }

    internal static void Release(int owner)
    {
        lock (_ownerLock)
        {
            if ((_owners & owner) == 0) return;
            _owners &= ~owner;
            if (_owners != 0) return;
            // a walk or a drive the player's own move ended (PlayerMovedAt is written only while one holds the input): the keys they move with
            // reach the game at the closing read, not after a second press (the review, 2026-11-14)
            if ((owner & (AutoWalk | AutoDrive)) != 0 && Volatile.Read(ref _playerMovedAt) >= _walkBlockedAt)
                Interlocked.Exchange(ref _movesBack, 1);
            Interlocked.Exchange(ref _closing, 1);
            Interlocked.Exchange(ref _padClosing, 0xF);
            _blocking = false;
        }
    }
    private static readonly object _ownerLock = new();

    /// <summary>Someone besides <paramref name="owner"/> holds the block (the mod menu, the map cursor, the wizard): the auto drive's push
    /// would reach the game under that screen — the hooks feed whenever the input is blocked (review, 2026-11-10).</summary>
    internal static bool HeldByOthers(int owner) => (Volatile.Read(ref _owners) & ~owner) != 0;

    // Single keys taken from the game while a screen of the mod's works over a screen of the game's — the map screen's cursor
    // (MapScreen): I J K L and its own keys are the mod's, the game keeps the rest (its list, confirm, close). Each key taken
    // stays hidden until it is let go, as the closing keys do. Replaced whole (null = none), read on the game's thread.
    private static volatile int[]? _takenDiks;

    /// <summary>Hide these DirectInput keys from the game (null = give them back; a key still held stays hidden until let go).</summary>
    internal static void TakeKeys(int[]? diks) => _takenDiks = diks;

    private static long _padPressedAt;

    /// <summary>When the game's own read of the pad first saw a button newly pressed (Environment.TickCount64; 0 = never): the moment of the
    /// press itself, not when a poll noticed it - PadSilence's floor (review, 2026-11-28: a poll 50 ms late dropped the press's own answer).</summary>
    internal static long PadPressedAt => Volatile.Read(ref _padPressedAt);

    /// <summary>The pad's REAL buttons (every connected pad together), as the game last read them —
    /// XINPUT_GAMEPAD bits. 0 when the game has not read a pad for half a second.</summary>
    internal static ushort PadButtons
    {
        get
        {
            long now = Environment.TickCount64;
            int b = 0;
            for (int i = 0; i < 4; i++)
                if (now - Volatile.Read(ref _padSeenAt[i]) < 500) b |= Volatile.Read(ref _padRaw[i]);
            return (ushort)b;
        }
    }

    /// <summary>The game read a connected pad in the last half second (a real XInput one or <see cref="PadBridge"/>'s): the auto drive's
    /// stick goes in as that pad's (<see cref="StickFeed"/>), else as the movement keys.</summary>
    internal static bool PadPolled
    {
        get
        {
            long now = Environment.TickCount64;
            for (int i = 0; i < 4; i++)
                if (now - Volatile.Read(ref _padSeenAt[i]) < 500) return true;
            return false;
        }
    }

    internal const ushort PadUp = 0x0001, PadDown = 0x0002, PadLeft = 0x0004, PadRight = 0x0008, PadA = 0x1000, PadB = 0x2000;

    /// <summary>The pads the game read in the last half second, together: their REAL buttons, the right stick pushed furthest
    /// (−32767…32767, up positive) and which users they are (bits) — for <see cref="PadKeys"/>. False when none.</summary>
    /// <summary>The pads the game has read in the last half second (bit per XInput user), as <see cref="TryGetPad"/> counts them.</summary>
    internal static uint PadsRead
    {
        get
        {
            uint users = 0;
            long now = Environment.TickCount64;
            for (int i = 0; i < 4; i++) if (now - Volatile.Read(ref _padSeenAt[i]) < 500) users |= 1u << i;
            return users;
        }
    }

    internal static bool TryGetPad(out ushort buttons, out int rx, out int ry, out uint users)
    {
        buttons = 0; rx = ry = 0; users = 0;
        long now = Environment.TickCount64;
        for (int i = 0; i < 4; i++)
        {
            if (now - Volatile.Read(ref _padSeenAt[i]) >= 500) continue;
            users |= 1u << i;
            buttons |= Volatile.Read(ref _padRaw[i]);
            int x = Volatile.Read(ref _padRx[i]), y = Volatile.Read(ref _padRy[i]);
            if (Math.Max(Math.Abs(x), Math.Abs(y)) > Math.Max(Math.Abs(rx), Math.Abs(ry))) (rx, ry) = (x, y);
        }
        return users != 0;
    }

    // ── keyboard: DirectInput ────────────────────────────────────────────────────────────

    [Function(CallingConventions.Microsoft)]
    private delegate int GetDeviceStateFn(nint self, uint cbData, nint lpvData);
    [Function(CallingConventions.Microsoft)]
    private delegate uint XInputGetStateFn(uint userIndex, nint state);

    private sealed class StateHook
    {
        public IHook<GetDeviceStateFn>? Hook;
        public GetDeviceStateFn? Detour;
    }

    private static readonly int[] EnterDiks = { 0x1C, 0x9C };   // Enter, the keypad's Enter
    private static long _tapUntil;
    private static int _tapButtons;

    private static long _keyTapUntil;
    private static int _keyTapDik;

    /// <summary>The game sees the DirectInput key <paramref name="dik"/> down for 120 ms: one press (NamePicker: the screen's OK after the second
    /// finish, Enter with a keyboard).</summary>
    internal static void TapKey(int dik)
    {
        Volatile.Write(ref _keyTapDik, dik);
        Volatile.Write(ref _keyTapUntil, Environment.TickCount64 + 120);
    }

    /// <summary>On the game's keyboard read, after the filter: the tapped key (TapKey), whatever the filter hid.</summary>
    private static void KeyTap(byte* data)
    {
        if (Environment.TickCount64 < Volatile.Read(ref _keyTapUntil) && Volatile.Read(ref _keyTapDik) is int dik and > 0 and < 256) data[dik] = 0x80;
    }

    /// <summary>The game sees <paramref name="buttons"/> held on the pad for 120 ms: one press (NamePicker's Start on OK = the game's A).</summary>
    internal static void TapPad(ushort buttons)
    {
        Volatile.Write(ref _tapButtons, buttons);
        Volatile.Write(ref _tapUntil, Environment.TickCount64 + 120);
    }

    // Rooted here for the life of the process: a collected delegate under a live hook kills the game.
    private static readonly List<object> _roots = new();
    private static IHook<XInputGetStateFn>? _xinputHook;
    private static XInputGetStateFn? _xinputDetour;

    private static readonly Guid IID_IDirectInput8W = new("BF798031-483A-4DA2-AA99-5D64ED369700");
    private static readonly Guid IID_IDirectInput8A = new("BF798030-483A-4DA2-AA99-5D64ED369700");
    private static readonly Guid GUID_SysKeyboard = new("6F1D2B61-D5A0-11CF-BFC7-444553540000");

    [DllImport("dinput8.dll")] private static extern int DirectInput8Create(nint hinst, uint version, in Guid riid, out nint ppvOut, nint punkOuter);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadLibrary(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern nint GetProcAddress(nint module, string name);

    internal static void Install(IReloadedHooks hooks)
    {
        try { InstallKeyboard(hooks); }
        catch (Exception ex) { LogError($"[InputBlock] keyboard hook FAILED: {ex.GetType().Name}: {ex.Message}"); }
        try { InstallPad(hooks); }
        catch (Exception ex) { LogError($"[InputBlock] pad hook FAILED: {ex.GetType().Name}: {ex.Message}"); }
    }

    private static void InstallKeyboard(IReloadedHooks hooks)
    {
        var states = new HashSet<nint>();
        nint hinst = GetModuleHandle(null);
        foreach (var iid in new[] { IID_IDirectInput8W, IID_IDirectInput8A })
        {
            if (DirectInput8Create(hinst, 0x0800, iid, out nint di, 0) != 0 || di == 0) continue;
            nint diVtbl = *(nint*)di;
            var createDevice = (delegate* unmanaged<nint, Guid*, nint*, nint, int>)(*(nint*)(diVtbl + 3 * 8));
            var releaseDi = (delegate* unmanaged<nint, uint>)(*(nint*)(diVtbl + 2 * 8));
            Guid kbd = GUID_SysKeyboard;
            nint dev;
            if (createDevice(di, &kbd, &dev, 0) == 0 && dev != 0)
            {
                nint devVtbl = *(nint*)dev;
                states.Add(*(nint*)(devVtbl + 9 * 8));    // GetDeviceState
                ((delegate* unmanaged<nint, uint>)(*(nint*)(devVtbl + 2 * 8)))(dev);
            }
            releaseDi(di);
        }

        foreach (nint a in states)
        {
            var h = new StateHook();
            h.Detour = (self, cb, data) =>
            {
                int hr = h.Hook!.OriginalFunction(self, cb, data);
                if (hr == 0 && cb == 256 && data != 0) { FilterKeyboard((byte*)data); KeyTap((byte*)data); }
                // the auto drive's keys with the keyboard not acquired (the window behind another, as the background tests run it): the
                // read answered with the fed keys alone. A player's drive ends as the game loses focus, so this lasts a tick at most.
                else if (cb == 256 && data != 0 && _blocking && StickFeed.On && !StickFeed.UsePad)
                {
                    new Span<byte>((void*)data, 256).Clear();
                    StickFeed.IntoKeys((byte*)data);
                    hr = 0;
                }
                return hr;
            };
            h.Hook = hooks.CreateHook(h.Detour, a);   // set BEFORE it goes live: the detour reads h.Hook (full review)
            h.Hook.Activate();
            _roots.Add(h);
        }
        Log($"[InputBlock] DirectInput GetDeviceState hooks: {states.Count}");
    }

    /// <summary>The game's keyboard read (DIK-indexed bytes, 0x80 = down), on the game's own thread.</summary>
    private static void FilterKeyboard(byte* data)
    {
        // a key NEWLY down marks the keyboard as used (a key held — walking — refreshed it every frame and kept the pad's words off:
        // the 2026-10-26 review's minors 3 / 4)
        ulong* words = (ulong*)data;
        bool pressed = false;
        // the player's OWN move while a walk or drive holds the input: theirs again (PlayerMove; Haru, 2026-11-12). From the real keys,
        // before the read below takes them as the last ones
        if ((Volatile.Read(ref _owners) & (AutoWalk | AutoDrive)) != 0 && _moveDiks is { } moves
            && PlayerMove.KeyMove(new ReadOnlySpan<ulong>(words, 32), _lastKeyWords, moves))
            Volatile.Write(ref _playerMovedAt, Environment.TickCount64);
        for (int i = 0; i < 32; i++)
        {
            ulong down = words[i] & 0x8080808080808080UL;
            ulong fresh = down & ~_lastKeyWords[i];
            if (fresh != 0)
            {
                pressed = true;
                long now = Environment.TickCount64;
                for (int b = 0; b < 8; b++)
                    if ((fresh & (0x80UL << (b * 8))) != 0) Volatile.Write(ref _keyDownAt[i * 8 + b], now);
            }
            _lastKeyWords[i] = down;
        }
        if (pressed) Volatile.Write(ref _keysUsedAt, Environment.TickCount64);
        if (_blocking)
        {
            for (int i = 0; i < 256; i++)
                if ((data[i] & 0x80) != 0) { data[i] = 0; if (!_keyHidden[i]) { _keyHidden[i] = true; _keysHidden++; } }
            // the auto drive's push as the movement keys (a keyboard player's): written after the player's own were hidden, and never
            // counted as the player's (_keysUsedAt was taken from the real keys above)
            StickFeed.IntoKeys(data);
            return;
        }
        if (Interlocked.Exchange(ref _closing, 0) == 1)
        {
            // the player's own move ended the walk: the movement keys and Shift they hold are theirs at once (PlayerMove.GivenBack)
            int[]? back = Interlocked.Exchange(ref _movesBack, 0) == 1 ? _moveDiks : null;
            for (int i = 0; i < 256; i++)
            {
                if ((data[i] & 0x80) == 0) continue;
                if (back != null && PlayerMove.GivenBack(i, back)) { if (_keyHidden[i]) { _keyHidden[i] = false; _keysHidden--; } }
                else if (!_keyHidden[i]) { _keyHidden[i] = true; _keysHidden++; }
            }
        }
        // the name screen's box: Enter reaches the game only as the typed carriage return (WM_CHAR, the window's own), which closes the box
        // straight to OK - the key read here closed it onto the name field, one silent press more (Haru, 2026-12-06: "the cursor is in the name
        // field, when I press again it'll move but the mod won't say anything"). Each until let go, as the other hidden keys
        if (Components.NamePicker.BoxOpen)
            foreach (int dik in EnterDiks)
                if ((data[dik] & 0x80) != 0 && !_keyHidden[dik]) { _keyHidden[dik] = true; _keysHidden++; }
        // Shift + I / J / K / L are the MOD's camera keys (Haru, 2026-10-18): the game must not turn or tilt the camera under
        // the mod's turn, so with Shift down those keys are hidden — each until it is let go, like the menu's closing keys.
        // Only while Joker can move, where those keys act: darts aims with J / L while Shift is held (2026-10-21).
        if (Native.Field.CouldMove && ((data[DikLeftShift] & 0x80) != 0 || (data[DikRightShift] & 0x80) != 0))
            foreach (int k in CameraDiks)
                if ((data[k] & 0x80) != 0 && !_keyHidden[k]) { _keyHidden[k] = true; _keysHidden++; }
        if (_takenDiks is { } taken)
            foreach (int k in taken)
                if ((uint)k < 256 && (data[k] & 0x80) != 0 && !_keyHidden[k]) { _keyHidden[k] = true; _keysHidden++; }
        if (_keysHidden == 0) return;
        for (int i = 0; i < 256; i++)
        {
            if (!_keyHidden[i]) continue;
            if ((data[i] & 0x80) != 0) data[i] = 0;
            else { _keyHidden[i] = false; _keysHidden--; }
        }
    }

    // ── pad: XInput ──────────────────────────────────────────────────────────────────────

    private static void InstallPad(IReloadedHooks hooks)
    {
        nint dll = GetModuleHandle("xinput1_4.dll");
        if (dll == 0) dll = LoadLibrary("xinput1_4.dll");
        nint fn = dll == 0 ? 0 : GetProcAddress(dll, "XInputGetState");
        if (fn == 0) { LogError("[InputBlock] XInputGetState not found"); return; }
        _xinputDetour = XInputDetour;
        _xinputHook = hooks.CreateHook(_xinputDetour, fn);   // set BEFORE it goes live: the detour reads it (full review)
        _xinputHook.Activate();
        // the pad presented to a keyboard player (VirtualPad: the stick walk's stick), from the game's first look at its pads
        Log($"[InputBlock] XInputGetState hook @ 0x{fn:X}; a pad is presented on any read that finds none at user 0 (VirtualPad)");
        PadBridge.Start();
    }

    // XINPUT_STATE: u32 packet number, then XINPUT_GAMEPAD { u16 buttons; u8 lt, rt; s16 lx, ly, rx, ry }.
    private static uint XInputDetour(uint user, nint state)
    {
        uint result = _xinputHook!.OriginalFunction(user, state);
        // a pad that is not XInput answers as user 0: from here on it is one more pad, for the game, the chords and the blocks alike
        bool presented = false;
        if (PadBridge.TryAnswer(user, result, state)) result = 0;
        // no pad at all: the one the mod presents, idle but for the walk's / drive's stick (VirtualPad). Never to the mod's OWN reads:
        // PadBridge's look for a real XInput pad would find this one and stop serving a PlayStation pad
        else if (!ModRead && VirtualPad.TryAnswer(user, result, state, PadBridge.Serving)) { result = 0; presented = true; }
        if (result != 0 || state == 0 || user >= 4 || ModRead) return result;

        ushort* buttons = (ushort*)(state + 4);
        short* rightStick = (short*)(state + 12);          // rx, ry
        ushort raw = *buttons;
        if ((raw & ~Volatile.Read(ref _padRaw[user])) != 0) Volatile.Write(ref _padPressedAt, Environment.TickCount64);   // a new press, as the game reads it
        Volatile.Write(ref _padRaw[user], raw);
        Volatile.Write(ref _padRx[user], rightStick[0]);
        Volatile.Write(ref _padRy[user], rightStick[1]);
        Volatile.Write(ref _padSeenAt[user], Environment.TickCount64);
        byte lt = *(byte*)(state + 6), rt = *(byte*)(state + 7);
        short* leftStick = (short*)(state + 8);            // lx, ly
        // a NEW press, or a trigger / stick newly past its dead zone, marks the pad as used (a worn stick resting past the dead
        // zone refreshed it every frame: the 2026-10-26 review's minors 3 / 4)
        int out_ = (lt > TriggerThreshold ? 1 : 0) | (rt > TriggerThreshold ? 2 : 0)
                 | (Math.Abs((int)leftStick[0]) > LeftDeadZone || Math.Abs((int)leftStick[1]) > LeftDeadZone ? 4 : 0)
                 | (Math.Abs((int)rightStick[0]) > RightDeadZone || Math.Abs((int)rightStick[1]) > RightDeadZone ? 8 : 0);
        // the player's own stick while a walk or drive holds the input (PlayerMove): the real state, before the block clears it; its rest
        // followed on every read, so a stick held as the walk begins is no move
        if (PlayerMove.StickMove(leftStick[0], leftStick[1], ref _stickArmed[user]) && (Volatile.Read(ref _owners) & (AutoWalk | AutoDrive)) != 0)
            Volatile.Write(ref _playerMovedAt, Environment.TickCount64);
        if ((raw & ~_padLastButtons[user]) != 0 || (out_ & ~_padLastOut[user]) != 0)
        {
            Volatile.Write(ref _padUsedAt, Environment.TickCount64);
            PadWords.Sony = PadBridge.ServingSony;
            int fresh = raw & ~_padLastButtons[user];
            for (int b = 0; b < 16; b++)
                if ((fresh & (1 << b)) != 0) Volatile.Write(ref _padButtonAt[b], Environment.TickCount64);
        }
        (_padLastButtons[user], _padLastOut[user]) = (raw, out_);
        PadKeys.Triggers(user, lt, rt);

        if (_blocking)
        {
            _padHidden[user] |= raw;
            _stickHidden[user] = true;
            // the battle trigger layer sees every read, a blocked one too (review 25: skipped here, a trigger let go during a block gave the
            // game a phantom tap after it) - before the clear, which zeroes whatever it wrote
            PadKeys.BattleTrigger(user, raw, (byte*)(state + 6));
            new Span<byte>((void*)(state + 4), 12).Clear();
            // the auto drive's push as this pad's left stick: after the player's own was cleared, and never counted as the player's
            // (_padUsedAt was taken from the real state above)
            StickFeed.IntoPad(state);
            // its packet number as a device keeps it: new only when what is answered changes (VirtualPad.Stamp; the stick stood still under a
            // number raised every read, and a real pad's own number would not move with the mod's stick)
            VirtualPad.Stamp(user, state);
            return result;
        }
        int bit = 1 << (int)user;
        if ((Volatile.Read(ref _padClosing) & bit) != 0)
        {
            Interlocked.And(ref _padClosing, ~bit);
            _padHidden[user] |= raw;
        }
        // THE PAD LAYER: what a chord of the mod takes (PadKeys.Take) — decided here, from the same read the chord comes from, so
        // not one frame of it reaches the game; each part stays hidden until it is let go (the right stick until it is centred)
        ushort take = PadKeys.Take(user, out bool takeStick);
        _padHidden[user] |= (ushort)(raw & take);
        if (takeStick) _stickHidden[user] = true;
        if (_padHidden[user] != 0)
        {
            _padHidden[user] &= raw;                       // released buttons come back
            *buttons = (ushort)(raw & ~_padHidden[user]);
        }
        // a button the mod presses for the player for a moment (the name screen: Start on OK = the game's A; TapPad)
        if (Environment.TickCount64 < Volatile.Read(ref _tapUntil)) *buttons |= (ushort)Volatile.Read(ref _tapButtons);
        if (_stickHidden[user])
        {
            if (!takeStick && Math.Abs((int)rightStick[0]) < StickCentre && Math.Abs((int)rightStick[1]) < StickCentre) _stickHidden[user] = false;
            else { rightStick[0] = 0; rightStick[1] = 0; }
        }
        PadKeys.BattleTrigger(user, raw, (byte*)(state + 6));   // in a battle the triggers are the mod's layers: the game gets a press only on a bare release
        if (presented) VirtualPad.Stamp(user, state);      // the presented pad's number, once, on its final answer
        return result;
    }
}
