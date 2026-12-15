namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE DRAWBRIDGES (Kamoshida's Underground Prison: model M052_003, its layout named m052_003_bridge; RE §107) - pure. A list row with no
/// walking route that a lowered drawbridge would give one says why, ", the drawbridge is up", and Backspace / P "No route to ...: the
/// drawbridge is up." (Haru, 2026-12-15, after a player's "no walking route" to Underground Prison 2F: from April 17 until the Palace is done the
/// game raises the prison's east bridge at every load, FINI_152_001 BRIDGE_SET, and its one Pull Jaw stands on the far side - the way is closed by
/// the story, and the row now says what closes it). The poses, from the switch script FSCR0152_001_020: lowering plays 0 -> 1 -> 2, raising
/// 2 -> 3 -> 0; up = 0 and 3, down = -1 (as laid out), 1 and 2.
/// </summary>
internal static class Drawbridges
{
    internal const int ModelMajor = 52, ModelMinor = 3;
    internal const int DownPose = 2;

    internal static bool IsDrawbridge(int modelMajor, int modelMinor) => modelMajor == ModelMajor && modelMinor == ModelMinor;

    internal static bool IsUp(int anim) => anim is 0 or 3;

    /// <summary>The field's drawbridges that are up now: its moving models (res id, model) and their live animations.</summary>
    internal static List<int> Raised(IEnumerable<(int Res, int ModelMajor, int ModelMinor)> models, IReadOnlyDictionary<int, int> anims)
        => models.Where(m => IsDrawbridge(m.ModelMajor, m.ModelMinor) && anims.TryGetValue(m.Res, out int anim) && IsUp(anim)).Select(m => m.Res).ToList();

    /// <summary>The live animations with those drawbridges down: the walk map a route is tried on, to say why there is none.</summary>
    internal static Dictionary<int, int> Lowered(IReadOnlyDictionary<int, int> anims, IEnumerable<int> raised)
    {
        var down = new Dictionary<int, int>(anims);
        foreach (int res in raised) down[res] = DownPose;
        return down;
    }
}
