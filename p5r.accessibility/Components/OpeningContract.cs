using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The OPENING CONTRACT after New Game — "This story is a work of fiction." … "I agree." /
/// "I do not agree." … "You are the Trickster…". A second task named <c>TITLE_DRAW</c> runs it,
/// with its own update function FUN_1413713B0 (RE_FINDINGS §42c); the real title screen's task
/// has FUN_14138E3C0 and is <see cref="TitleMenu"/>'s. Fields from FUN_1413713B0, its page
/// input FUN_141372D40 and choice input FUN_141372AA0, confirmed live 2026-09-25:
///
///   work + 0x00  ushort flags   bit 1 = animating (the choice takes no input while set)
///   work + 0x02  ushort STATE   16 = a page waiting for confirm · 18 = the agree / disagree choice
///   work + 0x1C  short  choice  0 = "I agree.", 1 = "I do not agree."
///   work + 0x20  int    PAGE    0..6 the agreeing path; "I do not agree." jumps to 7, and after
///                               page 10 the game goes back to the title screen
///
/// ⚠ Every page is ARTWORK (title_fiction.pak), so the sentences are authored — copied off the
/// screen exactly, both paths walked with PadDriver.
/// </summary>
internal unsafe class OpeningContract
{
    private const string TaskName = "TITLE_DRAW";
    private const int ContractFunction = 0x13713B0;
    private const int StatePage = 16, StateChoice = 18;

    private static readonly string?[] Pages =
    {
        "This story is a work of fiction.",
        "Similarities between characters or events to persons living or dead in your world are purely coincidental.",
        "Only those who have agreed to the above have the privilege of partaking in this game.",
        "...The contract has been sealed.",
        "The world is not as it should be. It's filled with distortion, and \"ruin\" can no longer be avoided.",
        "Those who oppose fate and desire change... From time to time, they were referred to as Tricksters.",
        "You are the Trickster... Now is the time to rise against the abyss of distortion.",
        // "I do not agree." — then the game returns to the title screen.
        "...I see.",
        "Everything that happens from here on in is real... Is that your cognition of this?",
        "...Then unfortunately, I cannot allow you to partake of this game.",
        "I must ask that you leave...",
    };

    private readonly Thread _thread;

    internal OpeningContract()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.OpeningContract" };
        _thread.Start();
    }

    // the words in the game's language, read off its own pages (ScreenWords "contract.N", RE §153); English the copies here
    private static string Choice(int cursor) => cursor == 0 ? ScreenWords.Get("contract.agree", "I agree.") : ScreenWords.Get("contract.disagree", "I do not agree.");

    private void Poll()
    {
        byte* w = stackalloc byte[0x24];
        int spokenPage = -1, spokenChoice = -1;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, ContractFunction));
                if (work == 0 || !TryReadRaw(work, w, 0x24)) { spokenPage = spokenChoice = -1; continue; }

                int state = *(ushort*)(w + 0x02);
                int page = *(int*)(w + 0x20);

                if (state == StatePage)
                {
                    spokenChoice = -1;
                    if (page == spokenPage) continue;
                    spokenPage = page;
                    string? text = (uint)page < (uint)Pages.Length && Pages[page] is { } english ? ScreenWords.Get($"contract.{page}", english) : null;
                    if (text is null) { LogDebug($"[Contract] page {page} has no authored text"); continue; }
                    // Igor's voiced pages: the dialogue reader's switch rules them too (Haru, 2026-10-19: read in voice mode)
                    if (DialogueReader.ReaderOn) Speech.SayAsync(text);
                    else Speech.RecordForBraille(text);
                }
                else if (state == StateChoice && (*(ushort*)w & 2) == 0)
                {
                    int choice = *(short*)(w + 0x1C);
                    if (choice == spokenChoice) continue;
                    spokenChoice = choice;
                    Speech.SayAsync(Choice(choice));
                }
            }
            catch (Exception ex)
            {
                LogError($"[Contract] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
