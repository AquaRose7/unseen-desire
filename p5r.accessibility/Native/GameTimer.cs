using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// THE GAME'S COUNTDOWN — a real-time limit on screen (Okumura's fight: the goal "Win within the time limit", 28 minutes left at
/// its first turn, test of 2026-10-20). Read as the game's own builtins read it (RE_FINDINGS §87; C:\p5r_re\scripts\
/// timer_builtins.out): the task "timer(FLD)" (its node is also the global 0x142901FE0 the builtins use), its work:
///   + 4 flags: bit 0x2 shown (TIMER_GET_VISIBLE / TIMER_SET_VISIBLE), bit 0x4 paused (TIMER_GET_PAUSE);
///   + 8 the seconds left, a float (TIMER_GET_TIME: rounded up).
/// </summary>
internal static unsafe class GameTimer
{
    /// <summary>The whole seconds left on the SHOWN countdown, rounded up as the game's TIMER_GET_TIME; null with none shown.</summary>
    internal static int? SecondsLeft()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("timer(FLD)"));
        uint flags = 0;
        float left = 0;
        if (work == 0 || !TryReadRaw(work + 4, &flags, 4) || (flags & 2) == 0) return null;
        if (!TryReadRaw(work + 8, &left, 4) || !(left >= 0 && left < 360_000)) return null;
        return (int)MathF.Ceiling(left);
    }

    /// <summary>"26 minutes 49 seconds" · "1 minute" · "45 seconds".</summary>
    internal static string Words(int seconds)
    {
        int m = seconds / 60, s = seconds % 60;
        string Minutes(int n) => Components.ModWords.Plural("time.minute", n, "{n} minute", "{n} minutes").Replace("{n}", Components.ModWords.Number(n));   // lang: id (a slot)
        string Seconds(int n) => Components.ModWords.Plural("time.second", n, "{n} second", "{n} seconds").Replace("{n}", Components.ModWords.Number(n));   // lang: id (a slot)
        if (m == 0) return Seconds(s);
        return s == 0 ? Minutes(m) : $"{Minutes(m)} {Seconds(s)}";
    }
}
