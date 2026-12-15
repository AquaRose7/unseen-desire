using p5r.accessibility.Input;
using Xunit;

public class GamePadTests
{
    private static byte[] Row(uint product, (byte Button, ushort Game)[] buttons, int[] axes)
    {
        var r = new byte[GamePadBits.RowSize];
        BitConverter.GetBytes(product).CopyTo(r, 0);
        for (int i = 0; i < 6; i++) BitConverter.GetBytes(axes[i]).CopyTo(r, 0x50 + i * 4);
        for (int i = 0; i < buttons.Length; i++)
        {
            r[0x68 + i * 8] = buttons[i].Button;
            BitConverter.GetBytes((uint)buttons[i].Game).CopyTo(r, 0x68 + i * 8 + 4);
        }
        r[0x68 + buttons.Length * 8] = 0xFF;
        return r;
    }

    // the game's own PS4 row
    private static readonly GamePadBits.PadRow Ps4 = GamePadBits.ParseRow(Row(0x05C4054C,
        new (byte, ushort)[] { (1, 0x4000), (2, 0x2000), (0, 0x8000), (3, 0x1000), (9, 0x8), (13, 0x1), (4, 0x400), (6, 0x100), (10, 0x2), (5, 0x800), (7, 0x200), (11, 0x4) },
        new[] { 0, 1, 2, 5, 3, 4 }));

    private static byte[] Joy(int[]? axes = null, uint pov = 0xFFFFFFFF, params int[] buttons)
    {
        var j = new byte[GamePadBits.JoyStateSize];
        if (axes != null) for (int i = 0; i < axes.Length; i++) BitConverter.GetBytes(axes[i]).CopyTo(j, i * 4);
        BitConverter.GetBytes(pov).CopyTo(j, 0x20);
        foreach (int b in buttons) j[0x30 + b] = 0x80;
        return j;
    }

    private static (ushort Buttons, byte Lt, byte Rt, short Lx, short Ly, short Rx, short Ry) Read(byte[] joy, GamePadBits.PadRow? row = null, bool pov = true)
    {
        var g = new byte[GamePadBits.XInputStateSize];
        GamePadBits.Fill(joy, row ?? Ps4, pov, g);
        return (BitConverter.ToUInt16(g, 0), g[2], g[3], BitConverter.ToInt16(g, 4), BitConverter.ToInt16(g, 6), BitConverter.ToInt16(g, 8), BitConverter.ToInt16(g, 10));
    }

    [Theory]
    [InlineData(1, 0x1000)]    // Cross is A
    [InlineData(2, 0x2000)]    // Circle is B
    [InlineData(0, 0x4000)]    // Square is X
    [InlineData(3, 0x8000)]    // Triangle is Y
    [InlineData(4, 0x0100)]    // L1 is LB
    [InlineData(5, 0x0200)]    // R1 is RB
    [InlineData(9, 0x0010)]    // Options is Start
    [InlineData(13, 0x0020)]   // the touchpad is View
    [InlineData(10, 0x0040)]   // L3
    [InlineData(11, 0x0080)]   // R3
    public void ThePlayStationButtons(int button, int xinput) => Assert.Equal((ushort)xinput, Read(Joy(buttons: button)).Buttons);

    [Fact]
    public void TheTriggersAreFullOrNothing()
    {
        var r = Read(Joy(buttons: new[] { 6 }));
        Assert.Equal((255, 0), (r.Lt, r.Rt));
        r = Read(Joy(buttons: new[] { 7 }));
        Assert.Equal((0, 255), (r.Lt, r.Rt));
        Assert.Equal(0, r.Buttons);
    }

    [Theory]
    [InlineData(0u, 0x0001)]        // up
    [InlineData(4500u, 0x0009)]     // up and right
    [InlineData(9000u, 0x0008)]     // right
    [InlineData(18000u, 0x0002)]    // down
    [InlineData(27000u, 0x0004)]    // left
    [InlineData(31500u, 0x0005)]    // left and up
    [InlineData(0xFFFFFFFFu, 0)]    // centred
    public void TheDpad(uint angle, int xinput) => Assert.Equal((ushort)xinput, Read(Joy(pov: angle)).Buttons);

    [Fact]
    public void APadWithNoPov_ReadsNoDpad() => Assert.Equal(0, Read(Joy(pov: 0), pov: false).Buttons);

    [Fact]
    public void TheSticks_UpIsPositive_RightStickFromTheRowsAxes()
    {
        // lX, lY, lZ, lRx, lRy, lRz
        var r = Read(Joy(new[] { 1000, -1000, -500, 900, 900, 500 }));
        Assert.Equal(32767, r.Lx);
        Assert.Equal(32767, r.Ly);     // pushed up: DirectInput's -1000
        Assert.Equal(-16383, r.Rx);    // lZ
        Assert.Equal(-16383, r.Ry);    // lRz, pushed down
    }

    [Fact]
    public void AnAxisTheRowDoesNotHaveReadsZero()
    {
        var row = GamePadBits.ParseRow(Row(1, Array.Empty<(byte, ushort)>(), new[] { 0, 1, -1, -1, -1, -1 }));
        var r = Read(Joy(new[] { 0, 0, 1000, 1000, 1000, 1000 }), row);
        Assert.Equal((0, 0), ((int)r.Rx, (int)r.Ry));
    }

    private static List<GamePadBits.PadRow> List()
    {
        var rows = new List<GamePadBits.PadRow>();
        foreach (uint p in new uint[] { 0x09CC054C, 0x05C4054C, 0x028E045E, 0x02FF045E, 0x11FF28DE, 0x2009057E, 0 })
            rows.Add(GamePadBits.ParseRow(Row(p, Array.Empty<(byte, ushort)>(), new[] { 0, 1, 2, 3, 4, 5 })));
        return rows;
    }

    [Fact]
    public void AKnownPadGetsItsOwnRow() => Assert.Equal(0x2009057Eu, GamePadBits.RowFor(List(), 0x2009057E, false)!.Product);

    [Fact]
    public void TheDualSense_ReadsAsAPs4Pad() => Assert.Equal(0x05C4054Cu, GamePadBits.RowFor(List(), 0x0CE6054C, false)!.Product);

    [Fact]
    public void AnUnknownGamepad_GetsTheGenericRow() => Assert.Equal(0u, GamePadBits.RowFor(List(), 0x12345678, true)!.Product);

    [Fact]
    public void AWheelOrAFlightStick_IsLeftAlone() => Assert.Null(GamePadBits.RowFor(List(), 0x12345678, false));

    [Theory]
    [InlineData("LT and Y guide", "L2 and Triangle guide")]
    [InlineData("B", "Circle")]
    [InlineData("A", "Cross")]
    [InlineData("LT and A", "L2 and Cross")]
    [InlineData("RT and X", "R2 and Square")]
    [InlineData("LT, RT and Start", "L2, R2 and Options")]
    [InlineData("LT and X, Y, B, left stick click", "L2 and Square, Triangle, Circle, left stick click")]
    [InlineData("A stays the game's, so you can act", "Cross stays the game's, so you can act")]
    [InlineData("The d-pad moves, A chooses, B goes back or closes it.", "The d-pad moves, Cross chooses, Circle goes back or closes it.")]
    [InlineData("Menu button plus View button", "Options button plus Touchpad button")]
    [InlineData("A category with nothing in it is skipped.", "A category with nothing in it is skipped.")]
    [InlineData("It moves. A beacon plays.", "It moves. A beacon plays.")]
    [InlineData("An Xbox pad works as it is. A PlayStation or Switch Pro pad works too.", "An Xbox pad works as it is. A PlayStation or Switch Pro pad works too.")]
    [InlineData("A Switch Pro pad works too.", "A Switch Pro pad works too.")]
    [InlineData("Right stick click", "Right stick click")]
    [InlineData("Hold LT to use these keys. Both triggers held work the same.", "Hold L2 to use these keys. Both triggers held work the same.")]
    [InlineData("LTとYで案内します", "L2とTriangleで案内します")]   // a language with no spaces: the names still found
    [InlineData("Aで決定", "Crossで決定")]
    [InlineData("LT y Y te guían", "L2 y Triangle te guían")]   // Spanish "y" is not the button
    public void TheNamesOnAPlayStationPad(string line, string said) => Assert.Equal(said, PadWords.Translate(line));

    [Theory]   // "A" opening a sentence is the English article only in English; the name picker's "A enters it" / "A l'entre" is the button
    [InlineData("A enters it, B deletes, Start finishes.", "EN", "Cross enters it, Circle deletes, Options finishes.")]
    [InlineData("Then Start again confirms it. A opens the letters.", "EN", "Then Options again confirms it. Cross opens the letters.")]
    [InlineData("A category with nothing in it is skipped.", "EN", "A category with nothing in it is skipped.")]
    [InlineData("Haut et bas pour choisir. A l'entre, B efface, Start termine.", "FR", "Haut et bas pour choisir. Croix l'entre, Rond efface, Options termine.")]
    [InlineData("Hoch und runter. A gibt ihn ein, B löscht.", "DE", "Hoch und runter. Kreuz gibt ihn ein, Kreis löscht.")]
    [InlineData("Su e giù. A la inserisce, B cancella.", "IT", "Su e giù. Croce la inserisce, Cerchio cancella.")]
    [InlineData("Año nuevo. A confirma.", "ES", "Año nuevo. Equis confirma.")]   // an accented letter is part of the word, not its edge (review 2026-12-13)
    [InlineData("Bébé dort. B efface.", "FR", "Bébé dort. Rond efface.")]
    [InlineData("LTとYで切り替え", "JP", "L2とサンカクで切り替え")]
    // each language's own names for the symbols the game prints ("la touche ○", "○ボタン"; Haru, 2026-12-13)
    [InlineData("A, B, X, Y.", "KR", "엑스, 동그라미, 네모, 세모.")]
    [InlineData("A键, B键, X键, Y键", "SC", "叉键, 圈键, 方块键, 三角键")]
    [InlineData("A键, B键, X键, Y键", "TC", "叉键, 圈键, 方塊键, 三角键")]
    [InlineData("X and Y, LB.", "EN", "Square and Triangle, L1.")]   // a language with no spaces: a kana is an edge
    // Korean: a name that now ENDS IN A CONSONANT (Options 옵션, L1 엘원, R1 알원) where the Xbox one ended in a vowel (스타트, 엘비) takes
    // the consonant form of the particle written after it (the leftovers review: "Options를" -> "Options을"); a vowel end keeps its form
    [InlineData("Start를 누르세요.", "KR", "Options을 누르세요.")]
    [InlineData("Start로 확인합니다.", "KR", "Options으로 확인합니다.")]
    [InlineData("Start와 B.", "KR", "Options과 동그라미.")]
    [InlineData("Start는 메뉴, Start가 시작.", "KR", "Options은 메뉴, Options이 시작.")]
    [InlineData("LB로 이전, RB를 눌러.", "KR", "L1으로 이전, R1을 눌러.")]
    [InlineData("LT로 이동, RT를 눌러.", "KR", "L2로 이동, R2를 눌러.")]
    [InlineData("Start 버튼.", "KR", "Options 버튼.")]
    [InlineData("Start로 확인.", "JP", "Options로 확인.")]   // only Korean has the particles
    public void TheNamesOnAPlayStationPad_ByLanguage(string line, string lang, string said) => Assert.Equal(said, PadWords.Translate(line, lang));
}
