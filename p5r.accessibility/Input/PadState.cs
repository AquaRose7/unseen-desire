using System.Runtime.InteropServices;

namespace p5r.accessibility.Input;

/// <summary>
/// The first connected pad's sticks, read with XInputGetState like the game does (the mod's own call: read-only, nothing is
/// injected) — for the bump's push (left stick) and the camera's tilt (right stick). A missing controller is slow to ask
/// about, so the four slots are searched at most once a second and then only the found one is asked.
/// </summary>
internal static class PadState
{
    private static int _pad = -1;
    private static long _searchAt;
    private static readonly object _lock = new();

    /// <summary>Sticks as -1..1 (y up = forward); false when no pad answers.</summary>
    internal static bool TryGet(out float lx, out float ly, out float rx, out float ry)
    {
        lx = ly = rx = ry = 0;
        lock (_lock)
        {
            long now = Environment.TickCount64;
            if (_pad < 0)
            {
                if (now < _searchAt) return false;
                _searchAt = now + 1000;
                for (uint i = 0; i < 4 && _pad < 0; i++) if (XInputGetState(i, out _) == 0) _pad = (int)i;
                if (_pad < 0) return false;
            }
            if (XInputGetState((uint)_pad, out var s) != 0) { _pad = -1; return false; }
            (lx, ly, rx, ry) = (s.LeftX / 32767f, s.LeftY / 32767f, s.RightX / 32767f, s.RightY / 32767f);
            return true;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState { public uint Packet; public ushort Buttons; public byte LeftTrigger, RightTrigger; public short LeftX, LeftY, RightX, RightY; }

    // the same function the game calls, hooked by InputBlock: the mod's own read passes it untouched (InputBlock.ModRead)
    private static uint XInputGetState(uint user, out XInputState state)
    {
        InputBlock.ModRead = true;
        try { return XInputGetStateRaw(user, out state); }
        finally { InputBlock.ModRead = false; }
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] private static extern uint XInputGetStateRaw(uint user, out XInputState state);
}
