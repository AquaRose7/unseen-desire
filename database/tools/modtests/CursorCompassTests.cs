using System.Numerics;
using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Native;
using Xunit;

namespace modtests;

// The top-down map cursor's eight ways (Haru, 2026-11-25: "move in 8 directions", "always north"): I north, L east, K south, J west; a key held
// beside the pressed one makes the diagonal; the pad's right stick by its own angle. North = -z, east = +x.
public class CursorCompassTests
{
    private static void Is(float x, float z, Vector2 v)
    {
        Assert.Equal(x, v.X, 3);
        Assert.Equal(z, v.Y, 3);
    }

    private const float D = 0.70710677f;

    [Fact] public void I_IsNorth() => Is(0, -1, CursorCompass.Way(0, true, false, false, false));
    [Fact] public void L_IsEast() => Is(1, 0, CursorCompass.Way(90, false, false, false, true));
    [Fact] public void K_IsSouth() => Is(0, 1, CursorCompass.Way(180, false, true, false, false));
    [Fact] public void J_IsWest() => Is(-1, 0, CursorCompass.Way(-90, false, false, true, false));

    [Fact] public void I_WithL_IsNorthEast() => Is(D, -D, CursorCompass.Way(0, true, false, false, true));
    [Fact] public void L_WithI_IsNorthEast_TheSameWay() => Is(D, -D, CursorCompass.Way(90, true, false, false, true));
    [Fact] public void I_WithJ_IsNorthWest() => Is(-D, -D, CursorCompass.Way(0, true, false, true, false));
    [Fact] public void J_WithI_IsNorthWest() => Is(-D, -D, CursorCompass.Way(-90, true, false, true, false));
    [Fact] public void K_WithL_IsSouthEast() => Is(D, D, CursorCompass.Way(180, false, true, false, true));
    [Fact] public void L_WithK_IsSouthEast() => Is(D, D, CursorCompass.Way(90, false, true, false, true));
    [Fact] public void K_WithJ_IsSouthWest() => Is(-D, D, CursorCompass.Way(180, false, true, true, false));
    [Fact] public void J_WithK_IsSouthWest() => Is(-D, D, CursorCompass.Way(270, false, true, true, false));

    [Fact] public void BothSidesHeld_KeepsTheKey() => Is(0, -1, CursorCompass.Way(0, true, false, true, true));
    [Fact] public void TheOppositeKeyHeld_KeepsTheKey() => Is(0, -1, CursorCompass.Way(0, true, true, false, false));

    [Fact] public void Stick_UpRight_IsNorthEast() => Is(D, -D, CursorCompass.Way(0, false, false, false, false, (0.7f, 0.7f)));
    [Fact] public void Stick_StraightUp_IsNorth() => Is(0, -1, CursorCompass.Way(0, false, false, false, false, (0.05f, 0.9f)));
    [Fact] public void Stick_DownLeft_IsSouthWest() => Is(-D, D, CursorCompass.Way(180, false, false, false, false, (-0.7f, -0.7f)));
    [Fact] public void Stick_TooSmall_UsesTheKeys() => Is(D, -D, CursorCompass.Way(0, false, false, false, true, (0.2f, 0.2f)));
    [Fact] public void Stick_FarFromItsKey_IsTheKeysWay() => Is(0, -1, CursorCompass.Way(0, false, false, false, false, (0f, -0.9f)));

    [Fact] public void Diagonal_Detected()
    {
        Assert.True(CursorCompass.IsDiagonal(CursorCompass.Way(0, true, false, false, true)));
        Assert.False(CursorCompass.IsDiagonal(CursorCompass.Way(0, true, false, false, false)));
    }

    // the north-up frame the cursor's sounds are placed in: north ahead, east right
    [Fact] public void NorthFrame_NorthEast_IsAheadRight() => Assert.Equal(45f, Bearing.Of(Bearing.NorthYaw, 300, 0, -300).azimuthDeg, 2);
    [Fact] public void NorthAxes_ForwardIsNorth_RightIsEast()
    {
        var (f, r) = Bearing.Axes(Bearing.NorthYaw);
        Assert.Equal(0f, f.x, 3); Assert.Equal(-1f, f.z, 3);
        Assert.Equal(1f, r.x, 3); Assert.Equal(0f, r.z, 3);
    }
    [Fact] public void NorthRelative_SouthIsBehind() => Assert.Equal(-1f, Bearing.Relative(Bearing.NorthYaw, 0, 400).ahead, 3);
}
