using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A PEDESTAL'S LIGHT CHANGING in a row that spells a code (the Chamber of Guilt, 155_3; <see cref="DigitRows"/>): its laid-out model's animation (1 lighting,
/// 3 going dark - LayoutModels, a free read) is the moment the game SHOWS the change; said then: "Blue 2, off. Blue row: 1 0 1 1 1." Not the COUNT: the press
/// flips it before the game's first-time question, and "Not now" leaves it flipped with the light unchanged (Haru, 2026-11-14: "the mod says off/on when I
/// just press on it not when I change it"). Only within one field, once the row is dealt; the field's setup putting the lights in place is not a change.
/// </summary>
internal sealed class DigitRowWatch
{
    internal DigitRowWatch()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DigitRows" }.Start();
    }

    private static readonly List<LayoutModels.Laid> _laid = new();
    private static readonly object _readLock = new();

    /// <summary>The lights of a field's pedestals now: model id -> its animation (the laid-out list, one walk of it). Empty when it cannot be read.</summary>
    internal static Dictionary<int, int> Anims()
    {
        lock (_readLock)
        {
            var anims = new Dictionary<int, int>();
            if (!LayoutModels.TryGet(_laid)) return anims;
            foreach (var l in _laid) anims.TryAdd(l.ResId, l.Anim);
            return anims;
        }
    }

    /// <summary>A row's code as its lights read, in the code's order; null when one is not known.</summary>
    internal static string? CodeOf(IEnumerable<DigitRows.Row> row, IReadOnlyDictionary<int, int> anims)
        => DigitRows.Code(row.Where(r => r.Place > 0).OrderBy(r => r.Place)
            .Select(r => anims.TryGetValue(r.Model, out int a) ? DigitRows.Lit(a) : null).ToList());

    /// <summary>What the scanner says for this pedestal or check now (FieldNavigator.Label).</summary>
    internal static string Label(DigitRows.Row r, string gameName)
    {
        var anims = Anims();
        var row = FieldTargets.DigitRowTable().Where(x => x.Stem == r.Stem && x.Letter == r.Letter).ToList();
        bool? lit = anims.TryGetValue(r.Model, out int a) ? DigitRows.Lit(a) : null;
        return DigitRows.Label(r, DigitRows.IsDealt(GameFlags.Count(r.Count)), lit, CodeOf(row, anims), gameName);
    }

    /// <summary>The field's first moments: its setup puts the lights in place (and a model left from the field before goes): recorded, not said.</summary>
    private const long SettleMs = 2000;

    private static void Poll()
    {
        string? field = null;
        long fieldSince = 0;
        var last = new Dictionary<int, bool>();
        while (true)
        {
            Thread.Sleep(100);
            try
            {
                // A battle is leaving the field: the lights it brings back under the results are its setup, not a change ("Red 2, on.
                // Red row: 0 1 1 0 0." said twice after a battle in the Chamber of Guilt, Haru, 2026-12-01).
                if (BattleState.InBattle || !Field.TryGetCurrent(out int major, out int minor, out int div)) { field = null; continue; }
                string stem = $"F{major:D3}_{minor:D3}_{div:D2}";
                var rows = FieldTargets.DigitRowTable().Where(r => r.Stem == stem && r.Model >= 0 && r.Place > 0).ToList();
                if (rows.Count == 0) { field = null; continue; }
                if (stem != field) { field = stem; last.Clear(); fieldSince = Environment.TickCount64; }
                var anims = Anims();
                // The settling counts from when the pedestals are laid out, not from the field's id: they come back a moment later.
                if (!rows.Any(r => anims.ContainsKey(r.Model))) { last.Clear(); fieldSince = Environment.TickCount64; continue; }
                bool settled = Environment.TickCount64 - fieldSince >= SettleMs;
                foreach (var r in rows)
                {
                    if (!anims.TryGetValue(r.Model, out int anim) || DigitRows.Lit(anim) is not { } lit) continue;
                    bool known = last.TryGetValue(r.Model, out bool was);
                    last[r.Model] = lit;
                    if (!known || was == lit || !settled || !DigitRows.IsDealt(GameFlags.Count(r.Count))) continue;
                    string line = DigitRows.Change(r, lit, CodeOf(rows.Where(x => x.Letter == r.Letter), anims));
                    Speech.SayAsync(line);
                    Log($"[DigitRows] {DigitRows.Colour(r.Letter)} {r.Place} (model {r.Model}): animation {anim} - {line}");
                }
            }
            catch (Exception ex)
            {
                LogError($"[DigitRows] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
