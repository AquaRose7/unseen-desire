using p5r.accessibility.Input;
using Xunit;

namespace modtests;

/// <summary>The pad the mod presents to a keyboard player's game (plan `2026-11-12-stick-walk.md`, Task 1): it answers XInput user 0 only
/// while nothing else does — never beside a real pad or PadBridge's, which would double every press.</summary>
public class VirtualPadTests
{
    private const uint Disconnected = 0x48F, Success = 0;

    [Fact]
    public void AnswersUserZeroWhenNothingIsThere() => Assert.True(VirtualPad.ShouldAnswer(0, Disconnected, bridgeServing: false));

    [Fact]
    public void StepsAsideForARealPad() => Assert.False(VirtualPad.ShouldAnswer(0, Success, bridgeServing: false));

    [Fact]
    public void StepsAsideForTheBridge() => Assert.False(VirtualPad.ShouldAnswer(0, Disconnected, bridgeServing: true));

    [Fact]
    public void OnlyUserZero() => Assert.False(VirtualPad.ShouldAnswer(1, Disconnected, bridgeServing: false));

    // The keyboard's way back after a walk (live, 2026-11-12: one read of Scroll Lock turned the game's device flag from pad to keyboard):
    // the kick presses it for exactly its reads, then never again, and says when it has gone.
    [Fact]
    public unsafe void TheKickPressesScrollLockForItsReadsOnly()
    {
        byte* keys = stackalloc byte[256];
        StickFeed.Clear();
        StickFeed.Kick(2);
        Assert.False(StickFeed.Kicked);
        for (int read = 0; read < 3; read++)
        {
            new Span<byte>(keys, 256).Clear();
            StickFeed.IntoKeys(keys);
            Assert.Equal(read < 2 ? 0x80 : 0, keys[0x46]);
        }
        Assert.True(StickFeed.Kicked);
    }

    [Fact]
    public unsafe void TheAnswerIsAnIdlePad()
    {
        byte* state = stackalloc byte[16];
        for (int i = 0; i < 16; i++) state[i] = 0xAB;
        VirtualPad.Fill((nint)state);
        for (int i = 4; i < 16; i++) Assert.Equal(0, state[i]);   // no button, no trigger, both sticks centred
    }

    // THE PACKET NUMBER (live, 2026-11-12): a number raised on EVERY read left Joker standing under a full push (8 cm in 1.2 s), while
    // the background server's pad — raised only when its state changes, as a real device's — walked him 2.1 m. A stamped state keeps
    // its number until the state itself changes.
    [Fact]
    public unsafe void SameStateKeepsItsPacket()
    {
        byte* state = stackalloc byte[16];
        VirtualPad.Fill((nint)state); VirtualPad.Stamp(2, (nint)state);
        uint first = *(uint*)state;
        VirtualPad.Fill((nint)state); VirtualPad.Stamp(2, (nint)state);
        Assert.Equal(first, *(uint*)state);
    }

    [Fact]
    public unsafe void ChangedStateRaisesThePacket()
    {
        byte* state = stackalloc byte[16];
        VirtualPad.Fill((nint)state); VirtualPad.Stamp(3, (nint)state);
        uint first = *(uint*)state;
        *(short*)((nint)state + 10) = 32767;                     // the left stick pushed up
        VirtualPad.Stamp(3, (nint)state);
        uint pushed = *(uint*)state;
        Assert.NotEqual(first, pushed);
        VirtualPad.Stamp(3, (nint)state);                        // held: the same number
        Assert.Equal(pushed, *(uint*)state);
    }
}
