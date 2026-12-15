using System.Text.Json;

namespace P5RAccessInstaller;

/// <summary>
/// Brings the installed mod folders to a release, FILE BY FILE (Haru, 2026-10-29: "only check the updated files when updating so
/// not all the files will get changed"): a file is downloaded only when it is missing or its SHA-256 differs.
///   · OUR mod's folder is always brought to the release.
///   · A DEPENDENCY's folder (p5rpc.modloader, p5rpc.lib, the file emulators … shipped with the release) is left alone when the
///     player has a NEWER version of it (its ModConfig.json's ModVersion against the release's) — other mods may need it
///     (review, 2026-10-29); same, older or missing = brought to the release.
///   · Files the last release put in OUR folder and this one no longer has are removed, only if untouched since; nothing else
///     is ever deleted. The player's own files (mod_settings.json, the extracted GameData) are in no release.
/// The release's list is kept as <see cref="InstalledList"/> in the mod's folder: the installed version and the stale-file check
/// read it.
/// </summary>
public sealed class PackageSync
{
    public const string InstalledList = "installed_release.json";
    const string ModsPrefix = "Mods/";

    readonly IUserInteraction _ui;
    readonly ReleaseSource _source;

    public PackageSync(IUserInteraction ui, ReleaseSource source) { _ui = ui; _source = source; }

    /// <summary>"Mods/&lt;id&gt;/x/y.dll" → the file under Reloaded's Mods folder; null for a path outside it (refused).</summary>
    public static string? Destination(string modsDir, string path)
    {
        if (!path.StartsWith(ModsPrefix, StringComparison.Ordinal)) return null;
        string rel = path[ModsPrefix.Length..].Replace('/', '\\');
        string full = Path.GetFullPath(Path.Combine(modsDir, rel));
        string root = Path.GetFullPath(modsDir).TrimEnd('\\') + "\\";
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;   // no "..\" out of the Mods folder
    }

    /// <summary>"Mods/&lt;folder&gt;/…" → the folder.</summary>
    static string FolderOf(string path) => path.Length > ModsPrefix.Length && path.IndexOf('/', ModsPrefix.Length) is int i and > 0
        ? path[ModsPrefix.Length..i] : "";

    public static Manifest? Installed(string modsDir)
    {
        try
        {
            string p = Path.Combine(modsDir, Product.ModId, InstalledList);
            return File.Exists(p) ? Manifest.Parse(File.ReadAllText(p)) : null;
        }
        catch (Exception) { return null; }   // unreadable: treated as not installed, every file checked
    }

    /// <summary>A mod folder's ModVersion, or null (no folder, no or a broken ModConfig.json).</summary>
    static string? InstalledVersion(string modsDir, string folder)
    {
        try
        {
            string p = Path.Combine(modsDir, folder, "ModConfig.json");
            if (!File.Exists(p)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            return doc.RootElement.TryGetProperty("ModVersion", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        }
        catch (Exception) { return null; }
    }

    /// <summary>The files to download (missing, or of another size or hash — every one with <paramref name="force"/>, a reinstall),
    /// and the dependency folders kept because the player's copy is newer (folder, its version).</summary>
    public (List<(ManifestFile File, string Dest)> Todo, List<(string Folder, string Version)> KeptNewer) Plan(Manifest release, string modsDir, bool force = false)
    {
        var todo = new List<(ManifestFile, string)>();
        var kept = new List<(string, string)>();
        var keep = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in release.Files)
        {
            string dest = Destination(modsDir, f.Path) ?? throw new InvalidDataException($"The release names a file outside the Mods folder: {f.Path}");
            string folder = FolderOf(f.Path);
            if (!folder.Equals(Product.ModId, StringComparison.OrdinalIgnoreCase))
            {
                if (!keep.TryGetValue(folder, out bool skip))
                {
                    string? theirs = InstalledVersion(modsDir, folder), ours = release.Mods?.GetValueOrDefault(folder);
                    skip = theirs != null && ours != null && Manifest.ParseVersion(theirs) > Manifest.ParseVersion(ours);
                    keep[folder] = skip;
                    if (skip) kept.Add((folder, theirs!));
                }
                if (skip) continue;
            }
            var info = new FileInfo(dest);
            if (force || !info.Exists || info.Length != f.Size || Manifest.Sha256Of(dest) != f.Sha256) todo.Add((f, dest));
        }
        return (todo, kept);
    }

    public async Task<int> ApplyAsync(Manifest release, string modsDir, List<(ManifestFile File, string Dest)> todo, CancellationToken ct)
    {
        // eight at once: thousands of small files, each one a round trip (one after another took minutes, release day 2026-10-30)
        long total = Math.Max(1, todo.Sum(t => t.File.Size)), done = 0;
        var report = new object();
        await Parallel.ForEachAsync(todo, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = ct }, async (t, token) =>
        {
            await _source.FetchAsync(t.File, t.Dest, token);
            lock (report)
            {
                done += t.File.Size;
                _ui.Progress("Downloading the mod's files", (int)(done * 100 / total));
            }
        });
        int removed = RemoveStale(release, modsDir);
        Directory.CreateDirectory(Path.Combine(modsDir, Product.ModId));
        string list = Path.Combine(modsDir, Product.ModId, InstalledList);
        File.WriteAllText(list + ".tmp", release.ToJson());
        File.Move(list + ".tmp", list, true);
        return removed;
    }

    /// <summary>Files the previous release put in OUR folder that this one does not have, deleted when still as installed; then the
    /// folders they leave empty.</summary>
    int RemoveStale(Manifest release, string modsDir)
    {
        var old = Installed(modsDir);
        if (old == null) return 0;
        var keep = new HashSet<string>(release.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
        string ourRoot = Path.GetFullPath(Path.Combine(modsDir, Product.ModId));
        int n = 0;
        foreach (var f in old.Files)
        {
            if (keep.Contains(f.Path) || !FolderOf(f.Path).Equals(Product.ModId, StringComparison.OrdinalIgnoreCase)) continue;
            if (Destination(modsDir, f.Path) is not { } p || !File.Exists(p)) continue;
            try
            {
                if (Manifest.Sha256Of(p) != f.Sha256) continue;
                File.Delete(p);
                n++;
                for (var dir = Path.GetDirectoryName(p); dir != null && dir.Length > ourRoot.Length
                     && dir.StartsWith(ourRoot, StringComparison.OrdinalIgnoreCase) && !Directory.EnumerateFileSystemEntries(dir).Any();
                     dir = Path.GetDirectoryName(dir))
                    Directory.Delete(dir);
            }
            catch (Exception) { }   // locked or read-only: left; the update itself goes on
        }
        return n;
    }
}
