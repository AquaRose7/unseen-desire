using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace P5RAccessInstaller;

/// <summary>Finds P5R.exe through Steam's registry key and every library in libraryfolders.vdf (P4G's installer, adapted).</summary>
public static class SteamLocator
{
    static readonly Regex PathLine = new("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled);

    public static IReadOnlyList<string> ParseLibraryFolders(string vdfText)
    {
        var list = new List<string>();
        foreach (Match m in PathLine.Matches(vdfText))
        {
            var p = m.Groups[1].Value.Replace("\\\\", "\\");
            if (!list.Contains(p, StringComparer.OrdinalIgnoreCase)) list.Add(p);
        }
        return list;
    }

    public static string? FindSteamRoot()
    {
        try
        {
            var v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
                 ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
            if (!string.IsNullOrWhiteSpace(v))
            {
                var normalized = v.Replace('/', '\\');
                if (Directory.Exists(normalized)) return normalized;
            }
        }
        catch (Exception) { /* registry unavailable */ }
        var def = @"C:\Program Files (x86)\Steam";
        return Directory.Exists(def) ? def : null;
    }

    public static string? FindGameExe()
    {
        var root = FindSteamRoot();
        if (root == null) return null;
        var libs = new List<string> { root };
        var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            foreach (var l in ParseLibraryFolders(File.ReadAllText(vdf)))
                if (!libs.Contains(l, StringComparer.OrdinalIgnoreCase)) libs.Add(l);
        foreach (var lib in libs)
        {
            var exe = Path.Combine(lib, "steamapps", "common", Product.SteamFolder, Product.GameExe);
            if (File.Exists(exe)) return TrueCase(exe);
        }
        return null;
    }

    /// <summary>The path as the drive spells it (the registry and the vdf can differ in case from the folder).</summary>
    public static string TrueCase(string path)
    {
        try
        {
            var di = new DirectoryInfo(path);
            var parent = di.Parent;
            if (parent == null) return di.Name.ToUpperInvariant();
            return Path.Combine(TrueCase(parent.FullName), parent.GetFileSystemInfos(di.Name)[0].Name);
        }
        catch (Exception) { return path; }
    }
}
