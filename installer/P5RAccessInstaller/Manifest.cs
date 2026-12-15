using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace P5RAccessInstaller;

/// <summary>One file of a release: its path from the package root ("Mods/p5r.accessibility/p5r.accessibility.dll"), size and
/// SHA-256. The file itself lives at <c>files/&lt;sha256&gt;</c> beside the manifest, so an update fetches only what changed.</summary>
public sealed record ManifestFile(
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("size")] long Size,
    [property: JsonPropertyName("sha256")] string Sha256);

/// <summary>A release: version, notes, the files, each mod folder's version (a player's NEWER copy of a dependency is kept), and
/// the Reloaded II build it was tested with (with its SHA-256).</summary>
public sealed record Manifest(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("notes")] string Notes,
    [property: JsonPropertyName("reloadedUrl")] string ReloadedUrl,
    [property: JsonPropertyName("reloadedVersion")] string ReloadedVersion,
    [property: JsonPropertyName("reloadedSha256")] string? ReloadedSha256,
    [property: JsonPropertyName("mods")] IReadOnlyDictionary<string, string>? Mods,
    [property: JsonPropertyName("files")] IReadOnlyList<ManifestFile> Files)
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public long TotalBytes => Files.Sum(f => f.Size);

    /// <summary>The release's list, checked: every field there, every hash 64 hex characters (lower-cased); throws when not.</summary>
    public static Manifest Parse(string json)
    {
        var m = JsonSerializer.Deserialize<Manifest>(json, Options) ?? throw new InvalidDataException("The release's file list is empty.");
        if (string.IsNullOrWhiteSpace(m.Version) || string.IsNullOrWhiteSpace(m.ReloadedUrl) || m.Files is null || m.Files.Count == 0)
            throw new InvalidDataException("The release's file list is incomplete.");
        var files = new List<ManifestFile>(m.Files.Count);
        foreach (var f in m.Files)
        {
            if (f is null || string.IsNullOrWhiteSpace(f.Path) || f.Sha256 is not { Length: 64 } h || !h.All(Uri.IsHexDigit) || f.Size < 0)
                throw new InvalidDataException("The release's file list has a broken entry.");
            files.Add(f with { Sha256 = h.ToLowerInvariant() });
        }
        return m with { Notes = m.Notes ?? "", Files = files, ReloadedSha256 = m.ReloadedSha256?.ToLowerInvariant() };
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>"1.2.3", "v1.2.3" or "1.2.3-beta" as a version (the part before a "-"); 0.0 when it is not one.</summary>
    public static System.Version ParseVersion(string? v)
    {
        string s = (v ?? "").Trim().TrimStart('v', 'V');
        int dash = s.IndexOf('-');
        if (dash >= 0) s = s[..dash];
        return System.Version.TryParse(s, out var r) ? r : new System.Version(0, 0);
    }

    public static string Sha256Of(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    }
}

/// <summary>Where a release comes from: heavenay.com, or a local folder laid out the same way (testing before an upload).</summary>
public sealed class ReleaseSource
{
    readonly string _root;
    readonly string? _mirror;
    readonly HttpClient _http;

    /// <param name="mirror">The same files elsewhere, tried first for each file (the hash decides; the root when it fails).</param>
    public ReleaseSource(string root, HttpClient http, string? mirror = null)
    {
        _root = root.EndsWith('/') || root.EndsWith('\\') ? root : root + "/";
        _http = http;
        _mirror = mirror;
    }

    bool IsLocal => !_root.StartsWith("http", StringComparison.OrdinalIgnoreCase);
    public string Describe => IsLocal ? "a local folder" : new Uri(_root).Host;

    /// <summary>The release's list; a server that does not answer in 30 s counts as unreachable (the window must not hang).</summary>
    public Task<Manifest> ManifestAsync(CancellationToken ct) => ListAsync(Product.ManifestFile, ct);

    /// <summary>The Testing version's list; null when there is none or it cannot be read: only Stable is offered then.</summary>
    public async Task<Manifest?> TestingAsync(CancellationToken ct)
    {
        try { return await ListAsync(Product.TestingManifestFile, ct); }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }

    async Task<Manifest> ListAsync(string file, CancellationToken ct)
    {
        if (IsLocal) return Manifest.Parse(await File.ReadAllTextAsync(Path.Combine(_root, file), ct));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        return Manifest.Parse(await _http.GetStringAsync(_root + file, cts.Token));
    }

    /// <summary>Copies the file with this hash to <paramref name="dest"/>, checking the hash on arrival; nothing is left behind when it
    /// fails. The mirror first when there is one; any failure there (missing, damaged, unreachable) tries the root.</summary>
    public async Task FetchAsync(ManifestFile f, string dest, CancellationToken ct)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest)!);
        if (_mirror != null && !IsLocal && !_mirrorOff)
        {
            try
            {
                await FetchFromAsync(_mirror, f, dest, ct, TimeSpan.FromMinutes(2));
                Interlocked.Exchange(ref _mirrorFails, 0);
                return;
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // a mirror that keeps failing (blocked, unreachable) is left for the rest of the run: each try would cost a
                // timeout per file (review, 2026-10-30)
                if (Interlocked.Increment(ref _mirrorFails) >= MirrorFailsToStop) _mirrorOff = true;
            }
        }
        await FetchFromAsync(_root, f, dest, ct, TimeSpan.FromMinutes(10));
    }

    const int MirrorFailsToStop = 8;   // one per download running at once
    volatile bool _mirrorOff;
    int _mirrorFails;

    /// <param name="limit">The whole file's time, the body included (HttpClient.Timeout stops at the headers with ResponseHeadersRead:
    /// a server that stalls after them held the download forever; review, 2026-10-30).</param>
    async Task FetchFromAsync(string root, ManifestFile f, string dest, CancellationToken ct, TimeSpan limit)
    {
        string tmp = dest + ".download";
        try
        {
            if (IsLocal) File.Copy(Path.Combine(root, "files", f.Sha256), tmp, true);
            else
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(limit);
                using var r = await _http.GetAsync(root + "files/" + f.Sha256, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                r.EnsureSuccessStatusCode();
                await using (var o = File.Create(tmp)) await r.Content.CopyToAsync(o, cts.Token);
            }
            if (Manifest.Sha256Of(tmp) != f.Sha256) throw new InvalidDataException($"{f.Path} arrived damaged; run the installer again.");
            File.Move(tmp, dest, true);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try { File.Delete(tmp); } catch (Exception) { }
            throw new TimeoutException($"{f.Path} took too long to download; run the installer again.");
        }
        catch
        {
            try { File.Delete(tmp); } catch (Exception) { }
            throw;
        }
    }
}
