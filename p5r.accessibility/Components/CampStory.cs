using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → System → STORY: the list of chapter synopses ("Which synopsis do you want to read?").
/// Task <c>CMP_STORY_PROC</c>, FUN_140CE6800 → logic FUN_140CE8960 (RE_FINDINGS §43b):
///
///   work + 0x04  int  STATE   4 = taking input · 5/6 the viewer (TUTORIAL_MAIN) is open
///   work + 0x14  int  cursor  within the visible window (10 rows)
///   work + 0x18  int  scroll  → entry = cursor + scroll
///   work + 0x28  ptr  entries, 0xC each: short chapter id · u32 "read" flag (clear = drawn NEW)
///   work + 0x30  int  entry count
///
/// Titles: the game's own <c>ttrTitleName_STORY.ttd</c> (static 0x142959728, 0x40 stride),
/// looked up ONLY for ids in this list — the table holds every chapter, future ones included.
/// Opening an entry starts the tutorial viewer; <see cref="DialogueReader"/> + <see cref="TutorialText"/>
/// read its pages.
/// </summary>
internal unsafe class CampStory
{
    private const string TaskName = "CMP_STORY_PROC";
    private const int InputState = 4;
    private static readonly nint TitleTable = unchecked((nint)0x142959728L);

    /// <summary>The screen as it opens (a burst, 2026-12-06; Haru: "the other stuf in the camp menu"); the rows say their own NEW.</summary>
    private const string Look =
        "Joker's black silhouette leaps across the scene behind, tinted red, and a black panel slants in over it; STORY in huge black hand-cut letters " +
        "sits on a torn white band at the top left, TIPS & KEYWORDS beside it, the synopses are listed in white below, the chosen one " +
        "on a red slash, and a big grey top hat fills the bottom right.";

    private readonly Thread _thread;

    internal CampStory()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampStory" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x34];
        byte* e = stackalloc byte[0x0C];
        int spoken = -1;
        bool fresh = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x34)) { spoken = -1; fresh = true; continue; }
                if (*(int*)(w + 0x04) != InputState) { spoken = -1; continue; }

                int index = *(int*)(w + 0x14) + *(int*)(w + 0x18);
                int count = *(int*)(w + 0x30);
                nint entries = *(nint*)(w + 0x28);
                if (index == spoken || count <= 0 || count > 200 || (uint)index >= (uint)count || entries < 0x10000) continue;
                if (!TryReadRaw(entries + index * 0x0C, e, 0x0C)) continue;

                int id = *(short*)e;
                string? title = FtdTable.Text(TitleTable, (uint)id, 0x40);
                if (title is null) continue;
                spoken = index;

                bool isNew = GameFlags.IsSet(*(uint*)(e + 4)) == false;
                string row = $"{(isNew ? "New, " : "")}{title}, {ModWords.Of(index + 1, count)}";
                if (fresh)
                {
                    fresh = false;
                    row = Looks.After($"{ModWords.Get("camp.story.question", "Story. Which synopsis do you want to read?")} {row}", "camp.story", Look);
                }
                Speech.SayAsync(row);
            }
            catch (Exception ex)
            {
                LogError($"[Story] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
