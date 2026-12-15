using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// CHECK FOR UPDATES (Haru, 2026-12-05: "can we make a check for updates button?"): the site's two version lists read from heavenay.com, as the
/// installer reads them (installer Product.BaseUrl: manifest.json and testing/manifest.json; the mirror holds no lists - 404), both at once and
/// only their FIRST BYTES (each list is ~600 KB with the release's files, the version its first key: a range request answered in 0.4 - 0.7 s,
/// the whole list took 2 - 8 s, live). <see cref="UpdateWords"/> says what that means; nothing is downloaded or changed: the installer updates.
/// The menu's button (<see cref="Run"/>: the chime, then the line - Haru) and the title's notice once a launch (<see cref="UpdateNotice"/>).
/// </summary>
internal static class UpdateCheck
{
    private const string Site = "https://heavenay.com/unseenDesire/";
    private const string StableList = "manifest.json", TestingList = "testing/manifest.json";
    private const int StartBytes = 512;

    /// <summary>The mod menu's "Check for updates at start" (on by default): the title's notice asks the site once a launch.</summary>
    internal const string AtStartKey = "update_check_at_start";
    internal static bool AtStart => ModSettings.GetBool(AtStartKey, Defaults.UpdateCheckAtStart);

    private static int _running;

    /// <summary>The mod's own version, as its ModConfig.json says (what the installer put there); "unknown" unread.</summary>
    internal static string InstalledVersion()
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(DataPath("ModConfig.json")));
            return doc.RootElement.TryGetProperty("ModVersion", out var v) && v.GetString() is { Length: > 0 } s ? s : "unknown";
        }
        catch { return "unknown"; }
    }

    /// <summary>The site's Stable and Testing versions, asked at once (null: unread / no Testing list now; TestingUnread: the Testing list
    /// could not be read - an error, not "there is none"). Blocking: from a worker thread.</summary>
    internal static (string? Stable, string? Testing, bool TestingUnread) Fetch(string installed)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("UnseenDesire/" + (installed == "unknown" ? "0" : installed));   // lang: id
        var stable = Task.Run(() => Version(http, StableList));
        var testing = Task.Run(() => Version(http, TestingList));
        var (s, t) = (stable.GetAwaiter().GetResult(), testing.GetAwaiter().GetResult());
        return (s.Version, t.Version, t.Version == null && !t.Missing);
    }

    /// <summary>The menu's button: "Checking for updates.", then the chime and the line (Haru: "the sound plays as well when you press check for
    /// update and the checking finish then the mod read"); no chime when the site cannot be read.</summary>
    internal static void Run()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1) { Speech.SayAsync(ModWords.Get("upd.still_checking", "Still checking.")); return; }
        Speech.SayAsync(ModWords.Get("upd.checking", "Checking for updates."));
        new Thread(() =>
        {
            try
            {
                string installed = InstalledVersion();
                var (stable, testing, testingUnread) = Fetch(installed);
                string line = UpdateWords.Line(installed, stable, testing, testingUnread);
                if (stable != null) Audio.MenuSounds.Update?.Play();
                Speech.SayAsync(line);
                Log($"[Update] installed {installed}, stable {stable ?? "unread"}, testing {testing ?? (testingUnread ? "unread" : "none")}: {line}");
            }
            catch (Exception ex)
            {
                Speech.SayAsync(ModWords.Get("upd.unreachable", "Couldn't reach the site."));
                LogError($"[Update] {ex.GetType().Name}: {ex.Message}");
            }
            finally { Volatile.Write(ref _running, 0); }
        }) { IsBackground = true, Name = "P5RAccess.UpdateCheck" }.Start();
    }

    /// <summary>One list read: its version; Missing = the site has no such list (404: no Testing now) - else a null version is an error.</summary>
    private readonly record struct ListRead(string? Version, bool Missing);

    /// <summary>A list's "version" from its first bytes. The WHOLE answer is read inside HttpClient's timeout - headers and body (review,
    /// 2026-12-05: with the headers alone timed, a server stalling in the body hung the check for good); a server that ignores the range sends
    /// the whole list, still inside it. A start with no "version" (the list laid out otherwise one day) is read again WHOLE; a failed read is
    /// tried once more (Haru, 2026-12-05: "can you check about the others" - the review's deferred minors).</summary>
    private static ListRead Version(HttpClient http, string list)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, Site + list);
                request.Headers.Range = new RangeHeaderValue(0, StartBytes - 1);
                using var response = http.Send(request);
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return new ListRead(null, Missing: true);
                if (!response.IsSuccessStatusCode) continue;
                byte[] body = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                if (UpdateWords.VersionIn(Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, StartBytes))) is { } version)
                    return new ListRead(version, false);
                // no "version" in the first bytes: the whole list
                using var whole = http.Send(new HttpRequestMessage(HttpMethod.Get, Site + list));
                if (whole.IsSuccessStatusCode
                    && UpdateWords.VersionIn(whole.Content.ReadAsStringAsync().GetAwaiter().GetResult()) is { } inWhole)
                    return new ListRead(inWhole, false);
                LogDebug($"[Update] {Site}{list}: no version in it");
                return new ListRead(null, false);
            }
            catch (Exception ex) { LogDebug($"[Update] {Site}{list}: {ex.GetType().Name} (try {attempt + 1})"); }
        }
        return new ListRead(null, false);
    }
}
