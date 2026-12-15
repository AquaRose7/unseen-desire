using p5r.accessibility.Input;
using Xunit;

namespace modtests;

/// <summary>The player's own move ends a walk (Haru, 2026-11-12: "let's make it stop the auto walk"; plan Task 3): a movement key NEWLY down,
/// or the real left stick NEWLY past its dead zone — never one already held as the walk began, nor a worn stick resting past it.</summary>
public class PlayerMoveTests
{
    private static readonly int[] Wasd = { 0x11, 0x1F, 0x1E, 0x20 };   // W S A D

    private static ulong[] Down(params int[] diks)
    {
        var words = new ulong[32];
        foreach (int d in diks) words[d >> 3] |= 0x80UL << ((d & 7) * 8);
        return words;
    }

    [Fact]
    public void NewKeyIsAMove() => Assert.True(PlayerMove.KeyMove(Down(0x11), Down(), Wasd));

    [Fact]
    public void HeldBeforeTheWalkIsNotAMove() => Assert.False(PlayerMove.KeyMove(Down(0x11), Down(0x11), Wasd));

    [Fact]
    public void OtherKeysAreNot() => Assert.False(PlayerMove.KeyMove(Down(0x0E, 0x2A), Down(), Wasd));   // Backspace, Shift

    [Fact]
    public void ASecondMoveKeyWhileOneIsHeldIsAMove() => Assert.True(PlayerMove.KeyMove(Down(0x11, 0x20), Down(0x11), Wasd));

    // the pad's reads one after another, as InputBlock's hook calls it (armed kept per pad)
    private static bool[] Moves(params (short X, short Y)[] reads)
    {
        bool armed = false;
        var moves = new bool[reads.Length];
        for (int i = 0; i < reads.Length; i++) moves[i] = PlayerMove.StickMove(reads[i].X, reads[i].Y, ref armed);
        return moves;
    }

    [Fact]
    public void StickPushedFromRestIsAMove() => Assert.Equal(new[] { false, true, false }, Moves((0, 0), (0, 20000), (0, 20000)));

    [Fact]
    public void StickHeldAsTheWalkBeganIsNot() => Assert.Equal(new[] { false, false }, Moves((9000, 0), (20000, 0)));

    [Fact]
    public void StickInsideDeadZoneIsNot() => Assert.Equal(new[] { false, false }, Moves((0, 0), (5000, -5000)));

    [Fact]
    public void StickWaveringRoundTheDeadZoneIsOneMoveNotOnePerCrossing()
        => Assert.Equal(new[] { false, true, false, false, false, false }, Moves((0, 0), (7900, 0), (7800, 0), (7900, 0), (7800, 0), (7900, 0)));

    [Fact]
    public void StickBackAtRestThenPushedAgainIsASecondMove()
        => Assert.Equal(new[] { false, true, false, true }, Moves((0, 0), (0, -20000), (1000, 1000), (-20000, 0)));

    [Fact]
    public void MovementKeysAndShiftAreGivenBackOthersNot()
    {
        Assert.True(PlayerMove.GivenBack(0x11, Wasd));    // W
        Assert.True(PlayerMove.GivenBack(0x2A, Wasd));    // left Shift: run
        Assert.True(PlayerMove.GivenBack(0x36, Wasd));    // right Shift
        Assert.False(PlayerMove.GivenBack(0x0E, Wasd));   // Backspace
        Assert.False(PlayerMove.GivenBack(0x1C, Wasd));   // Enter: confirm stays hidden until let go
    }
}
