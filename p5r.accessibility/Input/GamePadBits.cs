namespace p5r.accessibility.Input;

/// <summary>
/// A PAD THAT IS NOT XINPUT, TURNED INTO XINPUT'S TERMS (RE_FINDINGS §113; <see cref="PadBridge"/>), by the game's own list of pads: its rows of 0x114 bytes at 0x141796B20 (PS4 v2, PS4, Xbox 360,
/// Xbox One, Steam, Switch Pro, Generic) say which DirectInput button is which of the game's buttons and which axis which stick. The Steam release never uses the list (its flag at
/// 0x142536A59 keeps the game on XInput), the data is the game's all the same. Pure.
/// </summary>
internal static class GamePadBits
{
    internal const int JoyStateSize = 0x50;                       // DIJOYSTATE
    internal const int RowSize = 0x114, ListRows = 7, GenericRow = 6, PlayStationRow = 1;
    internal const int XInputStateSize = 12;                      // XINPUT_GAMEPAD
    private const int RowProduct = 0, RowAxes = 0x50, RowButtons = 0x68, RowButtonsMax = 21;
    private const int PovAt = 0x20, ButtonsAt = 0x30;
    private const ushort GameLt = 0x0100, GameRt = 0x0200, XUp = 0x0001, XDown = 0x0002, XLeft = 0x0004, XRight = 0x0008;
    private const float AxisRange = 1000f;                        // the range PadBridge sets, as the game does (FUN_1401EA990)

    // the game's table (0x141796A50): its mask, XINPUT_GAMEPAD's bit
    private static readonly (ushort Game, ushort XInput)[] Map =
    {
        (0x0008, 0x0010), (0x0001, 0x0020), (0x0010, XUp), (0x0040, XDown), (0x0080, XLeft), (0x0020, XRight), (0x4000, 0x1000),
        (0x2000, 0x2000), (0x8000, 0x4000), (0x1000, 0x8000), (0x0400, 0x0100), (0x0800, 0x0200), (0x0002, 0x0040), (0x0004, 0x0080),
    };

    /// <summary>A mask of the game's buttons (its key configuration's: A 0x4000, X 0x8000 ...) as XINPUT_GAMEPAD's bits; the triggers (LT / RT) have none.</summary>
    internal static ushort ToXInput(ushort game)
    {
        ushort x = 0;
        foreach (var (g, xb) in Map)
            if ((game & g) != 0) x |= xb;
        return x;
    }

    /// <summary>One row of the game's list: the product it is for (vendor | product &lt;&lt; 16), its buttons and its axes.</summary>
    internal sealed record PadRow(uint Product, (byte Button, ushort Game)[] Buttons, int LeftX, int LeftY, int RightX, int RightY);

    internal static PadRow ParseRow(ReadOnlySpan<byte> row)
    {
        var buttons = new List<(byte, ushort)>();
        for (int i = 0; i < RowButtonsMax; i++)
        {
            byte button = row[RowButtons + i * 8];
            if (button == 0xFF) break;
            buttons.Add((button, BitConverter.ToUInt16(row.Slice(RowButtons + i * 8 + 4, 2))));
        }
        return new PadRow(BitConverter.ToUInt32(row.Slice(RowProduct, 4)), buttons.ToArray(), RowAxis(row, 0), RowAxis(row, 1), RowAxis(row, 2), RowAxis(row, 3));
    }

    private static int RowAxis(ReadOnlySpan<byte> row, int n) => BitConverter.ToInt32(row.Slice(RowAxes + n * 4, 4));

    /// <summary>The row of this product; a Sony pad the list does not know (the DualSense, whose buttons lie as the DualShock 4's) the PS4's; anything else that calls itself a gamepad the
    /// Generic; null: not a pad to read (a wheel, a flight stick).</summary>
    internal static PadRow? RowFor(IReadOnlyList<PadRow> list, uint product, bool isGamepad)
    {
        if (list.Count < ListRows) return null;
        foreach (var row in list)
            if (row.Product == product && row.Product != 0) return row;
        if ((product & 0xFFFF) == 0x054C) return list[PlayStationRow];
        return isGamepad ? list[GenericRow] : null;
    }

    /// <summary>A DIJOYSTATE as an XINPUT_GAMEPAD { u16 buttons; u8 lt, rt; s16 lx, ly, rx, ry }. The dead zones stay the game's, which it applies to any XInput pad.</summary>
    internal static void Fill(ReadOnlySpan<byte> joy, PadRow row, bool hasPov, Span<byte> gamepad)
    {
        ushort game = 0;
        foreach (var (b, g) in row.Buttons)
            if (b < 32 && (joy[ButtonsAt + b] & 0x80) != 0) game |= g;
        ushort buttons = 0;
        foreach (var (g, x) in Map)
            if ((game & g) != 0) buttons |= x;
        if (hasPov) buttons |= Pov(BitConverter.ToUInt32(joy.Slice(PovAt, 4)));
        BitConverter.TryWriteBytes(gamepad, buttons);
        gamepad[2] = (game & GameLt) != 0 ? (byte)255 : (byte)0;
        gamepad[3] = (game & GameRt) != 0 ? (byte)255 : (byte)0;
        Stick(gamepad, 4, Value(joy, row.LeftX));
        Stick(gamepad, 6, -Value(joy, row.LeftY));
        Stick(gamepad, 8, Value(joy, row.RightX));
        Stick(gamepad, 10, -Value(joy, row.RightY));
    }

    private static ushort Pov(uint angle)
    {
        if ((angle & 0xFFFF) == 0xFFFF || angle >= 36000) return 0;   // centred
        return (angle / 4500) switch
        {
            0 => XUp, 1 => XUp | XRight, 2 => XRight, 3 => XRight | XDown, 4 => XDown, 5 => XDown | XLeft, 6 => XLeft, _ => XLeft | XUp,
        };
    }

    private static int Value(ReadOnlySpan<byte> joy, int axis) => axis is >= 0 and < 8 ? BitConverter.ToInt32(joy.Slice(axis * 4, 4)) : 0;

    private static void Stick(Span<byte> gamepad, int at, int value)
        => BitConverter.TryWriteBytes(gamepad.Slice(at, 2), (short)Math.Clamp(value / AxisRange * 32767f, -32767f, 32767f));
}
