using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle's GOALS — the list a boss fight draws top right ("Defeat Kamoshida", "Beware the super attack!", "Steal the
/// Treasure", "Draw Kamoshida's attention"; none of them was said in Kamoshida's fight, 2026-10-20). A goal is said as it
/// appears: "New goal: Steal the Treasure." — queued behind the game's lines around it; one that leaves is not said (the list
/// just drops it), and comes back as new if the fight adds it again. The PERIOD key reads the list in a battle ("Goals: Defeat
/// Kamoshida. Steal the Treasure.") as it reads the field's banner outside one. Source: <see cref="MissionBanner.BattleGoals"/>
/// — silent while the banner is not in its battle mode.
/// </summary>
internal class BattleGoals
{
    private readonly Thread _thread;

    internal BattleGoals()
    {
        Hotkeys.Register("battle goals", Hotkeys.VkPeriod, () => Speech.SayAsync(Line()), shift: false, battle: true);
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleGoals" };
        _thread.Start();
    }

    private static string Line() => Row() is { } row ? row.Text : ModWords.Get("bat.goals.none", "No goals.");

    /// <summary>The goals and a fight's time left as one row — the period key's line, and the LAST I J K L row of the target
    /// rows and the enemy panel (Haru, 2026-10-21: "add the timer and the other banners in the same enemy IJKL in a unique row
    /// at last"): "Goals: Joker is targeted! Defeat Okumura. Win within the time limit. 29 minutes 20 seconds left.", J / L
    /// one goal at a time, the time left last. Null with no goal and no countdown.</summary>
    internal static PanelCursor.Row? Row()
    {
        var goals = MissionBanner.BattleGoals()?.Select(g => g.Text).ToList() ?? new List<string>();
        // a fight's time limit (Okumura's "Win within the time limit"): the countdown it shows, GameTimer
        string? left = GameTimer.SecondsLeft() is { } seconds ? ModWords.Fill("bat.goals.left", "{s1} left", ("s1", GameTimer.Words(seconds))) : null;
        if (goals.Count == 0 && left == null) return null;
        string text = goals.Count > 0 ? ModWords.Fill("bat.goals.goals", "Goals: {s1}", ("s1", Sentences(goals))) : "";
        if (left != null) text = text.Length > 0 ? $"{text} {left}." : $"{Capital(left)}.";
        var items = new List<string>(goals);
        if (left != null) items.Add(left);
        return new PanelCursor.Row(text, items);
    }

    private static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;

    /// <summary>Each goal as a sentence — one that ends in its own "!" takes no period ("Beware the super attack!." was heard).</summary>
    private static string Sentences(IEnumerable<string> goals) =>
        string.Join(" ", goals.Select(g => g.Length > 0 && g[^1] is '.' or '!' or '?' ? g : g + "."));

    private void Poll()
    {
        var known = new Dictionary<int, long>();             // a goal's row → when it was last shown
        string candidate = "";
        nint battle = 0;
        while (true)
        {
            Thread.Sleep(100);
            try
            {
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package != battle) { battle = package; known.Clear(); candidate = ""; }
                if (package == 0 || MissionBanner.BattleGoals() is not { } goals) continue;
                // the same list on two polls: a slot is not read half-written
                string key = string.Join("|", goals.Select(g => g.Row));
                if (key != candidate) { candidate = key; continue; }
                long now = Environment.TickCount64;
                var fresh = goals.Where(g => !known.ContainsKey(g.Row)).ToList();
                foreach (var g in goals) known[g.Row] = now;
                // a goal is "new" again only after it has been gone a second (one that blinks off and on is not — review)
                foreach (int row in known.Where(k => now - k.Value > 1000).Select(k => k.Key).ToList()) known.Remove(row);
                if (fresh.Count == 0) continue;
                Speech.SayEventAsync(fresh.Count == 1 ? ModWords.Fill("bat.goals.new_goal", "New goal: {s1}", ("s1", Sentences(fresh.Select(g => g.Text))))
                                                      : ModWords.Fill("bat.goals.new_goals", "New goals: {s1}", ("s1", Sentences(fresh.Select(g => g.Text)))));
            }
            catch (Exception ex)
            {
                LogError($"[BattleGoals] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
