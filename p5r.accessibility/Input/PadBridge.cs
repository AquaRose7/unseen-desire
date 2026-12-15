using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Input;

/// <summary>
/// A PAD THAT IS NOT XINPUT (Haru, 2026-11-02: "we want so ps controlors and other types work"; RE_FINDINGS §113). The Steam release reads pads through XInput alone: its DirectInput path is
/// shut by a flag (0x142536A59), so a DualSense with Steam Input off is no pad at all to the game. This reads such a pad through DirectInput itself, in the background, and
/// <see cref="InputBlock"/>'s XInputGetState hook answers for it as XInput user 0: then the game, the mod's chords and every block see one ordinary pad. Only while no real XInput pad is
/// connected: Steam Input and DS4Windows already give one, and a second would double every press. The layouts are the game's own list (<see cref="GamePadBits"/>). Nothing in the game's
/// memory is written. ⚠ Plug it in BEFORE the game starts: the game looks for pads at its start and when a device changes, and a pad first plugged in later is seen by the game before this
/// finds it. One that was there at the start and comes back is answered at once.
/// </summary>
internal static unsafe class PadBridge
{
    private const uint Disconnected = 0x48F;
    private const int ListAddress = 0x1796B20;
    private const int ScanEveryMs = 2000, EnumEveryMs = 10000;
    // IDirectInput8W, IDirectInputDevice8W: vtable slots
    private const int DiCreateDevice = 3, DiEnumDevices = 4, DevRelease = 2, DevGetCapabilities = 3, DevSetProperty = 6, DevAcquire = 7, DevGetDeviceState = 9, DevSetDataFormat = 11, DevSetCooperativeLevel = 13, DevPoll = 25;
    private const uint ClassGameControllers = 4, AttachedOnly = 1, CooperativeBackground = 0x0A, DiPropRange = 4, TypeGamepad = 0x15;
    private const int CapsSize = 0x2C, CapsPovs = 0x14, InstanceGuid = 4, InstanceProduct = 0x14, InstanceType = 0x24;

    private static nint _di;
    private static nint _device;                 // the pad read, or 0
    private static GamePadBits.PadRow? _row;
    private static bool _hasPov;
    private static byte* _format;
    private static int _packet;
    private static List<GamePadBits.PadRow>? _list;
    private static volatile bool _serving;
    private static volatile bool _sony;
    private static string? _chosen;
    private static uint _chosenProduct;
    private static Guid _chosenInstance;
    private static GamePadBits.PadRow? _chosenRow;

    [ThreadStatic] private static bool _scanning;

    /// <summary>The bridge is answering for a pad, and it is a PlayStation pad: its buttons are said by their own names (<see cref="PadWords"/>).</summary>
    internal static bool ServingSony => _serving && _sony;
    /// <summary>A pad that is not XInput is answered for as user 0 (<see cref="VirtualPad"/> then stays out).</summary>
    internal static bool Serving => _serving;

    /// <summary>The XInput hook, for user 0 when the real call said not connected. Any thread (the game's, and PadState's). True: the state is filled.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool TryAnswer(uint user, uint result, nint state) => user == 0 && result == Disconnected && _serving && state != 0 && !_scanning && Fill(state);

    private static bool Fill(nint state)
    {
        nint device = _device;
        var row = _row;
        if (device == 0 || row == null) return false;
        byte* joy = stackalloc byte[GamePadBits.JoyStateSize];   // freed as this returns: a leaf, not a loop
        nint vtable = *(nint*)device;
        ((delegate* unmanaged<nint, int>)(*(nint*)(vtable + DevPoll * 8)))(device);
        var getState = (delegate* unmanaged<nint, uint, byte*, int>)(*(nint*)(vtable + DevGetDeviceState * 8));
        int hr = getState(device, GamePadBits.JoyStateSize, joy);
        if (hr < 0)
        {
            ((delegate* unmanaged<nint, int>)(*(nint*)(vtable + DevAcquire * 8)))(device);
            hr = getState(device, GamePadBits.JoyStateSize, joy);
        }
        if (hr < 0) return false;   // unplugged: the device stays, and answers again as soon as it is back, for the game's look at the moment it comes back
        *(uint*)state = (uint)Interlocked.Increment(ref _packet);
        GamePadBits.Fill(new ReadOnlySpan<byte>(joy, GamePadBits.JoyStateSize), row, _hasPov, new Span<byte>((void*)(state + 4), GamePadBits.XInputStateSize));
        return true;
    }

    /// <summary>The first look, before the game's first look at its pads, then a thread that keeps looking.</summary>
    internal static void Start()
    {
        try
        {
            _scanning = true;
            if (DirectInput8Create(GetModuleHandle(null), 0x0800, IID_IDirectInput8W, out _di, 0) != 0 || _di == 0) { LogError("[PadBridge] no DirectInput"); return; }
            _list = ReadList();
            Scan(enumerate: true);
        }
        catch (Exception ex) { LogError($"[PadBridge] {ex.GetType().Name}: {ex.Message}"); }
        finally { _scanning = false; }
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.PadBridge" }.Start();
    }

    private static void Run()
    {
        _scanning = true;
        long nextEnum = Environment.TickCount64 + EnumEveryMs;
        while (true)
        {
            Thread.Sleep(ScanEveryMs);
            try
            {
                bool enumerate = Environment.TickCount64 >= nextEnum;
                if (enumerate) nextEnum = Environment.TickCount64 + EnumEveryMs;
                Scan(enumerate);
            }
            catch (Exception ex) { LogError($"[PadBridge] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(5000); }
        }
    }

    private static void Scan(bool enumerate)
    {
        bool realPad = false;
        InputBlock.ModRead = true;   // the mod's own read passes the hook untouched: the chords and the last input stay the game thread's (review, 2026-11-03)
        try
        {
            for (uint i = 0; i < 4 && !realPad; i++)
                if (XInputGetState(i, out _) == 0) realPad = true;
        }
        finally { InputBlock.ModRead = false; }
        if (_device == 0 && !realPad && enumerate) FindPad();
        bool serving = _device != 0 && !realPad;
        if (serving != _serving)
        {
            _serving = serving;
            Log(serving ? $"[PadBridge] reading {_chosen} as XInput user 0" : "[PadBridge] a real XInput pad is connected: stepping aside");
        }
    }

    private static void FindPad()
    {
        if (_list == null || _list.Count < GamePadBits.ListRows) return;
        _chosenRow = null;
        nint vtable = *(nint*)_di;
        var enumDevices = (delegate* unmanaged<nint, uint, delegate* unmanaged<byte*, nint, int>, nint, uint, int>)(*(nint*)(vtable + DiEnumDevices * 8));
        enumDevices(_di, ClassGameControllers, &OnDevice, 0, AttachedOnly);
        if (_chosenRow == null) return;
        Guid instance = _chosenInstance;
        nint device = 0;
        var create = (delegate* unmanaged<nint, Guid*, nint*, nint, int>)(*(nint*)(vtable + DiCreateDevice * 8));
        if (create(_di, &instance, &device, 0) < 0 || device == 0) return;
        nint dv = *(nint*)device;
        var format = Format();
        int a = ((delegate* unmanaged<nint, byte*, int>)(*(nint*)(dv + DevSetDataFormat * 8)))(device, format);
        int b = ((delegate* unmanaged<nint, nint, uint, int>)(*(nint*)(dv + DevSetCooperativeLevel * 8)))(device, GetDesktopWindow(), CooperativeBackground);
        // the range the game sets on its pads
        int* range = stackalloc int[6] { 0x18, 0x10, 0, 0, -1000, 1000 };
        ((delegate* unmanaged<nint, nint, int*, int>)(*(nint*)(dv + DevSetProperty * 8)))(device, (nint)DiPropRange, range);
        byte* caps = stackalloc byte[CapsSize];
        new Span<byte>(caps, CapsSize).Clear();
        *(uint*)caps = CapsSize;
        bool pov = ((delegate* unmanaged<nint, byte*, int>)(*(nint*)(dv + DevGetCapabilities * 8)))(device, caps) >= 0 && *(uint*)(caps + CapsPovs) > 0;
        if (a < 0 || b < 0)
        {
            ((delegate* unmanaged<nint, uint>)(*(nint*)(dv + DevRelease * 8)))(device);
            LogError($"[PadBridge] {_chosen}: could not set it up (0x{a:X}, 0x{b:X})");
            return;
        }
        ((delegate* unmanaged<nint, int>)(*(nint*)(dv + DevAcquire * 8)))(device);
        (_row, _hasPov, _sony) = (_chosenRow, pov, (_chosenProduct & 0xFFFF) == 0x054C);
        _device = device;
    }

    [UnmanagedCallersOnly]
    private static int OnDevice(byte* instance, nint context)
    {
        try
        {
            uint product = *(uint*)(instance + InstanceProduct), type = *(uint*)(instance + InstanceType) & 0xFF;
            var row = GamePadBits.RowFor(_list!, product, type == TypeGamepad);
            if (row == null) return 1;   // DIENUM_CONTINUE
            _chosenRow = row;
            _chosenProduct = product;
            _chosenInstance = *(Guid*)(instance + InstanceGuid);
            _chosen = $"VID {product & 0xFFFF:X4} PID {product >> 16:X4}, type 0x{type:X}";   // lang: id (logged)
            return 0;                    // DIENUM_STOP
        }
        catch { return 1; }
    }

    private static List<GamePadBits.PadRow>? ReadList()
    {
        var rows = new List<GamePadBits.PadRow>();
        var raw = new byte[GamePadBits.RowSize];
        fixed (byte* p = raw)
            for (int i = 0; i < GamePadBits.ListRows; i++)
            {
                if (!TryReadRaw(BaseAddress + ListAddress + i * GamePadBits.RowSize, p, GamePadBits.RowSize)) { LogError("[PadBridge] the game's list of pads cannot be read"); return null; }
                rows.Add(GamePadBits.ParseRow(raw));
            }
        return rows;
    }

    // c_dfDIJoystick, which lives in a static library: DIDATAFORMAT { size, object size, DIDF_ABSAXIS, data size, objects, → objects }, then per object { → guid, offset, type, flags }
    private static byte* Format()
    {
        if (_format != null) return _format;
        const int Objects = 8 + 4 + 32, ObjectSize = 24, Guids = 8;
        byte* mem = (byte*)NativeMemory.AllocZeroed(32 + Objects * ObjectSize + Guids * 16);
        byte* objects = mem + 32;
        Guid* guids = (Guid*)(objects + Objects * ObjectSize);
        string[] names = { "A36D02E0", "A36D02E1", "A36D02E2", "A36D02F4", "A36D02F5", "A36D02E3", "A36D02E4", "A36D02F2" };   // X, Y, Z, Rx, Ry, Rz, Slider, POV
        for (int i = 0; i < names.Length; i++) guids[i] = new Guid($"{names[i]}-C9F3-11CF-BFC7-444553540000");   // lang: id (a GUID)
        int n = 0;
        void Add(Guid* guid, uint offset, uint type, uint flags)
        {
            byte* o = objects + n++ * ObjectSize;
            *(Guid**)o = guid;
            *(uint*)(o + 8) = offset;
            *(uint*)(o + 12) = type;
            *(uint*)(o + 16) = flags;
        }
        const uint Axis = 0x80FFFF03, PovType = 0x80FFFF10, Button = 0x80FFFF0C, AspectPosition = 0x100;
        for (int i = 0; i < 6; i++) Add(guids + i, (uint)(i * 4), Axis, AspectPosition);
        Add(guids + 6, 0x18, Axis, AspectPosition);
        Add(guids + 6, 0x1C, Axis, AspectPosition);
        for (int i = 0; i < 4; i++) Add(guids + 7, (uint)(0x20 + i * 4), PovType, 0);
        for (int i = 0; i < 32; i++) Add(null, (uint)(0x30 + i), Button, 0);
        *(uint*)mem = 32;
        *(uint*)(mem + 4) = ObjectSize;
        *(uint*)(mem + 8) = 1;
        *(uint*)(mem + 12) = GamePadBits.JoyStateSize;
        *(uint*)(mem + 16) = Objects;
        *(byte**)(mem + 24) = objects;
        return _format = mem;
    }

    private static readonly Guid IID_IDirectInput8W = new("BF798031-483A-4DA2-AA99-5D64ED369700");
    [DllImport("dinput8.dll")] private static extern int DirectInput8Create(nint hinst, uint version, in Guid riid, out nint ppvOut, nint punkOuter);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] private static extern nint GetDesktopWindow();
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] private static extern uint XInputGetState(uint user, out XInputState state);
    [StructLayout(LayoutKind.Sequential, Size = 16)] private struct XInputState { public uint Packet; }
}
