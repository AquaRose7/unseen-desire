using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The <c>notifyWindow</c> dialog — the framed box the save-data sequencer (and the New Game+
/// carry-over check) uses for its questions and notices: the VOICE LANGUAGE choice after New
/// Game ("English or Japanese voices"), its follow-up notice, "Checking for save data...",
/// "Receive bonuses?", the New Game+ carry-over pages… All of them are messages of
/// <c>game/save_data_message.bmd</c>, so the TEXT is the game's own; only the two option
/// captions of the language choice are artwork.
///
/// Layout from the task function FUN_141381010, the opener FUN_15270C3D0 and the text setter
/// FUN_15273BED0 (RE_FINDINGS §42b), confirmed live 2026-09-25:
///
///   work + 0x000  int  STATE   4 open → 5 fade → 7/8 text → **9 = taking input** → 10/11 → 12/13 close
///   work + 0x1C8  int  MODE    1..2 notice (confirm closes) · 3 two-choice · 4 language choice
///   work + 0x1CC  int  result  1 = top option, 2 = bottom (the caller reads it)
///   work + 0x1DC  int  CURSOR  1 = TOP option, 0 = bottom (set to 1 on open; Up/Down flip it)
///   work + 0x2D0  int  type    the opener's parameter block, copied verbatim:
///                              type ≥ 2 → slot +0x2D4, message +0x2D8
///                              type 0/1 → slot +0x2D8, message +0x2DC
///
/// ⚠ Mode 3's captions are assumed "Yes" (top) / "No": the sequencer treats result 1 as the
/// accepting answer, but no mode-3 box has been seen on screen yet.
/// </summary>
internal unsafe class NotifyWindow
{
    private const string TaskName = "notifyWindow";
    private const int InputState = 9;
    private const int ModeChoice = 3, ModeLanguage = 4;

    private readonly Thread _thread;

    internal NotifyWindow()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.NotifyWindow" };
        _thread.Start();
    }

    private static string Option(int mode, int cursor) => mode switch
    {
        // the captions in the game's language: the exe's own pair for it (ANGLAIS / JAPONAIS ... at file 0x18FF2E0; RE §153)
        ModeLanguage => cursor != 0 ? ScreenWords.Get("voice.english", "English") : ScreenWords.Get("voice.japanese", "Japanese"),
        ModeChoice => cursor != 0 ? ScreenWords.Get("camp.yes", "Yes") : ScreenWords.Get("camp.no", "No"),   // the game's Yes / No words
        _ => "",
    };

    private void Poll()
    {
        byte* w = stackalloc byte[0x300];
        (nint work, int slot, int message) spoken = default;
        int spokenCursor = -1;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x300) || *(int*)w != InputState)
                {
                    spoken = default;
                    spokenCursor = -1;
                    continue;
                }

                int mode = *(int*)(w + 0x1C8);
                int cursor = *(int*)(w + 0x1DC);
                int type = *(int*)(w + 0x2D0);
                int slot = type >= 2 ? *(int*)(w + 0x2D4) : *(int*)(w + 0x2D8);
                int message = type >= 2 ? *(int*)(w + 0x2D8) : *(int*)(w + 0x2DC);

                if (spoken != (work, slot, message))
                {
                    string? text = MessagePanel.ReadMessage(slot, message);
                    if (text is null) continue;             // retry next poll; stay silent

                    spoken = (work, slot, message);
                    spokenCursor = cursor;
                    string option = Option(mode, cursor);
                    LogDebug($"[Notify] mode {mode} type {type} slot {slot} message {message}");
                    Speech.SayAsync(option.Length > 0 ? $"{text} {option}" : text);
                }
                else if (cursor != spokenCursor && Option(mode, cursor) is { Length: > 0 } option)
                {
                    spokenCursor = cursor;
                    Speech.SayAsync(option);
                }
            }
            catch (Exception ex)
            {
                LogError($"[Notify] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
