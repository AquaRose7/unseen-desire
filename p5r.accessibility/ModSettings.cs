using System.Text.Json;

namespace p5r.accessibility;

/// <summary>
/// The SHIPPED defaults for every setting in the mod menu — ONE source, used when a setting was never
/// saved and by "Restore defaults". Each matches what the mod did before the menu existed.
/// </summary>
internal static class Defaults
{
    public const int PlaceDescriptions = Looks.OnceEver;       // Describe: an area's description on entering (Haru, 2026-11-27); Ctrl + Y always
    public const int CharacterDescriptions = Looks.OnceEver;   // Describe: a portrait look the first time it appears; Y always
    public const int ObjectDescriptions = Looks.OnceEver;      // Describe: a check prompt's thing, the first time (Haru, 2026-12-01: "first time only"); Y always
    public const int MenuDescriptions = Looks.Always;   // Haru, 2026-10-29: a new player hears the title's and the opening's looks
    public const int SkillDescriptions = Components.Describe.SkillLooks.OncePerBattle;   // Haru, 2026-11-29: "default once in battle"
    public const bool AlwaysCameraNorth = false;
    public const bool AlwaysWallSounds = true;     // Haru, 2026-10-28: "we'll keep default for wall is on" (not a setup question)
    public const bool ObjectsNearby = true;   // NearbyObjects: "Sofa." as Joker walks up to one
    public const bool WindowsVoice = true;   // Prism: a Windows voice (OneCore, then SAPI) when no screen reader runs (as P4G Access)
    public const string WindowsVoiceKey = "windows_voice";
    public const bool Hrtf3D = true;   // 3D sound: every sound from a place through the measured head (BeaconVoice.Hrtf3D)
    public const bool JunctionsAndStairs = true;   // CorridorGuide: "Junction: north, east." "Stairs up, north." "Dead end."
    public const bool CutsceneDescriptions = true; // CutsceneDescriptions: the anime movies and key events described
    public const bool PersonaDescriptions = true;  // PersonaDescriptions: what a Persona, Shadow or boss looks like (Haru, 2026-11-05)
    public const bool UpdateCheckAtStart = true;   // UpdateNotice: the site asked once a launch, at the title (Haru, 2026-12-05)
    public const bool StillHidden = true;          // StillHidden: Shadows that have not noticed you cannot see you while you stand still (Haru, 2026-12-05: "on for starter")
    public const bool PadStopsSpeech = false;      // PadSilence: a controller button stops the speech (a player's ask, as P3R Access; Haru: default off, 2026-11-27)
    public const bool AnimeSubtitles = false;      // AnimeSubtitles: the anime movies' subtitles read as they appear (off: Haru, 2026-10-26)
    public const bool DialogueReader = true;       // DialogueReader: speak the game's dialogue lines (off = voice mode, Shift + /)
    public const bool CoverJumps = true;           // CoverGuide: "Jump: cover, south west, 6 meters." while hidden
    public const bool ScreenKeysOnOpen = true;     // KeyHelp: a menu's keys said after its opening line (Haru, 2026-11-25: "every time you open the menu")" while hidden
    public const int RoomDetail = 0;               // RoomGuide: 0 = short on entry (counts), 1 = full (each thing, what lies beyond)
    public const bool DescribeRooms = true;        // RoomGuide: "Round room, 15 meters across …" / "Corridor, north to south"
    public const bool StreetNames = true;          // ZoneTracker: the street / doorway / room label as Joker walks in
    public const int OpeningWhere = Components.Navigation.OpeningWinds.Everywhere;   // OpeningWinds: the Metaverse only or everywhere (Haru, 2026-11-06: "make it a choice")
    public const int ShadowSounds = Components.Navigation.SpotSounds.OnlyThirdEye;   // SpotSounds: when the Shadows sound from where they are
    public const bool ShadowsSeeingYou = true;     // SpotSounds: a Shadow facing or chasing Joker sounds without the Third Eye
    public const bool AutoWalkLimit = true;        // StickWalker / AutoDrive: no auto walk or drive past 20 meters of route (Haru, 2026-10-25)
    public const int Volume = 100;          // percent of the loudness each sound was tuned to
    public const bool SoundOn = true;
}

/// <summary>
/// Persisted settings — <c>mod_settings.json</c> flat in the mod folder, next to the DLL (ported from
/// P4G Access). Loaded once at startup, before any component is built; every Set writes the file at
/// once (settings change rarely, and a crash then loses nothing). A missing file or key = the default
/// from <see cref="Defaults"/>. Keep the file out of release zips: it is the player's own.
/// </summary>
internal static class ModSettings
{
    private static readonly object _lock = new();
    private static Dictionary<string, JsonElement> _values = new();
    private static bool _saveWarned;
    // the file is there but could not be read, or could not be moved aside: nothing is saved over it this session
    private static volatile bool _loadFailed;

    private static string FilePath => Path.Combine(Utils.ModDir, "mod_settings.json");

    internal static void Load()
    {
        if (string.IsNullOrEmpty(Utils.ModDir) || !File.Exists(FilePath)) return;
        // A file another program holds (an antivirus scan, an editor) is tried again, then left exactly as it is, and nothing
        // is saved over it this session: moving it aside, or saving the defaults over it, would lose the player's settings and
        // the looks heard (the session's review, 2026-10-26).
        string? text = null;
        for (int attempt = 1; text == null; attempt++)
        {
            try { text = File.ReadAllText(FilePath); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt < 3) { Thread.Sleep(200); continue; }
                _loadFailed = true;
                Utils.LogError($"[Settings] could not read the settings ({e.Message}): defaults this session, the file left as it is");
                return;
            }
        }
        try
        {
            var d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(text);
            if (d != null) lock (_lock) _values = d;
            Utils.Log($"[Settings] loaded {d?.Count ?? 0} saved setting(s)");
        }
        catch (Exception e)
        {
            // a file that reads but is not settings is KEPT, never overwritten by the next change: moved aside, and the mod goes
            // on with the defaults (full review, 2026-10-26)
            Utils.LogError($"[Settings] load failed: {e.Message}");
            try
            {
                string kept = FilePath + $".bad-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Move(FilePath, kept);
                Utils.LogError($"[Settings] the unreadable file was kept as {Path.GetFileName(kept)}");
            }
            catch (Exception m)
            {
                _loadFailed = true;
                Utils.LogError($"[Settings] could not keep the unreadable file ({m.Message}): nothing is saved over it this session");
            }
        }
    }

    internal static bool GetBool(string key, bool def)
    {
        lock (_lock)
            if (_values.TryGetValue(key, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False)
                return v.GetBoolean();
        return def;
    }

    internal static void SetBool(string key, bool value) => Set(key, JsonSerializer.SerializeToElement(value));

    internal static int GetInt(string key, int def)
    {
        lock (_lock)
            if (_values.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i))
                return i;
        return def;
    }

    internal static void SetInt(string key, int value) => Set(key, JsonSerializer.SerializeToElement(value));

    internal static string GetString(string key, string def)
    {
        lock (_lock)
            if (_values.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String)
                return v.GetString() ?? def;
        return def;
    }

    internal static string[] GetStrings(string key)
    {
        lock (_lock)
            if (_values.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Array)
                return v.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToArray();
        return Array.Empty<string>();
    }

    internal static void SetStrings(string key, IEnumerable<string> values) => Set(key, JsonSerializer.SerializeToElement(values.ToArray()));

    private static void Set(string key, JsonElement value)
    {
        lock (_lock) _values[key] = value;
        Save();
    }

    private static readonly object _saveLock = new();

    /// <summary>The whole file, written ATOMICALLY: a temporary file, then moved over the old one — a crash mid-write leaves the
    /// old file whole, and two threads saving at once take turns (full review, 2026-10-26).</summary>
    private static void Save()
    {
        try
        {
            if (string.IsNullOrEmpty(Utils.ModDir) || _loadFailed) return;
            lock (_saveLock)
            {
                string json;
                lock (_lock) json = JsonSerializer.Serialize(_values, new JsonSerializerOptions { WriteIndented = true });
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, FilePath, overwrite: true);
            }
        }
        catch (Exception e)
        {
            Utils.LogError($"[Settings] save failed: {e.Message}");
            if (!_saveWarned) { _saveWarned = true; Speech.SayAsync(Components.ModWords.Get("mod.settings_unsaved", "Settings could not be saved.")); }
        }
    }
}
