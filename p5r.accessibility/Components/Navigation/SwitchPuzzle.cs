namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// SWITCH PUZZLES (Haru, 2026-12-06, after a player was stuck in Okumura's Transfer Line: "we need to make a system for this type of puzle";
/// plan database\plans\2026-12-06-switch-puzzles.md): levers decide which of an area's airlocks work. The player solves it with the whole
/// picture - every airlock listed, "dimmed" while off, what a lever changed said, the bookmark naming the airlock that leads to it - and the
/// mod never pulls a lever for them ("I don't like the sound for soulving a puzle for the player"). The words, pure: the caller reads the game.
/// </summary>
internal static class SwitchPuzzle
{
    /// <summary>Past this height between an airlock and its landing, the float goes "up" or "down" (the walk map's own level step).</summary>
    internal const float LevelCm = 150f;

    /// <summary>Where an airlock floats Joker: "floats up to the north", "floats down", "floats to the east" - <paramref name="compass"/> is the way
    /// from its stand to its landing (Compass.Toward), null when they stand over one another.</summary>
    internal static string Floats(string? compass, float dy)
    {
        bool up = dy > LevelCm, down = dy < -LevelCm;
        if (compass is not { Length: > 0 } c)
            return up ? ModWords.Get("nav.sw.floats_up", "floats up") : down ? ModWords.Get("nav.sw.floats_down", "floats down") : ModWords.Get("nav.sw.floats", "floats");
        return up ? ModWords.Fill("nav.sw.floats_up_to", "floats up to the {s1}", ("s1", c))
             : down ? ModWords.Fill("nav.sw.floats_down_to", "floats down to the {s1}", ("s1", c))
             : ModWords.Fill("nav.sw.floats_to", "floats to the {s1}", ("s1", c));
    }

    /// <summary>"3", "3 and 7", "3, 7 and 9".</summary>
    internal static string Numbers(IReadOnlyList<int> n)
        => n.Count switch
        {
            0 => "",
            1 => n[0].ToString(),
            _ => string.Join(", ", n.Take(n.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + n[^1],
        };

    /// <summary>What a lever changed, the numbers nearest first: "Airlocks 3 and 7 open; 5 and 9 dimmed." - at most <paramref name="most"/>
    /// of each by number, then "and N more". Null when nothing changed.</summary>
    internal static string? ChangeLine(string name, IReadOnlyList<int> opened, IReadOnlyList<int> dimmed, int most = 4)
    {
        if (opened.Count == 0 && dimmed.Count == 0) return null;
        string said = NavNames.Say(name);
        string Part(IReadOnlyList<int> nums, bool noun, bool open)
        {
            string shown = Numbers(nums.Take(most).ToList());
            string more = nums.Count > most ? ModWords.Fill("nav.sw.more", ", and {s1} more", ("s1", nums.Count - most)) : "";
            bool many = nums.Count > 1;
            string line = open
                ? (many ? ModWords.Fill("nav.sw.open_many", "{s1}s {s2} open", ("s1", said), ("s2", shown)) : ModWords.Fill("nav.sw.open_one", "{s1} {s2} opens", ("s1", said), ("s2", shown)))
                : !noun ? ModWords.Fill("nav.sw.dimmed_bare", "{s1} dimmed", ("s1", shown))
                : many ? ModWords.Fill("nav.sw.dimmed_many", "{s1}s {s2} dimmed", ("s1", said), ("s2", shown))
                : ModWords.Fill("nav.sw.dimmed_one", "{s1} {s2} dimmed", ("s1", said), ("s2", shown));
            return line + more;
        }
        var parts = new List<string>();
        if (opened.Count > 0) parts.Add(Part(opened, true, true));
        if (dimmed.Count > 0) parts.Add(Part(dimmed, opened.Count == 0, false));
        return string.Join("; ", parts) + ".";
    }

    // ── THE SWITCH ROUTE (Haru, 2026-12-06: "can we make a way so a route can be made to the yellow button" - for the LEVERS only, choice A) ──────

    /// <summary>A float between two islands of the walk map: it works while the switch flags in <paramref name="OnMask"/> are on and those in
    /// <paramref name="OffMask"/> off (<paramref name="Fixed"/>: every other flag allows it now, its effect known), and flips <paramref name="ToggleMask"/>
    /// as Joker floats through (156_6's green airlocks), and turns <paramref name="SetMask"/> on (its first pass, 06 to 07: an event sets 7998).</summary>
    internal sealed record Gate(int Id, int From, int To, int OnMask, int OffMask, bool Fixed, int ToggleMask, int SetMask = 0);

    /// <summary>A lever on an island: pulling it flips <paramref name="ToggleMask"/>.</summary>
    internal sealed record Lever(int Id, int Island, int ToggleMask);

    /// <summary>A step of a switch route: a lever pulled, or a gate floated through.</summary>
    internal readonly record struct Step(bool IsLever, int Id);

    /// <summary>The fewest lever pulls and floats from <paramref name="start"/> (switch flags <paramref name="state"/>) to <paramref name="goal"/>, over
    /// the islands and every setting of the switch flags; <paramref name="links"/> are the ways between islands that are always open (climbs, ungated
    /// moves) - walked, no step. Empty when the goal's island is the start's; null when no setting reaches it.</summary>
    internal static List<Step>? Route(int start, int state, int goal, IReadOnlyList<Gate> gates, IReadOnlyList<Lever> levers, IReadOnlyList<(int From, int To)> links)
    {
        var dist = new Dictionary<(int I, int S), int> { [(start, state)] = 0 };
        var prev = new Dictionary<(int I, int S), ((int I, int S) From, Step? Via)>();
        var queue = new LinkedList<(int I, int S)>();
        queue.AddFirst((start, state));
        while (queue.Count > 0)
        {
            var node = queue.First!.Value;
            queue.RemoveFirst();
            int d = dist[node];
            if (node.I == goal)
            {
                var steps = new List<Step>();
                for (var at = node; prev.TryGetValue(at, out var back); at = back.From)
                    if (back.Via is { } via) steps.Add(via);
                steps.Reverse();
                return steps;
            }
            void Reach((int I, int S) next, int cost, Step? via)
            {
                if (dist.TryGetValue(next, out int had) && had <= d + cost) return;
                dist[next] = d + cost;
                prev[next] = (node, via);
                if (cost == 0) queue.AddFirst(next); else queue.AddLast(next);
            }
            foreach (var (from, to) in links)
                if (from == node.I) Reach((to, node.S), 0, null);
            foreach (var g in gates)
                if (g.From == node.I && g.Fixed && (node.S & g.OnMask) == g.OnMask && (node.S & g.OffMask) == 0)
                    Reach((g.To, (node.S ^ g.ToggleMask) | g.SetMask), 1, new Step(false, g.Id));
            foreach (var l in levers)
                if (l.Island == node.I) Reach((node.I, node.S ^ l.ToggleMask), 1, new Step(true, l.Id));
        }
        return null;
    }

    /// <summary>The airlock a route reaches its goal through: the LAST of <paramref name="stepHits"/> (a plan's steps, in order) that is one of
    /// <paramref name="gates"/>; -1 when the plan takes none.</summary>
    internal static int LastGate(IEnumerable<int> stepHits, ISet<int> gates)
    {
        int last = -1;
        foreach (int hit in stepHits)
            if (gates.Contains(hit)) last = hit;
        return last;
    }
}
