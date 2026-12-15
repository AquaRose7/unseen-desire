using System.Numerics;
using p5r.accessibility.Components.Navigation;

// walktest <dir> --cursor [filter] : the MAP CURSOR held down every corridor (WalkMap.Cursor.cs). From up to three points of
//   every corridor of every Palace field (the room cut's corridors and long passages), each of the four keys is HELD (the
//   same key again and again, following the floor) until the cursor stops, leaves the corridor, or 80 steps. A run that moved
//   and then stopped INSIDE the corridor while open floor went on (1.5 m within 100 degrees of the key and 90 of its last
//   heading) is STUCK; a step back to where it was two steps before is a ZIG-ZAG. Haru (2026-10-18), on P4G's cursor: "it
//   wasn't good at all except for straight ways … narrow way or circle or anything will feel wrong while moving".
// WT_NAIVE=1: the plain compass cursor (one meter straight by the key, nothing else) — what P4G's was — to compare.
internal static class CursorMode
{
    private static readonly (string Name, Vector2 Dir)[] Keys = { ("N", new(0, -1)), ("E", new(1, 0)), ("S", new(0, 1)), ("W", new(-1, 0)) };

    internal static void Run(string dir, string filter)
    {
        bool naive = Environment.GetEnvironmentVariable("WT_NAIVE") != null;
        if (naive) { WalkMap.KeySpreadDeg = 0; WalkMap.FollowMaxDeg = 0; WalkMap.NarrowCm = 0; }
        var ents = File.ReadAllLines(Path.Combine(dir, "navmesh", "entrances.txt")).Select(l => l.Split(' ')).GroupBy(p => p[0])
                       .Where(g => g.Key.StartsWith("F1") && g.Key.Contains(filter));
        int runs = 0, moved = 0, left = 0, stuck = 0, zig = 0, steps = 0, fieldsN = 0;
        var worst = new List<string>();
        var zigs = new List<string>();
        var throughFails = new List<string>();
        int throughTried = 0, throughOk = 0, throughNamed = 0;
        int unnamedStairs = 0; var unnamed = new List<string>();
        var sides = new List<string>();
        int side = 0;
        foreach (var g in ents.OrderBy(g => g.Key))
        {
            int major = int.Parse(g.Key.Substring(1, 3)), minor = int.Parse(g.Key.Substring(5, 3));
            var map = WalkMap.For(major, minor);
            if (map == null) continue;
            var seen = new HashSet<WalkMap.RoomMap>();
            int fRuns = 0, fStuck = 0, fZig = 0;
            foreach (var p in g)
            {
                var rm = map.Rooms(new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3])), Array.Empty<Vector3>());
                if (rm == null || !seen.Add(rm)) continue;
                // SHIFT in each room toward each way out: from the room's middle, the compass key nearest the opening
                foreach (var room in rm.Rooms.Where(r => !r.Corridor && r.Points.Length > 0))
                {
                    var mid = room.Points.MinBy(q => Vector3.DistanceSquared(q, room.Centre));
                    foreach (var o in room.Openings)
                    {
                        var d = new Vector2(o.At.X - mid.X, o.At.Z - mid.Z);
                        if (d.LengthSquared() < 1f) continue;
                        var (kn, key) = Keys.MaxBy(k => Vector2.Dot(k.Dir, Vector2.Normalize(d)));
                        throughTried++;
                        if (map.CursorThrough(rm, room, mid, key, out _) is { } beyond && !ReferenceEquals(map.SpaceAt(rm, beyond), room))
                        {
                            throughOk++;
                            if (map.SpaceAt(rm, beyond) is { } sp && !(sp.Passage && !sp.Describable)) throughNamed++;
                            else if (map.CursorThrough(rm, room, mid, key, out var via) is not null && via is { } v) { if (MathF.Abs(v.RiseCm) >= 100f) unnamedStairs++; else if (unnamed.Count < 8) unnamed.Add($"  unnamed {g.Key} room {room.Id} via ({v.At.X:F0}, {v.At.Y:F0}, {v.At.Z:F0}) rise {v.RiseCm:F0} passage {v.PassageM2:F0} m2 -> ({beyond.X:F0}, {beyond.Y:F0}, {beyond.Z:F0})"); }
                        }
                        else if (throughFails.Count < 15) throughFails.Add($"  no way through {g.Key} room {room.Id} key {kn} toward opening ({o.At.X:F0}, {o.At.Y:F0}, {o.At.Z:F0}) from ({mid.X:F0}, {mid.Z:F0})");
                    }
                }
                foreach (var c in rm.Rooms.Where(r => r.Corridor).Concat(rm.Passages.Where(q => q.Describable)))
                {
                    if (c.Points.Length == 0) continue;
                    var starts = new[] { c.Points.MinBy(q => Vector3.DistanceSquared(q, c.Centre)), c.Points[c.Points.Length / 3], c.Points[2 * c.Points.Length / 3] };
                    foreach (var s in starts.Distinct())
                        foreach (var (kn, key) in Keys)
                        {
                            var r = Hold(map, rm, c, s, key);
                            runs++; fRuns++; steps += r.Steps;
                            if (r.Steps == 0) continue;
                            moved++;
                            if (r.Left) left++;
                            if (r.Stuck) { stuck++; fStuck++; if (worst.Count < 25) worst.Add($"  stuck {g.Key} corridor {c.Id} key {kn} after {r.Steps} steps at ({r.At.X:F0}, {r.At.Y:F0}, {r.At.Z:F0})"); }
                            if (r.Sideways) { side++; if (sides.Count < 15) sides.Add($"  sideways {g.Key} corridor {c.Id} key {kn} from ({s.X:F0}, {s.Y:F0}, {s.Z:F0}) to ({r.At.X:F0}, {r.At.Z:F0})"); }
                            if (r.Zig) { zig++; fZig++; if (zigs.Count < 15) zigs.Add($"  zig-zag {g.Key} corridor {c.Id} key {kn} from ({s.X:F0}, {s.Y:F0}, {s.Z:F0})"); }
                        }
                }
            }
            fieldsN++;
            if (fStuck + fZig > 0) Console.WriteLine($"{g.Key}: {fRuns} runs, {fStuck} stuck, {fZig} zig-zag");
        }
        foreach (var w in worst) Console.WriteLine(w);
        foreach (var w in zigs) Console.WriteLine(w);
        foreach (var w in sides) Console.WriteLine(w);
        foreach (var w in throughFails) Console.WriteLine(w);
        foreach (var w in unnamed) Console.WriteLine(w);
        Console.WriteLine($"unnamed landings through stairs: {unnamedStairs}");
        Console.WriteLine($"SHIFT through a room's way out: {throughOk} / {throughTried}, landing in a named space (a room, a corridor, a long passage) {throughNamed}");
        Console.WriteLine($"{(naive ? "NAIVE compass cursor" : "floor-following cursor")}: {fieldsN} fields, {runs} runs, {moved} moved, {left} reached the corridor's end, " +
                          $"{stuck} STUCK ({100f * stuck / Math.Max(1, moved):F1} % of moved), {zig} zig-zag, {side} sideways (3 m+ off at 70+ deg), {steps} steps " +
                          $"(spread {WalkMap.KeySpreadDeg}, follow {WalkMap.FollowMaxDeg}, narrow {WalkMap.NarrowCm})");
    }

    private readonly record struct Result(int Steps, bool Left, bool Stuck, bool Zig, Vector3 At, bool Sideways = false);

    private static Result Hold(WalkMap map, WalkMap.RoomMap rm, WalkMap.Room c, Vector3 start, Vector2 key)
    {
        var r = HoldRaw(map, rm, c, start, key);
        var net = new Vector2(r.At.X - start.X, r.At.Z - start.Z);
        return r with { Sideways = net.Length() >= 300f && WalkMap.AngleDeg(net, key) > 70f };
    }

    private static Result HoldRaw(WalkMap map, WalkMap.RoomMap rm, WalkMap.Room c, Vector3 start, Vector2 key)
    {
        bool trace = Environment.GetEnvironmentVariable("WT_TRACE") is { } tr && tr.Split(' ') is { Length: 3 } tp
                     && MathF.Abs(float.Parse(tp[0]) - start.X) < 1 && MathF.Abs(float.Parse(tp[1]) - start.Z) < 1 && Keys.First(k => k.Name == tp[2]).Dir == key;
        var at = start;
        Vector2? follow = null;
        var trail = new List<Vector3> { at };
        bool zig = false;
        for (int n = 0; n < 80; n++)
        {
            var m = map.CursorStep(at, key.X, key.Y, follow);
            if (!m.Moved)
            {
                if (trace) Console.WriteLine($"    blocked at ({at.X:F0}, {at.Z:F0})");
                if (n == 0) return new(0, false, false, false, at);
                return new(n, false, WayOn(map, at, key, follow ?? key), zig, at);
            }
            at = m.To; follow = m.Heading;
            if (trace) Console.WriteLine($"    step {n + 1}: ({at.X:F0}, {at.Y:F0}, {at.Z:F0}) heading ({m.Heading.X:F2}, {m.Heading.Y:F2}) walked {m.Walked:F0} width {map.WidthAt(at, m.Heading):F0}");
            if (trail.Count >= 2 && Vector3.Distance(trail[^2], at) < 30f) zig = true;
            trail.Add(at);
            if (!ReferenceEquals(map.SpaceAt(rm, at), c)) return new(n + 1, true, false, zig, at);
        }
        return new(80, false, false, zig, at);
    }

    /// <summary>A person would have expected it to go on: 1.5 m of floor straight on (within 30 degrees of the key), or — in a
    /// NARROW way (under 3.5 m across) — the way going on ahead (within 45 degrees of the last step, 100 of the key). Stopping
    /// at the far wall of a wide hall crossed sideways is right, not stuck.</summary>
    private static bool WayOn(WalkMap map, Vector3 at, Vector2 key, Vector2 last)
    {
        bool narrow = map.WidthAt(at, last) < 350f;
        for (int deg = 0; deg < 360; deg += 5)
        {
            float r = deg * MathF.PI / 180f;
            var d = new Vector2(MathF.Sin(r), -MathF.Cos(r));
            bool straight = WalkMap.AngleDeg(d, key) <= 30f;
            bool ahead = narrow && WalkMap.AngleDeg(d, last) <= 45f && WalkMap.AngleDeg(d, key) <= 100f;
            if ((straight || ahead) && map.WalkAlong(at, d, 150f, out _) >= 150f) return true;
        }
        return false;
    }
}
