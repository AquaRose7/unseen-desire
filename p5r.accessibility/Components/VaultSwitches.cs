using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// KANESHIRO'S VAULT SWITCHES (Haru, 2026-11-11: "there is button that open 2 ways but you choose what to open, we want the mod to say open
/// cinter open left when they open"; RE_FINDINGS §125). Two switch boxes in 154_5 (FSCR0154_005_120: D03_154_05_KINKO_04_MOVE and _05_MOVE,
/// "Press the right button" / "Press the left button", later "Press the button") each turn one ring — 3203 (model 154_54) and 1604
/// (154_55) — and then write the choice into COUNT[163]: bits 1 / 2 for 3203, 4 / 8 for 1604 (KINKO_ROTATE waits for the turn before
/// SET_COUNT). On a change of a ring's bits the ring's own facing (node 0, LayoutModels.TryReadFacing) says where its opening is now:
/// yaw 0 = on the line from the entrance to the middle — "center"; positive = west of it, on the left as you come in — "left"; negative
/// "right". Read live on Haru's game: the right button rests ring 3203 at 0, the left button at +20, COUNT 5 -> 6 (Haru: "the left open
/// left the right open cinter and no other way").
/// </summary>
internal sealed unsafe class VaultSwitches
{
    private const int FieldMajor = 154, FieldMinor = 5, ChoiceCount = 163;
    private const float CenterDeg = 10f;
    private static readonly (int Mask, int ResId, int Major, int Minor)[] Rings = { (0x3, 3203, 154, 54), (0xC, 1604, 154, 55) };

    private readonly List<LayoutModels.Laid> _laid = new();

    internal VaultSwitches()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.VaultSwitches" }.Start();
    }

    private void Poll()
    {
        int? last = null;   // COUNT[163] as last read in the field; null = not read yet in this visit (a change is news only after it)
        while (true)
        {
            Thread.Sleep(200);
            try
            {
                if (!Field.TryGetCurrent(out int major, out int minor, out _) || major != FieldMajor || minor != FieldMinor) { last = null; continue; }
                if (GameFlags.Count(ChoiceCount) is not int now) continue;
                if (last is not int was) { last = now; continue; }
                if (now == was) continue;
                last = now;
                foreach (var ring in Rings)
                {
                    if (((now ^ was) & ring.Mask) == 0 || (now & ring.Mask) == 0) continue;
                    if (Facing(ring.ResId, ring.Major, ring.Minor) is not float yaw) continue;
                    Speech.SayEventAsync(ModWords.Fill("vault.open", "Open: {s1}.", ("s1", Way(yaw))));
                    Log($"[VaultSwitches] COUNT 163 {was} -> {now}: ring {ring.ResId} rests at yaw {yaw:F0}");
                }
            }
            catch (Exception ex)
            {
                LogError($"[VaultSwitches] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The ring's yaw now (degrees, −180 … 180), or null when it is not loaded or cannot be read.</summary>
    private float? Facing(int resId, int modelMajor, int modelMinor)
    {
        if (!LayoutModels.TryGet(_laid)) return null;
        foreach (var l in _laid)
            if (l.ResId == resId && l.Major == modelMajor && l.Minor == modelMinor && LayoutModels.TryReadFacing(l.At, 0, out float yaw, out _))
                return yaw;
        return null;
    }

    /// <summary>Where a ring's opening is at <paramref name="yaw"/>: "center", "left" or "right".</summary>
    internal static string Way(float yaw)
    {
        float y = ((yaw % 360f) + 540f) % 360f - 180f;
        return MathF.Abs(y) < CenterDeg ? "center" : y > 0 ? "left" : "right";
    }
}
