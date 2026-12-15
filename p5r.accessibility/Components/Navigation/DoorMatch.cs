namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// WHICH OPEN POSE A DOOR STANDS IN (plan 2026-11-13-door-leaves; pure, for MovingCollision): a door of navmesh\door_leaves.bin against the game's own
/// door list (Native\DoorModels: id, place, the animation it plays — 2 once opened, and it stays). Matched by its id (room key x 1600 + resId; the
/// bare resId as MovingCollision's second try) AND its place: the live door within <see cref="PlaceCm"/> of the middle of its laid-out pose. Two
/// matches or none: no pose (a door is never guessed). A state the data has no open pose for (shut 0 / 10, nothing playing -1, a half-open pose
/// that still stands across the doorway): no pose — nothing added, the doorway stays as the static map has it.
/// </summary>
internal static class DoorMatch
{
    internal readonly record struct LiveDoor(int Id, float X, float Z, int State);

    // 4 m: Maruki's 162_12 door 6524 has its model 3.7 m from its frame's middle (the door audit, 2026-11-28); the id must match as well
    internal const float PlaceCm = 400f;

    /// <summary>The open pose the walk map should add for this door now, or null.</summary>
    internal static int? OpenPose(int id, float midX, float midZ, IReadOnlyCollection<int> openPoses, IReadOnlyList<LiveDoor> live)
    {
        int found = 0, state = -1;
        foreach (var l in live)
        {
            if (!Same(id, midX, midZ, l)) continue;
            found++;
            state = l.State;
        }
        return found == 1 && state >= 0 && openPoses.Contains(state) ? state : null;
    }

    /// <summary>THE DOORWAY of a live door: the middle of its laid-out frame in the data (the one door <see cref="Same"/> matches), else the model's own
    /// place. The game places a hinged leaf's model at its hinge: 153_7's door 1603 spans 314 cm and its frame's middle (-2450, -2800) is where the
    /// scanner lists it - a 1 m test against the model's place missed it, and a walk went on into the shut door (Haru's walk, 2026-11-28).</summary>
    internal static (float X, float Z) Doorway(LiveDoor l, IEnumerable<(int Id, float MidX, float MidZ)> data)
    {
        var (x, z, _) = Doorway(l, data.Select(d => (d.Id, d.MidX, d.MidZ, 0f)));
        return (x, z);
    }

    /// <summary>The doorway and the door's HALF WIDTH (its frame's longer side / 2 in the data, <paramref name="data"/>'s Half; 0 = not known).</summary>
    internal static (float X, float Z, float Half) Doorway(LiveDoor l, IEnumerable<(int Id, float MidX, float MidZ, float Half)> data)
    {
        (float X, float Z, float Half) found = (l.X, l.Z, 0f);
        int n = 0;
        foreach (var d in data)
            if (Same(d.Id, d.MidX, d.MidZ, l)) { n++; found = (d.MidX, d.MidZ, d.Half); }
        return n == 1 ? found : (l.X, l.Z, 0f);
    }

    /// <summary>Is this live door the data's door: its id (whole or bare) and its place within <see cref="PlaceCm"/>?</summary>
    internal static bool Same(int id, float midX, float midZ, LiveDoor l)
    {
        // whole or bare (MovingCollision's second try). The data's room keys are the game's (dungeon_map.read_map; 155_2's were one off until
        // 2026-11-14, and a "bare on both sides" match stood in for them)
        if (l.Id != id && l.Id != id % 1600) return false;
        float dx = l.X - midX, dz = l.Z - midZ;
        return dx * dx + dz * dz < PlaceCm * PlaceCm;
    }

    // ── A SHUT DOOR'S BODY (2026-11-13): a walk that ends at a shut door must stop outside it. The walk map leaves shut doors out (a door's shut pose
    // would wall its doorway), so the stop was chosen as if the door were not there: 1.0 m from Kaneshiro's bank door's middle - inside its body,
    // which reaches about a metre out of its line - and behind 151_19's door. The rail went into the body to its stop; the stick walk was held
    // by it, 31 cm short. ──

    /// <summary>Joker's centre stays this far off any wall (pressed against one: 40 - 45 cm).</summary>
    internal const float BodyClearCm = 45f;

    /// <summary>The plan outline of a door's shut collision where a body meets it (20 - 180 cm over <paramref name="floorY"/>): every edge of every
    /// triangle that reaches that band.</summary>
    internal static List<(float AX, float AZ, float BX, float BZ)> BodySegments(IReadOnlyList<System.Numerics.Vector3> tris, float floorY)
    {
        var segs = new List<(float, float, float, float)>();
        for (int i = 0; i + 2 < tris.Count; i += 3)
        {
            var a = tris[i]; var b = tris[i + 1]; var c = tris[i + 2];
            float lo = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), hi = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));
            if (hi < floorY + 20f || lo > floorY + 180f) continue;
            segs.Add((a.X, a.Z, b.X, b.Z));
            segs.Add((b.X, b.Z, c.X, c.Z));
            segs.Add((c.X, c.Z, a.X, a.Z));
        }
        return segs;
    }

    /// <summary>Is (x, z) nearer than <paramref name="cm"/> to the outline - no stop for a body there?</summary>
    internal static bool TooClose(IReadOnlyList<(float AX, float AZ, float BX, float BZ)> segs, float x, float z, float cm)
    {
        float c2 = cm * cm;
        foreach (var (ax, az, bx, bz) in segs)
        {
            float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
            float t = l2 < 1e-6f ? 0f : Math.Clamp(((x - ax) * dx + (z - az) * dz) / l2, 0f, 1f);
            float px = ax + t * dx - x, pz = az + t * dz - z;
            if (px * px + pz * pz < c2) return true;
        }
        return false;
    }
}
