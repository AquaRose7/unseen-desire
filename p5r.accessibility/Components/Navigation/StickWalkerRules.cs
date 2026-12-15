namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// HOW A STICK WALK ENDS (pure; <see cref="StickWalker"/>, plan `2026-11-12-stick-walk.md`, Task 4), in this order: the player's OWN move (Haru,
/// 2026-11-12: it stops the walk and the input is theirs at once); the target's own prompt (the rail's rule: not one he set off from until it has
/// gone, unless he stands in the target's own trigger with it up — Haru's Sweets Shop, 2026-11-09); the route's end; no progress for
/// <see cref="StuckMs"/> (the walker plans again once before it counts).
/// </summary>
internal static class StickWalkerRules
{
    internal enum End { None, PlayerMoved, Prompt, RouteEnd, Stuck }

    /// <summary>Less than the walker's progress distance in this long = stuck (the walk moves 3.2 m/s; the game's start lag is ~0.2 s).</summary>
    internal const long StuckMs = 2500;

    // the mod's own words for a door row (FieldTargets.DoorName / DoorTo) and the game's ACTION rows that raise a door and a chest: kinds 2 - 4
    // name their prompt from FLDACTIONNAME, row 16 = "Open Door" ("Ouvrir la porte", "扉を開ける"), rows 9 and 62 = "Open Chest" (row 46 is
    // "Open Vault") - the same rows in all nine languages (all the game's languages, 2026-12-10)
    private const string DoorName = "Door", DoorTo = "Door to ";
    private const int OpenDoorRow = 16;
    private static readonly int[] OpenChestRows = { 9, 62 };

    /// <summary>Is the game's prompt (its text, kind and row) the walk target's own? A listed "Door" is raised as the action "Open Door" while
    /// it is shut, a "Chest" / "Locked Chest" (ChestSpots' words) as "Open Chest"; a door into another field as its place's name; anything
    /// else by the prompt's own name, which comes from the same table as the row's. By the game's ROW, never its English words.</summary>
    internal static bool PromptMeans(string prompt, int kind, int id, string name)
    {
        bool action = kind is 2 or 3 or 4;
        return prompt == name
            || (name == DoorName && action && id == OpenDoorRow)
            || (name.EndsWith("Chest", StringComparison.Ordinal) && action && Array.IndexOf(OpenChestRows, id) >= 0)   // lang: mod text (ChestSpots' names)
            || (name.StartsWith(DoorTo, StringComparison.Ordinal) && prompt == name[DoorTo.Length..]);                // "Door to West Building 1F"
    }

    /// <summary>The end this tick, and the "prompt was up as he set off" flag for the next.</summary>
    internal static (End End, bool PromptAtStart) Decide(bool promptUp, bool promptAtStart, bool inItsTrigger, bool arrived, long sinceMovedMs, bool playerMoved)
    {
        if (playerMoved) return (End.PlayerMoved, promptAtStart);
        if (promptAtStart && !inItsTrigger) promptAtStart = promptUp;
        else if (promptUp) return (End.Prompt, promptAtStart);
        if (arrived) return (End.RouteEnd, promptAtStart);
        if (sinceMovedMs > StuckMs) return (End.Stuck, promptAtStart);
        return (End.None, promptAtStart);
    }

    /// <summary>A hold of the game's (Joker not free to move) ends the walk after this long — a laser line's hit comes a moment after its hold.</summary>
    internal const long HeldGraceMs = 200;
    /// <summary>THE REAL WORLD'S SHORT HOLD (Haru's city test, 2026-11-15): in the RAIN Joker stops to close his umbrella as he comes under a roof
    /// (and to open it again), and the game takes him for about a second — four long walks ended so in one test (Haru: "in places that have roof
    /// joker stop close the umbrella and continue walking"). In the real world the walk waits up to this long and goes on.</summary>
    internal const long RideOutMs = 3000;   // the night of 2026-11-15: 62 umbrella holds, median 1.69 s, the longest 1.985 s; one past 2 s ended a walk
    /// <summary>Holds waited out IN A ROW, with less than <see cref="RideOutProgressCm"/> walked between them: a hold that keeps coming where he
    /// stands is no umbrella, and the walk ends on the next as before. A long rainy walk passes many roof edges, each with its hold.</summary>
    internal const int MaxRideOuts = 3;
    internal const float RideOutProgressCm = 100f;

    /// <summary>The holds in a row as he walks on: none once he is <see cref="RideOutProgressCm"/> from where the last one was.</summary>
    internal static int RideOutsInARow(int rideOuts, float fromLastCm) => fromLastCm >= RideOutProgressCm ? 0 : rideOuts;

    /// <summary>A HOLD THAT SET HIM DOWN ELSEWHERE: the game MOVED Joker - a ticket gate's push carries him about 3 m - where the umbrella's hold
    /// leaves him standing. The leg he walked is over: on to the walk's own target when it was a step to it, else the walk ends. Live, Shibuya's
    /// walkway (the night of 2026-11-15): ridden out as an umbrella, a walk via a gate turned back to the gate's stop behind him and went through
    /// the gates three times.</summary>
    internal const float MovedByGameCm = 150f;
    /// <summary>A step's walk at its end (in the gate's trigger) waits this long for the game's push before it ends as it is.</summary>
    internal const long StepWaitMs = 1500;
    internal static bool MovedByGame(float heldFromCm) => heldFromCm > MovedByGameCm;

    /// <summary>Does a hold of <paramref name="heldMs"/> end the walk? A battle or a talk window (not the crowd's chatter) at once — the player's
    /// keys are theirs for it; in the real world, with ride-outs in a row left, after <see cref="RideOutMs"/>; anywhere else (a Palace's lasers,
    /// traps, Shadows; Mementos) after <see cref="HeldGraceMs"/>.</summary>
    internal static bool HoldEnds(long heldMs, bool realWorld, bool battle, int rideOuts, bool talk = false)
        => battle || talk || heldMs >= (realWorld && rideOuts < MaxRideOuts ? RideOutMs : HeldGraceMs);

    /// <summary>Carrying on into the trigger this long at most, then the route's end as it is.</summary>
    internal const long IntoTriggerMs = 1500;

    /// <summary>THE ROUTE'S END SHORT OF THE TRIGGER ITS STOP IS IN: the stick's arrival is 25 cm wide and the rail lands on the stop, so a stop
    /// near the trigger's edge ended the stick walk outside it, no prompt (155_9's Dog Face Vase 3: 22 cm short of its circle, the night sweep,
    /// 2026-11-14; the rail had the prompt). True = not arrived yet: on at a walk toward the trigger's middle, until he is in it (its prompt ends
    /// the walk, or the route's end turns him) or <see cref="IntoTriggerMs"/> has gone.</summary>
    internal static bool IntoTrigger(bool arrived, bool stopInTrigger, bool inTrigger, long carriedOnMs)
        => arrived && stopInTrigger && !inTrigger && carriedOnMs < IntoTriggerMs;

    /// <summary>Carrying on to a ledge stops this far past the stop along the ledge's way.</summary>
    internal const float LedgePastCm = 30f;

    /// <summary>Standing this long without a step while carrying on to a ledge = pressed against it (the game starts him ~0.2 s after a push).</summary>
    internal const long PressedMs = 300;

    /// <summary>THE ROUTE'S END SHORT OF A LEDGE: a Climb's or a Jump Down's prompt comes in a narrow strip against the ledge - the Jump Down's own
    /// test casts 50 cm ahead from 40 cm up and wants the ledge's lip there (FUN_141127680, RE §129). 155_5's Jump Down 2: the stop 34 cm off its lip,
    /// the stick's 25 cm arrival ended 56 cm off it, no prompt (Haru's, the night of 2026-11-13); pressed to 45 cm the game offered it (live, 2026-11-14).
    /// True = not arrived yet: on along the ledge's way, until its prompt ends the walk, he stands pressed (<see cref="PressedMs"/>), he is
    /// <see cref="LedgePastCm"/> past the stop, or <see cref="IntoTriggerMs"/> has gone.</summary>
    internal static bool OntoLedge(bool arrived, bool ledge, float pastStopCm, long stillMs, long carriedOnMs)
        => arrived && ledge && pastStopCm < LedgePastCm && stillMs < PressedMs && carriedOnMs < IntoTriggerMs;

    /// <summary>No carrying on past a ledge stop this near a laser that is on: a Slide's or Jump's walk faces the beam, and on past its stop he
    /// would walk into it (the alarm).</summary>
    internal const float BeamClearCm = 150f;

    /// <summary>Is <paramref name="p"/> within <paramref name="within"/> of a beam's rectangle (A, B along the beam, C, D its other side) or in it?</summary>
    internal static bool NearBeam(System.Numerics.Vector2 p, IEnumerable<BeamLine.Beam> beams, float within)
    {
        foreach (var b in beams)
            foreach (var (u, v) in new[] { (b.A, b.B), (b.B, b.D), (b.D, b.C), (b.C, b.A) })
            {
                var e = v - u;
                float t = e.LengthSquared() < 1e-6f ? 0f : Math.Clamp(System.Numerics.Vector2.Dot(p - u, e) / e.LengthSquared(), 0f, 1f);
                if (System.Numerics.Vector2.Distance(p, u + e * t) <= within) return true;
            }
        return false;
    }

    /// <summary>
    /// A PERSON'S "Talk" (and a pair's "Listen") needs them ON SCREEN: the game tests their head against the camera's six planes
    /// (FUN_141062A00, RE §112) besides the distance and Joker's facing. A walk to Chihaya with the camera north and Joker walking south-east
    /// toward it kept her behind the view: no prompt, the walk pushed into her table and gave up (Haru, 2026-12-14: "sometimes the mod stuck").
    /// Within <see cref="LookAtPersonCm"/> of the walk's person, with them more than <see cref="ViewHalfDeg"/> off the camera's forward line
    /// (seen from Joker: the camera stands behind him, so it is the stricter angle), the walk turns the camera toward them, once.
    /// </summary>
    internal static bool LookAtPerson(System.Numerics.Vector2 here, System.Numerics.Vector2 person, float cameraYaw)
    {
        float d = System.Numerics.Vector2.Distance(here, person);
        if (d < OnThemCm || d > LookAtPersonCm) return false;
        float off = MathF.Abs(((YawToward(here, person) - cameraYaw) % 360f + 540f) % 360f - 180f);
        return off > ViewHalfDeg;
    }
    internal const float LookAtPersonCm = 300f;   // the person prompts come at 1.2 - 2 m: the turn a step before
    internal const float ViewHalfDeg = 35f;       // the view's half width (fovy 45 at 16:9: 36 degrees)
    private const float OnThemCm = 30f;           // on them: no direction to turn to

    /// <summary>The camera yaw that looks from <paramref name="from"/> to <paramref name="to"/> (yaw 0 = +Z, 90 = +X; RE §24).</summary>
    internal static float YawToward(System.Numerics.Vector2 from, System.Numerics.Vector2 to)
        => (MathF.Atan2(to.X - from.X, to.Y - from.Y) * 180f / MathF.PI + 360f) % 360f;

    /// <summary>The turn from yaw <paramref name="from"/> to <paramref name="to"/> the short way round, -180 .. 180 degrees.</summary>
    internal static float YawDelta(float from, float to) => ((to - from) % 360f + 540f) % 360f - 180f;
}
