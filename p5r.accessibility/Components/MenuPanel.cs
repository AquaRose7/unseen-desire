using p5r.accessibility.Input;

namespace p5r.accessibility.Components;

/// <summary>
/// The I J K L cursor OUTSIDE battle — one shared panel for every long screen (P4G's panel navigation: "too dense to read in one
/// breath … explore any panel at your own pace"): I / K move between rows and read the row whole, J / L step through the row's
/// items. A screen's reader offers its rows while it is up (<see cref="Set"/>, silently — the reader says the screen itself) and
/// withdraws them when it goes (<see cref="Clear"/>, only its own). Readers: the Persona status page (<see cref="StatusPagePanel"/>),
/// the camp's Stats, Equip and Confidant (<see cref="CampStats"/>, <see cref="CampEquip"/>, <see cref="CampConfidant"/>), the twins'
/// Challenge Battle menu (<see cref="ChallengeBattle"/>). A Challenge's result page lives in the battle task: its rows are the battle
/// panel's (Battle.BattlePanels).
/// In a battle the battle's own panel has the keys (Hotkeys' battle scope).
/// </summary>
internal static class MenuPanel
{
    private static readonly Battle.PanelCursor Cursor = new();
    private static readonly object Lock = new();
    private static object? _owner;
    private static bool _yields;        // the holder took the rows with TrySet (a dialogue's): they give way to a screen's own
    private static bool _registered;

    /// <summary>Register I J K L once, at startup (field keys: they never fire in a battle).</summary>
    internal static void Init()
    {
        if (_registered) return;
        _registered = true;
        // Plain I J K L outside a battle are the game's camera keys (Shift + I J K L the mod's); they act only while a panel is up.
        Hotkeys.Register("panel row up", Hotkeys.VkI, () => Say(Cursor.Move(-1, out bool e), e), shift: false);
        Hotkeys.Register("panel row down", Hotkeys.VkK, () => Say(Cursor.Move(+1, out bool e), e), shift: false);
        Hotkeys.Register("panel item left", Hotkeys.VkJ, () => Say(Cursor.Step(-1, out bool e), e), shift: false);
        Hotkeys.Register("panel item right", Hotkeys.VkL, () => Say(Cursor.Step(+1, out bool e), e), shift: false);
    }

    private static void Say(string? line, bool edge)
    {
        if (line == null) return;
        if (edge) Audio.UiSounds.Edge?.Play();
        Speech.SayAsync(line);
    }

    /// <summary>Offer <paramref name="rows"/> for the screen <paramref name="key"/> names; a new key starts at row 1 again, or at
    /// <paramref name="row"/> when one is given (the phone chat puts the cursor on its newest message). <paramref name="rowsOnly"/>:
    /// J / L stay silent — they are the game's keys there (darts' rows: they turn the oval).</summary>
    internal static void Set(object owner, string key, List<Battle.PanelCursor.Row> rows, int? row = null, bool rowsOnly = false)
    {
        lock (Lock)
        {
            _owner = owner;
            _yields = false;
            Cursor.Set(key, rows, row, rowsOnly: rowsOnly);
        }
    }

    /// <summary>Offer rows only when no other screen holds the panel (or this owner already does): the dialogue's rows
    /// (<see cref="DialoguePanel"/>) give way to a screen's own. False when another holds it.</summary>
    internal static bool TrySet(object owner, string key, List<Battle.PanelCursor.Row> rows, int? row = null, bool quietEdges = false)
    {
        lock (Lock)
        {
            if (_owner != null && !ReferenceEquals(_owner, owner)) return false;
            _owner = owner;
            _yields = true;
            Cursor.Set(key, rows, row, quietEdges);
            return true;
        }
    }

    /// <summary>The rows offered are <paramref name="owner"/>'s (a screen's <see cref="Set"/> takes them without asking).</summary>
    internal static bool Owns(object owner) { lock (Lock) return ReferenceEquals(_owner, owner); }

    /// <summary>Another SCREEN holds the rows (not a dialogue's, which give way): a poller that offers again and again leaves them
    /// be — a shop re-taking them every 20 ms would fight it, each back at row 1 (review, 2026-10-28).</summary>
    internal static bool HeldByAnother(object owner) { lock (Lock) return _owner != null && !ReferenceEquals(_owner, owner) && !_yields; }

    /// <summary>A screen offers its rows now (the pad's right stick is then I J K L: <see cref="PadKeys"/>).</summary>
    internal static bool Offered { get { lock (Lock) return _owner != null; } }

    /// <summary>Withdraw the rows — only when <paramref name="owner"/> is the one that offered them.</summary>
    internal static void Clear(object owner)
    {
        lock (Lock)
        {
            if (!ReferenceEquals(_owner, owner)) return;
            _owner = null;
            _yields = false;
            Cursor.Clear();
        }
    }
}
