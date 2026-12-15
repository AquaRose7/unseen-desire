using p5r.accessibility.Components.Describe;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// THE LIGHTING THE FIELD HAS LOADED - which of its ENV files (day / evening / night, clear / cloudy / rain / snow) the game shows now
/// (RE_FINDINGS §148; plan 2026-12-01-evening-weather.md). The field work keeps two lighting handles (FLD_SET_ANOTHER_ENV, FUN_14115EDF0):
/// + 0x290 the area's own, + 0x298 the "another" one, used while + 0x1E0 bit 26 or 37 is set or an event task at + 0x16F60 runs
/// (FUN_1411A74E0). A handle's first qword names the file (<see cref="PlaceVariants.FromHead"/>). The game builds the file's name in a
/// stack buffer and keeps no copy: the head is the one place the choice stays. Free reads, no text.
/// </summary>
internal static unsafe class FieldLight
{
    private const int OffEnv = 0x290, OffEnvAnother = 0x298, OffFlags = 0x1E0;

    /// <summary>The loaded lighting's variant; null when unreadable, or when a second lighting is loaded beside the first and the game
    /// may be showing either (the event task's test is not read: silence beats a wrong time of day).</summary>
    internal static EnvVariant? Now()
    {
        nint w = Field.Work();
        if (w == 0) return null;
        nint own = 0, another = 0;
        ulong flags = 0, head = 0;
        if (!TryReadRaw(w + OffEnv, &own, 8) || !TryReadRaw(w + OffEnvAnother, &another, 8) || !TryReadRaw(w + OffFlags, &flags, 8)) return null;
        nint pick = another == 0 ? own
                  : ((flags >> 37) & 1) != 0 || ((flags >> 26) & 1) != 0 ? another
                  : 0;
        return pick != 0 && TryReadRaw(pick, &head, 8) ? PlaceVariants.FromHead(head) : null;
    }
}
