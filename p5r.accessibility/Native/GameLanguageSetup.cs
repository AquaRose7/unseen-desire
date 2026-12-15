using Reloaded.Hooks.Definitions;
using Reloaded.Mod.Interfaces;
using Reloaded.Universal.Localisation.Framework.Interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// Sets <see cref="GameLanguage.Code"/> once, at the mod's start (after ModSettings.Load). The source is the Localisation Framework
/// (Reloaded.Universal.Localisation.Framework): its Steam provider asks Steam at its own load (SteamAPI_Init, then
/// GetCurrentGameLanguage), the same answer the game maps in FUN_148007F80 - and the one p5rpc.modloader binds its files by. When it has
/// none, the one language CPK beside the game; else English (<see cref="GameLanguage.Resolve"/>).
/// The hidden test switch <see cref="GameLanguage.TestKey"/> (a code in mod_settings.json, set by database\tools\test_settings.py):
/// Steam's answer to the GAME is that language (<see cref="SteamLanguageTest"/>) and the framework is told so; absent = nothing hooked.
/// </summary>
internal static class GameLanguageSetup
{
    internal static void Initialise(IModLoader loader, IReloadedHooks? hooks, string gameDir)
    {
        // The framework's types live in their own methods: a missing interfaces assembly fails THEIR compile, caught here, and the CPK
        // fallback below still runs (review, 2026-12-11: in this method it failed the whole setup and left the language English).
        object? framework = null;
        string? id = null;
        try { id = FrameworkLanguage(loader, out framework); }
        catch (Exception ex) { LogError($"[Language] the Localisation Framework: {ex.GetType().Name}: {ex.Message}"); }

        string[] cpks = Array.Empty<string>();
        try
        {
            string dir = Path.Combine(gameDir, "CPK");
            if (Directory.Exists(dir)) cpks = Directory.GetFiles(dir, "*.CPK").Select(Path.GetFileNameWithoutExtension).OfType<string>().ToArray();
        }
        catch (Exception ex) { LogError($"[Language] the CPK folder: {ex.GetType().Name}: {ex.Message}"); }

        // Steam's own answer from the app's manifest (steamapps\appmanifest_1687950.acf, two folders above the game's): read only
        // when the framework gave none - two language CPKs could not tell (review, 2026-12-11)
        string? steam = null;
        if (GameLanguage.FromFrameworkId(id) == null)
        {
            try
            {
                string acf = Path.Combine(gameDir, "..", "..", "appmanifest_1687950.acf");
                if (File.Exists(acf)) steam = GameLanguage.ManifestLanguage(File.ReadAllText(acf));
            }
            catch (Exception ex) { LogError($"[Language] Steam's app manifest: {ex.GetType().Name}: {ex.Message}"); }
        }

        GameLanguage.Set(GameLanguage.Resolve(id, cpks, steam));
        Log($"[Language] {GameLanguage.Code} (framework {id ?? "none"}; Steam {steam ?? "not read"}; CPKs {string.Join(" ", cpks)})");

        string test = ModSettings.GetString(GameLanguage.TestKey, "").Trim().ToUpperInvariant();
        if (test.Length == 0) return;
        if (Array.IndexOf(GameLanguage.Codes, test) < 0) { LogError($"[Language] TEST: '{test}' is none of {string.Join(" ", GameLanguage.Codes)}"); return; }
        if (hooks == null || !SteamLanguageTest.Apply(hooks, test)) { LogError("[Language] TEST: Steam's answer could not be changed: the game stays in its own language"); return; }
        try { if (framework != null) FrameworkSet(framework, test); }
        catch (Exception ex) { LogError($"[Language] TEST: the framework: {ex.GetType().Name}: {ex.Message}"); }
        GameLanguage.Set(test);
        Log($"[Language] TEST: the game and the mod read {test}");
    }

    /// <summary>The framework's language id (null: none), and the framework itself as an object for <see cref="FrameworkSet"/>.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static string? FrameworkLanguage(IModLoader loader, out object? handle)
    {
        handle = null;
        ILocalisationFramework? framework = null;
        try
        {
            var controller = loader.GetController<ILocalisationFramework>();
            if (controller == null || !controller.TryGetTarget(out framework)) framework = null;
        }
        catch (Exception ex) { LogError($"[Language] the Localisation Framework: {ex.GetType().Name}: {ex.Message}"); }
        handle = framework;
        try { if (framework != null && framework.TryGetLanguage(out var language)) return language.Id; }
        catch (Exception ex) { LogError($"[Language] the framework's language: {ex.GetType().Name}: {ex.Message}"); }
        return null;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void FrameworkSet(object handle, string code)
    {
        if (handle is ILocalisationFramework framework && Language.TryGetById(GameLanguage.FrameworkIdOf(code), out var l)) framework.SetLanguage(l);
    }
}
