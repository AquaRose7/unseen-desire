using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The DIALOGUE'S I / K ROWS (Haru, 2026-10-28: "in dialog let's make the IK work so I go to the name and K go to the text box,
/// it'll make the reading more friendly, make it work in battle as well"): while a dialogue window is up and the game holds
/// Joker, two rows — the speaker, then the line (<see cref="DialogueReader.Current"/>; in voice mode too, the line not spoken).
/// I reads the name, K the line, each straight away: no end-of-list sound (the rows are keys, not a list). A line with no
/// speaker is one row, read by either key. Outside battle through <see cref="MenuPanel"/>, only while no screen holds it
/// (<see cref="MenuPanel.TrySet"/>: a menu's own rows win); in a battle through Battle.BattlePanels' cursor (<see cref="Rows"/>).
/// </summary>
internal sealed class DialoguePanel
{
    private static readonly object Owner = new();

    internal DialoguePanel()
    {
        MenuPanel.Init();
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DialoguePanel" }.Start();
    }

    /// <summary>The rows of a line: its speaker (when named), then its text.</summary>
    internal static List<Battle.PanelCursor.Row> Rows(DialogueReader.Line line)
    {
        var rows = new List<Battle.PanelCursor.Row>(2);
        if (line.Speaker is { Length: > 0 } who) rows.Add(new(who, new[] { who }));
        rows.Add(new(line.Text, new[] { line.Text }));
        return rows;
    }

    /// <summary>The cursor's row for a new line: the text (J / L read it too).</summary>
    internal static int TextRow(List<Battle.PanelCursor.Row> rows) => rows.Count - 1;

    private static void Poll()
    {
        long shown = -1;                 // the line whose rows are offered (-1 = none)
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                // a talk or a scene, not a passer-by's bubble while Joker walks (plain I J K L are then the game's camera)
                var line = DialogueReader.Current;
                bool up = line != null && DialogueReader.DialogueOnScreen && !BattleState.InBattle && !Field.JokerCanMove();
                if (!up)
                {
                    if (shown >= 0) { MenuPanel.Clear(Owner); shown = -1; }
                    continue;
                }
                // offered and still ours: nothing to do — a screen that took the rows (MenuPanel.Set) and gave them back leaves the
                // line's rows to be offered again (review, 2026-10-28: the line on screen had no I / K until the next one)
                if (line!.Serial == shown && MenuPanel.Owns(Owner)) continue;
                var rows = Rows(line);
                if (MenuPanel.TrySet(Owner, $"dialogue|{line.Serial}", rows, TextRow(rows), quietEdges: true)) shown = line.Serial;
            }
            catch (Exception ex)
            {
                LogError($"[DialoguePanel] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
