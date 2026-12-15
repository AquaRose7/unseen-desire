using System.Numerics;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// MADARAME'S "SAYURI" PUZZLE (153_8, the twisted labyrinth): sixteen easels, each the same model (53_82) showing one of four
/// versions of the painting by the animation it plays (+ 0xA8 of the laid-out model, <see cref="LayoutModels"/>). The model's
/// animation block (M053_082.GMD, chunk 0x100FD) moves the texture f053_sayuri_gimic02's UV: 0 none, 1 right, 2 down, 3 both — its
/// four quarters: red robe, plum branch, a lock of hair over the robe · the branch gone · the robe blue · the lock gone. Checked
/// live 2026-11-05: the easel at the first stage that plays 2 drew the blue robe. The game's script counts one easel per stage as
/// the real one (FHIT_153_008: PICTURE_BROKEN_01..03; the three easels that play 0).
/// Haru, 2026-11-05: "write a description for all of them … that hint for the real but not just give the answer": at a painting's
/// prompt its description is said, the same three things in the same order on every one, and no word of real or fake — the player
/// compares them, as the eye does.
/// </summary>
internal sealed class SayuriPaintings
{
    private const int Major = 153, Minor = 8, EaselMajor = 53, EaselMinor = 82;
    private const float Near = 250f, NearHeight = 200f;           // the easel he stands at (the prompt's own trigger is ~1 m)
    private static readonly (int, int) SayuriPrompt = (1, 56);    // FLDCHECKNAME 56, the panel at every easel ("[Check] kind 1 id 56 = 'Sayuri'")

    // each version whole (the same moon and clouds behind her in all four), marked for desc_lines.py, said in the game's language
    private static readonly string[] Versions =
    {
        Describe.DescWords.En("Painting: a woman in a red robe, a blossoming plum branch across the top, a long lock of her hair falling over the robe. Pale yellow moon behind her, purple clouds below."),
        Describe.DescWords.En("Painting: a woman in a red robe, bare sky across the top with no branch, a long lock of her hair falling over the robe. Pale yellow moon behind her, purple clouds below."),
        Describe.DescWords.En("Painting: a woman in a blue robe, a blossoming plum branch across the top, a long lock of her hair falling over the robe. Pale yellow moon behind her, purple clouds below."),
        Describe.DescWords.En("Painting: a woman in a red robe, a blossoming plum branch across the top, her hair drawn back, ending at her neck. Pale yellow moon behind her, purple clouds below."),
    };

    private readonly Thread _thread;

    internal SayuriPaintings()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.SayuriPaintings" };
        _thread.Start();
    }

    private void Poll()
    {
        nint said = 0;                                   // the easel described for the prompt up now
        var laid = new List<LayoutModels.Laid>();
        var place = new Vector3[1];
        while (true)
        {
            Thread.Sleep(100);
            try
            {
                if (!GameHasFocus()) continue;
                // only at the painting's OWN prompt (check kind 1, name id 56 "Sayuri"): a Climb or a Jump beside an easel said the painting too
                // (Haru, 2026-11-05: "when I … go to another prompt like jump, climb etc it'll say the description as well")
                if (CheckPrompt.Current != SayuriPrompt) { said = 0; continue; }
                if (!Field.TryGetCurrent(out int major, out int minor, out _) || major != Major || minor != Minor
                    || !Field.TryGetDungeonPosition(out float x, out float y, out float z) || !LayoutModels.TryGet(laid)) continue;
                nint best = 0;
                int anim = -1;
                float bestD = Near * Near;
                foreach (var m in laid)
                {
                    if (m.Major != EaselMajor || m.Minor != EaselMinor || LayoutModels.ReadNodes(m.At, place) < 1) continue;
                    float dx = place[0].X - x, dz = place[0].Z - z, d = dx * dx + dz * dz;
                    if (d < bestD && Math.Abs(place[0].Y - y) < NearHeight) (best, anim, bestD) = (m.At, m.Anim, d);
                }
                // once per easel while its prompt stays up: stepping to the next easel says the next painting
                if (best == 0 || best == said || (uint)anim >= (uint)Versions.Length) continue;
                said = best;
                Speech.SayEventAsync(Describe.DescWords.Say(Versions[anim]));           // after the prompt's own "Examine, Sayuri"
                LogDebug($"[Sayuri] easel {best:X} plays {anim}");
            }
            catch (Exception ex)
            {
                LogError($"[Sayuri] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
