namespace P5RAccessInstaller;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // --extract-to <mod folder> [game folder]: only the game data, no window — a support step and the extraction's own test
        if (args.Length >= 2 && args[0] == "--extract-to")
        {
            var ui = new FileLog(Path.Combine(args[1], "extract_log.txt"));
            string game = args.Length >= 3 ? args[2] : Path.GetDirectoryName(SteamLocator.FindGameExe() ?? "") ?? "";
            try { ui.Log($"Extracted {GameDataExtractor.Extract(args[1], game, ui, CancellationToken.None)} files."); }
            catch (Exception ex) { ui.Error("Extraction failed", ex.ToString()); Environment.ExitCode = 1; }
            return;
        }
        // --unattended --mode with|without --folder <path> [--source …] [--game …] [--channel stable|testing] [--steam on|off] [--console hide|show]
        // [--shortcuts on|off]: the whole install with no window, every question answered yes, the log in the folder — the install's own end-to-end
        // test; an option not given starts as the window's box would
        if (args.Contains("--unattended"))
        {
            var opt = Options.Parse(args);
            string folder = ArgAfter(args, "--folder") ?? throw new ArgumentException("--unattended needs --folder");
            var mode = ArgAfter(args, "--mode") == "without" ? InstallMode.WithoutReloaded : InstallMode.WithReloaded;
            var ui = new FileLog(Path.Combine(Path.GetTempPath(), "P5RAccessInstaller_unattended.txt"));
            var engine = new InstallEngine(ui, opt);
            var state = engine.RefreshAsync(CancellationToken.None).GetAwaiter().GetResult();
            ui.Log($"state: game {state.GameExe}, reloaded {state.Reloaded?.RootDir}, installed {state.InstalledVersion}, stable {state.Latest?.Version}, testing {state.Testing?.Version}, problem {state.Problem}");
            var kind = ArgAfter(args, "--kind") switch { "update" => InstallKind.Update, "reinstall" => InstallKind.Reinstall, _ => InstallKind.Install };
            bool wantsTesting = ArgAfter(args, "--channel") == "testing";
            if (wantsTesting && state.Testing == null) { ui.Error("No Testing version", "The site has no Testing version newer than Stable."); Environment.ExitCode = 1; return; }
            var o = state.Options ?? InstallOptions.Defaults;
            var options = new InstallOptions(ArgAfter(args, "--steam") is { } st ? st == "on" : o.SteamStart,
                                             ArgAfter(args, "--console") is { } co ? co == "hide" : o.HideConsole,
                                             ArgAfter(args, "--shortcuts") is { } sc ? sc == "on" : o.Shortcuts);
            ui.Log($"options: {options}");
            Environment.ExitCode = engine.InstallAsync(state, mode, folder, CancellationToken.None, kind, wantsTesting ? state.Testing : state.Latest, options).GetAwaiter().GetResult() ? 0 : 1;
            return;
        }
        ApplicationConfiguration.Initialize();
        // one readable sentence instead of the WinForms crash dialog's stack trace
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show("Unexpected error: " + e.Exception.Message, $"{Product.Name} Installer", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Application.Run(new MainForm(Options.Parse(args)));
    }

    static string? ArgAfter(string[] args, string name) => Array.IndexOf(args, name) is var i and >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

/// <summary>The headless steps' log: a text file.</summary>
sealed class FileLog : IUserInteraction
{
    readonly string _path;
    public FileLog(string path) { _path = path; Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, ""); }
    public void Log(string line) => File.AppendAllText(_path, line + Environment.NewLine);
    public bool AskYesNo(string title, string question) { Log(title + ": " + question); return true; }
    public void Error(string title, string message) => Log("Problem: " + title + ": " + message);
    public string? BrowseForFile(string title, string filter) => null;
    public void Progress(string what, int percent) { if (percent % 25 == 0) Log($"{what}: {percent}%"); }
}
