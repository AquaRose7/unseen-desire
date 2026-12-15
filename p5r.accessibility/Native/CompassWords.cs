namespace p5r.accessibility.Native;

/// <summary>
/// The camera's direction in 16 compass words (Haru, 2026-10-17: turning the camera yourself, "you'll hear it like north north
/// east"). Game yaw convention (FLD_CAMERA_GET_YAW, camWork + 0x304): north = 180, east = 90, south = 0, west = 270; a BEARING
/// here is clockwise from north (north 0, east 90). Pure (modtests).
/// </summary>
internal static class CompassWords
{
    // in the game's language (Components.ModWords; mod_words.txt compass16.0 - 15)
    private static string[] Names => _names.Value;
    private static readonly Components.PerLanguage<string[]> _names = new(() => Components.ModWords.List("compass16",
        "north", "north north east", "north east", "east north east", "east", "east south east", "south east", "south south east",
        "south", "south south west", "south west", "west south west", "west", "west north west", "north west", "north north west"));

    internal static float BearingOf(float gameYawDeg) => ((180f - gameYawDeg) % 360f + 360f) % 360f;

    /// <summary>A yaw as the nearest of the 8 compass points, a bearing (0, 45 … 315) — the map cursor's "ahead".</summary>
    internal static float Bearing8(float gameYawDeg) => MathF.Round(BearingOf(gameYawDeg) / 45f) * 45f % 360f;
    internal static float YawOfBearing(float bearingDeg) => ((180f - bearingDeg) % 360f + 360f) % 360f;

    /// <summary>0 = north … 15 = north north west, the nearest of the 16 points.</summary>
    internal static int Wind16(float gameYawDeg) => (int)MathF.Round(BearingOf(gameYawDeg) / 22.5f) % 16;

    internal static string Name16(int wind) => Names[(wind % 16 + 16) % 16];

    /// <summary>The next main direction (north / east / south / west) clockwise (<paramref name="dir"/> = 1) or anticlockwise
    /// (-1) from a yaw — Shift + L / J — at least a degree on, so a yaw just short of east turns past it.</summary>
    internal static float NextQuarterYaw(float gameYawDeg, int dir)
    {
        float b = BearingOf(gameYawDeg);
        float target = dir > 0 ? (MathF.Floor((b + 1f) / 90f) + 1f) * 90f : (MathF.Ceiling((b - 1f) / 90f) - 1f) * 90f;
        return YawOfBearing(target);
    }
}
