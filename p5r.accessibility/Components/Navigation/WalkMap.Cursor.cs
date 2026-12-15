using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The MAP CURSOR's moves (Haru, 2026-10-18: "IJKL move it meter and with shift it move it by room"; and the warning from
/// P4G: "it wasn't good at all except for straight ways … narrow way or circle or anything will feel wrong while moving").
/// So the cursor FOLLOWS THE FLOOR instead of stepping blindly by compass:
///   - a step tries the headings within <see cref="KeySpreadDeg"/> of the key, nearest the key first, and takes the first that
///     walks a full <see cref="CursorStepCm"/> on open floor — a slanted wall or a diagonal corridor slides it along;
///   - in a NARROW way (<see cref="NarrowCm"/> across) it follows the way it came while the same key is held: the headings
///     nearest the last one, up to <see cref="FollowMaxDeg"/> from the key — round a bend, along a curve — and the end point
///     is centred between the walls;
///   - nothing a full step: the longest that walks <see cref="MinStepCm"/>; nothing: blocked.
/// Pure arithmetic on the walk map (walktest <c>--cursor</c> measures it over every Palace corridor).
/// </summary>
internal sealed partial class WalkMap
{
    internal const float CursorStepCm = 100f;
    internal static float KeySpreadDeg = 55f, FollowSpreadDeg = 45f, FollowMaxDeg = 100f, NarrowCm = 350f;
    private const float MinStepCm = 50f, AngleStepDeg = 5f, CentreReachCm = 300f, PartialSpreadDeg = 10f;

    /// <param name="To">Where the cursor is now (on open floor, at its height).</param>
    /// <param name="Heading">The way it went (unit, flat) — the next step's "follow" when the same key is held.</param>
    internal readonly record struct CursorMove(Vector3 To, bool Moved, Vector2 Heading, float Walked);

    /// <summary>One step of the cursor from <paramref name="from"/> for a key pointing (<paramref name="keyX"/>,
    /// <paramref name="keyZ"/>) (unit, flat; north = -z).</summary>
    /// <param name="follow">The last step's heading when the same key is still being pressed; null on a fresh key.</param>
    internal CursorMove CursorStep(Vector3 from, float keyX, float keyZ, Vector2? follow = null)
    {
        if (!TrySnap(from, out Node start, 3)) return new(from, false, new(keyX, keyZ), 0);
        var at = CentreOf(start);
        at = new Vector3(from.X, at.Y, from.Z);
        var key = Vector2.Normalize(new Vector2(keyX, keyZ));
        bool narrow = WidthAt(at, key) < NarrowCm;
        Vector2 baseDir = key;
        float spread = KeySpreadDeg;
        if (follow is { } f && narrow && f.LengthSquared() > 0.5f && AngleDeg(f, key) <= FollowMaxDeg)
            (baseDir, spread) = (Vector2.Normalize(f), FollowSpreadDeg);

        // 1. nearly straight on, a full step; 2. else straight on up to the wall, half a step or more; 3. else a SLIDE — the
        //    nearest heading to one side that walks a full step, unless the other side walks at the same angle: a FORK (a
        //    T-junction ahead) stops it, so the player chooses (walktest: a south-held cursor took a T's west arm by itself).
        // ⚠ A full slide must not beat a short straight step (80 cm from a wall the cursor went diagonal), and a short step
        //   is never a slide: a short slide into the side wall, pulled back by the centring, walked north-held cursors west
        //   down an east-west corridor (walktest, F151_002, 2026-10-18).
        Vector3 bestEnd = at; Vector2 bestDir = baseDir; float bestWalk = 0;
        for (float off = 0; off <= PartialSpreadDeg + 0.01f; off += AngleStepDeg)
            for (int side = 0; side < (off == 0 ? 1 : 2); side++)
            {
                var dir = Rotate(baseDir, side == 0 ? off : -off);
                if (!Allowed(dir)) continue;
                float walked = WalkAlong(at, dir, CursorStepCm, out var end);
                if (walked >= CursorStepCm - 0.5f) return Finish(at, end, dir);
                if (walked > bestWalk + 1f) { bestWalk = walked; bestEnd = end; bestDir = dir; }
            }
        if (bestWalk >= MinStepCm) return Finish(at, bestEnd, bestDir);
        for (float off = PartialSpreadDeg + AngleStepDeg; off <= spread + 0.01f; off += AngleStepDeg)
        {
            var a = Rotate(baseDir, off); var b = Rotate(baseDir, -off);
            bool okA = Allowed(a) && WalkAlong(at, a, CursorStepCm, out var endA) >= CursorStepCm - 0.5f;
            bool okB = Allowed(b) && WalkAlong(at, b, CursorStepCm, out var endB) >= CursorStepCm - 0.5f;
            if (okA && okB) break;   // a fork
            if (okA) { WalkAlong(at, a, CursorStepCm, out endA); return Finish(at, endA, a); }
            if (okB) { WalkAlong(at, b, CursorStepCm, out endB); return Finish(at, endB, b); }
        }
        return new(at, false, baseDir, 0);

        bool Allowed(Vector2 dir)
            => AngleDeg(dir, key) <= (baseDir == key ? KeySpreadDeg : FollowMaxDeg)
               // a held key never swings back more than 90 degrees from its last step: pressed into a corner, the cursor slid
               // north-west, south-west, north-west … (walktest, F151_002, 2026-10-18); it stops there instead
               && !(follow is { } last && last.LengthSquared() > 0.5f && AngleDeg(dir, last) > 90f);

        CursorMove Finish(Vector3 a, Vector3 end, Vector2 dir)
        {
            // In a narrow way: toward the middle between the walls, across the heading (a corridor's centre line), at most
            // CentreStepCm a step, when it walks. The HEADING stays the step's own: a sideways nudge followed as a heading
            // made the cursor swing from wall to wall in a dead end (walktest, F151_002, 2026-10-18).
            var perp = new Vector2(-dir.Y, dir.X);
            float l = ClearDistance(end, perp.X, perp.Y, CentreReachCm), r = ClearDistance(end, -perp.X, -perp.Y, CentreReachCm);
            if (l < CentreReachCm && r < CentreReachCm && l + r < NarrowCm)
            {
                float shift = Math.Clamp((l - r) / 2f, -CentreStepCm, CentreStepCm);
                var mid = new Vector3(end.X + perp.X * shift, end.Y, end.Z + perp.Y * shift);
                var d = new Vector2(mid.X - a.X, mid.Z - a.Z);
                if (MathF.Abs(shift) > _cell * 0.5f && d.LengthSquared() > 1f
                    && WalkAlong(a, Vector2.Normalize(d), d.Length(), out var m2) >= d.Length() - _cell) end = m2;
            }
            var moved = new Vector2(end.X - a.X, end.Z - a.Z);
            return new(end, true, dir, moved.Length());
        }
    }

    private const float CentreStepCm = 50f;

    /// <summary>
    /// SHIFT in a room (Haru: "with shift it move it by room"): through the way out nearest that side — an opening of the
    /// room within <see cref="ThroughSpreadDeg"/> of the key, seen from the cursor (the smaller the angle the better, then
    /// the nearer) — into the space beyond: walked straight out from the opening (away from the room's middle), the first
    /// point 1 to 4 m out on open floor that is no longer this room. Null when no way out lies that way.
    /// </summary>
    internal Vector3? CursorThrough(RoomMap rooms, Room room, Vector3 from, Vector2 key, out Opening? through)
    {
        through = null;
        key = Vector2.Normalize(key);
        var ranked = room.Openings.Select(o =>
        {
            var d = new Vector2(o.At.X - from.X, o.At.Z - from.Z);
            float dist = d.Length();
            var dir = dist > 50f ? d / dist : Outward(room, o);
            // seen from the cursor OR from the room's middle: right beside a way out, the cursor sees it at a slant (live, a
            // T-shaped corridor's door 2 m off the cursor's line); never one clearly behind the cursor
            float fromCursor = AngleDeg(dir, key);
            return (o, ang: dist > 200f && fromCursor > 120f ? 999f : MathF.Min(fromCursor, AngleDeg(Outward(room, o), key)), dist);
        }).Where(t => t.ang <= ThroughSpreadDeg).OrderBy(t => t.ang + t.dist / 100f * 2f).ToList();
        foreach (var (o, _, _) in ranked)
            if (Beyond(rooms, room, o) is { } p) { through = o; return p; }
        return null;
    }

    private const float ThroughSpreadDeg = 60f, ThroughMinCm = 120f, ThroughFarCm = 1200f;

    /// <summary>The floor just past an opening: a flood from the opening over the island's open cells, the first cell
    /// <see cref="ThroughMinCm"/> or more away (by the floor) that is outside the room and on the far side of the opening.
    /// (A straight walk out missed 79 of 1,310 ways out — passages that turn or climb at once; walktest, 2026-10-18.)</summary>
    private Vector3? Beyond(RoomMap rooms, Room room, Opening o)
    {
        if (!TrySnap(o.At, out Node start, 3) || !rooms.Space.Contains(start)) return null;
        var outward = Outward(room, o);
        var dist = new Dictionary<Node, float> { [start] = 0 };
        var queue = new Queue<Node>();
        queue.Enqueue(start);
        Vector3? first = null;   // the first floor past the opening, whatever it is
        while (queue.TryDequeue(out Node cur))
        {
            float d = dist[cur];
            var c = CentreOf(cur);
            bool mine = rooms.RoomOf.TryGetValue(cur, out int id) && id == room.Id;
            if (!mine && d >= ThroughMinCm && (c.X - o.At.X) * outward.X + (c.Z - o.At.Z) * outward.Y > 0)
            {
                // on through a short doorway passage (no line of its own) to the room or corridor beyond: live, Shift east in
                // West Building 1F's dining room stopped silent in the passage past its north-east way out
                bool named = rooms.RoomOf.ContainsKey(cur) || rooms.PassageOf.TryGetValue(cur, out int pi) && rooms.Passages[pi].Describable;
                if (named) return c;
                first ??= c;
            }
            // only OUT through the opening: the flood does not wander back across the room to its other ways out
            if (d >= ThroughFarCm || mine && d > ThroughMinCm) continue;
            int ci = cur.Cell % _w, cj = cur.Cell / _w;
            float y = HeightOf(cur);
            for (int k = 0; k < 4; k++)
            {
                int i = ci + (k == 0 ? 1 : k == 1 ? -1 : 0), j = cj + (k == 2 ? 1 : k == 3 ? -1 : 0);
                int layer = Neighbour(i, j, y);
                if (layer < 0) continue;
                var next = new Node(j * _w + i, layer);
                if (dist.ContainsKey(next) || !rooms.Space.Contains(next)) continue;
                dist[next] = d + _cell;
                queue.Enqueue(next);
            }
        }
        return first;
    }

    /// <summary>Out of the room through an opening: from the room's middle to the opening (flat, unit).</summary>
    private static Vector2 Outward(Room room, Opening o)
    {
        var d = new Vector2(o.At.X - room.Centre.X, o.At.Z - room.Centre.Z);
        return d.LengthSquared() > 1f ? Vector2.Normalize(d) : new Vector2(0, -1);
    }

    /// <summary>How wide the open floor is across a heading at a point (cm, both sides, each up to 3 m; a side past 3 m
    /// makes it at least 3 m — not narrow).</summary>
    internal float WidthAt(Vector3 p, Vector2 heading)
    {
        var perp = new Vector2(-heading.Y, heading.X);
        float l = ClearDistance(p, perp.X, perp.Y, CentreReachCm), r = ClearDistance(p, -perp.X, -perp.Y, CentreReachCm);
        return l >= CentreReachCm || r >= CentreReachCm ? MathF.Max(l + r, CentreReachCm + 1f) + NarrowCm : l + r;
    }

    /// <summary>Walks straight from <paramref name="from"/> along a heading on open floor (step by step, keeping to the floor's
    /// height, as a route does) up to <paramref name="max"/>; the distance walked and where it ended.</summary>
    internal float WalkAlong(Vector3 from, Vector2 dir, float max, out Vector3 end)
    {
        end = from;
        if (!TrySnap(from, out Node n, 2)) return 0;
        float y = HeightOf(n), stepLen = _cell * 0.5f, walked = 0;
        int pi = CellX(from.X), pj = CellZ(from.Z);
        for (float d = stepLen; d <= max + 0.01f; d += stepLen)
        {
            float x = from.X + dir.X * d, z = from.Z + dir.Y * d;
            int i = CellX(x), j = CellZ(z), layer = Neighbour(i, j, y);
            if (layer < 0) break;
            // no slipping through a diagonal gap between two blocked cells
            if (i != pi && j != pj && Neighbour(i, pj, y) < 0 && Neighbour(pi, j, y) < 0) break;
            y = _heights[j * _w + i]![layer];
            (pi, pj) = (i, j);
            end = new Vector3(x, y, z);
            walked = d;
        }
        return walked;
    }

    private static Vector2 Rotate(Vector2 v, float deg)
    {
        float r = deg * MathF.PI / 180f, c = MathF.Cos(r), s = MathF.Sin(r);
        return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
    }

    internal static float AngleDeg(Vector2 a, Vector2 b)
    {
        float dot = Math.Clamp(Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b)), -1f, 1f);
        return MathF.Acos(dot) * 180f / MathF.PI;
    }
}
