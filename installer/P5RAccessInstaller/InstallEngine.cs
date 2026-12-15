using System.Diagnostics;

namespace P5RAccessInstaller;

/// <summary>What the window shows before anything is done.</summary>
/// <param name="Latest">The Stable version.</param>
/// <param name="Testing">The Testing version, only when it is newer than Stable.</param>
public sealed record InstallState(string? GameExe, ReloadedInfo? Reloaded, string? InstalledVersion, Manifest? Latest, string? Problem, Manifest? Testing = null,
                                  InstallOptions? Options = null);

/// <summary>The window's three options (Haru, 2026-12-06; plans\2026-12-06-installer-options.md): the mod when the game is started from Steam,
/// Reloaded's console hidden, the shortcuts.</summary>
public sealed record InstallOptions(bool SteamStart, bool HideConsole, bool Shortcuts)
{
    /// <summary>The first time the options are shown: Steam start and the hidden console on, no shortcuts (Haru: "let's make the shortcut off by
    /// default, since making the game start from steam then the steam shortcut will work").</summary>
    public static readonly InstallOptions Defaults = new(true, true, false);
}

/// <summary>How the player chose to install (Haru, 2026-10-29: "download use reloaded or without … reloaded recommended if you want to
/// use more mods with the game").</summary>
public enum InstallMode
{
    /// <summary>Reloaded II in a folder of the player's choosing, with a Start menu shortcut to open it for more mods.</summary>
    WithReloaded,
    /// <summary>Reloaded II kept inside the mod's own folder in the game's folder, never shown: only the game shortcut.</summary>
    WithoutReloaded,
}

/// <summary>What the player asked for (Haru, 2026-10-29: "a choice for updates and a choice for installing / reinstalling").</summary>
public enum InstallKind
{
    /// <summary>Not installed yet: everything.</summary>
    Install,
    /// <summary>Only the files that changed; the game data only if it is missing.</summary>
    Update,
    /// <summary>Every file downloaded again and the game data extracted again (a broken install).</summary>
    Reinstall,
}

/// <summary>The install / update, step by step, every step a line in the window's log.</summary>
public sealed class InstallEngine
{
    readonly IUserInteraction _ui;
    readonly Options _opt;
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(10) };
    readonly ReleaseSource _source;

    public InstallEngine(IUserInteraction ui, Options opt)
    {
        _ui = ui; _opt = opt;
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("P5RAccessInstaller/1.0");
        _source = new ReleaseSource(opt.Source, _http, opt.Source == Product.BaseUrl ? Product.MirrorUrl : null);
        if (opt.TestDir != null) { _testDir = opt.TestDir; ReloadedSetup.ConfigOverride = Path.Combine(opt.TestDir, "ReloadedII.json"); }
    }

    static string? _testDir;

    /// <summary>Why this folder cannot take Reloaded II, or null. Not a drive's root, the game's own folder, a system or user folder
    /// itself, a network path or a partial path (review, 2026-10-29: Reloaded's zip is unpacked with overwrite into it).</summary>
    public static string? FolderProblem(string folder, string? gameDir)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder)) return "Type a full folder path, like D:\\Reloaded-II.";
        if (folder.StartsWith(@"\\", StringComparison.Ordinal)) return "Choose a folder on a drive of this PC, not a network folder.";
        string full = Path.GetFullPath(folder).TrimEnd('\\');
        if (full.Length <= 2 || string.Equals(full + "\\", Path.GetPathRoot(full), StringComparison.OrdinalIgnoreCase)) return "Choose a folder, not a whole drive.";
        if (gameDir != null && string.Equals(full, Path.GetFullPath(gameDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            return "Choose a folder of its own, not the game's folder itself.";
        foreach (var sf in new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.ProgramFiles,
                                   Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.Desktop,
                                   Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.ApplicationData,
                                   Environment.SpecialFolder.LocalApplicationData })
        {
            string p = Environment.GetFolderPath(sf);
            if (p.Length > 0 && string.Equals(full, p.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                return "Choose a folder of its own inside it, like " + Path.Combine(p, "Reloaded-II") + ".";
        }
        return null;
    }

    public static string DefaultFolder(InstallMode mode, string? gameExe)
    {
        if (_testDir != null) return Path.Combine(_testDir, mode == InstallMode.WithoutReloaded ? Product.Name : "Reloaded-II");
        string game = gameExe != null ? Path.GetDirectoryName(gameExe)! : Path.Combine(@"C:\", Product.SteamFolder);
        return mode == InstallMode.WithoutReloaded
            ? Path.Combine(game, Product.Name)                                   // inside the game's folder, out of the way
            : Path.Combine(Path.GetPathRoot(game) ?? @"C:\", "Reloaded-II");     // the game's drive, easy to find and open
    }

    public async Task<InstallState> RefreshAsync(CancellationToken ct)
    {
        string? game = _opt.GameExe ?? SteamLocator.FindGameExe();
        var reloaded = ReloadedSetup.FindExisting();
        string? installed = reloaded != null ? PackageSync.Installed(reloaded.ModsDir)?.Version : null;
        Manifest? latest = null, testing = null;
        string? problem = null;
        try
        {
            latest = await _source.ManifestAsync(ct);
            testing = await _source.TestingAsync(ct);
            if (testing != null && Manifest.ParseVersion(testing.Version) <= Manifest.ParseVersion(latest.Version)) testing = null;
        }
        catch (Exception ex) { problem = $"Could not reach {_source.Describe} to get the mod's files ({ex.Message}). Check your internet connection, then open the installer again."; }
        return new InstallState(game, reloaded, installed, latest, problem, testing, CurrentOptions(game, reloaded));
    }

    /// <summary>Written into the mod's folder after a run: the options have been shown once, so from then on the boxes start as the PC is.</summary>
    const string OptionsMarker = "installer_options.json";

    static string DesktopShortcut => Path.Combine(ShortcutWriter.DesktopDir, Product.ShortcutName + ".lnk");
    static string StartMenuShortcut => Path.Combine(ShortcutWriter.StartMenuDir, Product.ShortcutName + ".lnk");

    /// <summary>The boxes as the PC is: the bootstrapper in the game's folder, Reloaded's console off, a shortcut there — so a shortcut the
    /// player deleted stays deleted (Haru, 2026-12-06: "whenever we update ... a new shortcut will be made, we want to remove that"). The
    /// defaults only the first time the options are shown (no marker in the mod's folder).</summary>
    InstallOptions CurrentOptions(string? game, ReloadedInfo? reloaded)
    {
        if (reloaded == null || !File.Exists(Path.Combine(reloaded.ModsDir, Product.ModId, OptionsMarker))) return InstallOptions.Defaults;
        bool steam = game != null && File.Exists(game) && SteamStart.IsOn(Path.GetDirectoryName(game)!);
        bool hidden = ReloadedSetup.ShowConsole == false;
        bool shortcuts = !_opt.Test && (File.Exists(DesktopShortcut) || File.Exists(StartMenuShortcut));
        return new InstallOptions(steam, hidden, shortcuts);
    }

    bool HasShortcuts => !_opt.Test && (File.Exists(DesktopShortcut) || File.Exists(StartMenuShortcut));

    /// <summary>A folder inside the test install's folder: the only game folder a test install may write.</summary>
    static bool InTestDir(string dir) => _testDir != null
        && Path.GetFullPath(dir).TrimEnd('\\').StartsWith(Path.GetFullPath(_testDir).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>How the player starts the mod after the last run, for the done message.</summary>
    public string HowToPlay { get; private set; } = $"Open \"{Product.ShortcutName}\" on your Desktop to play.";

    /// <param name="version">The version to bring the mod to, older than the installed one too; Stable when null.</param>
    public async Task<bool> InstallAsync(InstallState state, InstallMode mode, string folder, CancellationToken ct, InstallKind kind = InstallKind.Install, Manifest? version = null,
                                         InstallOptions? options = null)
    {
        try { return await Run(state, mode, folder, kind, version, options ?? state.Options ?? InstallOptions.Defaults, ct); }
        catch (OperationCanceledException) { _ui.Log("Cancelled."); return false; }
        catch (Exception ex) { _ui.Error("The installation stopped", ex.Message); return false; }
    }

    async Task<bool> Run(InstallState state, InstallMode mode, string folder, InstallKind kind, Manifest? chosen, InstallOptions options, CancellationToken ct)
    {
        // 1. the game
        string? game = state.GameExe;
        if (game == null || !File.Exists(game))
        {
            _ui.Log("Persona 5 Royal was not found in your Steam libraries. Please choose P5R.exe.");
            game = _ui.BrowseForFile($"Choose {Product.GameExe}", $"{Product.GameExe}|{Product.GameExe}");
            if (game == null) { _ui.Log("Cancelled: no game chosen."); return false; }
        }
        string gameDir = Path.GetDirectoryName(game)!;
        _ui.Log($"Game: {game}");
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Product.GameExe)).Length > 0)
        {
            _ui.Error("The game is running", "Please close Persona 5 Royal first, then press Install again.");
            return false;
        }
        var release = chosen ?? state.Latest ?? await _source.ManifestAsync(ct);
        bool back = kind != InstallKind.Reinstall && state.InstalledVersion != null && Manifest.ParseVersion(state.InstalledVersion) > Manifest.ParseVersion(release.Version);

        // 2. where Reloaded is or goes
        var reloaded = state.Reloaded ?? ReloadedSetup.FindExisting();
        bool newReloaded = reloaded == null;
        if (newReloaded && FolderProblem(folder, gameDir) is { } problem) { _ui.Error("Choose another folder", problem); return false; }
        if (newReloaded && Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any() && !File.Exists(Path.Combine(folder, "Reloaded-II.exe"))
            && !_ui.AskYesNo("The folder has other files", $"{folder} already has other files in it. Reloaded II's files go into it beside them, and a file of the same name is replaced.\n\nUse this folder anyway?"))
        { _ui.Log("Cancelled: choose an empty folder or a new one."); return false; }
        string modsDir = reloaded?.ModsDir ?? Path.Combine(folder, "Mods");
        if (newReloaded && ReloadedSetup.ConfigExists
            && !_ui.AskYesNo("Reloaded II's settings", $"Reloaded II's settings file exists but names a Reloaded that is gone:\n{ReloadedSetup.ConfigPath}\n\nReplace it with the new Reloaded II in {folder}?"))
        { _ui.Log("Cancelled: Reloaded II's settings were left as they are."); return false; }

        // 3. what will happen, before anything is written (Haru: say the size and where the files go)
        var (todo, keptNewer) = new PackageSync(_ui, _source).Plan(release, modsDir, force: kind == InstallKind.Reinstall);
        long download = todo.Sum(t => t.File.Size) + (newReloaded ? 25_000_000 : 0);
        string modDir = Path.Combine(modsDir, Product.ModId), dataDir = Path.Combine(modDir, GameDataExtractor.Folder);
        bool extract = GameDataExtractor.CanExtract(modDir) && (kind == InstallKind.Reinstall || !GameDataExtractor.Ready(modDir, gameDir));
        long need = todo.Sum(t => t.File.Size) + (newReloaded ? 120_000_000 : 0) + (extract ? GameDataExtractor.ApproxBytes : 0);
        var drive = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(modsDir))!);   // a network folder was refused above
        string runtimes = Runtimes.HasDesktopRuntime9() && Runtimes.HasVcRuntime() ? "" : "\n · Microsoft's .NET 9 and Visual C++ runtimes, which are missing: installed once for the whole PC (Windows asks for permission).";
        string summary =
            $"{(kind == InstallKind.Reinstall ? "Reinstall" : state.InstalledVersion == null ? "Install" : back ? "Go back to" : "Update to")} {Product.Name} {release.Version}.\n\n" +
            (back ? "Your settings and your saves stay as they are.\n\n" : string.IsNullOrWhiteSpace(release.Notes) ? "" : $"What's new: {release.Notes.Trim()}\n\n") +
            (download == 0 ? "Download: nothing, every file is already up to date.\n"
                : $"Download: about {Mb(download)} ({todo.Count} of {release.Files.Count} files{(newReloaded ? ", and Reloaded II" : "")}).\n") +
            $"Space needed on drive {drive.Name.TrimEnd('\\', ':')}: about {Mb(need)} ({Mb(drive.AvailableFreeSpace)} free).\n\nWhere the files go:\n" +
            (newReloaded ? $" · Reloaded II: {folder}\n" : $" · Your Reloaded II: {reloaded!.RootDir}\n") +
            $" · The mod: {modDir}\n" +
            (extract ? $" · The game data the mod reads, extracted from your own game (about {Mb(GameDataExtractor.ApproxBytes)}): {dataDir}\n" : "") +
            (newReloaded ? $" · Reloaded II's settings file: {Path.GetDirectoryName(ReloadedSetup.ConfigPath)}\n" : "") +
            (options.SteamStart ? $" · Starting the game from Steam starts the mod: Reloaded II's bootstrapper and the Ultimate ASI Loader go into the game's folder, {gameDir}\n"
                : SteamStart.IsOn(gameDir) ? " · Starting the game from Steam no longer starts the mod: Reloaded II's bootstrapper is taken out of the game's folder\n" : "") +
            (options.HideConsole ? " · Reloaded II's console window: hidden (for every game you use with Reloaded II)\n" : " · Reloaded II's console window: shown\n") +
            (options.Shortcuts ? $" · Shortcuts on the Desktop and in the Start menu: {Product.ShortcutName}\n"
                : HasShortcuts ? $" · The shortcuts \"{Product.ShortcutName}\" on the Desktop and in the Start menu are removed\n" : "") +
            (!options.SteamStart && !options.Shortcuts ? " · With neither Steam start nor shortcuts, start the game from Reloaded II to play with the mod.\n" : "") +
            (runtimes.Length > 0 ? runtimes.TrimStart('\n') + "\n" : "") + "\nContinue?";
        if (need > drive.AvailableFreeSpace) { _ui.Error("Not enough space", summary.Replace("\n\nContinue?", "") + "\n\nFree some space on that drive, or choose another folder."); return false; }
        if (!_ui.AskYesNo($"{Product.Name} {release.Version}", summary)) { _ui.Log("Cancelled."); return false; }

        // 4. Windows' runtimes, then Reloaded
        await Runtimes.EnsureAsync(_http, _ui, ct);
        if (newReloaded) reloaded = await ReloadedSetup.InstallPortableAsync(folder, release, _http, _ui, ct);
        else _ui.Log($"Using your Reloaded II in {reloaded!.RootDir}.");

        foreach (var (folder2, version) in keptNewer) _ui.Log($"Kept your newer {folder2} {version}: other mods may use it.");
        // the game started while the steps above ran: its files would be locked half-way
        if (Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Product.GameExe)).Length > 0)
        { _ui.Error("The game is running", "Please close Persona 5 Royal first, then press the button again."); return false; }

        // 5. the mod's files: only the ones that differ
        _ui.Log(todo.Count == 0 ? "The mod's files are already up to date." : $"Downloading {todo.Count} files ({Mb(todo.Sum(t => t.File.Size))})"
                + (todo.Count <= 10 ? ": " + string.Join(", ", todo.Select(t => t.File.Path.Split('/').Last())) : "") + "...");
        int removed = await new PackageSync(_ui, _source).ApplyAsync(release, reloaded!.ModsDir, todo, ct);
        if (removed > 0) _ui.Log($"Removed {removed} files this version does not use.");

        // 6. starting from Steam (SteamStart): set up or taken out. A test install touches only a game folder inside its test folder
        //    A step that fails (a locked file, a folder that needs administrator rights) is said and the install goes on: the mod is still
        //    turned on below, and the shortcuts are made when Steam start was asked for and is not there (review 28)
        bool steamOn = SteamStart.IsOn(gameDir);
        if (_opt.Test && !InTestDir(gameDir)) _ui.Log("Test install: the game's folder is left as it is.");
        else
        {
            string loader = Path.Combine(reloaded.ModsDir, Product.ModId, SteamStart.LoaderInMod);
            try
            {
                if (options.SteamStart)
                {
                    if (!SteamStart.Enable(game, ReloadedSetup.Bootstrapper64 ?? Path.Combine(reloaded.RootDir, "Loader", "x64", "Bootstrapper",
                                           "Reloaded.Mod.Loader.Bootstrapper.dll"), loader, _ui))
                        SteamStart.RemoveBootstrapper(gameDir);   // not set up: nothing of ours half-set
                }
                else if (steamOn) SteamStart.Disable(game, loader, _ui);
            }
            catch (Exception ex)
            {
                _ui.Log($"Steam start could not be {(options.SteamStart ? "set up" : "taken out")}: {ex.Message}");
                if (options.SteamStart) try { SteamStart.RemoveBootstrapper(gameDir); } catch (Exception) { }
            }
            steamOn = SteamStart.IsOn(gameDir);
        }

        // 7. the game's entry in Reloaded, the mod enabled; Reloaded does not load itself a second time while the game loads it (DontInject)
        if (AppConfigWriter.Write(reloaded.AppsDir, game, dontInject: steamOn))
            _ui.Log("Reloaded II's entry for the game could not be read, so it was made again; the old one is kept as AppConfig.json.bak.");
        _ui.Log("The mod is turned on for Persona 5 Royal.");

        // 8. Reloaded's console window (its own setting, the whole PC's)
        if (ReloadedSetup.SetShowConsole(!options.HideConsole))
            _ui.Log(options.HideConsole ? "Reloaded II's console window is hidden." : "Reloaded II's console window is shown.");
        else _ui.Log("Reloaded II's console setting could not be changed: its settings file could not be read or written.");

        // 9. the shortcuts, BEFORE the game data: an extraction that fails leaves a playable install (the mod extracts it on its
        //    first start; review, 2026-10-29). Made when chosen, and when Steam start was asked for and could not be set up: the
        //    player is never left with no way to start the mod. A test install makes none: its Reloaded is not the PC's.
        bool shortcuts = options.Shortcuts || options.SteamStart && !steamOn;
        try
        {
            if (_opt.Test) _ui.Log("Test install: no shortcuts made or removed.");
            else if (shortcuts)
            {
                string args = $"--launch \"{game}\"";
                ShortcutWriter.Create(DesktopShortcut, reloaded.LauncherPath, args, reloaded.RootDir, game, Product.ShortcutTitle);
                ShortcutWriter.Create(StartMenuShortcut, reloaded.LauncherPath, args, reloaded.RootDir, game, Product.ShortcutTitle);
                _ui.Log($"Shortcuts made: \"{Product.ShortcutName}\" on the Desktop and in the Start menu{(options.Shortcuts ? "" : ", as Steam start could not be set up")}.");
            }
            else if (HasShortcuts)
            {
                // only OURS: a shortcut of that name that starts Reloaded II (a player's own of the same name stays; review 28)
                foreach (var lnk in new[] { DesktopShortcut, StartMenuShortcut })
                    if (File.Exists(lnk) && ShortcutWriter.TargetOf(lnk)?.EndsWith("Reloaded-II.exe", StringComparison.OrdinalIgnoreCase) == true) File.Delete(lnk);
                _ui.Log($"The shortcuts \"{Product.ShortcutName}\" are removed.");
            }
        }
        catch (Exception ex) { _ui.Log($"The shortcuts could not be {(shortcuts ? "made" : "removed")}: {ex.Message}"); }
        // no copy of the installer and no shortcut to it (Haru, 2026-10-29: "we don't want to put the mod exe in the start menu for
        // players"): an update is the downloaded installer run again. Reloaded's own, to add more mods: once, with a new Reloaded
        if (!_opt.Test && newReloaded && mode == InstallMode.WithReloaded)
        {
            ShortcutWriter.Create(Path.Combine(ShortcutWriter.StartMenuDir, "Reloaded II.lnk"), reloaded.LauncherPath, "", reloaded.RootDir, reloaded.LauncherPath);
            _ui.Log("Shortcut made: \"Reloaded II\" in the Start menu.");
        }
        try
        {
            File.WriteAllText(Path.Combine(reloaded.ModsDir, Product.ModId, OptionsMarker),
            $"{{\n  \"note\": \"The installer's options were shown here once: from now on its check boxes start as the PC is.\",\n" +
            $"  \"steam_start\": {(steamOn ? "true" : "false")},\n  \"hide_console\": {(options.HideConsole ? "true" : "false")},\n" +
            $"  \"shortcuts\": {(shortcuts ? "true" : "false")}\n}}\n");
        }
        catch (Exception ex) { _ui.Log($"The installer's note of the options could not be written: {ex.Message}"); }
        HowToPlay = steamOn ? "Start Persona 5 Royal from Steam to play."
                  : shortcuts ? $"Open \"{Product.ShortcutName}\" on your Desktop to play."
                  : "Start Persona 5 Royal from Reloaded II to play.";

        // 10. the game data
        if (extract)
        {
            _ui.Log($"Extracting the game data the mod reads from your game into {dataDir}. This takes a minute or two.");
            try
            {
                int n = await Task.Run(() => GameDataExtractor.Extract(modDir, gameDir, _ui, ct), ct);
                _ui.Log($"Extracted {n} game files.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _ui.Log($"The game data could not be extracted now ({ex.Message}). The mod extracts it by itself on its first start.");
            }
        }
        else _ui.Log(GameDataExtractor.CanExtract(modDir) ? "The game data is already extracted." : "The game data folder is a link to another folder: it was left as it is.");

        _ui.Log($"Done: {Product.Name} {release.Version} is installed{(_opt.Test ? " in the test folder" : "")}.");
        return true;
    }

    static string Mb(long bytes) => bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.0} GB" : $"{Math.Max(1, bytes >> 20)} MB";
}
