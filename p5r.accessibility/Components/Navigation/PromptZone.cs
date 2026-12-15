using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// WHERE, AND FACING WHICH WAY, THE GAME RAISES A PROMPT (RE_FINDINGS §112; Haru, 2026-11-01: "the auto walks or navagation that doesn't
/// end with the check"). The game's own test, FUN_1410A7370 and FUN_1410A6730, against a hit record (<see cref="Native.HitRecords"/>):
///   shape 1  a circle: Joker within its radius; mode 1: the centre no more than 90 degrees off his facing; any other mode: any facing.
///   shape 2  a quad of triangles C0 C1 C2 and C1 C3 C2: Joker over it; mode 0: any facing; mode 1: the centre within 60 degrees of his
///            facing; modes 2 - 5: his facing within 60 degrees of the way from the zone's centre to the middle of one of its EDGES
///            (C0 C1, C1 C3, C3 C2, C2 C0), wherever in the zone he stands; a mode with bit 0x80: any edge but that one.
/// The hold is 1/6 s (FUN_14113C480), so the prompt follows at once.
/// ⚠ A trigger is often NOT at the thing: Shelf 1 stands at (2620, -3683), its trigger is centred 76 cm off in front of it; a door's a
/// meter before the door. 1,847 of the FBN's 4,618 triggers want a facing, 1,545 of those an edge's. The walk used to go to the thing and
/// turn toward it: 68 of 109 walks in the logs ended with no prompt.
/// A PERSON (FUN_1410E71B0): within their talk radius (120 - 200 cm live, the row's own), and they stand within 70 degrees of his facing (cos 0.342). The walk used to end ON
/// them: the rail has no collision, and with no distance between them there is no facing. So a ring before them: <see cref="Around"/>. And past their INNER radius
/// (FUN_1410F7640, often 0) they must face HIM: within half their view angle (entry + 0x128 degrees x pi / 360, against the cosine the game keeps at entry + 0x264) -
/// Iwai behind his counter, view 90: no prompt 57 degrees off his facing (Haru's two walks in the airsoft shop, 2026-11-28; RE §143). The ring holds only that cone.
/// A CHEST (FUN_1410A5E60): within 120 cm any facing, out to 200 cm within 60 degrees: <see cref="AChest"/>.
/// Pure (modtests).
/// </summary>
internal readonly record struct PromptZone(int Shape, int Mode, Vector2 Centre, float Radius, Vector2 C0, Vector2 C1, Vector2 C2, Vector2 C3, bool IsHook = false, float AnchorY = float.NaN,
    Vector2 Forward = default, float ViewCos = -2f, float Inner = 0f)
{
    internal const int Circle = 1, Quad = 2, Ring = 3, ToPoint = -1;
    private const float EdgeCos = 0.5f;   // cos 60
    private const float TalkCos = 0.342f, RingInner = 85f, RingOuter = 115f, ChestNear = 120f;

    /// <summary>A place to stand in: not only a way to face.</summary>
    internal bool HasArea => Shape is Circle or Quad or Ring;

    /// <summary>A person at (x, z): stand at talking distance, a body clear of them. <paramref name="talkRadius"/>: theirs, read live (0 = not known).</summary>
    internal static PromptZone Around(float x, float z, float talkRadius = 0f)
        => new(Ring, 1, new(x, z), talkRadius >= RingInner + 20f ? talkRadius - 5f : RingOuter, default, default, default, default);

    /// <summary>A person who must FACE Joker to be talked to: <paramref name="forward"/> their facing (x, z), <paramref name="viewDegrees"/> their whole view
    /// angle (360 or more: any side), <paramref name="inner"/> the radius inside which any side does.</summary>
    internal static PromptZone Around(float x, float z, float talkRadius, Vector2? forward, float viewDegrees, float inner)
    {
        var ring = Around(x, z, talkRadius);
        if (forward is not { } f || f.LengthSquared() < 0.25f || !(viewDegrees > 0f && viewDegrees < 360f)) return ring;
        return ring with { Forward = Vector2.Normalize(f), ViewCos = MathF.Cos(viewDegrees * MathF.PI / 360f), Inner = MathF.Max(0f, inner) };
    }

    /// <summary>The person sees a point there: no view limit, inside their inner radius, or within their view cone (the game's test is strict).</summary>
    internal bool InView(float x, float z)
    {
        if (ViewCos < -1f) return true;
        var way = new Vector2(x, z) - Centre;
        if (way.Length() < Inner) return true;
        return Vector2.Dot(Forward, Unit(way)) > ViewCos;
    }

    /// <summary>A Grappling Hook's anchor at (x, y, z). The game offers the hook only while the anchor is on screen (FUN_141126360 -> FUN_141062A00). Live, the Annex's return hook
    /// (2026-11-02): Joker facing it, camera west, no prompt and V did nothing; the camera turned east, "Grapple: V" at once. The East Building's, 12 m up at 6 m: not until the view
    /// was tilted up. The player moves the camera, told where the hook is (<see cref="GrappleGuide"/>).</summary>
    internal static PromptZone Anchor(float x, float y, float z) => Toward(x, z) with { IsHook = true, AnchorY = y };

    /// <summary>Too high to be on screen with the camera level, from a stop at (x, y, z)? 25 degrees up was on screen (the Annex), 44 not offered (the East Building's far edge).</summary>
    internal bool AnchorHigh(float x, float y, float z)
        => IsHook && !float.IsNaN(AnchorY) && AnchorY - y > Vector2.Distance(new(x, z), Centre) * HighAnchorSlope;
    private const float HighAnchorSlope = 0.6f;   // 31 degrees

    /// <summary>A chest at (x, z): within its near radius, facing it.</summary>
    internal static PromptZone AChest(float x, float z) => new(Circle, 1, new(x, z), ChestNear, default, default, default, default);

    /// <summary>Close enough for the game, wherever the walk would rather stop: a person's ring holds anything within its outer edge.</summary>
    internal bool Reaches(float x, float z) => Shape == Ring ? Vector2.Distance(new(x, z), Centre) < Radius && InView(x, z) : Contains(x, z);

    /// <summary>The point the stop should be nearest: the zone's centre; for a person, the ring's middle on his side of them, or the walk goes round them.</summary>
    internal Vector2 AimFrom(float x, float z)
    {
        if (Shape != Ring) return Centre;
        var way = Unit(new Vector2(x, z) - Centre);
        // a person who must face him: his side of them turned into their view cone, its nearer edge with a fifth of the angle to spare
        if (ViewCos >= -1f && Vector2.Dot(Forward, way) <= ViewCos)
        {
            float half = MathF.Acos(Math.Clamp(ViewCos, -1f, 1f)) * 0.8f;
            var fwd = Forward;
            Vector2 Turn(float a) => new(fwd.X * MathF.Cos(a) - fwd.Y * MathF.Sin(a), fwd.X * MathF.Sin(a) + fwd.Y * MathF.Cos(a));
            var left = Turn(half);
            var right = Turn(-half);
            way = Vector2.Dot(left, way) >= Vector2.Dot(right, way) ? left : right;
        }
        return Centre + way * ((RingInner + RingOuter) * 0.5f);
    }

    /// <summary>No area, only a facing: the Grappling Hook, whose game test wants the anchor ahead of him (FUN_1410ADCF0: the dot above 0).</summary>
    internal static PromptZone Toward(float x, float z) => new(ToPoint, 1, new(x, z), 0f, default, default, default, default);

    internal bool Contains(float x, float z)
    {
        var p = new Vector2(x, z);
        return Shape switch
        {
            Circle => Vector2.Distance(p, Centre) < Radius,
            Quad => InTriangle(p, C0, C1, C2) || InTriangle(p, C1, C3, C2),
            Ring => Vector2.Distance(p, Centre) >= RingInner && Vector2.Distance(p, Centre) < Radius && InView(x, z),
            ToPoint => true,
            _ => false,
        };
    }

    /// <summary>Well inside: every side of a small square round the point. A stop right on the zone's edge is one rounding away from outside.</summary>
    internal bool ContainsWell(float x, float z, float margin)
        => Contains(x + margin, z + margin) && Contains(x - margin, z + margin) && Contains(x + margin, z - margin) && Contains(x - margin, z - margin);

    private uint Mask
    {
        get
        {
            int m = Mode & 0x7F;
            if (Mode < 0x80) return 1u << (Mode & 0x1F);
            return (m == 2 ? 0u : 4u) | (m == 3 ? 0u : 8u) | (m == 4 ? 0u : 0x10u) | (m == 5 ? 0u : 0x20u);
        }
    }

    private static Vector2 Unit(Vector2 v) => v.LengthSquared() > 1e-6f ? Vector2.Normalize(v) : Vector2.Zero;

    private Vector2 EdgeWay(uint bit) => bit switch
    {
        4u => Unit((C0 + C1) * 0.5f - Centre),
        8u => Unit((C1 + C3) * 0.5f - Centre),
        0x10u => Unit((C3 + C2) * 0.5f - Centre),
        _ => Unit((C2 + C0) * 0.5f - Centre),
    };

    /// <summary>Does the game take this facing, standing there? (fx, fz) = a unit vector.</summary>
    internal bool FacingOk(float x, float z, float fx, float fz)
    {
        var f = new Vector2(fx, fz);
        if (Shape == ToPoint) return Vector2.Dot(Centre - new Vector2(x, z), f) > 0f;
        if (Shape == Ring) return Vector2.Dot(Unit(Centre - new Vector2(x, z)), f) >= TalkCos;
        if ((Mode & 0x7F) == 0) return true;
        if (Shape == Circle) return Mode != 1 || Vector2.Dot(Centre - new Vector2(x, z), f) >= 0f;
        if (Shape != Quad) return true;
        uint mask = Mask;
        if ((mask & 2u) != 0 && Vector2.Dot(Unit(Centre - new Vector2(x, z)), f) >= EdgeCos) return true;
        foreach (uint bit in new[] { 4u, 8u, 0x10u, 0x20u })
            if ((mask & bit) != 0 && Vector2.Dot(EdgeWay(bit), f) >= EdgeCos) return true;
        return false;
    }

    /// <summary>The way to turn standing there, as a unit vector; null = any facing does, or the zone gives no way (he stands on its centre).</summary>
    internal Vector2? FaceFrom(float x, float z)
    {
        Vector2 way = Vector2.Zero;
        if (Shape is ToPoint or Circle or Ring)
        {
            if (Shape == Circle && Mode != 1) return null;
            way = Unit(Centre - new Vector2(x, z));
        }
        else if (Shape == Quad)
        {
            if ((Mode & 0x7F) == 0) return null;
            uint mask = Mask;
            if ((mask & 2u) != 0) way = Unit(Centre - new Vector2(x, z));
            else foreach (uint bit in new[] { 4u, 8u, 0x10u, 0x20u })
                    if ((mask & bit) != 0) { way = EdgeWay(bit); break; }
        }
        return way == Vector2.Zero ? null : way;
    }

    /// <summary>SQUARE TO THE LEDGE: the outward way of the quad's edge nearest <paramref name="way"/> (a unit vector), when <paramref name="way"/> is
    /// <paramref name="minDeg"/> or more off it; null = a quad's way that is square already, or no quad. A Climb's or Jump Down's way toward its
    /// pair's spot can run slant across its ledge, and the game's Jump Down test casts 50 cm along it for the ledge's lip (RE §129): 155_5's Jump
    /// Down 12, 41 degrees off, met the lip at 48 cm from the stop - and past 50 once his body stood where the game put it, no prompt.</summary>
    internal Vector2? SquareTo(Vector2 way, float minDeg)
    {
        if (Shape != Quad || way.LengthSquared() < 1e-6f) return null;
        way = Vector2.Normalize(way);
        var mid = (C0 + C1 + C2 + C3) * 0.25f;
        Vector2? best = null;
        float bestDot = -2f;
        foreach (var (a, b) in new[] { (C0, C1), (C1, C3), (C3, C2), (C2, C0) })
        {
            var edge = b - a;
            if (edge.LengthSquared() < 1f) continue;
            var n = Vector2.Normalize(new Vector2(edge.Y, -edge.X));
            if (Vector2.Dot(n, (a + b) * 0.5f - mid) < 0f) n = -n;
            float d = Vector2.Dot(n, way);
            if (d > bestDot) (bestDot, best) = (d, n);
        }
        return best is { } sq && bestDot <= MathF.Cos(minDeg * MathF.PI / 180f) ? sq : null;
    }

    /// <summary>Does the line from <paramref name="from"/> along <paramref name="way"/>, <paramref name="length"/> long, cross one of the quad's edges?
    /// The game's zone test for a Climb or a Jump Down (FUN_1410AD4B0): his facing's 20 m ray must cross an edge of the PAIR's quad.</summary>
    internal bool CrossedBy(Vector2 from, Vector2 way, float length)
    {
        if (Shape != Quad || way.LengthSquared() < 1e-6f) return false;
        var to = from + Vector2.Normalize(way) * length;
        foreach (var (a, b) in new[] { (C0, C1), (C1, C3), (C3, C2), (C2, C0) })
            if (SegmentsCross(from, to, a, b)) return true;
        return false;
    }

    private static bool SegmentsCross(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
    {
        static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
        var r = q - p; var s = b - a;
        float den = Cross(r, s);
        if (MathF.Abs(den) < 1e-6f) return false;
        float t = Cross(a - p, s) / den, u = Cross(a - p, r) / den;
        return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
    }

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float Side(Vector2 u, Vector2 v) => (p.X - v.X) * (u.Y - v.Y) - (u.X - v.X) * (p.Y - v.Y);
        float d1 = Side(a, b), d2 = Side(b, c), d3 = Side(c, a);
        return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
    }
}
