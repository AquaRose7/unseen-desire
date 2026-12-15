using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// ROUTES THROUGH ACTIONS (Haru, 2026-09-28: "roots also yes, please do them"). A Palace's walkable ground falls into
/// ISLANDS (WalkMap.IslandOf) joined by the room models' climbs, jumps and grapple points — each a pair of spots, the
/// action at one end landing Joker at the other (palace_actions.txt, RE_FINDINGS §57d). When the target is not on
/// Joker's island, the plan is the fewest actions that link the two, then the shortest walk:
///   walk to the first action's spot → do it → walk to the next → … → walk to the target.
/// Only an action whose spot stands on the island Joker is on can be taken from there ("some places you can do the action
/// from the other side but not from your side" — Haru): an edge goes from its spot's island to its other end's island.
/// Locked doors are already walls in the islands (WalkMap.SetClosedDoors). Pure computation.
/// </summary>
internal static class RoutePlanner
{
    /// <summary>An action spot: do <paramref name="Name"/> at <paramref name="From"/>, land at <paramref name="To"/>. <paramref name="Hit"/>: a WARP
    /// (WarpRows), the field hit whose trigger is walked into — no ledge, no facing; <paramref name="From"/> is a place to stand in it.</summary>
    internal sealed record Edge(string Name, Vector3 From, Vector3 To, Vector3? Anchor = null, int Hit = -1);

    /// <summary>One leg: walk to <paramref name="Goal"/>, then do <paramref name="Action"/> (null = the target itself).
    /// <paramref name="Face"/> = the way to face for the action (across the ledge); <paramref name="Land"/> = where it
    /// puts Joker (the next leg starts there). <paramref name="Hit"/>: a warp's trigger (the walk goes into it).</summary>
    internal sealed record Step(Vector3 Goal, string? Action, Vector2 Face, Vector3 Land, Vector3? Anchor = null, int Hit = -1);

    private const float ActionCost = 800f;     // an action weighs like 8 m of walking: fewer actions first
    private const float Approach = 80f;        // the prompt comes against the ledge: aim this far past the spot, toward its other end
    // 12, not 6: 153_1's ground floor reaches the SP Exhibition Room by a climb, four jumps along the ledges and three climbs (eight); at 6 it was "no walking route"
    // where Haru had walked it (2026-11-04: "I have no idea why in the same route it says no route while I was able to go to it"). Fewer actions still win (ActionCost).
    // 32, not 12 (2026-12-14): the prologue's casino reaches its way into the Staff-Only Area by 16 (13 jumps along the ledges, the climbs), and
    // the scanner said "no walking route" from the start to the only way on (Haru). The sweep (walktest --plan, every Palace field): 922 targets
    // with no plan at 12, 802 at 24, 799 at 32 and at 64 - the longest plan anywhere is 26 actions (151_006). Dijkstra settles each island once (its own links, grouped):
    // a deeper limit costs nothing but the longer chains it lets through.
    private const int MaxActions = 32;

    /// <summary>The legs from <paramref name="from"/> to <paramref name="goal"/>, or null when not even actions link them.
    /// A plain walk is one leg.</summary>
    internal static List<Step>? Plan(WalkMap map, Vector3 from, Vector3 goal, IReadOnlyList<Edge> edges)
    {
        int start = map.IslandOf(from, 200f);
        if (start < 0) return null;
        // every island the target can be reached from (a target on a wall can be touched from both sides)
        var goals = map.GoalIslands(goal);
        if (goals.Contains(start)) return new List<Step> { new(goal, null, Vector2.Zero, goal) };

        // each island's links, in the edges' order: an island's turn reads its own, not every link (review 2026-12-14, at 32 actions)
        var links = new Dictionary<int, List<(int to, Edge edge)>>();
        foreach (var e in edges)
        {
            int a = map.IslandOf(e.From), b = map.IslandOf(e.To);
            if (a < 0 || b < 0 || a == b) continue;
            if (!links.TryGetValue(a, out var mine)) links[a] = mine = new List<(int, Edge)>();
            mine.Add((b, e));
        }

        // Dijkstra over (island, where Joker stands on it): cost = walked (straight, an estimate) + ActionCost per action
        var best = new Dictionary<int, float> { [start] = 0 };
        var back = new Dictionary<int, (int prev, Edge edge)>();
        var at = new Dictionary<int, Vector3> { [start] = from };
        var depth = new Dictionary<int, int> { [start] = 0 };
        var open = new PriorityQueue<int, float>();
        open.Enqueue(start, 0);
        int found = -1;
        while (open.TryDequeue(out int island, out float cost))
        {
            if (cost > best[island]) continue;
            if (goals.Contains(island)) { found = island; break; }
            if (depth[island] >= MaxActions || !links.TryGetValue(island, out var own)) continue;
            foreach (var (to, edge) in own)
            {
                float c = cost + Flat(at[island], edge.From) + ActionCost;
                if (best.TryGetValue(to, out float old) && old <= c) continue;
                best[to] = c; back[to] = (island, edge); at[to] = edge.To; depth[to] = depth[island] + 1;
                open.Enqueue(to, c);
            }
        }
        if (found < 0) return null;

        var steps = new List<Step> { new(goal, null, Vector2.Zero, goal) };
        for (int island = found; island != start; island = back[island].prev)
        {
            var e = back[island].edge;
            // a warp is walked INTO: its stand point as it is, and no way to face (its landing can be anywhere in the field)
            if (e.Hit >= 0) { steps.Insert(0, new Step(e.From, e.Name, Vector2.Zero, e.To, null, e.Hit)); continue; }
            var face = new Vector2(e.To.X - e.From.X, e.To.Z - e.From.Z);
            face = face.LengthSquared() > 1f ? Vector2.Normalize(face) : Vector2.Zero;
            steps.Insert(0, new Step(map.ToLedge(e.From, face.X, face.Y, Approach), e.Name, face, e.To, e.Anchor));
        }
        return steps;
    }

    /// <summary>Every island Joker can get to from <paramref name="from"/>, walking and through the actions — the graph <see cref="Plan"/>
    /// searches, without its action limit (FieldNavigator.MapMarks puts a minimap mark on ground in one of them).</summary>
    internal static HashSet<int> Reachable(WalkMap map, Vector3 from, IReadOnlyList<Edge> edges)
    {
        var seen = new HashSet<int>();
        int start = map.IslandOf(from, 200f);
        if (start < 0) return seen;
        var links = new List<(int From, int To)>();
        foreach (var e in edges)
        {
            int a = map.IslandOf(e.From), b = map.IslandOf(e.To);
            if (a >= 0 && b >= 0 && a != b) links.Add((a, b));
        }
        var stack = new Stack<int>();
        seen.Add(start);
        stack.Push(start);
        while (stack.TryPop(out int island))
            foreach (var (a, b) in links)
                if (a == island && seen.Add(b)) stack.Push(b);
        return seen;
    }

    private static float Flat(Vector3 a, Vector3 b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
}
