namespace P5RAccessInstaller;

/// <summary>Desktop / Start menu shortcuts through WScript.Shell (P4G's). The installer copies itself nowhere (Haru, 2026-10-29:
/// no installer in the Start menu; an update is the downloaded installer run again).</summary>
public static class ShortcutWriter
{
    public static string DesktopDir => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string StartMenuDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Product.Name);

    /// <summary>What a shortcut starts, or null when it cannot be read.</summary>
    public static string? TargetOf(string lnkPath)
    {
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t == null) return null;
            dynamic shell = Activator.CreateInstance(t)!;
            return (string?)shell.CreateShortcut(lnkPath).TargetPath;
        }
        catch (Exception) { return null; }
    }

    public static void Create(string lnkPath, string target, string arguments, string workingDir, string iconPath, string? description = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(lnkPath)!);
        var t = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows Script Host is unavailable.");
        dynamic shell = Activator.CreateInstance(t)!;
        dynamic sc = shell.CreateShortcut(lnkPath);
        sc.TargetPath = target;
        sc.Arguments = arguments;
        sc.WorkingDirectory = workingDir;
        sc.IconLocation = iconPath + ",0";
        sc.Description = description ?? Path.GetFileNameWithoutExtension(lnkPath);
        sc.Save();
    }
}
