using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Input;

/// <summary>
/// NO STEAM KEYBOARD (Haru, 2026-12-06: "in the naming field if the steam big picture mode is on, you can't type it becomes inaccessible").
/// With Big Picture on, the name screen opens Steam's own gamepad keyboard (ISteamUtils::ShowGamepadTextInput; the exe asks for
/// "SteamUtils010" and registers GamepadTextInputDismissed_t) - drawn by Steam over the game, nothing a screen reader reads. Outside Big
/// Picture that call fails and the game opens its own box, which takes the keyboard and NameEntry reads letter by letter. So the call fails
/// here always: its slot is READ from the game's own steam_api64.dll as loaded (its flat export SteamAPI_ISteamUtils_ShowGamepadTextInput is
/// `mov r10, [rcx]; jmp [r10 + 0xA0]`: 4C 8B 11 49 FF A2 A0 00 00 00), on the interface SteamAPI_SteamUtils_v010 returns once the game has
/// started Steam; a thunk of another shape hooks nothing (review 27: a wrong slot would hook an unrelated function). Arity from the SDK
/// header: this, mode, line mode, description, max chars, existing text; bool back.
/// </summary>
internal static unsafe class SteamKeyboard
{
    [Function(CallingConventions.Microsoft)]
    private delegate byte ShowGamepadTextInputFn(nint self, int mode, int lineMode, nint description, uint charMax, nint existing);

    // rooted for the life of the process: a collected delegate under a live hook kills the game
    private static IHook<ShowGamepadTextInputFn>? _hook;
    private static ShowGamepadTextInputFn? _detour;
    private static long _refusedAt;

    /// <summary>When the game last asked for Steam's keyboard and was refused (TickCount64), 0 never.</summary>
    internal static long RefusedAt => Volatile.Read(ref _refusedAt);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern nint GetProcAddress(nint module, string name);

    /// <summary>The vtable slot the game's steam_api64 jumps through for ShowGamepadTextInput, from its flat export's bytes: `mov r10, [rcx];
    /// jmp [r10 + d32]` (4C 8B 11 49 FF A2) or the same through rax (48 8B 01 48 FF A0); -1 for any other shape.</summary>
    private static int SlotFromThunk(nint dll)
    {
        nint thunk = GetProcAddress(dll, "SteamAPI_ISteamUtils_ShowGamepadTextInput");
        byte* b = stackalloc byte[10];
        if (thunk == 0 || !TryReadRaw(thunk, b, 10)) return -1;
        bool r10 = b[0] == 0x4C && b[1] == 0x8B && b[2] == 0x11 && b[3] == 0x49 && b[4] == 0xFF && b[5] == 0xA2;
        bool rax = b[0] == 0x48 && b[1] == 0x8B && b[2] == 0x01 && b[3] == 0x48 && b[4] == 0xFF && b[5] == 0xA0;
        if (!r10 && !rax) return -1;
        int slot = *(int*)(b + 6);
        return slot > 0 && slot < 0x400 && slot % 8 == 0 ? slot : -1;
    }

    internal static void Install(IReloadedHooks hooks)
        => new Thread(() => Wait(hooks)) { IsBackground = true, Name = "P5RAccess.SteamKeyboard" }.Start();

    /// <summary>Waits for the game to start Steam (the interface is null before), then hooks the call. Two minutes at most.</summary>
    private static void Wait(IReloadedHooks hooks)
    {
        try
        {
            nint utils = 0, dll = 0;
            for (int i = 0; i < 120 && utils == 0; i++)
            {
                Thread.Sleep(1000);
                dll = GetModuleHandle("steam_api64.dll");
                nint get = dll != 0 ? GetProcAddress(dll, "SteamAPI_SteamUtils_v010") : 0;
                if (get != 0) utils = ((delegate* unmanaged<nint>)get)();
            }
            int slot = utils != 0 ? SlotFromThunk(dll) : -1;
            if (utils != 0 && slot < 0)
            {
                Log("[SteamKeyboard] steam_api64's ShowGamepadTextInput is not the known jump: nothing hooked, the Steam keyboard stays");
                return;
            }
            nint vtable = 0, fn = 0;
            if (utils == 0 || !TryReadRaw(utils, &vtable, 8) || vtable == 0 || !TryReadRaw(vtable + slot, &fn, 8) || fn == 0)
            {
                Log("[SteamKeyboard] Steam's utils interface not found: the Steam keyboard stays");
                return;
            }
            // on the game's thread: no logging, no speech - only the moment, for NameEntry's log line
            _detour = (self, mode, lineMode, description, charMax, existing) =>
            {
                Volatile.Write(ref _refusedAt, Environment.TickCount64);
                return 0;   // "not shown": the game opens its own box
            };
            _hook = hooks.CreateHook(_detour, fn);   // set BEFORE it goes live
            _hook.Activate();
            Log($"[SteamKeyboard] ShowGamepadTextInput (slot 0x{slot:X}) hooked at 0x{fn:X}: the game's own name box instead of Steam's keyboard");
        }
        catch (Exception ex) { LogError($"[SteamKeyboard] FAILED: {ex.GetType().Name}: {ex.Message}"); }
    }
}
