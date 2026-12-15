using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The Palace's SECURITY LEVEL, said when the Third Eye shows it (Haru, 2026-10-19: "when you use the third eye in palaces the
/// … security level appear on screen but we don't read it yet, the % number"): "Security level 25 percent." The value is
/// <see cref="GameCounters.SecurityLevel"/>; it is said once per Third Eye press, the moment the gauge is VISIBLE — the test
/// FLD_ALERT_GET_VISIBLE's code makes (FUN_1411660C0): the gauge object *(*(0x14286C1D0) + 0x48), its + 0x08 bit 0 set or its
/// + 0x44 float above 0 (RE_FINDINGS §75).
/// </summary>
internal sealed unsafe class SecurityLevel
{
    private static readonly nint GaugeOwner = unchecked((nint)0x14286C1D0L);
    private const long ShowWindowMs = 1500;   // after the press: said when the gauge shows within this time, else nothing

    private bool _held;
    private long _pressedAt;

    internal SecurityLevel()
    {
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.SecurityLevel" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(50);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Security] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        bool held = Field.ThirdEyeHeld() && Field.TryGetCurrent(out int major, out _, out _) && Field.IsMetaverse(major)
                    && Field.JokerCanMove() && !BattleState.InBattle;
        if (held && !_held) _pressedAt = Environment.TickCount64;
        _held = held;
        if (_pressedAt == 0) return;
        if (!held || Environment.TickCount64 - _pressedAt > ShowWindowMs) { _pressedAt = 0; return; }
        if (!GaugeVisible()) return;
        _pressedAt = 0;
        if (GameCounters.SecurityLevel() is int level)
        {
            Speech.SayAsync(ModWords.Fill("nav.security", "{s1} {s2} percent.", ("s1", ScreenWords.Get("dungeon.security", "Security level")), ("s2", level)));   // the game's own name (its tutorial DUNGEON 13)
            LogDebug($"[Security] {level} percent");
        }
    }

    private static bool GaugeVisible()
    {
        nint owner = 0, gauge = 0;
        byte flags = 0;
        float alpha = 0;
        return TryReadRaw(GaugeOwner, &owner, 8) && owner >= 0x10000 && TryReadRaw(owner + 0x48, &gauge, 8) && gauge >= 0x10000
               && TryReadRaw(gauge + 0x08, &flags, 1) && TryReadRaw(gauge + 0x44, &alpha, 4)
               && ((flags & 1) != 0 || alpha > 0f);
    }
}
