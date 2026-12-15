namespace p5r.accessibility;

/// <summary>The mod's Utils as far as the compiled-in files need it: no game, no Reloaded logger.</summary>
internal static class Utils
{
    internal static string ModDir = "";
    internal static void Log(string message) { }
    internal static void LogDebug(string message) { }
    internal static void LogError(string message) { }
    internal static string DataPath(string fileName, string dbSubdir = "") => fileName;
}
