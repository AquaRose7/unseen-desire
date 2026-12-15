using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The THIEVES GUILD network question at every boot ("Do you want to connect?"). Task
/// <c>GAME_SEQUENCE_NEWTORK</c> (the developers' spelling), update function FUN_141379E30,
/// every field taken from its decompilation and confirmed live 2026-09-25 (RE_FINDINGS §42a):
///
///   work + 0x04  ushort STATE   2 = the question ("NetworkStateCofirm" layout), 3 = answered;
///                               Yes: 4/5 connecting → 6 → 7 → **8 = "you have chosen to connect"**
///                               No (or a failed connection): 10 → **11 = "…not to connect"**
///                               ("NetworkCheckNext" layout)
///   work + 0x06  short  cursor  0 = Yes, 1 = No — stepped by a driven Up/Down (PadDriver)
///   work + 0x10  byte   fade flags  } input is taken only when (+0x10 &amp; 0xB) == 0 and
///   work + 0x2C  byte   fade flags  }   (+0x2C &amp; 3) == 0 — the READY gate
///
/// ⚠ The screen is artwork (the words are not in memory), so the sentences are authored,
/// copied off the screen exactly. A FAILED connection also lands in state 11, with unknown text,
/// so state 11 is spoken only after the answer No.
/// </summary>
internal unsafe class NetworkPrompt
{
    private const string TaskName = "GAME_SEQUENCE_NEWTORK";
    private const int StateQuestion = 2, StateConnectedNotice = 8, StateDeclinedNotice = 11;

    private const string Question =
        "Thieves Guild. You can use a variety of features by connecting to the network. Do you want to connect?";
    private const string Connected =
        "You have chosen to connect to the network. You can change this option at any time in the Config menu.";
    private const string Declined =
        "You have chosen not to connect to the network. You can change this option at any time in the Config menu.";

    private readonly Thread _thread;

    internal NetworkPrompt()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.NetworkPrompt" };
        _thread.Start();
    }

    // the words in the game's language, read off its own picture (ScreenWords, RE §153); English the copy below
    private static string Answer(int cursor) => cursor == 0 ? ScreenWords.Get("network.yes", "Yes") : ScreenWords.Get("network.no", "No");

    private void Poll()
    {
        byte* w = stackalloc byte[0x30];
        int spokenState = -1, spokenCursor = -1, loggedState = -1;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x30))
                {
                    spokenState = spokenCursor = loggedState = -1;
                    continue;
                }

                int state = *(ushort*)(w + 0x04);
                int cursor = *(short*)(w + 0x06);
                bool ready = (w[0x10] & 0xB) == 0 && (w[0x2C] & 3) == 0;

                if (state != loggedState)
                {
                    loggedState = state;
                    LogDebug($"[Network] state -> {state} (cursor {cursor})");
                }
                if (!ready) continue;

                if (state == StateQuestion)
                {
                    // The question CUTS the photosensitivity warning (BootScreens) that is still being read
                    // when it appears (Haru, 2026-10-19: "when it appear to cut its text"); moving the cursor
                    // interrupts as usual.
                    if (spokenState != state) Speech.SayAsync($"{ScreenWords.Get("network.question", Question)} {Answer(cursor)}");
                    else if (cursor != spokenCursor) Speech.SayAsync(Answer(cursor));
                    spokenState = state;
                    spokenCursor = cursor;
                }
                else if (state == StateConnectedNotice && spokenState != state)
                {
                    Speech.SayAsync(ScreenWords.Get("network.connected", Connected));                 // Yes, and the connection worked (6 -> 7 -> 8)
                    spokenState = state;
                }
                else if (state == StateDeclinedNotice && spokenState != state && cursor == 1)
                {
                    // State 11 is also where a FAILED connection lands (state 6 -> 10); only
                    // the answer "No" is known to show this text, so only then is it spoken.
                    Speech.SayAsync(ScreenWords.Get("network.declined", Declined));
                    spokenState = state;
                }
            }
            catch (Exception ex)
            {
                LogError($"[Network] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
