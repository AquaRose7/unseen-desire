namespace P5RAccessInstaller;

/// <summary>Everything that names the mod, the game and where releases live — one place, so a rename is one edit.</summary>
public static class Product
{
    /// <summary>The name players see and hear (Haru, 2026-10-29: "Unseen Desire"; it was P5R Access).</summary>
    public const string Name = "Unseen Desire";
    public const string ModId = "p5r.accessibility";          // the mod's folder and Reloaded id: never renamed
    public const string AppId = "p5r.exe";                    // Reloaded's app id for Persona 5 Royal
    public const string AppName = "Persona 5 Royal";
    public const string GameExe = "P5R.exe";
    public const string SteamFolder = "P5R";                  // steamapps\common\P5R
    /// <summary>Where the release's file list and files live (heavenay.com; uploaded by Claude with Haru's yes).</summary>
    public const string BaseUrl = "https://heavenay.com/unseenDesire/";
    /// <summary>The same files on the fast mirror (Cloudflare R2, fe3h.heavenay.com): tried FIRST for each file, heavenay.com when it
    /// fails — the server sent 0.5 MB/s against the mirror's 13 on release day (2026-10-30). The list itself comes from BaseUrl.</summary>
    public const string MirrorUrl = "https://fe3h.heavenay.com/unseenDesire/";
    public const string ManifestFile = "manifest.json";
    /// <summary>The Testing version's list, beside the Stable one (Haru, 2026-11-03: "who want to test and who want to go with the
    /// Guaranteed"). Not there = no Testing version right now. Installers older than this one read only the Stable list.</summary>
    public const string TestingManifestFile = "testing/manifest.json";
    public static string InstallerExe => Name + " Installer.exe";
    /// <summary>The game shortcut (Haru, 2026-10-29: "Persona 5 Royal: Unseen Desire" — a colon cannot be in a Windows file name, so
    /// the file says a dash and the shortcut's description the colon).</summary>
    public const string ShortcutName = "Persona 5 Royal - Unseen Desire";
    public const string ShortcutTitle = "Persona 5 Royal: Unseen Desire";
}
