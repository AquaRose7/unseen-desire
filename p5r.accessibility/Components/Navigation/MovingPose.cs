using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// WHICH POSE A MODEL REALLY STANDS IN, by its nodes. The game's animation number (<c>LayoutModels</c>, + 0xA8) can say -1, "not animated", for a model whose script has moved it: the
/// Throne Room's portcullis over the east walkway stands lowered with -1 (RE_FINDINGS §112), and the walk map, taking -1 for raised, sent Joker through it. A node of the model standing
/// inside a pose's box and outside the laid-out one's says which. Pure.
/// </summary>
internal static class MovingPose
{
    private const float MarginCm = 1f;
    internal const int LaidOut = -1;

    /// <summary>The pose the nodes prove, or <see cref="LaidOut"/> when they prove none: the laid-out pose keeps a tie, so a model that has not moved never changes here.
    /// With the model's NODE PLACES per pose (<paramref name="places"/>: navmesh\moving_nodes.txt) the pose whose places the nodes stand on decides first (<see cref="ByPlaces"/>).</summary>
    internal static int FromNodes(IReadOnlyDictionary<int, Vector3[]> poses, ReadOnlySpan<Vector3> nodes, IReadOnlyDictionary<int, Vector3[]>? places = null)
    {
        if (places != null && ByPlaces(places, nodes) is int exact) return exact;
        var first = nodes.Length > BoxNodes ? nodes[..BoxNodes] : nodes;   // the boxes count the first three, as when only three were read
        int best = LaidOut, bestCount = poses.TryGetValue(LaidOut, out var laid) ? Inside(laid, first) : 0;
        foreach (var (anim, v) in poses)
        {
            if (anim == LaidOut) continue;
            int count = Inside(v, first);
            if (count > bestCount) { best = anim; bestCount = count; }
        }
        return best;
    }

    /// <summary>Does a node of the model stand within <see cref="LaidOutCm"/> of its laid-out pose's box - where its file lays it out? With its node places, only
    /// when its nodes stand on the laid-out pose's own places (or on no pose's: the boxes, as before).</summary>
    internal static bool StandsLaidOut(IReadOnlyDictionary<int, Vector3[]> poses, ReadOnlySpan<Vector3> nodes, IReadOnlyDictionary<int, Vector3[]>? places = null)
        => places != null && ByPlaces(places, nodes) is int exact ? exact == LaidOut
           : poses.TryGetValue(LaidOut, out var laid) && Inside(laid, nodes.Length > BoxNodes ? nodes[..BoxNodes] : nodes, LaidOutCm) > 0;
    private const float LaidOutCm = 50f;
    private const int BoxNodes = 3;

    /// <summary>How many of the nodes read are the model's own: the leading ones whose place is a real one within <see cref="NodeSpanCm"/> of node 0's (the model's
    /// own place) - the game keeps no count beside the node array, and a read past its end is some other memory.</summary>
    internal static int Plausible(ReadOnlySpan<Vector3> nodes)
    {
        int n = 0;
        for (; n < nodes.Length; n++)
        {
            var p = nodes[n];
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z) || Vector3.DistanceSquared(p, nodes[0]) > NodeSpanCm * NodeSpanCm) break;
        }
        return n;
    }
    private const float NodeSpanCm = 3000f;

    /// <summary>
    /// THE POSE BY THE NODES' OWN PLACES (tools\moving_nodes.py: each collision node's place in each pose). The boxes cannot tell poses whose boxes overlap: Madarame's
    /// 153_3 shutter had finished opening, its atari_grill node 310.5 up (live 2026-11-24), and its laid-out box (y 900 - 1300) and its open one (900 - 1524) both held
    /// every node - a tie, "laid out", and the open shutter walled off the Central Garden ("no walking route", Haru and a player). A pose HOLDS when each of its
    /// places has a live node of its own on it, within <see cref="PlaceCm"/>, wherever the node stands in the list: the game does not always list the collision
    /// nodes first or in the file's order (153_3's two wall gims), and after a reload the open shutter's grill came later - its first three nodes all stood at its
    /// base, where the laid-out pose's three places are, and it read SHUT for eight minutes, every unexplored area behind it "no walking route" (a player's log,
    /// 2026-12-13; Haru: "the game can't just close your way"). So a pose with a place of its own - one the laid-out pose lacks - that holds wins: its own node is
    /// really there. Else the laid-out pose if it holds, then the lowest animation that holds. Null when none holds (a part in motion): the boxes decide.
    /// </summary>
    internal static int? ByPlaces(IReadOnlyDictionary<int, Vector3[]> places, ReadOnlySpan<Vector3> nodes)
    {
        if (nodes.Length == 0 || places.Count == 0) return null;
        places.TryGetValue(LaidOut, out var laid);
        int? own = null;
        foreach (var (anim, set) in places)
            if (anim != LaidOut && (own == null || anim < own) && (laid == null || HasOwnPlace(set, laid)) && Holds(set, nodes)) own = anim;
        if (own != null) return own;
        if (laid != null && Holds(laid, nodes)) return LaidOut;
        int? best = null;
        foreach (var (anim, set) in places)
            if (anim != LaidOut && (best == null || anim < best) && Holds(set, nodes)) best = anim;
        return best;
    }

    /// <summary>Each place of <paramref name="set"/> has a live node of its own on it (any order, the first 32 nodes).</summary>
    private static bool Holds(Vector3[] set, ReadOnlySpan<Vector3> nodes)
    {
        if (set.Length == 0 || nodes.Length < set.Length) return false;
        int n = Math.Min(nodes.Length, 32);
        uint used = 0;
        foreach (var place in set)
        {
            int hit = -1;
            for (int i = 0; i < n; i++)
                if ((used & (1u << i)) == 0 && Vector3.DistanceSquared(place, nodes[i]) <= PlaceCm * PlaceCm) { hit = i; break; }
            if (hit < 0) return false;
            used |= 1u << hit;
        }
        return true;
    }

    /// <summary>A place of <paramref name="set"/> that none of <paramref name="laid"/>'s is.</summary>
    private static bool HasOwnPlace(Vector3[] set, Vector3[] laid)
    {
        foreach (var p in set)
        {
            bool shared = false;
            foreach (var q in laid)
                if (Vector3.DistanceSquared(p, q) <= PlaceCm * PlaceCm) { shared = true; break; }
            if (!shared) return true;
        }
        return false;
    }
    private const float PlaceCm = 5f;

    /// <summary>
    /// A MODEL THE GAME MOVES WHOLE (a script's FLD_MODEL_ADD_TRANSLATE, not an animation): the offset by which its nodes stand on <paramref name="set"/> (its
    /// pose's own places) all moved alike, each within <see cref="PlaceCm"/> - or null when they stand on the places themselves (under <see cref="ShiftMinCm"/>)
    /// or on no common offset. 156_11's elevator car plays its animation 3 twelve meters up: its nodes at its places + (0, 1200, 0), live 2026-11-26 - the walk map,
    /// taking the pose where the file lays it, had no floor under Joker in the car ("no walking route", Haru with a tester's save).
    /// </summary>
    internal static Vector3? Shift(Vector3[] set, ReadOnlySpan<Vector3> nodes)
    {
        if (nodes.Length == 0 || set.Length == 0) return null;
        for (int j = 0; j < set.Length && j < 31; j++)
        {
            var offset = nodes[0] - set[j];
            if (offset.Length() < ShiftMinCm) continue;
            var moved = new Vector3[set.Length];
            for (int i = 0; i < set.Length; i++) moved[i] = set[i] + offset;
            if (OnPlaces(moved, nodes)) return offset;
        }
        return null;
    }
    internal const float ShiftMinCm = 50f;

    private static bool OnPlaces(Vector3[] set, ReadOnlySpan<Vector3> nodes)
    {
        int k = Math.Min(Math.Min(set.Length, nodes.Length), 31);
        if (k == 0) return false;
        int used = 0;
        for (int i = 0; i < k; i++)
        {
            int hit = -1;
            for (int j = 0; j < set.Length && j < 31; j++)
                if ((used & (1 << j)) == 0 && Vector3.DistanceSquared(set[j], nodes[i]) <= PlaceCm * PlaceCm) { hit = j; break; }
            if (hit < 0) return false;
            used |= 1 << hit;
        }
        return true;
    }

    /// <summary>"F153_003 11 2 -3600.0 900.0 -3950.0 -3600.0 1210.5 -3950.0 ..." (navmesh\moving_nodes.txt): field, whole resId, pose, its nodes' places; null for a comment
    /// or a line that does not read whole.</summary>
    internal static (int Major, int Minor, int ResId, int Pose, Vector3[] Places)? ParsePlaces(string line)
    {
        if (line.StartsWith('#')) return null;
        var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (p.Length < 6 || (p.Length - 3) % 3 != 0 || p[0].Length != 8 || p[0][0] != 'F') return null;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (!int.TryParse(p[0].AsSpan(1, 3), out int major) || !int.TryParse(p[0].AsSpan(5, 3), out int minor)
            || !int.TryParse(p[1], out int res) || !int.TryParse(p[2], out int pose)) return null;
        var places = new Vector3[(p.Length - 3) / 3];
        for (int i = 0; i < places.Length; i++)
        {
            if (!float.TryParse(p[3 + i * 3], System.Globalization.NumberStyles.Float, inv, out float x)
                || !float.TryParse(p[4 + i * 3], System.Globalization.NumberStyles.Float, inv, out float y)
                || !float.TryParse(p[5 + i * 3], System.Globalization.NumberStyles.Float, inv, out float z)) return null;
            places[i] = new Vector3(x, y, z);
        }
        return (major, minor, res, pose, places);
    }

    private static int Inside(Vector3[] tris, ReadOnlySpan<Vector3> nodes, float margin = MarginCm)
    {
        if (tris.Length == 0) return 0;
        Vector3 min = tris[0], max = tris[0];
        foreach (var p in tris)
        {
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        int n = 0;
        foreach (var p in nodes)
            if (p.X >= min.X - margin && p.X <= max.X + margin && p.Y >= min.Y - margin && p.Y <= max.Y + margin && p.Z >= min.Z - margin && p.Z <= max.Z + margin) n++;
        return n;
    }
}
