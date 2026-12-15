using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// "SELECT THE DIFFICULTY" — the New Game's difficulty list in the interrogation room (Haru, 2026-10-18: "the difficulty
/// selection … we need to work on"; RE_FINDINGS §73f). Task <c>CMP_DIFFICULT_SETTING</c> (update 0x140C445B0), measured live
/// with one Down: work + 0x04 BYTE the row count (5), + 0x06 short the CURSOR (0 Safe, 1 Easy, 2 Normal, 3 Hard, 4 Merciless).
/// ⚠ + 0x05 is a byte of its own: 0 until a row is picked, 2 after its box is backed out of - read as one short with the count it
/// made 0x205, and the list fell silent after the first pick (a player's report and Haru's, 2026-11-27; read live: 05 02 01 00).
/// The row names are artwork (quoted off the screen); each row's help is the game's own text, the system message file
/// (static 0x142851A48) messages system_camp_difficult_sa / _ea / _no / _ha / _ch. The "Do you wish to begin the game with Normal
/// difficulty?" box that follows is a MSG_PNL_PROC panel (MessagePanel reads it).
/// I J K L (Haru, 2026-12-06: "add the IJKL cursor in the difficulty menu choosing"; "first row name + 1 of x, second row description, third
/// row the details you can change"): the difficulty, its description (the help's first page), its details (the pages after; one page: its
/// first sentence, then the rest), J / L by sentence; withdrawn as the list closes and while the confirm box is over it.
/// </summary>
internal unsafe class DifficultySelect
{
    private const string TaskName = "CMP_DIFFICULT_SETTING", ConfirmTask = "MSG_PNL_PROC";

    /// <summary>The screen as it opens (a burst of E101_001 with flags 12051 / 12052 off, 2026-12-06; Haru: "selict defeclty and name you
    /// can use f9 to jump to that seen"). CALL_DIFFICULT_SET (FUN_140C440C0) returns at once while 0x40000113 (12051) is set.</summary>
    private const string Look =
        "The room goes dark red as a red zigzag band shoots down through it; SELECT THE DIFFICULTY stands in black-and-white " +
        "ransom-note letters at the top left, the five levels are stacked down the band on black ransom-note tags, the chosen one " +
        "red on white, and its description sits in white at the right.";
    private static readonly nint SystemMessages = unchecked((nint)0x142851A48L);
    private static readonly string[] Rows = { "Safe", "Easy", "Normal", "Hard", "Merciless" };
    /// <summary>A row's name in the game's language, off its own art (ScreenWords "difficulty.N", RE §153).</summary>
    private static string Name(int row) => ScreenWords.Get($"difficulty.{row}", Rows[row]);
    private static readonly string[] Help = { "system_camp_difficult_sa", "system_camp_difficult_ea", "system_camp_difficult_no",
                                              "system_camp_difficult_ha", "system_camp_difficult_ch" };

    internal DifficultySelect()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Difficulty" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0;
        int spoken = -1;
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                byte count = 0;
                short cursor = 0;
                if (work == 0 || !TryReadRaw(work + 4, &count, 1) || !TryReadRaw(work + 6, &cursor, 2)
                    || count != Rows.Length || (uint)cursor >= (uint)Rows.Length)
                {
                    if (openWork != 0) MenuPanel.Clear(this);   // the list closed: its rows go
                    openWork = 0; spoken = -1; continue;
                }
                // the "Do you wish to begin the game with Normal difficulty?" box over the list: quiet under it, and the row said again when
                // the player backs out to the same row. The panel's task stays alive behind the list: it is UP only while its state,
                // work + 0x03, is 1 opening, 2 input or 3 closing (MessagePanel's layout; read live 0 on the list).
                nint panel = TaskRegistry.WorkOf(TaskRegistry.FindNode(ConfirmTask));
                byte panelState = 0;
                if (panel != 0 && TryReadRaw(panel + 3, &panelState, 1) && panelState is >= 1 and <= 3)
                {
                    if (spoken != -1) MenuPanel.Clear(this);   // the confirm box is its own screen
                    spoken = -1; continue;
                }
                if (work == openWork && cursor == spoken) continue;
                string row = $"{Name(cursor)}, {ModWords.Of(cursor + 1, Rows.Length)}.";
                var pages = HelpPages(Help[cursor]);
                if (pages.Count > 0) row += " " + string.Join(" ", pages);
                // J / L: the name, then its place (Haru, 2026-12-06: "the name is a word and the number is another")
                var rows = new List<Battle.PanelCursor.Row> { new($"{Name(cursor)}, {ModWords.Of(cursor + 1, Rows.Length)}.", new[] { Name(cursor), $"{ModWords.Of(cursor + 1, Rows.Length)}" }) };
                // the description, then the details: by page; one page, its first sentence and then the rest
                string description = "", details = "";
                if (pages.Count > 1) (description, details) = (pages[0], string.Join(" ", pages.Skip(1)));
                else if (pages.Count == 1)
                {
                    var sentences = PersonaLooks.Sentences(pages[0]);
                    description = sentences.Count > 0 ? sentences[0] : pages[0];
                    details = string.Join(" ", sentences.Skip(1));
                }
                if (description.Length > 0) rows.Add(new(description, PersonaLooks.Sentences(description)));
                if (details.Length > 0) rows.Add(new(details, PersonaLooks.Sentences(details)));
                MenuPanel.Set(this, $"difficulty.{cursor}", rows);
                Speech.SayAsync(work != openWork ? Looks.After(ScreenWords.Get("difficulty.title", "Select the difficulty.") + " " + row, "difficulty", Look) : row);
                openWork = work;
                spoken = cursor;
            }
            catch (Exception ex)
            {
                LogError($"[Difficulty] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>A system message by its NAME (the record's first 24 bytes), page by page; empty when not found.</summary>
    private static List<string> HelpPages(string name) => HelpRecord(name) is { } record ? MessagePanel.ReadPages(record) : new List<string>();

    /// <summary>A system message's record by its NAME (the record's first 24 bytes); null when not found.</summary>
    private static nint? HelpRecord(string name)
    {
        nint bmd = 0;
        uint count = 0;
        if (!TryReadRaw(SystemMessages, &bmd, 8) || bmd < 0x10000 || !TryReadRaw(bmd + 0x18, &count, 4) || count > 512) return null;
        byte* buf = stackalloc byte[24];
        for (int i = 0; i < count; i++)
        {
            nint entry = bmd + (nint)(i + 4) * 8;
            uint kind = 0, offset = 0;
            if (!TryReadRaw(entry, &kind, 4) || !TryReadRaw(entry + 4, &offset, 4) || kind != 0 || offset is 0 or > 0x400000) continue;
            nint record = entry + (nint)offset + 4;
            if (!TryReadRaw(record, buf, 24)) continue;
            int len = 0;
            while (len < 24 && buf[len] != 0) len++;
            if (len == name.Length && System.Text.Encoding.ASCII.GetString(buf, len) == name) return record;
        }
        return null;
    }
}
