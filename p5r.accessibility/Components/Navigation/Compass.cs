namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// Compass words for world directions. Measured 2026-09-19 in Shujin (RE_FINDINGS.md §24) by
/// setting FLD_MODEL_GET_Y_ROTATE against the minimap's arrow in four facings: the game's yaw
/// is degrees with 0 = +Z and 90 = +X, the minimap does not turn with the camera, and on it
/// **up is -Z, right is +X**. "North" here means the top of the game's own map.
/// </summary>
internal static class Compass
{
    private static readonly string[] English = { "north", "north east", "east", "south east", "south", "south west", "west", "north west" };

    /// <summary>An English wind ("north east", as the walk map's names are built) in the game's language.</summary>
    internal static string Say(string englishWind) => Array.IndexOf(English, englishWind) is var i and >= 0 ? Winds[i] : englishWind;

    // in the game's language (ModWords; mod_words.txt compass8.0 - 7)
    private static string[] Winds => ModWords.List("compass8", "north", "north east", "east", "south east", "south", "south west", "west", "north west");

    /// <summary>The direction of a world-space offset (dx, dz) from the listener.</summary>
    internal static string Toward(float dx, float dz) => Word(MathF.Atan2(dx, -dz) * 180f / MathF.PI);

    /// <summary>The direction a model with this game yaw is facing.</summary>
    internal static string Facing(float gameYawDegrees) => Word(180f - gameYawDegrees);

    private static string Word(float bearing)
    {
        bearing = (bearing % 360f + 360f) % 360f;
        return Winds[(int)MathF.Round(bearing / 45f) % 8];
    }
}
