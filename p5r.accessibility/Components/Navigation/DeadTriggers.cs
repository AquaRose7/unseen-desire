namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// REAL-WORLD TRIGGERS NO ARRIVAL REACHES (Haru, 2026-11-15: "for the room we want to remove the fake exit"), pure (modtests). Leblanc's attic
/// listed a second "Inside" (F003_002_01 hit 1, a prompted way down) whose trigger box lies on a strip a wall shuts off - nobody stands there, so the
/// game never offers it, and a walk to it stuck at the wall. Found from the game's own files, not by hand: every real-world field's arrival points
/// (FBN entrances), its trigger boxes and its through-exits, flooded over the walk map (tools\dead_triggers.py + walktest --dead-triggers) -
/// a box whose floor the walk map has but no arrival reaches is dead; a box with no floor at all in the map is not judged (the map may lack that
/// ground: a raised walkway, a narrow alley). navmesh\dead_triggers.txt: "F003_002_01 1" = the hit's file stem and index. Such a hit is listed
/// nowhere (FieldTargets.Load).
/// </summary>
internal static class DeadTriggers
{
    internal static HashSet<(string Stem, int Hit)> Parse(IEnumerable<string> lines)
    {
        var set = new HashSet<(string, int)>();
        foreach (string line in lines)
        {
            if (line.StartsWith('#')) continue;
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length >= 2 && int.TryParse(p[1], out int hit)) set.Add((p[0], hit));
        }
        return set;
    }
}
