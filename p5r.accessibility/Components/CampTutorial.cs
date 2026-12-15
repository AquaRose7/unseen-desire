using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → System → TUTORIAL: tabs (LB / RB) of tutorial titles — "Which tutorial do you want to
/// view?". Task <c>CMP_TUTORIAL_PROC</c>, FUN_140CF99D0 (logic behind a jump table at
/// FUN_140CFFE60, draw FUN_140CF9F60); fields found by driven presses (RE_FINDINGS §43b):
///
///   work + 0x08  int  STATE   4 = taking input · 6 = the viewer (TUTORIAL_MAIN) is open
///   work + 0x20  int  cursor  within the visible window
///   work + 0x24  int  scroll  → entry = cursor + scroll (checked 14 rows down: "Begging for Life")
///   work + 0x28  int  TAB
///   work + 0x38  ptr[tab]     the tab's list: {short category, short entry} per row
///   work + 0x60  int[tab]     the tab's row count
///
/// Titles are the game's <c>ttrTitleName_*</c> tables (<see cref="TutorialText"/>). The tab NAME is
/// the artwork caption for the category of its rows (Battle, Dungeon, Daily Life, Velvet Room,
/// System; Thieves Den when it exists), so a tab added later still reads right.
/// </summary>
internal unsafe class CampTutorial
{
    private const string TaskName = "CMP_TUTORIAL_PROC";
    private const int InputState = 4;
    private const int MaxTabs = 8;
    private const int Empty = -2;   // the "row" of an empty tab, for what was said

    private static readonly string[] CategoryTab =
        { "Battle", "Velvet Room", "Daily Life", "Dungeon", "System", "Story", "Thieves Den" };

    /// <summary>The screen as it opens (a burst, 2026-12-06; Haru: "the other stuf in the camp menu"); the tabs' keys are not named (they
    /// follow the device; F2 says them).</summary>
    private const string Look =
        "Joker's black silhouette leaps across the scene behind, tinted red, and a black panel slants in between white stripes; the tabs run across " +
        "the top on a black band, Battle, Dungeon, Daily Life, Velvet Room and System, the open one red, and the tutorials are listed in " +
        "white down a slight slant, each with a white dot, the chosen one on a red slash.";

    private readonly Thread _thread;

    internal CampTutorial()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampTutorial" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x80];
        short* pair = stackalloc short[2];
        (int tab, int index) spoken = (-1, -1);
        int emptySeen = -1;
        bool fresh = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x80)) { spoken = (-1, -1); emptySeen = -1; fresh = true; continue; }
                if (*(int*)(w + 0x08) != InputState) { spoken = (-1, -1); emptySeen = -1; continue; }

                int tab = *(int*)(w + 0x28);
                if ((uint)tab >= MaxTabs || tab * 8 + 0x38 + 8 > 0x80) continue;
                int index = *(int*)(w + 0x20) + *(int*)(w + 0x24);
                int count = *(int*)(w + 0x60 + tab * 4);
                nint list = *(nint*)(w + 0x38 + tab * 8);
                // an EMPTY tab draws "There are no tutorials available." (the casino's small camp menu, 2026-10-19: it said nothing);
                // its name is the art of its rows' category, so an empty one goes unnamed. Said once two polls agree.
                if (count == 0)
                {
                    if ((tab, Empty) == spoken) continue;
                    if (emptySeen != tab) { emptySeen = tab; continue; }
                    string none = ScreenWords.Get("camp.tutorial.none", "There are no tutorials available.");   // the exe's own line per language
                    if (fresh) { fresh = false; none = Looks.After($"{ScreenWords.Get("system.name.0", "Tutorial")}. {ScreenWords.Get("camp.q.tutorial", "Which tutorial do you want to view?")} {none}", "camp.tutorial", Look); }
                    spoken = (tab, Empty);
                    Speech.SayAsync(none);
                    continue;
                }
                emptySeen = -1;
                if ((tab, index) == spoken || count <= 0 || count > 200 || (uint)index >= (uint)count || list < 0x10000) continue;
                if (!TryReadRaw(list + index * 4, pair, 4)) continue;

                int category = pair[0], entry = pair[1];
                string? title = TutorialText.Title(category, entry);
                if (title is null) continue;

                string row = $"{title}, {ModWords.Of(index + 1, count)}";
                if (tab != spoken.tab)
                {
                    // the tab in the game's language, off its own art (ScreenWords "tutorial.tab.N", RE §153)
                    string tabName = (uint)category < (uint)CategoryTab.Length ? ScreenWords.Get($"tutorial.tab.{category}", CategoryTab[category]) : ModWords.Fill("tut.tab_n", "Tab {s1}", ("s1", tab + 1));
                    row = $"{tabName}. {row}";
                }
                if (fresh)
                {
                    fresh = false;
                    row = Looks.After($"{ScreenWords.Get("system.name.0", "Tutorial")}. {ScreenWords.Get("camp.q.tutorial", "Which tutorial do you want to view?")} {row}", "camp.tutorial", Look);
                }
                spoken = (tab, index);
                Speech.SayAsync(row);
            }
            catch (Exception ex)
            {
                LogError($"[TutorialList] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
