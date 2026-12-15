using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// FISHING (the fishing ponds; CALL_FISHING_POND) — the pond was silent (2026-10-21, RE_FINDINGS §92). Haru: "if the fish are a
/// lot and the player can see them let's make them read, then when you cast and a fish catches you hear a sound, then in the bar
/// minigame … same as p4g"; P4G's rule: inform, the game plays as for a sighted player. Task <c>FishingSceneCreate</c> (update
/// FUN_141478150 → the fish FUN_1414794B0, the reel FUN_141476700, the power bar FUN_141475750; `C:\p5r_re\scripts\fishing*.out`).
/// Its work:
///   + 0x48 the bait's object (its place at object + 0x50) · + 0x1F0 + fish × 0xC0 the 10 FISH: + 0x08 its object (where it is
///   NOW at object + 0x50; the slot's own + 0x50 is where its swim began), + 0x10 the baits it takes (the bait table's masks, in
///   either half of the word: 0x7 small, 0x38 medium, 0xC0 large, 0x300 the two special baits)
///   · + 0x9D8 int the scene (18 = the fishing itself: before it the menus, the bait, the tutorial — the phase is 0 there too;
///   22 … the catch's scene) · + 0x9DC int the PHASE: 0 aiming, 1 the power bar, 2 the cast in the air, 3 waiting, 4 a BITE, 5 reeling, 7 caught,
///   8 lost · + 0x9E4 float the arrow's angle (± 0.785 rad, 0 = −z, left = +; A / D turn it 1.5 rad a second)
///   · + 0x12C0 → the bait's row {item, mask, float REACH 90: a fish notices the bait this near, …}
///   · + 0x12C8 float the power bar's clock t: the bar shows |sin t| and the bait lands 58 + 751 × |sin t| from the rod's tip
///   (four casts fit it within 2 units, 2026-10-21) · + 0x1310 the rod's tip (x, y, z)
///   · REELING: + 0x12D0 float the NEEDLE, 0 (left) … 1 · + 0x978 → the hooked fish's row, + 0x7C w: the red zone is
///   0.495 − w … 0.505 + w (it narrows while you pull in it, widens again while you don't) · the needle past 0.02 / 0.98 is a
///   STRIKE (+ 0x132C, the needle goes back to the middle); + 0x1330 strikes lose the fish (2: the "1" at the bar's ends).
/// What is heard: aiming, the fish on I J K L rows ("Small fish, 1 o'clock, 4.5 meters") and a tick with the fish's size and
/// distance when the arrow points at one; the power bar, the <see cref="AimTone"/> rising with the cast's length (steady while
/// the bait would land in that fish's reach) and the <see cref="MinigameCue"/> early enough that a press on it lands the bait
/// there; where it landed; a bite, the chime at once; reeling, the tone for the needle (higher toward the bar's ends, from its
/// side, low and steady in the red zone: press rapidly to reel), each hit on the gauge walls, and the escape (the game shows it
/// without a word). A fish's kind is never said: the game hides it until it is caught.
/// </summary>
internal sealed unsafe class Fishing
{
    private const string TaskName = "FishingSceneCreate";
    private const int Read = 0x1CD0, FishCount = 10, SlotBase = 0x1F0, SlotSize = 0xC0;
    private const int ScenePlay = 18, PhaseAim = 0, PhaseBar = 1, PhaseWait = 3, PhaseBite = 4, PhaseReel = 5, PhaseLost = 8;
    private const float CastBase = 58f, CastSpan = 751f, AimLimit = 0.785f, PointIn = 40f, PointOut = 70f, DefaultReach = 90f;
    private const float Reaction = 0.27f, OutputDelay = 0.12f;
    private const long Forget = 1500;   // ms: a fish the arrow left and found again within this is not said again
    private const long AimSettle = 1500; // ms: a lost fish passes the aim for ~1 s on its way to the game's menu (heard 2026-10-21)

    private readonly AimTone _tone = new();
    private readonly byte[] _buf = new byte[Read];
    private readonly Vector2[] _fish = new Vector2[FishCount];
    private readonly bool[] _seen = new bool[FishCount];
    private readonly int[] _order = new int[FishCount];

    internal Fishing()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Fishing" }.Start();
    }

    private void Poll()
    {
        nint lastWork = 0;
        int lastPhase = -1, pointed = -1, lost = -1, target = -1, orderCount = 0, casts = 0, lastStrikes = 0;
        long aimMovedAt = 0, lostAt = 0, aimSince = 0;
        float prevAim = float.NaN, cueQuiet = -1f;
        string panel = "";
        bool fast = false, aimOpen = false;
        while (true)
        {
            Thread.Sleep(fast ? 10 : 30);
            try
            {
                if (!GameHasFocus()) { _tone.Off(); fast = false; continue; }
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                bool ok;
                fixed (byte* p = _buf) ok = work != 0 && TryReadRaw(work, p, Read);
                if (!ok)
                {
                    _tone.Off(); fast = false;
                    if (panel.Length > 0) { MenuPanel.Clear(this); panel = ""; }
                    lastWork = 0;
                    continue;
                }
                if (work != lastWork) { lastWork = work; lastPhase = pointed = lost = target = -1; casts = 0; prevAim = float.NaN; }
                // the menus, the bait and the catch's scene are the game's own screens; the first visit's tutorial covers the
                // pond: wait for both, then the phase is entered as new
                if (I(0x9D8) != ScenePlay || TutorialText.Showing())
                {
                    _tone.Off(); fast = false; lastPhase = -1;
                    if (panel.Length > 0) { MenuPanel.Clear(this); panel = ""; }
                    continue;
                }

                int phase = I(0x9DC), was = lastPhase;
                bool entered = phase != lastPhase;
                lastPhase = phase;
                fast = phase is PhaseBar or PhaseReel;
                if (phase != PhaseAim && panel.Length > 0) { MenuPanel.Clear(this); panel = ""; }
                if (phase is not (PhaseBar or PhaseReel)) _tone.Off();

                Vector2 tip = new(F(0x1310), F(0x1318));
                float aim = F(0x9E4), reach = Reach();
                long now = Environment.TickCount64;
                ReadFish();

                if (phase == PhaseAim)
                {
                    if (entered) { aimSince = now; aimOpen = false; }
                    if (!aimOpen)
                    {
                        if (now - aimSince < AimSettle) continue;
                        aimOpen = true;
                        // nearest the arrow first, in the order of this aim: the rows keep their fish while the arrow turns
                        orderCount = 0;
                        for (int f = 0; f < FishCount; f++) if (_seen[f]) _order[orderCount++] = f;
                        Array.Sort(_order, 0, orderCount, Comparer<int>.Create((a, b) =>
                            MathF.Abs(Against(_fish[a] - tip, aim).Rel).CompareTo(MathF.Abs(Against(_fish[b] - tip, aim).Rel))));
                        casts++;
                        pointed = lost = -1;
                        prevAim = aim;
                        string intro = orderCount > 0 ? ModWords.Fill("fish.aim_n", "Aim the cast. {s1} fish.", ("s1", orderCount)) : ModWords.Get("fish.aim", "Aim the cast.");
                        if (casts == 1 && Looks.Take("fishing")) intro += " " + Look();   // once a visit, not every cast
                        if (casts == 1) intro = KeyHelp.WithKeys(intro, "fishing.aim", rows: true);   // its keys the first cast of a visit (KeyHelp); the reel's on F2
                        Speech.SayEventAsync(intro);
                    }

                    var rows = new List<Battle.PanelCursor.Row>(orderCount);
                    for (int k = 0; k < orderCount; k++)
                    {
                        int f = _order[k];
                        if (!_seen[f]) continue;
                        var (rel, dist) = Against(_fish[f] - tip, aim);
                        string size = Size(SlotFlags(f)), clock = Clock(rel), meters = Meters(dist);
                        string text = $"{size}, {clock}, {meters}" + (Reachable(_fish[f] - tip, reach) ? "." : ModWords.Get("fish.out_of_reach", ", out of reach."));
                        rows.Add(new(text, new[] { size, clock, meters }));
                    }
                    string content = string.Join("|", rows.Select(r => r.Text));
                    if (content != panel)
                    {
                        // no rows = no panel ("" is also the "not ours" mark the clears test)
                        if (rows.Count > 0) MenuPanel.Set(this, $"fishing:{work}:{casts}", rows); else MenuPanel.Clear(this);
                        panel = content;
                    }

                    // the fish the arrow points at keeps it until it is clearly off the line (no flicker between two);
                    // no prediction ahead: at a tap's start and end it pointed the wrong way (heard 2026-10-21)
                    if (aim != prevAim) aimMovedAt = now;
                    prevAim = aim;
                    bool keep = pointed >= 0 && _seen[pointed] && OnLine(_fish[pointed] - tip, aim, PointOut, out _);
                    int best = keep ? pointed : -1;
                    float bestSide = float.MaxValue;
                    for (int f = 0; !keep && f < FishCount; f++)
                        if (_seen[f] && OnLine(_fish[f] - tip, aim, PointIn, out float side) && side < bestSide) { best = f; bestSide = side; }
                    if (best != pointed)
                    {
                        if (pointed >= 0) { lost = pointed; lostAt = now; }
                        pointed = best;
                        if (best >= 0)
                        {
                            MinigameCue.Tick?.Play();
                            string line = $"{Size(SlotFlags(best))}, {Meters(Against(_fish[best] - tip, aim).Dist)}.";
                            // turned onto it with A / D: the newest one replaces the last; a fish that swam into the line waits its
                            // turn; one found again just after the arrow left it only ticks
                            bool again = best == lost && now - lostAt < Forget;
                            if (!again && now - aimMovedAt < 400) Speech.SayAsync(line);
                            else if (!again) Speech.SayEventAsync(line);
                        }
                    }
                    target = pointed;
                    continue;
                }

                if (phase == PhaseBar)
                {
                    if (entered) cueQuiet = -1f;
                    float t = F(0x12C8), power = MathF.Abs(MathF.Sin(t)), lands = CastBase + CastSpan * power;
                    bool onTarget = false;
                    if (target >= 0 && _seen[target])
                    {
                        Vector2 to = _fish[target] - tip, dir = new(-MathF.Sin(aim), -MathF.Cos(aim));
                        onTarget = Vector2.Distance(dir * lands, to) <= reach * 0.75f;
                        // the next moment the bar passes the fish's distance, rising or falling (|sin t| repeats every π)
                        var (rel, dist) = Against(to, aim);
                        float want = (dist * MathF.Cos(rel) - CastBase) / CastSpan;
                        if (want is > 0.02f and < 0.98f)
                        {
                            float up = MathF.Asin(want), k = MathF.Floor(t / MathF.PI) * MathF.PI;
                            float next = k + up > t ? k + up : k + MathF.PI - up > t ? k + MathF.PI - up : k + MathF.PI + up;
                            if (t >= next - Reaction - OutputDelay && t > cueQuiet)
                            {
                                MinigameCue.Cue?.Play();
                                cueQuiet = next + 0.1f;
                            }
                        }
                    }
                    _tone.Set(power, 0f, onTarget);
                    continue;
                }

                if (phase == PhaseWait && entered && target >= 0 && _seen[target])
                {
                    nint baitObj = Q(0x48);
                    Vector3 bait = default;
                    if (baitObj > 0x10000 && TryReadRaw(baitObj + 0x50, &bait, 12))
                    {
                        // where the bait fell against the fish, in the arrow's own terms
                        Vector2 off = new Vector2(bait.X, bait.Z) - _fish[target];
                        var (rel, dist) = Against(off, aim);
                        float along = dist * MathF.Cos(rel), side = dist * MathF.Sin(rel);
                        string where = dist <= reach ? ModWords.Get("fish.in_reach", "Landed in the fish's reach.")
                            : MathF.Abs(along) >= MathF.Abs(side) ? (along > 0 ? ModWords.Fill("fish.past", "Landed {s1} past the fish.", ("s1", Meters(MathF.Abs(along))))
                                                                               : ModWords.Fill("fish.short", "Landed {s1} short of the fish.", ("s1", Meters(MathF.Abs(along)))))
                            : side > 0 ? ModWords.Fill("fish.left", "Landed {s1} to the fish's left.", ("s1", Meters(MathF.Abs(side))))
                                       : ModWords.Fill("fish.right", "Landed {s1} to the fish's right.", ("s1", Meters(MathF.Abs(side))));
                        Speech.SayEventAsync(where);
                    }
                    continue;
                }

                if (phase == PhaseBite)
                {
                    if (entered) MinigameCue.Cue?.Play();   // press now: speech is too slow for the moment
                    continue;
                }

                if (phase == PhaseReel)
                {
                    if (entered) lastStrikes = 0;
                    float needle = F(0x12D0), w = 0f;
                    nint hooked = Q(0x978);
                    if (hooked > 0x10000) TryReadRaw(hooked + 0x7C, &w, 4);
                    bool inZone = needle >= 0.495f - w && needle <= 0.505f + w;
                    _tone.Set(MathF.Abs(needle - 0.5f) / 0.48f, (needle - 0.5f) / 0.48f, inZone);
                    int strikes = I(0x132C), allowed = I(0x1330);
                    if (strikes > lastStrikes && allowed - strikes > 0) Speech.SayAsync(ModWords.Fill("fish.wall", "Hit the wall! {s1} left.", ("s1", allowed - strikes)));
                    lastStrikes = strikes;
                    continue;
                }

                // the game shows the escape without a word: the line snapping, or the fish swimming off a missed bite
                if (phase == PhaseLost && entered)
                    Speech.SayAsync(was == PhaseReel ? ModWords.Get("fish.broke", "The line broke. It got away.") : ModWords.Get("fish.too_late", "Too late. It got away."));
            }
            catch (Exception ex)
            {
                _tone.Off();
                LogError($"[Fishing] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>Where each fish is now (its object's place; a slot without one is skipped).</summary>
    private void ReadFish()
    {
        for (int f = 0; f < FishCount; f++)
        {
            nint obj = Q(SlotBase + f * SlotSize + 8);
            Vector3 at = default;
            _seen[f] = obj > 0x10000 && TryReadRaw(obj + 0x50, &at, 12) && float.IsFinite(at.X) && float.IsFinite(at.Z);
            if (_seen[f]) _fish[f] = new(at.X, at.Z);
        }
    }

    /// <summary>The bait's reach (its row's + 8): how near a fish notices it.</summary>
    private float Reach()
    {
        nint row = Q(0x12C0);
        float r = 0f;
        return row > 0x10000 && TryReadRaw(row + 8, &r, 4) && r is > 10f and < 1000f ? r : DefaultReach;
    }

    /// <summary>A flat offset from the rod's tip against the arrow: its angle off the arrow (left = +) and its length.</summary>
    private static (float Rel, float Dist) Against(Vector2 v, float aim)
    {
        // IEEERemainder, not a while loop: a garbage aim (±Inf, 1e30) never ends a loop (review)
        float rel = MathF.IEEERemainder(MathF.Atan2(-v.X, -v.Y) - aim, 2f * MathF.PI);
        return (rel, v.Length());
    }

    /// <summary>Is the offset <paramref name="v"/> on the arrow's line: ahead of the tip and within <paramref name="width"/> of it.</summary>
    private static bool OnLine(Vector2 v, float aim, float width, out float side)
    {
        var (rel, dist) = Against(v, aim);
        side = MathF.Abs(dist * MathF.Sin(rel));
        return dist * MathF.Cos(rel) > 0f && side <= width;
    }

    /// <summary>Can a cast reach it: the arrow turns ± 0.785 rad and the bait lands 58 … 809 from the tip.</summary>
    private static bool Reachable(Vector2 v, float reach)
    {
        float angle = MathF.Abs(MathF.Atan2(-v.X, -v.Y)), gap = MathF.Max(0f, angle - AimLimit), dist = v.Length();
        float along = dist * MathF.Cos(gap), side = dist * MathF.Sin(gap);
        return side <= reach && along <= CastBase + CastSpan + reach;
    }

    /// <summary>The fish's size, from the baits it takes (the game's bait table: Small / Medium / Large Boilie); the special
    /// baits' fish get no size word.</summary>
    internal static string Size(uint flags)
    {
        uint f = (flags | flags >> 16) & 0xFFFF;
        if ((f & 0x300) != 0) return ModWords.Get("fish.fish", "Fish");
        if ((f & 0xC0) != 0) return ModWords.Get("fish.large", "Large fish");
        if ((f & 0x38) != 0) return ModWords.Get("fish.medium", "Medium fish");
        if ((f & 0x7) != 0) return ModWords.Get("fish.small", "Small fish");
        return ModWords.Get("fish.fish", "Fish");
    }

    /// <summary>"1 o'clock" against the arrow (12 = along it, left = +).</summary>
    internal static string Clock(float rel)
    {
        int h = (int)MathF.Round(-rel * 180f / MathF.PI / 30f);
        h = (h % 12 + 12) % 12;
        return ModWords.Fill("fish.clock", "{s1} o'clock", ("s1", h == 0 ? 12 : h));
    }

    internal static string Meters(float units)
    {
        float m = MathF.Round(units / 50f) / 2f;
        return ModWords.Meters(m, "0.#");
    }

    private static string Look()
    {
        string left = KeyBindings.Keys(KeyBindings.MoveLeft) ?? "A", right = KeyBindings.Keys(KeyBindings.MoveRight) ?? "D";
        string go = KeyBindings.Keys(KeyBindings.Confirm) ?? "Space";
        return Input.KeyLayout.Say(ModWords.Fill("fish.look", "{s1} and {s2} turn the arrow: a tick and the fish's size when it points at one; <I> and <K> read every fish. {s3} starts the cast: a tone climbs and falls with its length, steady while the bait would land by the fish, and a chime comes early enough that pressing {s3} on it lands the bait there. A small bait catches only small fish. A bite is the chime: press {s3} at once. Reeling, the tone climbs toward the gauge walls, from the bobber's side: steer back with {s1} and {s2}. Low and steady is the red zone: press {s3} rapidly there to reel. Hitting the walls too often breaks the line.",
            ("s1", left), ("s2", right), ("s3", go)));
    }

    private uint SlotFlags(int f) => BitConverter.ToUInt32(_buf, SlotBase + f * SlotSize + 0x10);
    private int I(int o) => BitConverter.ToInt32(_buf, o);
    private float F(int o) => BitConverter.ToSingle(_buf, o);
    private nint Q(int o) => (nint)BitConverter.ToInt64(_buf, o);
}
