using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The CAMP MENU's main command list — Skill, Item, Equip, Persona, Stats, Confidant, Calendar,
/// System (and Thieves Den once unlocked). Task <c>CAMP_MAIN</c>, update FUN_140C7D220, list
/// input FUN_140CB5BD0 (RE_FINDINGS §43). Its work is one big STATIC block (0x14286EDB0) that
/// also holds every sub-menu's state:
///
///   work + 0x000  int  STATE     3 = the command list · 4..5 opening a command · 6 = a command's
///                                own screen runs (index at +0x0A; handler table 0x142401CD0,
///                                stride 0x30) · 2 = back to the list
///   work + 0x004  int  list state  **2 = taking input**
///   work + 0x00A  short  the running command
///   work + 0x020  the list object: cursor +0x14 (work+0x34), command id per row +0x120
///                (work+0x140), row count +0x148 (work+0x168)
///
/// Command ids: 0 Skill · 1 Item · 2 Equip · 3 Persona · 4 Stats · 5 Confidant · 7 Calendar ·
/// 8 System · 9 Thieves Den ("GoToMyPalace"); 6 has not been seen in a list. Names and help
/// lines are artwork — authored, copied off the screen. Money = u32 at 0x1428551FC (save block
/// 0x142851A90 + 0x376C, matched against the drawn ¥113,960).
/// </summary>
internal unsafe class CampMenu
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateList = 3, ListInput = 2, StateCommand = 6;
    private const int MoneyAddress = 0x28551FC;

    private static readonly Dictionary<int, (string Name, string Help)> Commands = new()
    {
        [0] = ("Skill", "Use a Skill"),
        [1] = ("Item", "Use/View Items"),
        [2] = ("Equip", "Change/View Equipment"),
        [3] = ("Persona", "Change/View Personas"),
        [4] = ("Stats", "View Stats/Organize Party"),
        [5] = ("Confidant", "View Confidants"),
        [6] = ("Request", "View Requests"),   // off the screen, 2026-10-23 (2251_camp7_s.png): it said only "7 of 10"
        [7] = ("Calendar", "View Plans"),
        [8] = ("System", "Change Game Settings"),
        [9] = ("Thieves Den", "Go to Thieves Den"),   // off the screen, 2026-10-22 (2078_camp_den_row.png)
    };

    // ── Thieves Den (command 9): the row also draws the P MEDALS (FUN_140CAC100: the digits of the int at 0x1428DF238, set by
    // FUN_140D72870, 0..9999), only while system flag 0x100 is set (that setter sets it); live 30 = the screen. Choosing it
    // asks "Go to Thieves Den?" in the camp's own list: list state 4 with the cursor still on the row (FUN_140CB5BD0's state
    // 4). The answer = int work + 0x510, 0 Yes / 1 No (+ 0x514 the one before; measured by Up / Down / Down with the box
    // drawn, 2026-10-22: 1 0 1 0, wrapping). ⚠ NOT + 0x4F0: the first build read it and stayed on "Yes" (Haru).
    private const int CommandDen = 9;
    private const int SystemFlags = 0x28DC740, MedalsShown = 0x100, PMedals = 0x28DF238;   // image-relative
    private const int DenQuestionState = 4, DenAnswer = 0x510, DenLeaving = 5;
    private const string DenQuestion = "Go to Thieves Den?";

    /// <summary>A command's name in the game's language, off its own art (ScreenWords "camp.name.N", RE §153); English the table's.</summary>
    private static string Name(int id, string english) => ScreenWords.Get($"camp.name.{id}", english);

    /// <summary>THE WAY TO THE DEN (the looks recheck, night 2026-12-06: a 17 s trip with nothing said - frame bursts
    /// `den_go`): the question's art, then the loading screen; the Den itself has its own arrival line (place 022_001). Said
    /// when Yes is taken - the question closes and the camp with it.</summary>
    private const string DenGoLook =
        "The camp's art becomes a white half-mask marked P5R, black tears running from its eye holes; then the screen goes " +
        "black and the mask turns slowly in the middle while the Thieves Den loads.";

    private static string DenRowExtra()
    {
        uint flags = 0;
        int medals = 0;
        return TryReadRaw(BaseAddress + SystemFlags, &flags, 4) && (flags & MedalsShown) != 0
               && TryReadRaw(BaseAddress + PMedals, &medals, 4) && medals is >= 0 and <= 9999
            ? ModWords.Fill("camp.p_medals", " {s1} P Medals.", ("s1", medals)) : "";
    }

    /// <summary>Haru asked for the look of the menu, once — it is part of the game's style.</summary>
    private const string Look =
        "The scene behind turns red as Joker's silhouette sweeps across; a giant white glove spreads its fingers over the " +
        "screen, the commands written down it in ransom-note letters. Behind the glove Joker's face grins in black and white, " +
        "one eye showing past a big red slash; on the right, signs on a black-and-white star collage read Don't look at me " +
        "like that, Menu: main, 01, and COMMAND sprawls along the bottom.";

    // ── System (command 8): its block is work + 0x53DA8 (FUN_140CF15B0, setup FUN_140CEA310).
    // Input when the camp's list state (work+0x04) is 4. Cursor short +0x38, row ids short
    // +0xB8.., count short +0xC4. Story is only listed when the game's own flag check allows it.
    private const int CommandSystem = 8;
    private const int SystemBlock = 0x53DA8, SystemInput = 4;
    private static readonly (string Name, string Help)[] SystemRows =
    {
        ("Story", "Read a Synopsis"),
        ("Tutorial", "View Tutorials"),
        ("Config", "Change Game Settings"),
        ("Load Data", "Load a Save File"),
        ("Save Data", "Save Progress"),
        ("Return to Title", "Return to the Title Screen"),
    };
    private const string SystemLook =
        "A star collage sweeps in from the right and Joker leaps across it in black silhouette, his coat flaring white; the " +
        "commands stack beside it in ransom-note letters, a sign reads Menu: System over a big 08, and the scene behind shows red on " +
        "the left.";

    private readonly Thread _thread;

    internal CampMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x170];
        byte* sub = stackalloc byte[0xC8];
        bool wasOpen = false, fresh = false, panel = false, denAsked = false;
        int spokenCursor = -1, spokenSub = -1, subCommand = -1, denAnswer = -1, denSeen = -1;
        bool subEntering = false;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x170))
                {
                    wasOpen = false;
                    spokenCursor = -1;
                    if (panel) { MenuPanel.Clear(this); panel = false; }   // the camp closed: its rows go
                    // the camp closed straight from the Den question on Yes: the way to the Den
                    if (denAsked && denAnswer == 0 && Looks.Take("den.go")) Speech.SayAsync(Describe.DescWords.Say(DenGoLook));
                    denAsked = false;
                    continue;
                }
                if (!wasOpen) { wasOpen = true; fresh = true; }

                // the rows belong to the command LIST only: a command's own screen, the Den question, a list not taking input - withdrawn
                bool listInput = *(int*)w == StateList && *(int*)(w + 0x04) == ListInput;
                if (!listInput && panel) { MenuPanel.Clear(this); panel = false; }
                if (*(int*)w == StateCommand)
                {
                    spokenCursor = -1;              // a command's screen: re-announce on return
                    int command = *(short*)(w + 0x0A);
                    if (command != subCommand) { subCommand = command; spokenSub = -1; subEntering = true; }
                    if (command == CommandSystem) PollSystem(work, *(int*)(w + 0x04), sub, ref spokenSub, ref subEntering);
                    continue;
                }
                subCommand = -1;

                if (*(int*)w == StateList && *(int*)(w + 0x04) == DenQuestionState)
                {
                    PollDenQuestion(work, w, ref denAnswer, ref denSeen);
                    spokenCursor = -1;              // back on the list after a No: the row is said again
                    denAsked = true;
                    continue;
                }
                // out of the question, the camp still up: Back and No go straight to the list's input (3, 2), Yes to (3, 5) - each
                // seen at the first poll after the question, four Backs and a No (review 30's probe, 2026-12-06)
                if (denAsked && denAnswer == 0 && *(int*)w == StateList && *(int*)(w + 0x04) == DenLeaving && Looks.Take("den.go"))
                    Speech.SayAsync(Describe.DescWords.Say(DenGoLook));
                denAsked = false;
                denAnswer = denSeen = -1;

                if (*(int*)w != StateList || *(int*)(w + 0x04) != ListInput)
                {
                    spokenCursor = -1;
                    continue;
                }

                int cursor = *(int*)(w + 0x34);
                int count = *(int*)(w + 0x168);
                if (count <= 0 || count > 10 || (uint)cursor >= (uint)count)
                {
                    if (panel) { MenuPanel.Clear(this); panel = false; }   // a list that does not read right keeps no old rows (review 29)
                    continue;
                }
                if (cursor == spokenCursor) continue;
                if (spokenCursor == -1) PartyMaxHp.AskAll();   // the list has come up: the screens under it say HP and SP out of their maximum
                spokenCursor = cursor;

                int id = *(int*)(w + 0x140 + cursor * 4);
                string row = Commands.TryGetValue(id, out var c)
                    ? (c.Help.Length > 0 ? $"{Name(id, c.Name)}, {ModWords.Of(cursor + 1, count)}. {ScreenWords.Get($"camp.help.{id}", c.Help)}" : $"{Name(id, c.Name)}, {ModWords.Of(cursor + 1, count)}")
                    : $"{ModWords.Of(cursor + 1, count)}";
                if (!Commands.ContainsKey(id)) LogDebug($"[Camp] unknown command id {id} at row {cursor}");
                if (id == CommandDen && DenRowExtra() is { Length: > 0 } medals) row += "." + medals;
                // I J K L (Haru, 2026-12-06: "in the main camp menu, we want to say the item, then its number x of y, in the second row your money")
                string name = Commands.TryGetValue(id, out var cmd) ? Name(id, cmd.Name) : ModWords.Get("camp.command", "Command"), place = $"{ModWords.Of(cursor + 1, count)}";
                var rows = new List<Battle.PanelCursor.Row> { new($"{name}, {place}.", new[] { name, place }) };
                if (MoneyText() is { } yen) rows.Add(new(yen + ".", new[] { yen }));
                if (id == CommandDen && DenRowExtra().Trim() is { Length: > 0 } medalRow) rows.Add(new(medalRow, new[] { medalRow.TrimEnd('.') }));   // the Den row draws them
                MenuPanel.Set(this, $"camp.main.{cursor}", rows);
                panel = true;

                if (fresh)
                {
                    fresh = false;
                    string intro = ModWords.Get("camp.menu", "Camp menu.");
                    if (MoneyText() is { } money) intro += $" {money}.";
                    Speech.SayAsync(KeyHelp.WithKeys(Looks.After($"{intro} {row}", "camp.main", Look), "camp"));   // its keys last (KeyHelp)
                }
                else Speech.SayAsync(row);
            }
            catch (Exception ex)
            {
                LogError($"[Camp] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The money the camp shows: "113,960 yen" (the save block's u32), or null when it does not read right.</summary>
    private static string? MoneyText()
    {
        uint money = 0;
        return TryReadRaw(BaseAddress + MoneyAddress, &money, 4) && money <= 99_999_999
            ? $"{ModWords.Number(money)} {ScreenWords.Yen}" : null;
    }

    /// <summary>"Go to Thieves Den? Yes" once, then the answer on each move. Only on the Den's row (the camp's other uses of
    /// list state 4 run with state 6, a command's own screen).</summary>
    private static void PollDenQuestion(nint work, byte* w, ref int spoken, ref int seen)
    {
        int cursor = *(int*)(w + 0x34), count = *(int*)(w + 0x168);
        if (count <= 0 || count > 10 || (uint)cursor >= (uint)count || *(int*)(w + 0x140 + cursor * 4) != CommandDen) return;
        int answer = 0;
        if (!TryReadRaw(work + DenAnswer, &answer, 4) || answer is not (0 or 1)) return;
        // a value counts once it reads the same on two polls running: the box may open on the answer left from last time
        // for the frame before the game resets it (ReturnTitlePrompt's rule)
        int now = answer;
        bool stable = now == seen;
        seen = now;
        if (!stable || now == spoken) return;
        string word = now == 0 ? ScreenWords.Get("camp.yes", "Yes") : ScreenWords.Get("camp.no", "No");
        Speech.SayAsync(spoken == -1 ? $"{ScreenWords.Get("camp.den.question", DenQuestion)} {word}" : word);
        spoken = now;
    }

    /// <summary>System's row list. Leaving input (Story, Config, Load… open) forgets the row, so
    /// coming back re-announces it; "System." and its look lead only on the way in.</summary>
    private void PollSystem(nint work, int listState, byte* s, ref int spokenSub, ref bool entering)
    {
        if (listState != SystemInput) { spokenSub = -1; return; }
        if (!TryReadRaw(work + SystemBlock, s, 0xC8)) return;

        int cursor = *(short*)(s + 0x38);
        int count = *(short*)(s + 0xC4);
        if (cursor == spokenSub || count <= 0 || count > SystemRows.Length || (uint)cursor >= (uint)count) return;
        int id = *(short*)(s + 0xB8 + cursor * 2);
        if ((uint)id >= (uint)SystemRows.Length) return;
        spokenSub = cursor;

        var (name, help) = SystemRows[id];
        // in the game's language: Story off its own art (INIT_P5CAMP 786 / 789), the other rows the small System menu's words - its
        // ids are these less one (ScreenWords, RE §153; the review's live check, 2026-12-11: this list was still English)
        (name, help) = id == 0 ? (ScreenWords.Get("system.story.name", name), ScreenWords.Get("system.story.help", help))
                               : (ScreenWords.Get($"system.name.{id - 1}", name), ScreenWords.Get($"system.help.{id - 1}", help));
        string row = $"{name}, {ModWords.Of(cursor + 1, count)}. {help}";
        if (entering)
        {
            entering = false;
            row = KeyHelp.WithKeys(Looks.After($"{Name(8, "System")}. {row}", "camp.system", SystemLook), "camp.system");
        }
        Speech.SayAsync(row);
    }
}
