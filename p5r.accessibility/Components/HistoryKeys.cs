using p5r.accessibility.Input;

namespace p5r.accessibility.Components;

/// <summary>
/// The SPEECH HISTORY keys (Haru, 2026-10-19: "we didn't made a speech history yet, so let's do it now"):
/// Ctrl + P repeats the last line, Ctrl + [ goes back to older lines, Ctrl + ] forward to newer ones (<see cref="Speech"/>
/// keeps the last 100 lines — everything the mod said, and in voice mode every dialogue line it did not read). Anywhere: in
/// the field, in a battle, with the map cursor open, running or not. They were Shift + P [ ] (P4G Access's layout) until
/// Haru, 2026-10-19: "shift move the dialog so it's messy" — Ctrl is the game's Third Eye, so in the field Ctrl + P also
/// opens it for that moment (Haru chose that over any guard). Without Ctrl, P [ ] stay the scanner's.
/// </summary>
internal sealed class HistoryKeys
{
    internal HistoryKeys()
    {
        foreach (bool battle in new[] { false, true })
        {
            Hotkeys.Register("repeat last line", Hotkeys.VkP, Speech.RepeatLast, battle: battle, mode: Hotkeys.KeyMode.Both, ctrl: true);
            Hotkeys.Register("older line", Hotkeys.VkLeftBracket, () => Speech.Step(-1), battle: battle, mode: Hotkeys.KeyMode.Both, ctrl: true);
            Hotkeys.Register("newer line", Hotkeys.VkRightBracket, () => Speech.Step(+1), battle: battle, mode: Hotkeys.KeyMode.Both, ctrl: true);
        }
    }
}
