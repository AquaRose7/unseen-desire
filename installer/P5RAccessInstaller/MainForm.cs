using System.Windows.Forms.Automation;

namespace P5RAccessInstaller;

/// <summary>
/// The installer's window, ONE page top to bottom, every control a stock Win32 one NVDA reads with no extra work (P4G's window,
/// adapted): the status summary; which version, only while a Testing version is up (Stable or Testing; focus starts here, so a
/// player hears the choice); how to install (with Reloaded II — recommended for more mods — or without it); the folder for
/// Reloaded II with Browse; the options (Steam start, Reloaded's console, the shortcuts: Haru, 2026-12-06); Install; the progress log and
/// the latest line. Every line goes to the log, a status-bar label and
/// a UIA notification that speaks without moving focus. With a Reloaded II already on the PC the way and the folder are hidden:
/// the mod is added to it.
/// </summary>
public class MainForm : Form, IUserInteraction
{
    readonly InstallEngine _engine;
    InstallState _state = new(null, null, null, null, null);
    bool _busy;

    readonly TableLayoutPanel _root = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
    readonly Label _summary = new() { AutoSize = true, AccessibleName = "Status summary" };
    readonly GroupBox _versionBox = new() { Text = "Which version", AccessibleName = "Which version", AutoSize = true, Dock = DockStyle.Top, Visible = false };
    readonly RadioButton _stable = new() { AutoSize = true, Checked = true };
    readonly RadioButton _testing = new() { AutoSize = true };
    readonly GroupBox _wayBox = new() { Text = "How to install", AccessibleName = "How to install", AutoSize = true, Dock = DockStyle.Top };
    readonly RadioButton _with = new() { Text = "With Reloaded II (recommended if you want to use more mods with the game)", AutoSize = true, Checked = true };
    readonly RadioButton _without = new() { Text = "Without Reloaded II (it is kept hidden inside the mod's folder in the game's folder)", AutoSize = true };
    readonly Label _folderLabel = new() { Text = "Folder for Reloaded II:", AutoSize = true };
    readonly TextBox _folder = new() { AccessibleName = "Folder for Reloaded II", Width = 520 };
    readonly Button _browse = new() { Text = "Browse...", AccessibleName = "Browse for the folder", AutoSize = true };
    readonly GroupBox _optionsBox = new() { Text = "Options", AccessibleName = "Options", AutoSize = true, Dock = DockStyle.Top };
    readonly CheckBox _steamStart = new() { Text = "Start the mod when you start the game from Steam (recommended)", AutoSize = true };
    readonly CheckBox _hideConsole = new() { Text = "Hide Reloaded II's console window (for every game you use with Reloaded II)", AutoSize = true };
    readonly CheckBox _shortcuts = new() { Text = "Make a shortcut on the Desktop and in the Start menu", AutoSize = true };
    readonly Button _install = new() { Text = "Install", AccessibleName = "Install", AutoSize = true, Enabled = false };
    readonly Button _update = new() { Text = "Update", AccessibleName = "Update", AutoSize = true, Visible = false };
    readonly Button _reinstall = new() { Text = "Reinstall", AccessibleName = "Reinstall", AutoSize = true, Visible = false };
    readonly ListBox _log = new() { AccessibleName = "Progress log", Dock = DockStyle.Fill, HorizontalScrollbar = true };
    readonly Label _live = new() { AutoSize = true, AccessibleRole = AccessibleRole.StatusBar, AccessibleName = "Latest message", Dock = DockStyle.Fill };
    string _lastWhat = ""; int _lastPct = -100;
    bool _folderTyped;
    bool _versionTouched, _settingVersion;

    public MainForm(Options opt)
    {
        _engine = new InstallEngine(this, opt);
        Text = $"{Product.Name} Installer{(opt.Test ? " (test)" : "")}"; Width = 820; Height = 600; StartPosition = FormStartPosition.CenterScreen;

        var way = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        way.Controls.Add(_with); way.Controls.Add(_without);
        var folderRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        folderRow.Controls.Add(_folderLabel); folderRow.Controls.Add(_folder); folderRow.Controls.Add(_browse);
        way.Controls.Add(folderRow);
        _with.TabIndex = 0; _without.TabIndex = 1; folderRow.TabIndex = 2; _folder.TabIndex = 0; _browse.TabIndex = 1;
        _wayBox.Controls.Add(way);
        var versions = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        versions.Controls.Add(_stable); versions.Controls.Add(_testing);
        _stable.TabIndex = 0; _testing.TabIndex = 1;
        _versionBox.Controls.Add(versions);
        var options = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        foreach (var c in new[] { _steamStart, _hideConsole, _shortcuts }) { c.AccessibleName = c.Text; options.Controls.Add(c); }
        _steamStart.TabIndex = 0; _hideConsole.TabIndex = 1; _shortcuts.TabIndex = 2;
        _optionsBox.Controls.Add(options);

        _root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _root.Controls.Add(_summary, 0, 0);
        _root.Controls.Add(_versionBox, 0, 1);
        _root.Controls.Add(_wayBox, 0, 2);
        _root.Controls.Add(_optionsBox, 0, 3);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        buttons.Controls.Add(_install); buttons.Controls.Add(_update); buttons.Controls.Add(_reinstall);
        _install.TabIndex = 0; _update.TabIndex = 1; _reinstall.TabIndex = 2;
        _root.Controls.Add(buttons, 0, 4);
        _root.Controls.Add(_log, 0, 5);
        _root.Controls.Add(_live, 0, 6);
        _summary.TabIndex = 0; _versionBox.TabIndex = 1; _wayBox.TabIndex = 2; _optionsBox.TabIndex = 3; buttons.TabIndex = 4; _log.TabIndex = 5; _live.TabIndex = 6;
        Controls.Add(_root);

        // the folder follows the way chosen until the player types or browses one
        _with.CheckedChanged += (_, _) => { if (!_folderTyped) _folder.Text = InstallEngine.DefaultFolder(Mode, _state.GameExe); };
        _folder.TextChanged += (_, _) => { if (_folder.Focused) _folderTyped = true; };
        _stable.CheckedChanged += (_, _) => { if (!_settingVersion) { _versionTouched = true; ShowButtons(); } };
        _browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { Description = "Choose the folder for Reloaded II", UseDescriptionForTitle = true, SelectedPath = _folder.Text };
            if (d.ShowDialog(this) == DialogResult.OK) { _folder.Text = d.SelectedPath; _folderTyped = true; Log($"Folder for Reloaded II: {d.SelectedPath}"); }
        };
        _install.Click += async (_, _) => await RunInstall(InstallKind.Install);
        _update.Click += async (_, _) => await RunInstall(InstallKind.Update);
        _reinstall.Click += async (_, _) => await RunInstall(InstallKind.Reinstall);
        FormClosing += (_, e) =>
        {
            if (!_busy) return;
            e.Cancel = true;
            MessageBox.Show(this, "An installation is in progress. Closing now would leave the mod half-installed. Please wait for it to finish.", "Installation in progress", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        Shown += async (_, _) =>
        {
            try { await RefreshState(); }
            catch (Exception ex) { Log("Could not check your computer: " + ex.Message); }
            if (IsDisposed || !IsHandleCreated) return;
            // the TOP of the window first (Haru, 2026-12-06: "take me to the top"): the version while a Testing one is up, else how to install
            // (a new install), else the options - the player reads down to the buttons
            if (_versionBox.Visible) (_testing.Checked ? _testing : _stable).Focus();
            else if (_wayBox.Visible) (_without.Checked ? _without : _with).Focus();
            else _steamStart.Focus();
        };
    }

    InstallMode Mode => _without.Checked ? InstallMode.WithoutReloaded : InstallMode.WithReloaded;

    /// <summary>The version the buttons act on: Stable, or Testing while it is offered and chosen.</summary>
    Manifest? Chosen => _testing.Checked && _state.Testing != null ? _state.Testing : _state.Latest;

    async Task RefreshState()
    {
        Log("Checking your computer...");
        _state = await _engine.RefreshAsync(CancellationToken.None);
        if (IsDisposed || !IsHandleCreated) return;
        string reloaded = _state.Reloaded?.RootDir ?? "not on this PC";
        string versions = _state.Testing != null ? $"Stable: {_state.Latest!.Version}.   Testing: {_state.Testing.Version}." : $"Newest: {_state.Latest?.Version ?? "unknown"}.";
        _summary.Text = $"Game: {_state.GameExe ?? "not found"}.   Reloaded II: {reloaded}.   Installed: {_state.InstalledVersion ?? "nothing yet"}.   {versions}";
        _summary.AccessibleName = "Status summary: " + _summary.Text;
        _wayBox.Visible = _state.Reloaded == null;   // a Reloaded already there: the mod goes into it
        if (!_folderTyped) _folder.Text = InstallEngine.DefaultFolder(Mode, _state.GameExe);
        _versionBox.Visible = _state.Testing != null;
        // the options as the PC is (the defaults the first time they are shown): a shortcut the player deleted stays unchecked
        var o = _state.Options ?? InstallOptions.Defaults;
        _steamStart.Checked = o.SteamStart; _hideConsole.Checked = o.HideConsole; _shortcuts.Checked = o.Shortcuts;
        _settingVersion = true;
        if (_state.Testing != null)
        {
            _stable.Text = _stable.AccessibleName = $"Stable {_state.Latest!.Version} (recommended: it has been played the longest)";
            _testing.Text = _testing.AccessibleName = $"Testing {_state.Testing.Version} (the newest fixes and features, and it may have new bugs; you can come back to Stable here)";
        }
        // a player already on Testing finds it chosen; everyone else finds Stable
        bool onTesting = _state.Testing != null && Manifest.ParseVersion(_state.InstalledVersion ?? "0") > Manifest.ParseVersion(_state.Latest!.Version);
        if (_state.Testing == null) _stable.Checked = true;
        else if (!_versionTouched) { _testing.Checked = onTesting; _stable.Checked = !onTesting; }
        _settingVersion = false;
        ShowButtons();
        Log(_summary.Text);
        if (_state.Reloaded != null) Log($"Reloaded II is already on this PC ({_state.Reloaded.RootDir}): the mod is added to it.");
        if (_state.Problem != null) Error("The mod's files cannot be reached", _state.Problem);
    }

    /// <summary>The buttons say what they would do with the version chosen.</summary>
    void ShowButtons()
    {
        var latest = Chosen;
        bool installed = _state.InstalledVersion != null;
        _install.Visible = !installed;
        _update.Visible = _reinstall.Visible = installed;
        _install.Enabled = _update.Enabled = _reinstall.Enabled = !_busy && latest != null;
        _install.Text = latest == null ? "Install (the mod's files cannot be reached)" : $"Install {Product.Name} {latest.Version}";
        var have = Manifest.ParseVersion(_state.InstalledVersion ?? "0");
        _update.Text = latest == null ? "Update (the mod's files cannot be reached)"
            : have < Manifest.ParseVersion(latest.Version) ? $"Update to {latest.Version}"
            : have > Manifest.ParseVersion(latest.Version) ? $"Go back to {latest.Version}"
            : $"Check for updates (you have {latest.Version}: only damaged or missing files are fetched)";
        _reinstall.Text = latest == null ? "Reinstall (the mod's files cannot be reached)" : $"Reinstall {latest.Version} (every file downloaded again, the game data extracted again)";
        foreach (var b in new[] { _install, _update, _reinstall }) b.AccessibleName = b.Text;
    }

    async Task RunInstall(InstallKind kind)
    {
        if (_busy) { Log("An installation is already running, please wait."); return; }
        string folder = _folder.Text.Trim();
        // the same check the install makes (InstallEngine.FolderProblem), said before anything starts
        if (_state.Reloaded == null && InstallEngine.FolderProblem(folder, Path.GetDirectoryName(_state.GameExe ?? "")) is { } problem) { Error("Choose another folder", problem); return; }
        _busy = true;
        _install.Enabled = _update.Enabled = _reinstall.Enabled = false;
        try
        {
            var mode = Mode;
            var chosen = Chosen;
            bool back = kind == InstallKind.Update && chosen != null && Manifest.ParseVersion(_state.InstalledVersion ?? "0") > Manifest.ParseVersion(chosen.Version);
            var options = new InstallOptions(_steamStart.Checked, _hideConsole.Checked, _shortcuts.Checked);
            var ok = await Task.Run(() => _engine.InstallAsync(_state, mode, folder, CancellationToken.None, kind, chosen, options));
            string done = back ? $"You are back on {chosen!.Version}." : kind == InstallKind.Update ? "Update complete." : kind == InstallKind.Reinstall ? "Reinstall complete." : "Installation complete.";
            if (ok) MessageBox.Show(this, $"{done} {_engine.HowToPlay} Run this installer again to update or to change the version.", "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            try { await RefreshState(); }
            finally { _busy = false; _install.Enabled = _update.Enabled = _reinstall.Enabled = _state.Latest != null; }
        }
    }

    // ---- IUserInteraction (any thread) ----
    void OnUi(Action a) { if (IsDisposed || !IsHandleCreated) return; if (InvokeRequired) Invoke(a); else a(); }
    T OnUi<T>(Func<T> f) { if (IsDisposed || !IsHandleCreated) return default!; return InvokeRequired ? Invoke(f) : f(); }

    public void Log(string line) => OnUi(() =>
    {
        _log.Items.Add(line); _log.TopIndex = _log.Items.Count - 1;
        if (!_log.Focused) _log.SelectedIndex = _log.Items.Count - 1;
        _live.Text = line;
        _live.AccessibleName = "Latest message: " + line;
        _live.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.All, line);
    });

    public void Progress(string what, int percent)
    {
        if (what != _lastWhat) { _lastWhat = what; _lastPct = -100; }
        if (percent < _lastPct + 20 && percent != 100) return;
        _lastPct = percent;
        Log($"{what}: {percent}%");
    }

    public bool AskYesNo(string title, string q) => OnUi(() =>
    {
        Log(q.Replace("\n", " "));   // the question stays in the log once the box is gone
        return MessageBox.Show(this, q, title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    });

    public void Error(string title, string m) => OnUi(() =>
    {
        Log("Problem: " + title); Log(m);
        MessageBox.Show(this, m, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    });

    public string? BrowseForFile(string title, string filter) => OnUi(() =>
    {
        using var d = new OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true };
        return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
    });
}
