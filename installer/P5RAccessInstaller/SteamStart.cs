using System.Diagnostics;
using System.Security.Cryptography;

namespace P5RAccessInstaller;

/// <summary>
/// THE MOD WHEN THE GAME IS STARTED FROM STEAM (a player's idea, Haru, 2026-12-06): what Reloaded II's own "Deploy ASI Loader" button
/// does (its launcher's AsiLoaderDeployer, followed step by step). Reloaded's bootstrapper goes in as an ASI plugin, and the Ultimate
/// ASI Loader stands in for a Windows DLL the game imports, so the game loads Reloaded however it is started. Reloaded's entry for the
/// game then says DontInject (AppConfigWriter), Reloaded's own advice for an ASI shim, or its launch would load it twice. The loader is
/// the copy Reloaded ships (Loader\Asi\UltimateAsiLoader.7z), carried in the mod's folder (<see cref="LoaderInMod"/>).
/// </summary>
public static class SteamStart
{
    const string AsiName = "Reloaded.Mod.Loader.Bootstrapper.asi";
    static readonly string[] AsiDirs = { "", "scripts", "plugins" };
    /// <summary>The 64-bit DLL names the Ultimate ASI Loader can stand in for, in Reloaded's order.</summary>
    static readonly string[] ProxyNames = { "version.dll", "winmm.dll", "wininet.dll", "dsound.dll", "dinput8.dll" };
    /// <summary>Names never used, though Reloaded's own button would: Steam's overlay (GameOverlayRenderer64.dll, in every game started from
    /// Steam) IMPORTS winmm.dll and follows the game into the programs it starts (it hooks CreateProcessW) - in the game's crash reporter
    /// (bin\crashpad_handler.exe) it loaded the game folder's winmm.dll, that loader started Reloaded there with its console, and the game
    /// waited on its crash reporter (Haru's first start from Steam, 2026-12-06). P5R then gets wininet.dll, which neither loads.</summary>
    static readonly string[] AvoidNames = { "winmm.dll" };
    /// <summary>The loader, in the mod's folder (a content file of the mod: installer\AsiLoader\ASILoader64.dll).</summary>
    public static readonly string LoaderInMod = Path.Combine("AsiLoader", "ASILoader64.dll");

    /// <summary>Reloaded's bootstrapper is in the game's folder (or its scripts / plugins folder): the game starts the mod by itself.</summary>
    public static bool IsOn(string gameDir) => FindAsi(gameDir) != null;

    static string? FindAsi(string gameDir)
        => AsiDirs.Select(d => Path.Combine(gameDir, d, AsiName)).FirstOrDefault(File.Exists);

    /// <summary>A folder that already holds ASI plugins (another loader loads them), as Reloaded's AreAnyAsiPluginsInstalled.</summary>
    static string? PluginFolder(string gameDir, bool exceptOurs = false)
    {
        foreach (var d in AsiDirs)
        {
            string dir = Path.Combine(gameDir, d);
            if (Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.asi")
                    .Any(f => !exceptOurs || !string.Equals(Path.GetFileName(f), AsiName, StringComparison.OrdinalIgnoreCase)))
                return dir;
        }
        return null;
    }

    /// <summary>Sets it up. False (with the reason said) when the game's folder holds a DLL of the loader's name from another program: it is
    /// never replaced.</summary>
    public static bool Enable(string gameExe, string bootstrapper, string loader, IUserInteraction ui)
    {
        string gameDir = Path.GetDirectoryName(gameExe)!;
        if (!File.Exists(bootstrapper)) { ui.Log($"Steam start was not set up: Reloaded II's bootstrapper is missing ({bootstrapper})."); return false; }
        // other plugins: their loader loads ours too. Our own bootstrapper is not "another plugin" (review 28: counted, it skipped the loader's
        // checks, and an old winmm.dll of ours stayed)
        string? plugins = PluginFolder(gameDir, exceptOurs: true);
        if (plugins == null)
        {
            var imports = PeImports.Of(gameExe);
            string? name = ProxyNames.Except(AvoidNames).FirstOrDefault(n => imports.Contains(n, StringComparer.OrdinalIgnoreCase));
            if (name == null) { ui.Log("Steam start was not set up: the game imports none of the DLLs the loader can stand in for."); return false; }
            string proxy = Path.Combine(gameDir, name);
            if (File.Exists(proxy) && !IsAsiLoader(proxy))
            {
                ui.Log($"Steam start was not set up: the game's folder already has {name} from another program, and it is left as it is.");
                return false;
            }
            if (!File.Exists(proxy))
            {
                if (!File.Exists(loader)) { ui.Log($"Steam start was not set up: the loader is missing from the mod's folder ({loader})."); return false; }
                File.Copy(loader, proxy);
                ui.Log($"Steam start: the Ultimate ASI Loader put in the game's folder as {name}.");
            }
            // our loader under another name (an earlier build put it in as winmm.dll) goes: one loader, under the name chosen
            if (File.Exists(loader))
            {
                string ours = Sha256(loader);
                foreach (var other in ProxyNames.Where(n => !n.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    string p = Path.Combine(gameDir, other);
                    if (File.Exists(p) && Sha256(p) == ours) { File.Delete(p); ui.Log($"Steam start: our loader's old copy {other} removed."); }
                }
            }
            plugins = gameDir;
        }
        string target = Path.Combine(plugins, AsiName);
        File.Copy(bootstrapper, target, overwrite: true);
        // one bootstrapper, beside the plugins that loader loads: a copy of ours left in another of the folders goes
        foreach (var d in AsiDirs)
        {
            string other = Path.Combine(gameDir, d, AsiName);
            if (File.Exists(other) && !string.Equals(Path.GetFullPath(other), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) File.Delete(other);
        }
        ui.Log($"Steam start: Reloaded II's bootstrapper put in {plugins}. Starting the game from Steam now starts the mod too.");
        return true;
    }

    /// <summary>Our bootstrapper out of every folder it may be in (Steam start could not be set up: nothing of ours stays half-set, and
    /// Reloaded's entry then says the launch loads it).</summary>
    public static void RemoveBootstrapper(string gameDir)
    {
        foreach (var d in AsiDirs)
        {
            string asi = Path.Combine(gameDir, d, AsiName);
            if (File.Exists(asi)) File.Delete(asi);
        }
    }

    /// <summary>Takes it out: the bootstrapper, and the loader only when it is OUR copy and no other plugin needs it.</summary>
    public static void Disable(string gameExe, string loader, IUserInteraction ui)
    {
        string gameDir = Path.GetDirectoryName(gameExe)!;
        bool any = false;
        foreach (var d in AsiDirs)
        {
            string asi = Path.Combine(gameDir, d, AsiName);
            if (File.Exists(asi)) { File.Delete(asi); any = true; }
        }
        if (PluginFolder(gameDir, exceptOurs: true) == null && File.Exists(loader))
        {
            string ours = Sha256(loader);
            foreach (var n in ProxyNames)
            {
                string proxy = Path.Combine(gameDir, n);
                if (File.Exists(proxy) && Sha256(proxy) == ours) { File.Delete(proxy); any = true; }
            }
        }
        if (any) ui.Log("Steam start taken out: the game starts without the mod from Steam; the mod starts from Reloaded II.");
    }

    /// <summary>An Ultimate ASI Loader of any version (its own version info), which loads the bootstrapper as well as ours does.</summary>
    static bool IsAsiLoader(string path)
    {
        try { return FileVersionInfo.GetVersionInfo(path).FileDescription?.Contains("Ultimate ASI Loader", StringComparison.OrdinalIgnoreCase) == true; }
        catch (Exception) { return false; }
    }

    static string Sha256(string path)
    {
        using var f = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f));
    }
}

/// <summary>The DLL names an executable imports, from its PE import directory (Reloaded's BasicPeParser does the same).</summary>
public static class PeImports
{
    /// <summary>Empty for a file that is not a readable PE (a short or odd file throws inside: review 28).</summary>
    public static List<string> Of(string exe)
    {
        try { return Read(exe); }
        catch (Exception) { return new List<string>(); }
    }

    static List<string> Read(string exe)
    {
        var names = new List<string>();
        using var f = File.OpenRead(exe);
        using var r = new BinaryReader(f);
        f.Position = 0x3C;
        int pe = r.ReadInt32();
        f.Position = pe;
        if (r.ReadUInt32() != 0x00004550) return names;                       // "PE\0\0"
        f.Position = pe + 4 + 2;
        int sections = r.ReadUInt16();
        f.Position = pe + 4 + 16;
        int optSize = r.ReadUInt16();
        long opt = pe + 24;
        f.Position = opt;
        bool pe32Plus = r.ReadUInt16() == 0x20B;
        f.Position = opt + (pe32Plus ? 112 : 96) + 8;                          // data directory 1: imports
        uint importRva = r.ReadUInt32();
        long sectionTable = opt + optSize;
        var secs = new List<(uint Va, uint Size, uint Raw)>();
        for (int i = 0; i < sections; i++)
        {
            f.Position = sectionTable + i * 40 + 8;
            uint vsize = r.ReadUInt32(), va = r.ReadUInt32(), rawSize = r.ReadUInt32(), raw = r.ReadUInt32();
            secs.Add((va, Math.Max(vsize, rawSize), raw));
        }
        long Offset(uint rva)
        {
            foreach (var s in secs) if (rva >= s.Va && rva < s.Va + s.Size) return s.Raw + (rva - s.Va);
            return -1;
        }
        long desc = Offset(importRva);
        if (importRva == 0 || desc < 0) return names;
        for (int i = 0; i < 512; i++, desc += 20)
        {
            f.Position = desc + 12;
            uint nameRva = r.ReadUInt32();
            if (nameRva == 0) break;
            long at = Offset(nameRva);
            if (at < 0) continue;
            f.Position = at;
            var sb = new System.Text.StringBuilder();
            for (int c; (c = f.ReadByte()) > 0 && sb.Length < 260;) sb.Append((char)c);
            names.Add(sb.ToString());
        }
        return names;
    }
}
