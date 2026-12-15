using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// TEST ONLY (mod_settings.json "test_language"): Steam answers the game's language question with another language, so the game loads
/// that language's CPK (Claude's tests of the other eight - all nine CPKs sit in the game's CPK folder on the developer's PC). The game
/// asks ISteamApps v008's GetCurrentGameLanguage (vtable slot 4, + 0x20: FUN_148007F80); the Localisation Framework's Steam provider has
/// already run SteamAPI_Init at its load, so the interface exists when the mod starts, before the game's own question. The slot's
/// function (steamclient64's) is hooked to return a pinned ASCII name. Never installed without the setting.
/// </summary>
internal static unsafe class SteamLanguageTest
{
    [Function(CallingConventions.Microsoft)]
    private delegate nint GetCurrentGameLanguage(nint self);

    [DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamAPI_GetHSteamUser")]
    private static extern int GetHSteamUser();

    [DllImport("steam_api64", CallingConvention = CallingConvention.Cdecl, EntryPoint = "SteamInternal_FindOrCreateUserInterface")]
    private static extern nint FindOrCreateUserInterface(int user, [MarshalAs(UnmanagedType.LPStr)] string version);

    // rooted: the hook, its delegate and the name it returns live as long as the game
    private static IHook<GetCurrentGameLanguage>? _hook;
    private static GetCurrentGameLanguage? _detour;
    private static nint _name;

    internal static bool Apply(IReloadedHooks hooks, string code)
    {
        try
        {
            int user = GetHSteamUser();
            nint apps = user == 0 ? 0 : FindOrCreateUserInterface(user, "STEAMAPPS_INTERFACE_VERSION008");
            nint vtable = 0, target = 0;
            if (apps == 0 || !TryReadRaw(apps, &vtable, 8) || vtable == 0 || !TryReadRaw(vtable + 0x20, &target, 8) || target == 0)
            {
                LogError($"[Language] TEST: no ISteamApps (user {user}, interface 0x{apps:X})");
                return false;
            }
            string steam = GameLanguage.SteamNameOf(code);
            _name = Marshal.StringToHGlobalAnsi(steam);
            _detour = _ => _name;
            _hook = hooks.CreateHook(_detour, target);
            _hook.Activate();
            Log($"[Language] TEST: Steam answers '{steam}' (GetCurrentGameLanguage 0x{target:X})");
            return true;
        }
        catch (Exception ex)
        {
            LogError($"[Language] TEST: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }
}
