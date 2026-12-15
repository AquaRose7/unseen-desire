using System.Text.Json;
using System.Text.Json.Nodes;

namespace P5RAccessInstaller;

/// <summary>Reloaded's entry for Persona 5 Royal (Apps\p5r.exe\AppConfig.json): the game's path and the mod enabled — the mods it
/// depends on load with it (Reloaded resolves them); the player's other enabled mods are kept (P4G's writer, adapted). The old
/// file is kept as AppConfig.json.bak; an entry that is not a mod id is skipped, a file that does not parse is started over (its
/// copy stays in the .bak); written to a temp file and moved over (review, 2026-10-29).</summary>
public static class AppConfigWriter
{
    static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    /// <param name="dontInject">Reloaded's "Don't Inject Loader": true while the game loads Reloaded by itself (SteamStart's ASI loader),
    /// or Reloaded's own launch would load it a second time; null leaves it as it is.</param>
    public static string Merge(string existingJson, string gameExe, out bool startedOver, bool? dontInject = null)
    {
        JsonObject root;
        startedOver = false;
        try { root = JsonNode.Parse(existingJson) as JsonObject ?? new JsonObject(); }
        catch (JsonException) { root = new JsonObject(); startedOver = true; }
        root["AppId"] ??= Product.AppId;
        root["AppName"] ??= Product.AppName;
        root["AppLocation"] = gameExe;
        root["AppArguments"] ??= "";
        root["AutoInject"] ??= false;
        if (dontInject is bool d) root["DontInject"] = d;
        var mods = new List<string>();
        if (root["EnabledMods"] is JsonArray arr)
            foreach (var n in arr)
                if (n is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) && !mods.Contains(s)) mods.Add(s);
        if (!mods.Contains(Product.ModId)) mods.Add(Product.ModId);
        root["EnabledMods"] = new JsonArray(mods.Select(m => (JsonNode)m).ToArray());
        return root.ToJsonString(Pretty);
    }

    /// <returns>true when the old file did not parse and was started over (its copy in AppConfig.json.bak).</returns>
    public static bool Write(string appsDir, string gameExe, bool? dontInject = null)
    {
        var dir = Path.Combine(appsDir, Product.AppId);
        var cfg = Path.Combine(dir, "AppConfig.json");
        Directory.CreateDirectory(dir);
        string existing = "{}";
        if (File.Exists(cfg))
        {
            existing = File.ReadAllText(cfg);
            File.Copy(cfg, cfg + ".bak", true);
        }
        string json = Merge(existing, gameExe, out bool startedOver, dontInject);
        File.WriteAllText(cfg + ".tmp", json);
        File.Move(cfg + ".tmp", cfg, true);
        return startedOver;
    }
}
