namespace p5r.accessibility.Input;

/// <summary>
/// THE PAD THE MOD PRESENTS (plan `2026-11-12-stick-walk.md`, Task 1; Haru, 2026-11-12: "can we use one system for both so it come same with
/// all the players"). The stick walk and the auto drive steer by the LEFT STICK (<see cref="StickFeed"/>), but the game only reads a pad it
/// found at its start or on a device change (RE §113) — a keyboard player's game would never read a stick fed mid-game. So, for a player with
/// no pad, <see cref="InputBlock"/>'s XInputGetState hook answers user 0 as a connected pad from the game's first look: idle (no button, no
/// trigger, both sticks centred) except while a walk or drive holds the block and feeds its stick. Never beside a real XInput pad or the one
/// <see cref="PadBridge"/> answers for: a second pad would double every press. Nothing in the game's memory is written.
/// ⚠ A keyboard player must notice NOTHING (Haru): the gate of Task 1 checks the game's device flag, its prompts and tutorials, and the mod's
/// key names with this pad present.
/// </summary>
internal static unsafe class VirtualPad
{
    private const uint Disconnected = 0x48F;

    /// <summary>Answer this read? Only user 0, only when the real call found no pad there and PadBridge serves none.</summary>
    internal static bool ShouldAnswer(uint user, uint originalResult, bool bridgeServing)
        => user == 0 && originalResult == Disconnected && !bridgeServing;

    /// <summary>The hook's call, after PadBridge's: true when it answered (the state filled, the read to report success).</summary>
    internal static bool TryAnswer(uint user, uint result, nint state, bool bridgeServing)
    {
        if (state == 0 || !ShouldAnswer(user, result, bridgeServing)) return false;
        Fill(state);
        return true;
    }

    /// <summary>An idle pad into an XINPUT_STATE: 12 zero bytes after the packet number. The number is the hook's to give, ONCE a read, on the
    /// final answer (<see cref="Stamp"/>): stamped here too, an idle answer and the walk's stick on top of it would change it twice every read.</summary>
    internal static void Fill(nint state) => new Span<byte>((void*)(state + 4), 12).Clear();

    // per user: the last answered 12 bytes (buttons, triggers, sticks) and its number
    private static readonly ulong[] _lastLow = new ulong[4];
    private static readonly uint[] _lastHigh = new uint[4];
    private static readonly uint[] _number = { 1000, 1000, 1000, 1000 };

    /// <summary>THE PACKET NUMBER as a real device keeps it: the same while the state is the same, a new one when it changes. Live, 2026-11-12:
    /// a number raised on every read left Joker standing under a full push (8 cm in 1.2 s); the background server's pad, raised only on a change,
    /// walked him 2.1 m. Given to the presented pad's every answer and to ANY pad's answer the mod has written a stick into (a real pad's own
    /// number does not move when the mod changes its stick). The game's thread only.</summary>
    internal static void Stamp(uint user, nint state)
    {
        if (user >= 4) return;
        ulong low = *(ulong*)(state + 4);
        uint high = *(uint*)(state + 12);
        if (low != _lastLow[user] || high != _lastHigh[user])
        {
            _lastLow[user] = low;
            _lastHigh[user] = high;
            _number[user]++;
        }
        *(uint*)state = _number[user];
    }
}
