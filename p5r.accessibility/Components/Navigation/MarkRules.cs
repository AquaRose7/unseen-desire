namespace p5r.accessibility.Components.Navigation;

/// <summary>Which listed thing a minimap mark belongs to (pure; database\tools\modtests). The Sealed Door mark (type 12) over the
/// escape's Iron Bars (152_2) seals ONE thing: the nearest interactable within the reach — the first rule (anything within 3 m)
/// put ", sealed" on a chest or a Shadow standing near and dropped the mark's own row for it (review, 2026-10-27).</summary>
internal static class MarkRules
{
    /// <summary>The index of the nearest ELIGIBLE candidate within <paramref name="reach"/> (cm, flat) of the mark, or -1.</summary>
    internal static int Owner((float X, float Z) mark, IReadOnlyList<(float X, float Z, bool Eligible)> candidates, float reach)
    {
        int best = -1;
        float bestD = reach * reach;
        for (int i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (!c.Eligible) continue;
            float d = (c.X - mark.X) * (c.X - mark.X) + (c.Z - mark.Z) * (c.Z - mark.Z);
            if (d <= bestD) (best, bestD) = (i, d);
        }
        return best;
    }

    /// <summary>What the mark seals: its <see cref="Owner"/> and every eligible thing of the owner's name within the reach — one
    /// thing hit twice (the prison's bars: two "Iron Bars" rows at one gate, live 2026-10-27).</summary>
    internal static bool[] Sealed((float X, float Z) mark, IReadOnlyList<(float X, float Z, bool Eligible, string Name)> candidates, float reach)
    {
        var sealedBy = new bool[candidates.Count];
        int owner = Owner(mark, candidates.Select(c => (c.X, c.Z, c.Eligible)).ToList(), reach);
        if (owner < 0) return sealedBy;
        for (int i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            sealedBy[i] = c.Eligible && c.Name == candidates[owner].Name
                          && (c.X - mark.X) * (c.X - mark.X) + (c.Z - mark.Z) * (c.Z - mark.Z) <= reach * reach;
        }
        return sealedBy;
    }
}
