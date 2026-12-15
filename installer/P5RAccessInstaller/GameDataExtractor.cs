using p5r.accessibility.Native;

namespace P5RAccessInstaller;

/// <summary>The game data's extraction at install: <see cref="GameDataFiles"/> (the mod's own file, linked in), with the window's
/// log and progress.</summary>
public static class GameDataExtractor
{
    public const string Folder = GameDataFiles.Folder;
    public const long ApproxBytes = GameDataFiles.ApproxBytes;

    /// <summary>Extracted from this game by these rules (its stamp), or a developer's link with files.</summary>
    public static bool Ready(string modDir, string gameDir) => GameDataFiles.Ready(modDir, gameDir);

    /// <summary>False when the GameData is a link to another folder (never extracted into, replaced or deleted).</summary>
    public static bool CanExtract(string modDir) => !GameDataFiles.IsLink(Path.Combine(modDir, Folder));

    public static int Extract(string modDir, string gameDir, IUserInteraction ui, CancellationToken ct)
        => GameDataFiles.Extract(modDir, gameDir, ui.Log, ui.Progress, ct);
}
