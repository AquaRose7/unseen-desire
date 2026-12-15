namespace p5r.accessibility.Input;

/// <summary>
/// THE AUTO DRIVE'S HANDS (plan `2026-11-09-auto-drive.md`; Haru's yes, 2026-11-09): a push of the LEFT STICK the mod holds for the player,
/// answered in the game's own input reads by <see cref="InputBlock"/> while it hides the player's input — the analog stick when the game
/// reads a pad (Xbox, or one <see cref="PadBridge"/> answers for), the movement keys otherwise (a keyboard player: the game only polls a
/// pad it found at its start, so a stick answered for no pad would never be read). Each player's game sees its own device. Nothing in the
/// game's memory is written; the game drives — its speed, its turning, its collision.
/// The push is (right, ahead) in -1 … 1 against the CAMERA, as the stick is. Keys can only push full: a smaller push presses them in
/// that share of the game's reads (<see cref="Duty"/>).
/// </summary>
internal static class StickFeed
{
    private static int _packed;                    // the push: x in the low 16 bits, y in the high, as XInput's shorts
    private static volatile bool _on;
    private static volatile bool _usePad;
    private static volatile int[] _moveDiks = { DikW, DikS, DikA, DikD };   // forward, back, left, right
    private static float _dutyAcc;                 // the keys' share, on the game's keyboard thread
    private const int DikW = 0x11, DikS = 0x1F, DikA = 0x1E, DikD = 0x20;

    /// <summary>A push is held (between <see cref="Set"/> and <see cref="Clear"/>).</summary>
    internal static bool On => _on;
    /// <summary>The game's DASH held with the push (the stick walk's run, Haru 2026-11-12: "if the player hold shift in it it'll be faster"):
    /// RT on the pad, Shift among the keys — the game's field bindings (RE §105, the pad's FIELD row: "Dash RT"). Cleared with the push.</summary>
    internal static bool Dash { get => _dash; set => _dash = value; }
    private static volatile bool _dash;
    private const int DikLeftShift = 0x2A;
    /// <summary>The push goes in as the pad's stick (true) or as the movement keys.</summary>
    internal static bool UsePad { get => _usePad; set => _usePad = value; }

    /// <summary>The game's own movement keys, as DirectInput codes (forward, back, left, right); a key it cannot name keeps W S A D.</summary>
    internal static void SetKeys(int forward, int back, int left, int right)
        => _moveDiks = new[] { forward > 0 ? forward : DikW, back > 0 ? back : DikS, left > 0 ? left : DikA, right > 0 ? right : DikD };

    /// <summary>Hold this push: right and ahead, -1 … 1 each (clamped into the stick's circle).</summary>
    internal static void Set(float right, float ahead)
    {
        float len = MathF.Sqrt(right * right + ahead * ahead);
        if (len > 1f) { right /= len; ahead /= len; }
        short x = (short)Math.Clamp((int)MathF.Round(right * 32767f), -32767, 32767);
        short y = (short)Math.Clamp((int)MathF.Round(ahead * 32767f), -32767, 32767);
        Volatile.Write(ref _packed, (ushort)x | (y << 16));
        var (px, py) = RawFor(right, ahead);
        Volatile.Write(ref _packedPad, (ushort)px | (py << 16));
        _on = true;
    }

    private static int _packedPad;                 // the push as the pad's stick must say it for the game to walk that way (RawFor)

    /// <summary>THE GAME'S STICK DEAD ZONE (FUN_1401ECFE0, stick_deadzone_1113.out): per AXIS, a part under 7849 of 32767 is zero and above it shifts
    /// down by 7849, then the whole is clamped to a circle — so a diagonal at the walk's 55 % lost its smaller part (45 degrees walked as 19, 29 as 0,
    /// 61 as 92: the stick walk's night, 2026-11-13) and every correction back onto the route failed. The raw stick that makes the game end up
    /// with the push's own direction and the length a STRAIGHT push of this tilt gives (so the measured walk / run tilts stand): each part gets
    /// the dead zone added back. A straight push is unchanged; under the dead zone, none.</summary>
    internal static (short X, short Y) RawFor(float right, float ahead)
    {
        const float D = 7849f, Max = 32767f, Range = Max - D;
        float len = MathF.Sqrt(right * right + ahead * ahead);
        if (len < 1e-6f) return (0, 0);
        if (len > 1f) { right /= len; ahead /= len; len = 1f; }
        float m = (len * Max - D) / Range - SecondDeadZone;   // what moves him of a straight push this long, past both dead zones
        if (m <= 0f) return (0, 0);
        static short Part(float u, float m)
        {
            float g = MathF.Abs(u) * m;              // this part's share past the second dead zone
            if (g * Range < 0.5f) return 0;
            return (short)Math.Clamp((int)MathF.Round(MathF.Sign(u) * (D + (SecondDeadZone + g) * Range)), -32767, 32767);
        }
        return (Part(right / len, m), Part(ahead / len, m));
    }

    /// <summary>THE SECOND DEAD ZONE, after FUN_1401ECFE0's (its output, 0 … 1): the field's own walk takes another ~0.19 off each axis — measured
    /// 2026-11-13 with the first one corrected: 29 degrees still walked as 4, 61 as 82, while 45 walked as 41; a straight 35 % did not move him
    /// and 45 % did. 24 of the stick bytes' 127.5 (FUN_1401ED120's 0 … 255) fits all of them. Not yet found in the code: measured.</summary>
    internal const float SecondDeadZone = 24f / 127.5f;

    /// <summary>Let go: the stick centred, no key. Every way a drive ends comes here.</summary>
    internal static void Clear()
    {
        _on = false;
        _dash = false;
        Volatile.Write(ref _packed, 0);
        Volatile.Write(ref _packedPad, 0);
    }

    /// <summary>The held push as XInput's stick (x right, y up = ahead).</summary>
    internal static (short X, short Y) Stick
    {
        get { int p = Volatile.Read(ref _packed); return ((short)(p & 0xFFFF), (short)(p >> 16)); }
    }

    /// <summary>The pad read: the fed stick into the left stick of a state the block has just cleared. The game's thread.</summary>
    internal static unsafe void IntoPad(nint state)
    {
        if (!_on || !_usePad) return;
        int p = Volatile.Read(ref _packedPad);     // the dead zone's parts added back (RawFor)
        *(short*)(state + 8) = (short)(p & 0xFFFF);
        *(short*)(state + 10) = (short)(p >> 16);
        if (_dash) *(byte*)(state + 7) = 255;      // the right trigger
    }

    // THE KEYBOARD'S WAY BACK (the stick walk's gate, 2026-11-12): a fed stick turns the game's device flag to the pad (input manager + 0x20 = 3)
    // and it stays there until a key — a keyboard player's screen would show pad buttons after every walk. One read of a key the game
    // binds to nothing (Scroll Lock) turns it back to 4: live, 60 ms of it. Given at a push's END, while the block still holds (never counted
    // as the player's: InputBlock took the real keys first).
    private const int DikScrollLock = 0x46;
    private static int _kickReads;

    /// <summary>Give the game <paramref name="reads"/> keyboard reads of Scroll Lock (the block must still hold). <see cref="Kicked"/> says when they went.</summary>
    internal static void Kick(int reads = 2) => Volatile.Write(ref _kickReads, reads);
    internal static bool Kicked => Volatile.Read(ref _kickReads) <= 0;

    /// <summary>The keyboard read: the movement keys for the push into a table the block has just cleared, or the kick. The game's thread.</summary>
    internal static unsafe void IntoKeys(byte* data)
    {
        if (Volatile.Read(ref _kickReads) > 0) { data[DikScrollLock] = 0x80; Interlocked.Decrement(ref _kickReads); }
        if (!_on || _usePad) return;
        var (x, y) = Stick;
        if (_dash) data[DikLeftShift] = 0x80;      // held on every read, the push's share or not
        var (forward, back, left, right, duty) = Keys(x / 32767f, y / 32767f);
        _dutyAcc += duty;
        if (_dutyAcc < 1f) return;                 // this read without a key: a push under full, kept as a share of the reads
        _dutyAcc -= 1f;
        var diks = _moveDiks;
        if (forward) data[diks[0]] = 0x80;
        if (back) data[diks[1]] = 0x80;
        if (left) data[diks[2]] = 0x80;
        if (right) data[diks[3]] = 0x80;
    }

    /// <summary>Which of the four movement keys make the push's direction (one of the eight a keyboard has), and the share of the
    /// reads they are pressed in (the push's length). Under <see cref="KeysDeadZone"/>: none.</summary>
    internal static (bool Forward, bool Back, bool Left, bool Right, float Duty) Keys(float right, float ahead)
    {
        float len = MathF.Sqrt(right * right + ahead * ahead);
        if (len < KeysDeadZone) return (false, false, false, false, 0f);
        // the eighth the push points into: 0 = ahead, clockwise
        float deg = MathF.Atan2(right, ahead) * 180f / MathF.PI;
        int eighth = ((int)MathF.Round(deg / 45f) % 8 + 8) % 8;
        bool fwd = eighth is 7 or 0 or 1, back = eighth is 3 or 4 or 5, rgt = eighth is 1 or 2 or 3, lft = eighth is 5 or 6 or 7;
        return (fwd, back, lft, rgt, MathF.Min(len, 1f));
    }
    internal const float KeysDeadZone = 0.25f;

    /// <summary>A keyboard key's DirectInput code from the USB HID usage the game's bindings keep (the key's PLACE, as DIK codes are:
    /// an AZERTY player's bound "Z" key is HID 0x1D wherever its letter is printed). 0 for a key not in the table.</summary>
    internal static int DikOfHid(ushort usage) => usage switch
    {
        >= 0x04 and <= 0x1D => Letters[usage - 0x04],
        >= 0x1E and <= 0x26 => 0x02 + (usage - 0x1E),    // 1 … 9
        0x27 => 0x0B,                                    // 0
        0x28 => 0x1C, 0x29 => 0x01, 0x2A => 0x0E, 0x2B => 0x0F, 0x2C => 0x39,   // Enter, Escape, Backspace, Tab, Space
        0x2D => 0x0C, 0x2E => 0x0D, 0x2F => 0x1A, 0x30 => 0x1B, 0x31 => 0x2B,   // - = [ ] \
        0x33 => 0x27, 0x34 => 0x28, 0x35 => 0x29, 0x36 => 0x33, 0x37 => 0x34, 0x38 => 0x35,   // ; ' ` , . /
        0x4F => 0xCD, 0x50 => 0xCB, 0x51 => 0xD0, 0x52 => 0xC8,                 // arrows: right, left, down, up
        0x59 => 0x4F, 0x5A => 0x50, 0x5B => 0x51, 0x5C => 0x4B, 0x5D => 0x4C,   // keypad 1 … 5
        0x5E => 0x4D, 0x5F => 0x47, 0x60 => 0x48, 0x61 => 0x49, 0x62 => 0x52,   // keypad 6 … 9, 0
        0xE0 => 0x1D, 0xE1 => 0x2A, 0xE2 => 0x38, 0xE4 => 0x9D, 0xE5 => 0x36, 0xE6 => 0xB8,   // Ctrl, Shift, Alt: left, then right
        _ => 0,
    };
    // A … Z: the scancode of each letter's place on a US board
    private static readonly int[] Letters =
    {
        0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32,   // A B C D E F G H I J K L M
        0x31, 0x18, 0x19, 0x10, 0x13, 0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C,   // N O P Q R S T U V W X Y Z
    };
}
