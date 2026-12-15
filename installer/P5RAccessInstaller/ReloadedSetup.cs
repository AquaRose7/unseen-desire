using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace P5RAccessInstaller;

/// <summary>Reloaded II as the installer uses it: its launcher, its Mods and Apps folders.</summary>
public sealed record ReloadedInfo(string LauncherPath, string ModsDir, string AppsDir)
{
    public string RootDir => Path.GetDirectoryName(LauncherPath)!;
}

/// <summary>
/// Reloaded II, WITHOUT its own setup program (Haru, 2026-10-29: players of the P4G installer found Reloaded installed where its
/// setup put it; its window is hard to use blind). Reloaded keeps ONE settings file for the whole PC, %AppData%\
/// Reloaded-Mod-Loader-II\ReloadedII.json — the launcher, the loader and the Mods / Apps folders. So:
///   · a Reloaded already there (that file names a launcher that exists) is used as it is, the mod added to it;
///   · else its portable release (Release.zip, the official GitHub build) is unpacked into the folder the player chose, and
///     that file is written pointing at it — the same settings its first start would write, its first-run guide skipped.
/// </summary>
public static class ReloadedSetup
{
    /// <summary>A test install's own settings file (<see cref="Options.TestDir"/>); null = the PC's.</summary>
    public static string? ConfigOverride { get; set; }

    public static string ConfigPath => ConfigOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                                    "Reloaded-Mod-Loader-II", "ReloadedII.json");

    public static ReloadedInfo? FindExisting()
    {
        try
        {
            if (!File.Exists(ConfigPath)) return null;
            var root = JsonNode.Parse(File.ReadAllText(ConfigPath)) as JsonObject;
            string? launcher = root?["LauncherPath"]?.GetValue<string>(), mods = root?["ModConfigDirectory"]?.GetValue<string>(),
                    apps = root?["ApplicationConfigDirectory"]?.GetValue<string>();
            if (launcher == null || mods == null || apps == null || !File.Exists(launcher)) return null;
            return new ReloadedInfo(launcher, mods, apps);
        }
        catch (Exception) { return null; }   // unreadable: as if none (the install then says so before writing anything)
    }

    /// <summary>True when the settings file exists at all (even one naming a launcher that is gone): never overwritten.</summary>
    public static bool ConfigExists => File.Exists(ConfigPath);

    static JsonObject? ReadConfig()
    {
        try { return File.Exists(ConfigPath) ? JsonNode.Parse(File.ReadAllText(ConfigPath)) as JsonObject : null; }
        catch (Exception) { return null; }
    }

    /// <summary>A true / false setting, or null when absent or of another type (a hand-edited file must not stop the installer: review 28).</summary>
    static bool? BoolAt(JsonObject root, string key) => root[key] is JsonValue v && v.TryGetValue(out bool b) ? b : null;

    /// <summary>Reloaded's console window shows (its own setting; true when the file does not say, as Reloaded reads it); null without a file.</summary>
    public static bool? ShowConsole => ReadConfig() is { } root ? BoolAt(root, "ShowConsole") ?? true : null;

    /// <summary>Reloaded's 64-bit bootstrapper (the DLL its "Deploy ASI Loader" copies as an ASI plugin), or null.</summary>
    public static string? Bootstrapper64 => ReadConfig()?["Bootstrapper64Path"] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    /// <summary>Sets Reloaded's own "ShowConsole" in its settings file, every other setting kept as it is (Haru, 2026-12-06: the console a
    /// check box). False when the file cannot be read.</summary>
    public static bool SetShowConsole(bool show)
    {
        if (ReadConfig() is not { } root) return false;
        if ((BoolAt(root, "ShowConsole") ?? true) == show) return true;
        root["ShowConsole"] = show;
        try
        {
            // paths keep their own letters (the default encoder writes non-ASCII and '+' as \uXXXX: valid, but no longer readable)
            File.WriteAllText(ConfigPath + ".tmp", root.ToJsonString(new JsonSerializerOptions
                { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            File.Move(ConfigPath + ".tmp", ConfigPath, true);
            return true;
        }
        catch (Exception) { return false; }
    }

    public static async Task<ReloadedInfo> InstallPortableAsync(string root, Manifest release, HttpClient http, IUserInteraction ui, CancellationToken ct)
    {
        Directory.CreateDirectory(root);
        string tmpDir = Path.Combine(Path.GetTempPath(), "UnseenDesire-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        string zip = Path.Combine(tmpDir, $"Reloaded-II-{release.ReloadedVersion}.zip");
        try
        {
            ui.Log($"Downloading Reloaded II {release.ReloadedVersion} from its official page on GitHub (about 25 MB)...");
            using (var r = await http.GetAsync(release.ReloadedUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                r.EnsureSuccessStatusCode();
                long total = r.Content.Headers.ContentLength ?? 25_000_000, got = 0;
                await using var src = await r.Content.ReadAsStreamAsync(ct);
                await using var dst = File.Create(zip);
                var buf = new byte[81920];
                for (int n; (n = await src.ReadAsync(buf, ct)) > 0;)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    got += n;
                    ui.Progress("Downloading Reloaded II", (int)(got * 100 / Math.Max(1, total)));
                }
            }
            // the build the release was tested with, byte for byte (the release's list carries its SHA-256)
            if (release.ReloadedSha256 != null && Manifest.Sha256Of(zip) != release.ReloadedSha256)
                throw new InvalidDataException("Reloaded II's download is not the expected file. Check your connection, then run the installer again.");
            ui.Log($"Unpacking Reloaded II into {root} ...");
            ZipFile.ExtractToDirectory(zip, root, overwriteFiles: true);
        }
        finally
        {
            try { Directory.Delete(tmpDir, recursive: true); } catch (Exception) { }
        }
        string launcher = Path.Combine(root, "Reloaded-II.exe");
        if (!File.Exists(launcher)) throw new InvalidDataException("Reloaded II's download did not contain Reloaded-II.exe.");

        var info = new ReloadedInfo(launcher, Path.Combine(root, "Mods"), Path.Combine(root, "Apps"));
        foreach (var d in new[] { info.ModsDir, info.AppsDir, Path.Combine(root, "User", "Mods"), Path.Combine(root, "User", "Misc"), Path.Combine(root, "Plugins") })
            Directory.CreateDirectory(d);
        WriteConfig(root, info);
        return info;
    }

    static void WriteConfig(string root, ReloadedInfo info)
    {
        var cfg = new JsonObject
        {
            ["LoaderPath32"] = Path.Combine(root, "Loader", "x86", "Reloaded.Mod.Loader.dll"),
            ["LoaderPath64"] = Path.Combine(root, "Loader", "x64", "Reloaded.Mod.Loader.dll"),
            ["LauncherPath"] = info.LauncherPath,
            ["Bootstrapper32Path"] = Path.Combine(root, "Loader", "x86", "Bootstrapper", "Reloaded.Mod.Loader.Bootstrapper.dll"),
            ["Bootstrapper64Path"] = Path.Combine(root, "Loader", "x64", "Bootstrapper", "Reloaded.Mod.Loader.Bootstrapper.dll"),
            ["ApplicationConfigDirectory"] = info.AppsDir,
            ["ModUserConfigDirectory"] = Path.Combine(root, "User", "Mods"),
            ["MiscConfigDirectory"] = Path.Combine(root, "User", "Misc"),
            ["PluginConfigDirectory"] = Path.Combine(root, "Plugins"),
            ["ModConfigDirectory"] = info.ModsDir,
            ["EnabledPlugins"] = new JsonArray(),
            ["LanguageFile"] = Path.Combine(root, "Assets", "Languages", "en-GB.xaml"),
            ["ThemeFile"] = Path.Combine(root, "Theme", "Default.xaml"),
            ["FirstLaunch"] = false,
            ["ShowConsole"] = false,
        };
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        File.WriteAllText(ConfigPath + ".tmp", cfg.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(ConfigPath + ".tmp", ConfigPath, true);   // never a half-written settings file (review, 2026-10-29)
    }
}
