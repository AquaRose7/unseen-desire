using System.Runtime.InteropServices;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Input;

/// <summary>
/// The mod's own keys — ONE registry of named actions, so every binding lives in one place
/// (and can become rebindable later without touching the features). Layout follows P4G Access
/// wherever the feature is the same (Haru: "the same layout as we can").
///
/// Keys are READ with GetAsyncKeyState — the mod never injects input (only Claude's outside tools do,
/// CLAUDE.md rule 11). Polled on a background thread, fires on the key-DOWN edge, and only
/// while the game has focus; nothing fires while the mod menu is open (<see cref="Suspended"/>).
/// Handlers must return at once — hand real work to a worker (<see cref="Native.Flow.TryPost"/>),
/// never block the poll.
/// </summary>
internal static class Hotkeys
{
    internal const int VkMinus = 0xBD, VkEquals = 0xBB, VkLeftBracket = 0xDB, VkRightBracket = 0xDD,
                       VkBackslash = 0xDC, VkP = 0x50, VkBackspace = 0x08,
                       VkComma = 0xBC, VkPeriod = 0xBE, VkSlash = 0xBF, VkG = 0x47, VkHome = 0x24, VkEscape = 0x1B,
                       VkPageUp = 0x21, VkPageDown = 0x22, VkEnd = 0x23, VkF2 = 0x71, VkF8 = 0x77, VkF9 = 0x78, VkTab = 0x09;
    private const int VkShift = 0x10, VkControl = 0x11;

    private sealed class Binding
    {
        public readonly string Name;
        public readonly int Vk;
        public readonly Action OnPress;
        public readonly bool? Shift;
        public readonly bool? Ctrl;
        public readonly bool Battle;         // true = a BATTLE key: fires only in a battle; false = a field key: never there
        public readonly KeyMode Mode;
        public readonly bool Repeat;
        public bool WasDown;
        public long NextRepeat;

        public Binding(string name, int vk, bool? shift, bool? ctrl, Action onPress, bool battle, KeyMode mode, bool repeat)
        { Name = name; Vk = vk; Shift = shift; Ctrl = ctrl; OnPress = onPress; Battle = battle; Mode = mode; Repeat = repeat; }
    }

    internal const int VkI = 0x49, VkJ = 0x4A, VkK = 0x4B, VkL = 0x4C, VkU = 0x55;

    /// <summary>Which keys a binding belongs to: the FIELD's (the scanner, the camera …; the default), the MAP CURSOR's (G),
    /// or both (G itself). While the map cursor is open only its keys fire (<see cref="MapMode"/>).</summary>
    internal enum KeyMode { Field, Map, Both }

    /// <summary>True while the map cursor is open (Components.Navigation.MapCursor): the field's keys wait, the cursor's fire.
    /// A key read outside this registry stays quiet while it is set, as while the mod menu is open.</summary>
    internal static volatile bool MapMode;
    private const int RepeatDelayMs = 400, RepeatEveryMs = 150;

    private static readonly List<Binding> _bindings = new();

    /// <summary>True while the mod menu is open: no binding fires. Key states are still tracked, so a
    /// key held while the menu closes does not fire afterwards either.</summary>
    internal static volatile bool Suspended;

    private static Thread? _thread;

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

    /// <summary>Shift held now — for a Shift-less key that stands down for its Shift twin (comma for Shift + comma).</summary>
    internal static bool ShiftHeld => (GetAsyncKeyState(VkShift) & 0x8000) != 0;

    /// <param name="shift">null = Shift does not matter (the default — Shift is the game's DASH key,
    /// so list keys must work while it is held); true = only WITH Shift; false = only WITHOUT it,
    /// for a key that also has a Shift variant ("Backspace" vs "Shift+Backspace").</param>
    /// <param name="battle">true = a BATTLE key (the IJKL panel cursor): it fires only while a battle is on. Every other
    /// key is a FIELD key and never fires in a battle (BATTLE_PLAN §7a). In the field P5R binds I / J / K / L to Turn
    /// Camera, so they stay the game's there.</param>
    /// <param name="mode">The field's keys (default), the map cursor's, or both.</param>
    /// <param name="repeat">Fires again while held: after 0.4 s, every 0.15 s (the map cursor's steps).</param>
    /// <param name="ctrl">Like <paramref name="shift"/> for Ctrl (the game's Third Eye): null = does not matter; true = only
    /// WITH Ctrl (the speech history, Ctrl + P [ ]); false = only WITHOUT it (the scanner's P [ ]).</param>
    internal static void Register(string name, int vk, Action onPress, bool? shift = null, bool battle = false, KeyMode mode = KeyMode.Field, bool repeat = false, bool? ctrl = null)
    {
        lock (_bindings) _bindings.Add(new Binding(name, vk, shift, ctrl, onPress, battle, mode, repeat));
        if (_thread != null) return;
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Hotkeys" };
        _thread.Start();
    }

    /// <summary>A key pressed by the PAD (<see cref="PadKeys"/>): the bindings this key fires on the keyboard with this Shift and
    /// Ctrl, under the same rules — none while the mod menu is open, the map cursor's own keys while it is open, battle keys in a
    /// battle. True when one of them repeats (a held pad direction repeats it too).</summary>
    internal static bool Press(int vk, bool shift, bool ctrl)
    {
        if (Suspended) return false;
        bool battle = Native.BattleState.InBattle, repeats = false;
        var run = new List<Action>(2);
        lock (_bindings)
            foreach (var b in _bindings)
                if (b.Vk == vk && (b.Shift == null || b.Shift == shift) && (b.Ctrl == null || b.Ctrl == ctrl)
                    && !(b.Mode == KeyMode.Field && MapMode || b.Mode == KeyMode.Map && !MapMode) && b.Battle == battle)
                { run.Add(b.OnPress); repeats |= b.Repeat; }
        foreach (var onPress in run) onPress();
        return repeats;
    }

    // This poll's key states: each key read ONCE however many bindings share it (about 70 bindings over 40 keys, every 10 ms
    // — full review, 2026-10-26). Only the poll thread uses it.
    private static readonly sbyte[] _keyState = new sbyte[256];   // 0 not read yet, 1 down, -1 up

    private static bool KeyDown(int vk)
    {
        if ((uint)vk >= 256) return (GetAsyncKeyState(vk) & 0x8000) != 0;
        // the key at this key's US place on the player's keyboard (KeyLayout: the game reads its keys by place too)
        if (_keyState[vk] == 0) _keyState[vk] = (GetAsyncKeyState(KeyLayout.Vk(vk)) & 0x8000) != 0 ? (sbyte)1 : (sbyte)-1;
        return _keyState[vk] == 1;
    }

    private static void Poll()
    {
        while (true)
        {
            Thread.Sleep(10);
            try
            {
                bool focused = GameHasFocus();
                KeyLayout.Refresh();
                bool shiftHeld = (GetAsyncKeyState(VkShift) & 0x8000) != 0;
                bool ctrlHeld = (GetAsyncKeyState(VkControl) & 0x8000) != 0;
                Array.Clear(_keyState);
                lock (_bindings)
                {
                    foreach (var b in _bindings)
                    {
                        bool held = focused && KeyDown(b.Vk);
                        bool down = held && (b.Shift == null || shiftHeld == b.Shift) && (b.Ctrl == null || ctrlHeld == b.Ctrl);
                        // a press is the KEY's own down edge with the right Shift and Ctrl: Ctrl let go a moment before P must
                        // not turn Ctrl + P (the history) into P (the guide) — the edge is the key's, not Ctrl's (review, 2026-10-19)
                        bool pressed = down && !b.WasDown;
                        long now = Environment.TickCount64;
                        if (pressed) b.NextRepeat = now + RepeatDelayMs;
                        else if (held && !b.WasDown) b.NextRepeat = long.MaxValue;   // went down with the other Shift / Ctrl: never repeats
                        else if (down && b.Repeat && now >= b.NextRepeat) { pressed = true; b.NextRepeat = now + RepeatEveryMs; }
                        b.WasDown = held;
                        if (!pressed) continue;
                        // Field keys (scanner, beacon, camera, walls, today…) mean nothing in a fight; battle keys
                        // mean nothing outside one (BATTLE_PLAN §7a).
                        bool fires = !Suspended && !(b.Mode == KeyMode.Field && MapMode || b.Mode == KeyMode.Map && !MapMode)
                                     && Native.BattleState.InBattle == b.Battle;
                        // a press that did not fire never repeats: I held, then G, stepped the map cursor at once (review,
                        // 2026-10-18) — the key must be let go and pressed again
                        if (!fires) { b.NextRepeat = long.MaxValue; continue; }
                        b.OnPress();
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"[Hotkeys] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
