using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Input;

/// <summary>
/// THE NAME BOX'S OTHER WAY IN (the name picker for every language, 2026-12-10; RE §152). The Japanese game's name box takes NO typed
/// character - WM_CHAR "Ren" / "れん" and WM_IME_CHAR did nothing - only an input method's finished text: on WM_IME_COMPOSITION with
/// GCS_RESULTSTR the game's own code (P5R.exe + 0x326672) asks imm32's ImmGetCompositionStringW for the result and appends it (measured
/// with database\frida\ime_probe.py: "れん", "か", "蓮" went in; the result message alone is enough). So the picker answers that one
/// call with its letter for a moment and posts the message: what the game receives is what a Japanese keyboard's input method sends.
/// Every other call (a player's own input method, NVDA's) goes to Windows as it was; the answer is the API's own (the text into the
/// caller's buffer, its size in bytes).
/// </summary>
internal static unsafe class ImeText
{
    private const uint GcsResultStr = 0x800, WmImeComposition = 0x010F;
    private const long AnswerMs = 1000;   // the game asks within its next frames

    [Function(CallingConventions.Microsoft)]
    private delegate int ImmGetCompositionStringWFn(nint himc, uint index, nint buffer, uint bytes);

    // Rooted for the life of the process: a collected delegate under a live hook kills the game.
    private static ImmGetCompositionStringWFn? _detour;
    private static IHook<ImmGetCompositionStringWFn>? _hook;
    // the letters waiting for the game's call, each until its moment passes: a queue, so two fast presses keep their order (review,
    // 2026-12-11: one pending letter answered both calls - "いい" for "あい")
    private static readonly System.Collections.Concurrent.ConcurrentQueue<(string Text, long Until)> _pending = new();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadLibrary(string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] private static extern nint GetProcAddress(nint module, string name);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint msg, nint wParam, nint lParam);

    internal static void Install(IReloadedHooks hooks)
    {
        nint dll = GetModuleHandle("imm32.dll");
        if (dll == 0) dll = LoadLibrary("imm32.dll");
        nint fn = dll == 0 ? 0 : GetProcAddress(dll, "ImmGetCompositionStringW");
        if (fn == 0) { LogError("[ImeText] ImmGetCompositionStringW not found"); return; }
        _detour = Detour;
        _hook = hooks.CreateHook(_detour, fn);   // set BEFORE it goes live: the detour reads it
        _hook.Activate();
        Log($"[ImeText] ImmGetCompositionStringW hook @ 0x{fn:X}");
    }

    private static int Detour(nint himc, uint index, nint buffer, uint bytes)
    {
        if (index == GcsResultStr)
        {
            long now = Environment.TickCount64;
            while (_pending.TryPeek(out var old) && now >= old.Until) _pending.TryDequeue(out _);   // its moment passed
            if (_pending.TryPeek(out var next))
            {
                int size = next.Text.Length * 2;
                if (buffer == 0) return size;   // a size question: the letter stays for the call that takes it
                // the game's own call (a 1,024-byte buffer) takes the letter ONCE: a later call - Windows' default handling, a player's
                // own input method, NVDA's - gets the original answer, not the picker's letter (review, 2026-12-11)
                if (bytes >= size && _pending.TryDequeue(out next))
                {
                    fixed (char* from = next.Text) Buffer.MemoryCopy(from, (void*)buffer, bytes, size);
                    return size;
                }
            }
        }
        return _hook!.OriginalFunction(himc, index, buffer, bytes);
    }

    /// <summary>Type <paramref name="text"/> into the game's window as an input method's finished word; false when the hook is not in.</summary>
    internal static bool Type(nint window, string text)
    {
        if (_hook == null || window == 0 || text.Length == 0) return false;
        _pending.Enqueue((text, Environment.TickCount64 + AnswerMs));
        return PostMessageW(window, WmImeComposition, 0, (nint)GcsResultStr);
    }
}
