namespace p5r.accessibility.Components;

/// <summary>
/// The darts board's geometry, pure (modtests): which of the game's 80 REGIONS holds a point, and their names. A region is
/// a ring wedge given by two edge segments A→B and C→D on its two radial sides (8 floats, DARTS_MAIN_TASK work + 0x404 +
/// i × 0x20); <see cref="Contains"/> is FUN_14140A950 line for line: the edges' lines meet at the board's centre O, the point's
/// distance from O lies between |A − O| and |B − O|, and its angle lies within the wedge (closer to the bisector of OA and OC
/// than OA is). Region i: ring i / 20 (0 = inner single, 1 = triple, 2 = outer single, 3 = double), its POINTS in the game's
/// byte table 0x141907530 (ring 0 = the plain numbers, clockwise from the slice below 6: 10 15 2 17 3 19 7 16 8 11 14 9 12 5
/// 20 1 18 4 13 6). RE_FINDINGS §90.
/// </summary>
internal static class DartsBoard
{
    internal const int Regions = 80, PerRing = 20;

    /// <summary>FUN_14140A950: is (px, py) inside the region whose edges are r[0..3] → r[2..3]… (x0 y0 x1 y1 x2 y2 x3 y3).</summary>
    internal static bool Contains(ReadOnlySpan<float> r, float px, float py)
    {
        float ax = r[0], ay = r[1], cx = r[4], cy = r[5];
        float ux = r[2] - ax, uy = r[3] - ay, vx = r[6] - cx, vy = r[7] - cy;
        float lu = MathF.Sqrt(MathF.Max(ux * ux + uy * uy, 0f)), lv = MathF.Sqrt(MathF.Max(vx * vx + vy * vy, 0f));
        if (lu == 0f || lv == 0f) return false;
        ux /= lu; uy /= lu; vx /= lv; vy /= lv;
        float dot = vx * ux + vy * uy, denom = 1f - dot * dot;
        if (denom == 0f) return false;
        denom = 1f / denom;
        float cv = (cx - ax) * vx + (cy - ay) * vy, cu = (cx - ax) * ux + (cy - ay) * uy;
        float t = (cu - cv * dot) * denom, s = (cu * dot - cv) * denom;
        float ox = t * ux + ax, oy = t * uy + ay;                       // where the two edge lines meet: the centre
        float ex = ox - (s * vx + cx), ey = oy - (s * vy + cy);
        if (ex * ex + ey * ey > 1e-5f) return false;
        float aox = ax - ox, aoy = ay - oy, qx = px - ox, qy = py - oy;
        float inner = MathF.Sqrt(MathF.Max(aox * aox + aoy * aoy, 0f)), dist = MathF.Sqrt(MathF.Max(qx * qx + qy * qy, 0f));
        float bx = r[2] - ox, by = r[3] - oy, outer = MathF.Sqrt(MathF.Max(bx * bx + by * by, 0f));
        if (inner > dist || dist > outer || inner == 0f || dist == 0f) return false;
        float cox = cx - ox, coy = cy - oy, lc = MathF.Sqrt(MathF.Max(cox * cox + coy * coy, 0f));
        if (lc == 0f) return false;
        float nax = aox / inner, nay = aoy / inner;
        float mx = cox / lc + nax, my = coy / lc + nay, lm = MathF.Sqrt(MathF.Max(mx * mx + my * my, 0f));
        if (lm == 0f) return false;
        mx /= lm; my /= lm;
        return nax * mx + nay * my <= qx / dist * mx + qy / dist * my;
    }

    /// <summary>The first region holding the point, or −1. <paramref name="regions"/> = 80 × 8 floats.</summary>
    internal static int Find(ReadOnlySpan<float> regions, float px, float py)
    {
        for (int i = 0; i < Regions; i++)
            if (Contains(regions.Slice(i * 8, 8), px, py)) return i;
        return -1;
    }

    /// <summary>"Triple 20", "Single 5", "Double 18" — or null when the index or its points are not a region's.</summary>
    internal static string? Name(int region, ReadOnlySpan<byte> points)
    {
        if ((uint)region >= Regions || points.Length < Regions) return null;
        int number = points[region % PerRing], ring = region / PerRing;
        if (number is < 1 or > 20) return null;
        return ring == 1 ? Triple(number) : ring == 3 ? Double(number) : Single(number);
    }

    // ── THE TARGET CURSOR (Haru, 2026-11-11: "we want to choose our target so we can know what point we are to hit") ──────────

    /// <summary>The target's rings, inside out: the inner bull, the bull, the inner single, the triple, the outer single, the double.</summary>
    internal const int TargetRings = 6;
    internal const int InnerBullRing = 0, BullRing = 1;

    /// <summary>The game's ring of a target ring (0 inner single, 1 triple, 2 outer single, 3 double), or −1 for a bull.</summary>
    internal static int GameRing(int targetRing) => targetRing switch { 2 => 0, 3 => 1, 4 => 2, 5 => 3, _ => -1 };

    /// <summary>The middle of a region: the mean of its edges' four points.</summary>
    internal static (float X, float Y) Centre(ReadOnlySpan<float> r) => ((r[0] + r[2] + r[4] + r[6]) / 4f, (r[1] + r[3] + r[5] + r[7]) / 4f);

    /// <summary>The region of <paramref name="number"/> in game ring <paramref name="gameRing"/>, or −1.</summary>
    internal static int RegionOf(int gameRing, int number, ReadOnlySpan<byte> points)
    {
        if ((uint)gameRing > 3 || points.Length < Regions) return -1;
        for (int k = 0; k < PerRing; k++)
            if (points[k] == number) return gameRing * PerRing + k;
        return -1;
    }

    /// <summary>The numbers round the board CLOCKWISE FROM THE TOP, from the game's own regions (the inner singles' middles about the
    /// board's centre; screen y down): 20, 1, 18, 4 … Empty when the board cannot be read.</summary>
    internal static int[] BoardOrder(ReadOnlySpan<float> regions, ReadOnlySpan<byte> points, float bx, float by)
    {
        if (regions.Length < Regions * 8 || points.Length < Regions) return Array.Empty<int>();
        var byAngle = new List<(float Angle, int Number)>(PerRing);
        for (int k = 0; k < PerRing; k++)
        {
            var (x, y) = Centre(regions.Slice(k * 8, 8));
            if (points[k] is < 1 or > 20 || x == bx && y == by) return Array.Empty<int>();
            float a = MathF.Atan2(x - bx, by - y);              // 0 = up, clockwise on screen
            byAngle.Add((a < 0 ? a + 2 * MathF.PI : a, points[k]));
        }
        return byAngle.OrderBy(e => e.Angle).Select(e => e.Number).ToArray();
    }

    /// <summary>"Triple 20, 60" — a target's name and its points. <paramref name="number"/> is ignored for the bulls.</summary>
    internal static string TargetName(int targetRing, int number) => targetRing switch
    {
        InnerBullRing => ModWords.Fill("darts.with_points", "{s1}, {s2}", ("s1", InnerBull), ("s2", 50)),
        BullRing => ModWords.Fill("darts.with_points", "{s1}, {s2}", ("s1", Bull), ("s2", 50)),
        2 => ModWords.Fill("darts.single_inner", "{s1}, inner, {s2}", ("s1", Single(number)), ("s2", number)),
        3 => ModWords.Fill("darts.with_points", "{s1}, {s2}", ("s1", Triple(number)), ("s2", number * 3)),
        4 => ModWords.Fill("darts.single_outer", "{s1}, outer, {s2}", ("s1", Single(number)), ("s2", number)),
        _ => ModWords.Fill("darts.with_points", "{s1}, {s2}", ("s1", Double(number)), ("s2", number * 2)),
    };

    /// <summary>The board's words in the game's language.</summary>
    internal static string Single(int n) => ModWords.Fill("darts.single", "Single {s1}", ("s1", n));
    internal static string Double(int n) => ModWords.Fill("darts.double", "Double {s1}", ("s1", n));
    internal static string Triple(int n) => ModWords.Fill("darts.triple", "Triple {s1}", ("s1", n));
    internal static string Bull => ModWords.Get("darts.bull", "Bull");
    internal static string InnerBull => ModWords.Get("darts.inner_bull", "Inner bull");
    internal static string OffBoard => ModWords.Get("darts.off_board", "Off the board");

    /// <summary>A region of the single rings (its name already says its points).</summary>
    internal static bool IsSingle(int region) => (region / PerRing) is not (1 or 3);

    /// <summary>Which way the target lies from the oval, in screen directions (y down): "up and a little left", "right", "here"
    /// within <paramref name="here"/> on both axes; "a little" below <paramref name="little"/>.</summary>
    internal static string Direction(float dx, float dy, float here, float little)
    {
        string Part(float d, string neg, string pos) => MathF.Abs(d) < here ? "" : MathF.Abs(d) < little ? ModWords.Fill("darts.a_little", "a little {s1}", ("s1", d < 0 ? neg : pos)) : d < 0 ? neg : pos;
        string v = Part(dy, ModWords.Get("darts.up", "up"), ModWords.Get("darts.down", "down")), h = Part(dx, ModWords.Get("darts.left_dir", "left"), ModWords.Get("darts.right_dir", "right"));
        return v.Length > 0 && h.Length > 0 ? $"{v}{ModWords.Get("nav.fn.and", " and ")}{h}" : v.Length > 0 ? v : h.Length > 0 ? h : ModWords.Get("darts.here", "here");
    }

    /// <summary>The oval's long axis against the ring at the aim: "along the ring" (± 25° of the tangent), "across the ring"
    /// (± 25° of the radius), else "slanted". Angles in degrees, screen space (y down); <paramref name="radial"/> = the
    /// direction from the board's centre to the aim.</summary>
    internal static string Orientation(float axisDegrees, float radialDegrees)
    {
        float d = MathF.Abs(((axisDegrees - radialDegrees) % 180f + 180f) % 180f);   // 0 … 180, 0 / 180 = along the radius
        if (d > 90f) d = 180f - d;                                                   // 0 = across the ring … 90 = along it
        return d >= 65f ? ModWords.Get("darts.along", "along the ring") : d <= 25f ? ModWords.Get("darts.across", "across the ring") : ModWords.Get("darts.slanted", "slanted");
    }
}
