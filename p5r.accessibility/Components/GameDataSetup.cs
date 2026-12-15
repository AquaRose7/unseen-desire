using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// A MANUAL install (the zip copied into Reloaded II by hand) has no GameData: on its first start the mod extracts it itself
/// from the player's own CPKs, on a background thread, while the game boots (a few seconds; the installer does the same at
/// install, <see cref="GameDataFiles"/> is the one list both use). Said, queued: "preparing" and "ready", or why it failed.
/// The game opens its CPKs for reading only, so they are read beside it.
/// </summary>
internal static class GameDataSetup
{
    /// <summary>The extraction is running: the title's "game data is missing" waits for it.</summary>
    internal static volatile bool Extracting;

    internal static void StartIfMissing()
    {
        if (GameDataReady || GameDataCustom) return;   // a config's own folder: never extracted beside it
        string game = Path.GetDirectoryName(Environment.ProcessPath ?? "") ?? "";
        if (!File.Exists(Path.Combine(game, "CPK", "BASE.CPK"))) { LogError($"[GameData] no CPK folder beside the game ({game}): nothing extracted"); return; }
        Extracting = true;
        new Thread(() => Run(game)) { IsBackground = true, Name = "P5RAccess.GameData", Priority = ThreadPriority.BelowNormal }.Start();
    }

    private static void Run(string game)
    {
        try
        {
            Speech.SayEventAsync(ModWords.Get("data.preparing", "Unseen Desire is preparing its game data from your game. This takes a few seconds."));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int n = GameDataFiles.Extract(ModDir, game, line => Log($"[GameData] {line}"), null, CancellationToken.None);
            GameDataReady = GameDataFiles.Ready(ModDir, game);
            Log($"[GameData] extracted {n} files in {watch.ElapsedMilliseconds} ms into {Path.Combine(ModDir, GameDataFiles.Folder)}");
            Speech.SayEventAsync(GameDataReady ? ModWords.Get("data.ready", "The game data is ready.") : ModWords.Get("data.failed", "The game data could not be prepared. Run the installer to extract it."));
        }
        catch (Exception ex)
        {
            LogError($"[GameData] extraction failed: {ex.GetType().Name}: {ex.Message}");
            Speech.SayEventAsync(ModWords.Fill("data.failed_why", "The game data could not be prepared: {s1} Run the installer to extract it.", ("s1", ex.Message)));
        }
        finally { Extracting = false; }
    }
}
