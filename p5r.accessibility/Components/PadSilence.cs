using p5r.accessibility.Input;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// CONTROLLER BUTTONS STOP SPEECH (a player's ask, as P3R Access does it; Haru, 2026-11-27: a mod menu setting, default off). While it is on, every
/// button newly pressed on the pad - the game's real buttons as the mod's XInput hook keeps them (<see cref="InputBlock.PadButtons"/>, the triggers
/// are not buttons there, so the LT / RT chords keep working) - stops what was being read: <see cref="Speech.SilenceBefore"/> cuts only what was said
/// before the press, so the line the press itself brings up (a menu's next row) is still read.
/// </summary>
internal sealed class PadSilence
{
    internal const string EnabledKey = "pad_stops_speech";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.PadStopsSpeech);

    // the press's own moment is the hook's (InputBlock.PadPressedAt: when the game first read it); a line queued after it answers the press. Without
    // one (no read seen in the last second) the poll's time less this: a poll noticed it up to 15 ms late (a 50 ms late poll dropped the press's own
    // answer under the old fixed lead: review, 2026-11-28)
    private const long PressLeadMs = 30, PressSeenMs = 1000;

    internal PadSilence()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PadSilence" }.Start();
    }

    private void Poll()
    {
        ushort held = 0;
        while (true)
        {
            Thread.Sleep(15);
            try
            {
                ushort now = InputBlock.PadButtons;
                ushort pressed = (ushort)(now & ~held);
                held = now;
                if (pressed == 0 || !Enabled || !GameHasFocus()) continue;
                long tick = Environment.TickCount64, at = InputBlock.PadPressedAt;
                Speech.SilenceBefore(at > 0 && tick - at < PressSeenMs ? at : tick - PressLeadMs);
                LogDebug($"[PadSilence] button 0x{pressed:X4}: the speech before it stopped");
            }
            catch (Exception ex)
            {
                LogError($"[PadSilence] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
