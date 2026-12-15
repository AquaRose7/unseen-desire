using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// OPENINGS (Haru, 2026-11-05: "a switch wind sound when a direction was blocked by a wall then it unblocks"): which ways just OPENED
/// beside Joker as he walks — a wall he walked along ends in a way through. Fed one poll at a time with where he is and a measure of
/// the walkable distance (the wall sounds' own, WalkMap.ClearDistance, and the lasers); it answers the WORLD directions that opened
/// this poll. Pure (modtests: OpeningRulesTests). OpeningWinds plays them, each from its direction against the camera.
///
/// EIGHT fixed directions on the ground, every 45 degrees — not the camera's four sides: with the camera at 45 degrees to a corridor
/// no side looked straight into its doors, and a door was never told (the first tests). The camera only places the sound.
///
/// What Haru wanted kept out: a crowded room's clutter, a small object that blocks a step or two, and every way "opening" after a
/// jump or a climb. Hence: a direction counts as walled only after he has walked ALONG its wall (<see cref="Tuning.AlongCm"/>) with
/// no gap that opens past the room's wall range (clutter has such gaps); it opens only by a JUMP, from one poll to the next, to a
/// way reaching past the farthest the wall has been (a pedestal's end against the wall behind it is no way), as wide as he is,
/// while he walks PAST it (across it, within 30 degrees); after a wind its neighbours keep quiet for a few meters; and any jump,
/// climb, teleport, fall or load starts everything over with nothing walled.
///
/// Haru's first test (2026-11-06, Madarame's Main Treasure Hall: "sometimes an opening don't sound"): the way had to reach the
/// room's whole wall range (up to 7 m) — a door into a shallower side room never counted as open; the width was probed only ahead
/// of him — at a run (about 50 cm a poll) a 1.2 m door failed it; and any change of 80 cm in the wall's distance (a plant against
/// the wall) started the walk along it over. Now: the way is measured against the wall, the width both ways from where he stands,
/// and objects against a wall keep it walled.
///
/// Haru's second test (2026-11-06, the same hall: "south of me is wall but when I go left an open way will appear … the sound won't
/// play"): he stood beside the wall and walked 1.6 m to the way — the 3 m the pillars had asked for. Now TWO lengths: the wall he
/// STANDS beside when he starts walking (after standing still, a load, a menu, a climb — <see cref="Tuning.StartCm"/>, one step), and
/// every wall that began after an open stretch while he walked (<see cref="Tuning.AlongCm"/>, 3 m). A short length for every wall
/// whose start he did not pass laterally was tried: a crowded shop floor went from 14 to 23 winds a 100 m (the sweep, F051_021).
///
/// Haru's third test (2026-11-06, the west room's corner, 153_9): a corner cut at a slant opens over a step or two (50, 170, 290,
/// 430 cm) — whether one poll's jump made 1.2 m depended on where his running steps fell: "sometimes didn't start". Now a way is a
/// reading that leaves the wall's LINE outward and reaches past it within <see cref="Tuning.RampCm"/> of walking. And a small object
/// he had stopped beside counted as the wall he stands beside: its end played "left" with the room's wall 5 m off. Now that wall
/// must also reach <see cref="Tuning.BehindCm"/> behind him.
///
/// Haru's ruling (2026-11-06): "winds can be fine no matter the count as long as they are real ways so we don't leave important
/// places or real turns". So a REAL WAY (the caller's <c>realWay</c>: in a Palace, the walk map's room cut says the space beyond is
/// another room, corridor or passage, or he walks a corridor or passage himself) is told after any wall he walked beside and
/// whatever the quiet — only a wind for the same way twice is kept out (<see cref="Tuning.DedupeCm"/>). The careful rules (the 3 m
/// wall, the 6 m quiet) are left for ways back into the same room: a room's pillars and clutter, and where there is no room cut.
/// </summary>
internal sealed class OpeningRules
{
    /// <param name="BlockMinCm">The wall range's floor: a direction nearer than the range is WALLED.</param>
    /// <param name="BlockMaxCm">… and its ceiling (a wide street).</param>
    /// <param name="BlockSpan">The range as a share of the narrowest span (a direction and its opposite). The wall sounds' 0.6 left the far
    /// wall of a 4 m corridor walked along its other side out (never a wall, so none of its ways told): 1.0 since the night of
    /// 2026-11-06 (the sweep's real ways told: 72 % at 0.6, 86 % at 1.0).</param>
    /// <param name="AlongCm">How far he must move along a wall that began after an open stretch while he walked (a pillar, a crate) before it counts.</param>
    /// <param name="StartCm">How far along the wall he stood beside when he started walking (still for <see cref="StillPolls"/> polls, or just reset).</param>
    /// <param name="WidthCm">How wide the way must be: measured in steps of an eighth of it, ahead of him and behind, from where he stands.</param>
    /// <param name="DepthCm">How deep the way must reach at least …</param>
    /// <param name="DepthPastCm">… and how far past the wall's line (and the farthest it has been while he walked along it).</param>
    /// <param name="QuietCm">After a wind, the directions within 60 degrees of it wait this far.</param>
    /// <param name="JumpCm">A move longer than this between two polls is a teleport or a jump: start over.</param>
    /// <param name="RiseCm">So is a rise or drop of more than this within <see cref="RisePolls"/> polls (a climb, a fall, stairs).</param>
    /// <param name="MaxRangeCm">The farthest any measure looks.</param>
    /// <param name="LineCm">A reading within this of the wall's line is the wall (a wall walked at a slant drifts); farther out, off it.</param>
    /// <param name="RampCm">The way must be reached within this much walking after the reading left the wall's line: a corner cut at a
    /// slant opens over a step or two (Haru, 2026-11-06: at a run "the right free sound sometimes didn't start"); a room widening
    /// slowly never leaves the line.</param>
    /// <param name="BehindCm">The wall he STANDS beside must reach this far behind him along his walk: a small object is no wall
    /// (Haru, 2026-11-06: "free sound on my left while there is the wall").</param>
    /// <param name="RealAlongCm">Even a real way needs a wall this long walked beside it: a lone object standing in open floor is no wall
    /// (the sweep: a passage open to a room told "west" at every object in that room).</param>
    /// <param name="InwardCm">A reading nearer than the wall's line for this much walking is the new wall (a pedestal is shorter).</param>
    /// <param name="WayCm">After this much walking in a way, its far side is a new wall line (the way has been walked past). On foot 1.5 m
    /// since the night of 2026-11-06: at 3 m a recess (a reading 1.6 m deeper, steady) taken for a way hid a real way right after it
    /// (the sweep: Palaces' real ways told 90 -> 92 %, 1.3 % more winds; Shibuya's F001_003).</param>
    /// <param name="DedupeCm">After a wind, the directions within 60 degrees of it keep quiet this far even for a real way: one
    /// door seen by two neighbouring directions is one wind.</param>
    internal readonly record struct Tuning(float BlockMinCm, float BlockMaxCm, float BlockSpan, float AlongCm, float StartCm, float WidthCm,
                                           float DepthCm, float DepthPastCm, float QuietCm, float JumpCm, float RiseCm, float MaxRangeCm,
                                           float LineCm, float RampCm, float BehindCm, float DedupeCm, float WayCm, float RealAlongCm, float InwardCm);

    /// <summary>On foot. Joker's body is about 80 cm wide (pressed to a wall his centre stays 40 – 45 cm off it). 3 m along and 6 m
    /// quiet from the sweep of every Palace floor (walktest --openings, 80 km of routes): 2 m and 3 m gave 4.1 winds a 100 m and 103
    /// bursts of three in 10 m — a room's square pillars, each gap a wind; 3 m and 6 m: 3.1 a 100 m, 18 bursts, all crossroads.</summary>
    internal static readonly Tuning Foot = new(BlockMinCm: 250f, BlockMaxCm: 700f, BlockSpan: 1.0f, AlongCm: 300f, StartCm: 30f, WidthCm: 80f,
                                              DepthCm: 200f, DepthPastCm: 120f, QuietCm: 600f, JumpCm: 250f, RiseCm: 50f, MaxRangeCm: 1000f,
                                              LineCm: 80f, RampCm: 80f, BehindCm: 100f, DedupeCm: 150f, WayCm: 150f, RealAlongCm: 60f, InwardCm: 150f);

    /// <summary>The Mementos car: ~17 m a second, a wide track (the wall sounds' own 1.2 x span there).</summary>
    internal static readonly Tuning Car = new(BlockMinCm: 600f, BlockMaxCm: 2000f, BlockSpan: 1.2f, AlongCm: 800f, StartCm: 200f, WidthCm: 300f,
                                             DepthCm: 600f, DepthPastCm: 400f, QuietCm: 1500f, JumpCm: 800f, RiseCm: 150f, MaxRangeCm: 3000f,
                                             LineCm: 300f, RampCm: 300f, BehindCm: 400f, DedupeCm: 600f, WayCm: 1000f, RealAlongCm: 400f, InwardCm: 600f);

    /// <summary>The polls (80 ms each, half a second) a rise is measured over: a slow climb rises less than RiseCm a poll.</summary>
    internal const int RisePolls = 6;

    private const float PastSin = 0.5f;      // sin 30: he walks PAST a direction when his walk is within 30 degrees of across it
    private const float NearCos = 0.5f;      // cos 60: the directions a wind quiets

    /// <summary>The eight directions, every 45 degrees from +x.</summary>
    internal static readonly Vector2[] Directions = Enumerable.Range(0, 8)
        .Select(i => new Vector2(MathF.Round(MathF.Cos(i * MathF.PI / 4f), 6), MathF.Round(MathF.Sin(i * MathF.PI / 4f), 6))).ToArray();

    private sealed class Track
    {
        public Vector2 Dir;
        public float Along, Wall = float.NaN, Line = float.NaN, Far, Quiet, Dedupe;
        public float Off = -1f;  // how far he has walked since the reading left the wall's line outward (-1: on the line)
        public float Prev = float.NaN, WayWalk;   // last poll's reading; how far he has walked in the way now
        public float In;         // how far ALONG the wall (net: back and forth cancels) he has gone with the reading off the line INWARD
        public bool Armed;
        public bool InWay;       // the ray is in a way now, until it comes back to a wall
        public bool AfterGap;    // this wall began after an open stretch while he walked: the long length (false: he stood beside it)
    }

    private readonly Track[] _tracks = Directions.Select(d => new Track { Dir = d }).ToArray();
    private readonly float[] _d = new float[8];                  // this poll's eight readings (one array, not one a poll)
    private static readonly float[] Beyonds = { 150f, 300f }, Signs = { 1f, -1f };
    private Vector3? _last;
    private readonly Queue<float> _heights = new();
    private int _still;

    /// <summary>Polls (80 ms) standing still after which the walls beside him are walls he STANDS beside: the short length.</summary>
    internal const int StillPolls = 4;

    /// <summary>⚠ TEMPORARY PROBE (Haru's first test, 2026-11-06: "sometimes an opening don't sound"): the ways that opened beside him this
    /// poll and were NOT told, with why. Remove once Haru's tests have answered it.</summary>
    internal readonly List<(Vector2 Dir, string Why)> NotTold = new();

    /// <summary>One direction's state, for the offline sweep's reasons (walktest --openings): the wall's line, the farthest it has
    /// been, in a way, how far off the line, armed.</summary>
    internal (float Line, float Far, bool InWay, float Off, bool Armed) State(Vector2 dir)
    {
        var tr = _tracks.OrderByDescending(x => Vector2.Dot(x.Dir, dir)).First();
        return (tr.Line, tr.Far, tr.InWay, tr.Off, tr.Armed);
    }

    /// <summary>The armed directions now, for the log.</summary>
    internal IEnumerable<(Vector2 Dir, float Wall)> Armed => _tracks.Where(t => t.Armed).Select(t => (t.Dir, t.Wall));

    /// <summary>Nothing walled, nothing remembered: after a jump, a climb, a load, a menu.</summary>
    internal void Reset()
    {
        foreach (var t in _tracks)
        {
            t.Along = t.Quiet = t.Far = t.Dedupe = t.WayWalk = t.In = 0f; t.Wall = t.Line = t.Prev = float.NaN; t.Off = -1f;
            t.Armed = t.InWay = t.AfterGap = false;
        }
        _last = null;
        _heights.Clear();
        _still = 0;
    }

    /// <summary>One poll. <paramref name="clear"/> = the walkable distance from a point along a unit (x, z) direction (cm, at most
    /// <see cref="Tuning.MaxRangeCm"/>; 0 from inside a wall). <paramref name="realWay"/> (here, a point just inside the way): is it
    /// a real way — another room, corridor or passage — when known (null: never known, the careful rules). Returns the world
    /// directions that opened.</summary>
    internal List<Vector2> Step(Vector3 here, Func<Vector3, Vector2, float> clear, in Tuning t, Func<Vector3, Vector3, bool>? realWay = null)
    {
        var opened = new List<Vector2>();
        NotTold.Clear();
        Vector2 move = Vector2.Zero;
        if (_last is { } last)
        {
            move = new Vector2(here.X - last.X, here.Z - last.Z);
            if (move.Length() > t.JumpCm || MathF.Abs(here.Y - last.Y) > t.RiseCm) { Reset(); _last = here; _heights.Enqueue(here.Y); return opened; }
        }
        _heights.Enqueue(here.Y);
        if (_heights.Count > RisePolls) _heights.Dequeue();
        if (_heights.Max() - _heights.Min() > t.RiseCm) { Reset(); _last = here; _heights.Enqueue(here.Y); return opened; }
        bool first = _last == null;
        _last = here;

        var d = _d;
        for (int i = 0; i < 8; i++) d[i] = clear(here, _tracks[i].Dir);
        // the space, as the wall sounds measure it: the narrowest span across him
        float span = float.PositiveInfinity;
        for (int i = 0; i < 4; i++) span = MathF.Min(span, d[i] + d[i + 4]);
        float block = Math.Clamp(span * t.BlockSpan, t.BlockMinCm, t.BlockMaxCm);
        float moved = move.Length();
        Vector2 walk = moved > 1f ? move / moved : Vector2.Zero;
        _still = moved < 2f ? _still + 1 : 0;
        if (_still == StillPolls)
            foreach (var tr in _tracks) tr.AfterGap = false;      // standing: the walls beside him now are the ones he starts from

        for (int i = 0; i < 8; i++)
        {
            var tr = _tracks[i];
            if (tr.Quiet > 0f) tr.Quiet -= moved;
            if (tr.Dedupe > 0f) tr.Dedupe -= moved;
            Vector2 sideways = move - Vector2.Dot(move, tr.Dir) * tr.Dir;   // his walk ALONG this direction's wall
            float along = sideways.Length();
            bool walled = d[i] < block;
            bool past = moved > 1f && MathF.Abs(Vector2.Dot(walk, tr.Dir)) <= PastSin;

            if (tr.InWay)
            {
                // in a way until the ray comes back to a wall — back where the old one was, or the way's far edge at any distance (the
                // reading closes in by more than a step's tolerance), or a new wall line after WayCm walked in it (the sweep: 196 of
                // 553 real ways missed because the wall beyond a door stood farther out and the way never ended); the wall after it
                // began after an open stretch
                float back = MathF.Max(t.DepthCm, MathF.Max(tr.Line, tr.Far) + t.DepthPastCm);
                tr.WayWalk += along;
                bool closes = float.IsFinite(tr.Prev) && d[i] < tr.Prev - t.LineCm;
                if (walled && (!(d[i] >= back) || closes || tr.WayWalk >= t.WayCm))
                { tr.InWay = false; tr.Along = tr.Far = tr.In = 0f; tr.Wall = tr.Line = d[i]; tr.Off = -1f; }
                tr.AfterGap = _still < StillPolls;
                tr.Prev = d[i];
                continue;
            }

            // the wall's own LINE: it follows a wall walked at a slant; a reading off it inward (an object in front) leaves it — until
            // the nearer reading has gone on for InwardCm of walking: then it IS the wall (the space narrowed; the sweep, the night of
            // 2026-11-06: a line kept on a far wall 5.4 m off while the wall beside him ran at 80 cm made its doors look shallow).
            // One off it outward starts the count of how far he walks until it is a way.
            if (walled && (float.IsNaN(tr.Line) || MathF.Abs(d[i] - tr.Line) <= t.LineCm)) { tr.Line = d[i]; tr.Off = -1f; tr.In = 0f; }
            else if (float.IsFinite(tr.Line) && d[i] > tr.Line + t.LineCm) { tr.Off = tr.Off < 0f ? 0f : tr.Off + along; tr.In = 0f; }
            else if (walled && float.IsFinite(tr.Line) && d[i] < tr.Line - t.LineCm)
            {
                // NET along the wall: walking up to an object and back past it again is no longer wall (Haru's west-room run, replayed
                // at a run: the object at the top counted 1.5 m out and back, became the wall, and its end played "left" again)
                tr.In += move.X * -tr.Dir.Y + move.Y * tr.Dir.X;
                if (MathF.Abs(tr.In) >= t.InwardCm) { tr.Line = d[i]; tr.Far = MathF.Min(tr.Far, d[i]); tr.Off = -1f; tr.In = 0f; }
            }
            // the way must reach past the wall's line AND the farthest it has been while he walked along it: past a pedestal standing
            // against the wall, the wall behind it is no way through
            float need = MathF.Max(t.DepthCm, MathF.Max(tr.Line, tr.Far) + t.DepthPastCm);

            if (!first && tr.Off >= 0f && tr.Off <= t.RampCm && d[i] >= need)   // a WAY: past the line within a step or two
            {
                // a REAL way (another room, corridor or passage beyond; or he walks a corridor): 1.5 m and 3 m past the wall's line,
                // inside the way — just past the line can still be the room's own edge
                bool real = false;
                if (past && realWay != null && tr.Along >= t.RealAlongCm)
                    foreach (float beyond in Beyonds)
                    {
                        float inside = MathF.Min(d[i] - 10f, MathF.Max(tr.Line, tr.Far) + beyond);
                        if (realWay(here, new Vector3(here.X + tr.Dir.X * inside, here.Y, here.Z + tr.Dir.Y * inside))) { real = true; break; }
                    }
                if (tr.Armed || real)
                {
                    bool wide = past && Wide(here, tr.Dir, sideways / along, need, clear, t);
                    if (!wide && past) NotTold.Add((tr.Dir, "narrower than him"));   // (not past: a diagonal seeing a way ahead or behind — no line)
                    if (wide)
                    {
                        bool waits = tr.Dedupe > 0f || (!real && tr.Quiet > 0f);
                        if (waits) NotTold.Add((tr.Dir, tr.Dedupe > 0f ? "told just now by its neighbour" : $"quiet for {tr.Quiet / 100f:F1} m more"));
                        if (!waits && !opened.Any(o => Vector2.Dot(o, tr.Dir) > NearCos)) opened.Add(tr.Dir);
                        foreach (var n in _tracks)
                            if (Vector2.Dot(n.Dir, tr.Dir) > NearCos) { n.Armed = false; n.Along = n.Far = 0f; n.Quiet = t.QuietCm; n.Dedupe = t.DedupeCm; }
                    }
                }
                else if (past)
                    NotTold.Add((tr.Dir, !tr.AfterGap && tr.Along >= t.StartCm
                        ? $"the wall he stood beside did not reach {t.BehindCm / 100f:F1} m behind him; {tr.Line:F0} to {d[i]:F0} cm"
                        : $"walked {tr.Along / 100f:F1} m along its wall, not {(tr.AfterGap ? t.AlongCm : t.StartCm) / 100f:F1}; {tr.Line:F0} to {d[i]:F0} cm"));
                tr.Armed = false; tr.Along = tr.Far = 0f; tr.Off = -1f;
                tr.InWay = true; tr.WayWalk = 0f;
                tr.AfterGap = true;
                tr.Prev = d[i];
                continue;
            }
            if (walled)
            {
                // a reading off the line OUTWARD that did not become a way within the ramp is the wall now (a shallow recess), as an inward
                // one becomes it after InwardCm: a line kept on objects 80 cm off while the wall stood at 190 let the ramp run out, and the
                // door further on was never told (the sweep, the night of 2026-11-06, F151_014)
                if (tr.Off > t.RampCm) { tr.Line = d[i]; tr.Off = -1f; tr.In = 0f; }
                tr.Along += along;
                // the farthest the wall has been, FADING as he walks (a meter a meter): only the last steps' wall guards a pedestal's end —
                // kept whole it grew over a long walk and asked a later way to be deeper than it was (the sweep: 104 of 553 missed)
                if (past) tr.Far = MathF.Max(tr.Far - along, d[i]);   // only while he walks along it (head-on it nears)
                tr.Wall = d[i];
                if (!tr.Armed)
                {
                    bool standing = !tr.AfterGap;
                    if (tr.Along >= (standing ? t.StartCm : t.AlongCm) && (!standing || WallBehind(here, tr.Dir, walk, d[i], clear, t)))
                        tr.Armed = true;
                }
            }
            else if (!(tr.Off >= 0f && tr.Off <= t.RampCm))
            {
                // open past the room's range: the next wall began after an open stretch — the long length (unless he stands still).
                // (A RAMP in progress — off the line, not yet deep enough — keeps its line: a corner cut at a slant beside a wall 3 m
                // off read past the range on its way and lost its wind; review, the night of 2026-11-06.)
                tr.Armed = false; tr.Along = tr.Far = 0f; tr.Line = float.NaN; tr.Off = -1f;
                tr.AfterGap = _still < StillPolls;
            }
            tr.Prev = d[i];
        }
        return opened;
    }

    /// <summary>Does the wall he stands beside reach <see cref="Tuning.BehindCm"/> behind him along his walk, at about the same
    /// distance: a wall, not a small object he stopped next to.</summary>
    private static bool WallBehind(Vector3 here, Vector2 dir, Vector2 walk, float d, Func<Vector3, Vector2, float> clear, in Tuning t)
    {
        if (walk == Vector2.Zero) return false;
        var p = new Vector3(here.X - walk.X * t.BehindCm, here.Y, here.Z - walk.Y * t.BehindCm);
        float b = clear(p, dir);
        return b > 0f && MathF.Abs(b - d) <= t.LineCm;
    }

    /// <summary>Is the way as wide as he is: the same depth reached in steps of an eighth of the width ahead of him along his walk
    /// and behind him, from where he stands (he may be anywhere in the doorway when it first shows: at a run 50 cm into it).</summary>
    private static bool Wide(Vector3 here, Vector2 dir, Vector2 walk, float need, Func<Vector3, Vector2, float> clear, in Tuning t)
    {
        float step = t.WidthCm / 8f, width = step;          // his own line is open: one step's worth
        foreach (float sign in Signs)
            for (float s = step; s <= t.WidthCm && width < t.WidthCm; s += step)
            {
                var p = new Vector3(here.X + sign * walk.X * s, here.Y, here.Z + sign * walk.Y * s);
                if (clear(p, dir) < need) break;
                width += step;
            }
        return width >= t.WidthCm;
    }

    /// <summary>The distance along a ray from <paramref name="o"/> (unit <paramref name="d"/>) to a laser's rectangle, its corners
    /// A, B, C, D (A B D C goes round it, as BeamLine.Beam): 0 from inside it, infinity when the ray misses it.</summary>
    internal static float RayToQuad(Vector2 o, Vector2 d, Vector2 a, Vector2 b, Vector2 c, Vector2 dd)
    {
        Vector2[] ring = { a, b, dd, c };
        if (Inside(o, ring)) return 0f;
        float best = float.PositiveInfinity;
        for (int i = 0; i < 4; i++)
        {
            Vector2 p = ring[i], q = ring[(i + 1) % 4], e = q - p;
            float den = d.X * e.Y - d.Y * e.X;
            if (MathF.Abs(den) < 1e-6f) continue;
            Vector2 w = p - o;
            float s = (w.X * e.Y - w.Y * e.X) / den;          // along the ray
            float u = (w.X * d.Y - w.Y * d.X) / den;          // along the edge
            if (s >= 0f && u >= 0f && u <= 1f && s < best) best = s;
        }
        return best;
    }

    private static bool Inside(Vector2 p, Vector2[] ring)
    {
        bool inside = false;
        for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
            if ((ring[i].Y > p.Y) != (ring[j].Y > p.Y) &&
                p.X < (ring[j].X - ring[i].X) * (p.Y - ring[i].Y) / (ring[j].Y - ring[i].Y) + ring[i].X) inside = !inside;
        return inside;
    }
}
