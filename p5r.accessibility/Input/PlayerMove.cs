namespace p5r.accessibility.Input;

/// <summary>
/// THE PLAYER'S OWN MOVE (pure; Haru, 2026-11-12: "let's make it stop the auto walk"; plan `2026-11-12-stick-walk.md`, Task 3): during a walk or a
/// drive, a movement key NEWLY down or the real left stick NEWLY past its dead zone hands the move back. Read in <see cref="InputBlock"/>'s hooks
/// from the REAL input, before it is hidden from the game. A key already held as the walk began, or a worn stick resting past the dead zone, is
/// not a move: only a new one.
/// </summary>
internal static class PlayerMove
{
    /// <summary>XInput's own left-stick dead zone (XINPUT_GAMEPAD_LEFT_THUMB_DEADZONE).</summary>
    internal const int LeftDeadZone = 7849;

    /// <summary>A movement key down now and not at the read before. The keyboard as InputBlock keeps it: 32 words of 8 bytes, 0x80 per key down.</summary>
    internal static bool KeyMove(ReadOnlySpan<ulong> nowDown, ReadOnlySpan<ulong> beforeDown, int[] moveDiks)
    {
        foreach (int d in moveDiks)
        {
            if ((uint)d >= 256) continue;
            ulong bit = 0x80UL << ((d & 7) * 8);
            if ((nowDown[d >> 3] & bit) != 0 && (beforeDown[d >> 3] & bit) == 0) return true;
        }
        return false;
    }

    /// <summary>Two thirds of the dead zone: a stick back under it on both axes has come to rest, and its next push past the dead zone is a move.</summary>
    internal const int RestZone = 5200;
    /// <summary>The game's run key on the keyboard (DIK_LSHIFT, DIK_RSHIFT).</summary>
    private const int DikLeftShift = 0x2A, DikRightShift = 0x36;

    /// <summary>The left stick pushed past its dead zone after it last came to rest (<paramref name="armed"/>: rested since the last push,
    /// kept by the caller per pad; read on EVERY pad read, so a stick held as a walk begins is not armed). A stick that wavers round the dead zone
    /// never rests between: one push, not one per crossing (the review, 2026-11-14: a worn stick at 7800 - 7900 would end every walk).</summary>
    internal static bool StickMove(short lx, short ly, ref bool armed)
    {
        if (Math.Abs((int)lx) < RestZone && Math.Abs((int)ly) < RestZone) { armed = true; return false; }
        if (!Past(lx, ly)) return false;
        bool move = armed;
        armed = false;
        return move;
    }

    internal static bool Past(short lx, short ly) => Math.Abs((int)lx) > LeftDeadZone || Math.Abs((int)ly) > LeftDeadZone;

    /// <summary>A key the game gets back AT ONCE when the player's own move ended a walk or a drive: a movement key and Shift (run). Every other
    /// key still down stays hidden until let go, as at every end of the block (the review, 2026-11-14: W pressed to take over ended the walk and
    /// Joker stood still until W was pressed again).</summary>
    internal static bool GivenBack(int dik, int[] moveDiks) => dik == DikLeftShift || dik == DikRightShift || Array.IndexOf(moveDiks, dik) >= 0;
}
