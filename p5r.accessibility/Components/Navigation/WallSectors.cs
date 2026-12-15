namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The four wall voices' QUARTERS against the camera — ahead, behind, left, right — which the doors and stairs are sorted into
/// by their own angle (WallTones plays each from its exact direction). Pure (modtests).
/// ⚠ Tried and REMOVED 2026-10-17: the WALLS by quarters too (each voice the nearest wall in its quarter, from its angle). A
/// slanted wall then sounded where the way straight out was OPEN (20 % of a West Building walk) and Haru could no longer tell
/// the free way; the walls are measured straight out again.
/// </summary>
internal static class WallSectors
{
    /// <summary>The voices' quarter centres, clockwise from the camera's forward: ahead, behind, left, right.</summary>
    internal static readonly float[] Centres = { 0f, 180f, 270f, 90f };

    /// <summary>The voice whose quarter holds a camera-relative azimuth: 0 ahead (-45..45), 3 right (45..135),
    /// 1 behind (135..225), 2 left (225..315).</summary>
    internal static int QuarterOf(float azimuthDeg)
    {
        float a = ((azimuthDeg % 360f) + 360f) % 360f;
        return a < 45f || a >= 315f ? 0 : a < 135f ? 3 : a < 225f ? 1 : 2;
    }
}
