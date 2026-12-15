using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>OpeningRules on made-up floors (cm, x / z), Joker walking 40 cm a poll.</summary>
public class OpeningRulesTests
{
    private sealed record Rect(float X0, float Z0, float X1, float Z1)
    {
        public bool Has(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
    }

    private static Func<Vector3, Vector2, float> Floor(Func<float, float, bool> walkable) => (from, dir) =>
    {
        if (!walkable(from.X, from.Z)) return 0f;
        float t = 0f;
        while (t < OpeningRules.Foot.MaxRangeCm && walkable(from.X + dir.X * (t + 5f), from.Z + dir.Y * (t + 5f))) t += 5f;
        return t;
    };

    private static Func<Vector3, Vector2, float> Floor(params Rect[] walkable) => Floor((x, z) => walkable.Any(r => r.Has(x, z)));

    /// <summary>Walks a straight line, 40 cm a poll, and returns every opening with how far along it came.</summary>
    private static List<(float At, Vector2 Dir)> Walk(OpeningRules rules, Func<Vector3, Vector2, float> clear, float from, float to,
                                                      float z = 0f, Vector2? along = null, float step = 40f, Func<Vector3, Vector3, bool>? real = null)
    {
        var got = new List<(float, Vector2)>();
        var a = along ?? new Vector2(1, 0);
        var side = new Vector2(-a.Y, a.X);
        for (float u = from; u <= to; u += step)
        {
            var p = a * u + side * z;
            foreach (var d in rules.Step(new Vector3(p.X, 0f, p.Y), clear, OpeningRules.Foot, real)) got.Add((u, d));
        }
        return got;
    }

    // a 2 m corridor along x, its +z wall opening at x 1000 - 1150 into a room
    private static readonly Rect Corridor = new(-100, -100, 3000, 100);
    private static readonly Rect Door = new(1000, 100, 1150, 200), Room = new(500, 200, 2500, 700);

    [Fact]
    public void SideDoor_OneWind_FromThatSide_AtTheDoor()
    {
        var got = Walk(new OpeningRules(), Floor(Corridor, Door, Room), 10, 2900);
        var only = Assert.Single(got);
        Assert.Equal(new Vector2(0, 1), only.Dir);
        Assert.InRange(only.At, 1000, 1080);
    }

    [Fact]
    public void WalkingBack_TheDoorAgain()
    {
        var rules = new OpeningRules();
        var clear = Floor(Corridor, Door, Room);
        Assert.Single(Walk(rules, clear, 10, 2900));
        var back = new List<Vector2>();
        for (float x = 2890; x >= 10; x -= 40) back.AddRange(rules.Step(new Vector3(x, 0, 0), clear, OpeningRules.Foot));
        Assert.Equal(new Vector2(0, 1), Assert.Single(back));
    }

    [Fact]
    public void DiagonalCorridor_OneWind()
    {
        // the same corridor turned 45 degrees: u along it, v across
        static (float u, float v) Uv(float x, float z) => ((x + z) / MathF.Sqrt(2f), (z - x) / MathF.Sqrt(2f));
        var clear = Floor((x, z) =>
        {
            var (u, v) = Uv(x, z);
            return (u >= -100 && u <= 3000 && v >= -100 && v <= 100) || (u >= 1000 && u <= 1150 && v >= 100 && v <= 200)
                || (u >= 500 && u <= 2500 && v >= 200 && v <= 700);
        });
        var along = Vector2.Normalize(new Vector2(1, 1));
        var only = Assert.Single(Walk(new OpeningRules(), clear, 10, 2900, along: along));
        Assert.True(Vector2.Dot(only.Dir, Vector2.Normalize(new Vector2(-1, 1))) > 0.99f);
    }

    [Fact]
    public void Crossroads_BothSidesAtOnce()
    {
        var clear = Floor(Corridor, Door, Room, new Rect(1000, -200, 1150, -100), new Rect(500, -700, 2500, -200));
        var got = Walk(new OpeningRules(), clear, 10, 2900);
        Assert.Equal(2, got.Count);
        Assert.Equal(got[0].At, got[1].At);
        Assert.Contains(got, g => g.Dir == new Vector2(0, 1));
        Assert.Contains(got, g => g.Dir == new Vector2(0, -1));
    }

    [Fact]
    public void CorridorEnd_IntoACrossCorridor_TheWayAheadIsNotTold_TheSidesAre()
    {
        // walking +x to a T: the corridor ends in a cross corridor running along z; its two ways open left and right
        var clear = Floor(new Rect(-100, -100, 1000, 100), new Rect(1000, -1500, 1200, 1500));
        var got = Walk(new OpeningRules(), clear, 10, 1100);
        Assert.Equal(2, got.Count);
        Assert.DoesNotContain(got, g => g.Dir == new Vector2(1, 0));
    }

    [Fact]
    public void WalledShorterThanThreeMeters_NoWind()
    {
        // the wall begins only 1.6 m before the door: never walked along far enough (3 m)
        var clear = Floor(new Rect(-100, -100, 3000, 100), new Rect(-100, 100, 840, 800), Door, Room);
        Assert.Empty(Walk(new OpeningRules(), clear, 10, 2900));
    }

    [Fact]
    public void Clutter_NoWind()
    {
        // open floor on the +z side, crates every 2 m (1 m long, 80 cm off the path): the side never stays walled 2 m
        var rects = new List<Rect> { new(-100, -100, 3000, 80) };
        for (float x = -100; x < 3000; x += 200) rects.Add(new Rect(x + 100, 80, x + 200, 900));
        rects.Add(new Rect(-100, 160, 3000, 900));
        Assert.Empty(Walk(new OpeningRules(), Floor(rects.ToArray()), 10, 2900));
    }

    [Fact]
    public void BigHall_DoorIntoAShallowRoom_Wind()
    {
        // a 20 m hall (its wall range 7 m): along its south wall 1 m off, a 1.5 m door into a room only 4 m deep
        var clear = Floor(new Rect(-100, -100, 3000, 1900), new Rect(1000, -200, 1150, -100), new Rect(800, -500, 1400, -200));
        var only = Assert.Single(Walk(new OpeningRules(), clear, 10, 2900));
        Assert.Equal(new Vector2(0, -1), only.Dir);
    }

    [Theory]
    [InlineData(10f)]
    [InlineData(30f)]
    [InlineData(50f)]
    public void Running_ADoor120Wide_Wind(float offset)
    {
        // 55 cm a poll (a run); the door is 1.2 m wide, wherever in it the first poll lands
        var clear = Floor(Corridor, new Rect(1000, 100, 1120, 200), Room);
        Assert.Single(Walk(new OpeningRules(), clear, offset, 2900, step: 55f));
    }

    [Fact]
    public void PlantsAgainstTheWall_TheDoorIsStillTold()
    {
        // 50 cm plants against the +z wall every 1.2 m: the wall stays walled, the door after them is told
        var plants = Enumerable.Range(0, 7).Select(i => new Rect(100 + i * 120, 50, 150 + i * 120, 100)).ToArray();
        var clear = Floor((x, z) => (Corridor.Has(x, z) || Door.Has(x, z) || Room.Has(x, z)) && !plants.Any(p => p.Has(x, z)));
        var only = Assert.Single(Walk(new OpeningRules(), clear, 10, 2900));
        Assert.Equal(new Vector2(0, 1), only.Dir);
    }

    [Fact]
    public void PedestalAgainstTheWall_ItsEnd_NoWind()
    {
        // a 3 m corridor, its +z wall 2 m off; pedestals 1.3 m deep against it: their ends show only the wall behind
        var peds = new[] { new Rect(600, 70, 720, 200), new Rect(1500, 70, 1620, 200) };
        var clear = Floor((x, z) => x >= -100 && x <= 3000 && z >= -100 && z <= 200 && !peds.Any(p => p.Has(x, z)));
        Assert.Empty(Walk(new OpeningRules(), clear, 10, 2900));
    }

    [Fact]
    public void StartingBesideTheWall_HalfAMeterBeforeTheWay_Wind()
    {
        // Haru's second test: standing beside the wall, a step or two from the way (here 70 cm), then walking past it
        var got = Walk(new OpeningRules(), Floor(Corridor, Door, Room), 930, 1300);
        Assert.Equal(new Vector2(0, 1), Assert.Single(got).Dir);
    }

    [Fact]
    public void HeadOnToTheWall_StopThenAlongIt_Wind()
    {
        // across a big room straight at its -z wall, a stop there, then along it 1 m to a door in it
        var clear = Floor(new Rect(-100, -100, 3000, 1500), new Rect(1000, -200, 1150, -100), new Rect(800, -500, 1400, -200));
        var rules = new OpeningRules();
        var got = new List<Vector2>();
        for (float z = 1200; z >= 0; z -= 40) got.AddRange(rules.Step(new Vector3(880, 0, z), clear, OpeningRules.Foot));
        for (int i = 0; i < 6; i++) got.AddRange(rules.Step(new Vector3(880, 0, 0), clear, OpeningRules.Foot));   // stops at the wall
        for (float x = 880; x <= 1300; x += 40) got.AddRange(rules.Step(new Vector3(x, 0, 0), clear, OpeningRules.Foot));
        Assert.True(got.Count == 1 && got[0] == new Vector2(0, -1), string.Join(" ", got));
    }

    [Fact]
    public void HeadOnToTheWall_TurningAlongItWithoutAStop_TheWallMustBeWalked()
    {
        // the same, turning along the wall without a stop: a wall that began after open floor needs its 3 m (crowded rooms)
        var clear = Floor(new Rect(-100, -100, 3000, 1500), new Rect(1000, -200, 1150, -100), new Rect(800, -500, 1400, -200));
        var rules = new OpeningRules();
        var got = new List<Vector2>();
        for (float z = 1200; z >= 0; z -= 40) got.AddRange(rules.Step(new Vector3(880, 0, z), clear, OpeningRules.Foot));
        for (float x = 920; x <= 1300; x += 40) got.AddRange(rules.Step(new Vector3(x, 0, 0), clear, OpeningRules.Foot));
        Assert.Empty(got);
    }

    [Fact]
    public void ClutterAfterAStop_AtMostOneWindASide()
    {
        // standing still in a cluttered aisle (crates every 2 m on +z with open floor behind), then walking it: the first gap may
        // be told, the rest need a 3 m wall
        var rects = new List<Rect> { new(-100, -100, 3000, 80) };
        for (float x = -100; x < 3000; x += 200) rects.Add(new Rect(x + 100, 80, x + 200, 900));
        rects.Add(new Rect(-100, 160, 3000, 900));
        var rules = new OpeningRules();
        var clear = Floor(rects.ToArray());
        for (int i = 0; i < 6; i++) rules.Step(new Vector3(150, 0, 0), clear, OpeningRules.Foot);
        Assert.True(Walk(rules, clear, 150, 2900).Count <= 1);
    }

    [Theory]
    [InlineData(0f, 55f)]
    [InlineData(15f, 55f)]
    [InlineData(30f, 55f)]
    [InlineData(45f, 55f)]
    [InlineData(10f, 40f)]
    [InlineData(25f, 40f)]
    public void SlantedCorner_AtARun_AlwaysTold(float offset, float step)
    {
        // Haru's third test: a corridor wall 50 cm off that ends in a corner cut at a slant (it falls back 3 cm a cm), then a room
        static float WallZ(float x) => x < 1000 ? 50 : x < 1320 ? 50 + 3 * (x - 1000) : 1000;
        var clear = Floor((x, z) => x >= -100 && x <= 3000 && z >= -100 && z <= WallZ(x));
        var got = Walk(new OpeningRules(), clear, 10 + offset, 2900, step: step);
        Assert.Equal(new Vector2(0, 1), Assert.Single(got).Dir);
    }

    [Fact]
    public void StoppedBesideASmallObject_ItsEnd_NoWind()
    {
        // Haru's third test: stopped with a 40 cm object 2.2 m to one side, the room's wall 5 m off; walking on past its end
        var obj = new Rect(-300, 0, -220, 40);
        var clear = Floor((x, z) => x >= -500 && x <= 50 && z >= -1000 && z <= 3000 && !obj.Has(x, z));
        var rules = new OpeningRules();
        for (int i = 0; i < 6; i++) Assert.Empty(rules.Step(new Vector3(0, 0, 20), clear, OpeningRules.Foot));
        var got = new List<Vector2>();
        for (float z = 20; z <= 1500; z += 40) got.AddRange(rules.Step(new Vector3(0, 0, z), clear, OpeningRules.Foot));
        Assert.Empty(got);
    }

    // the room cut, as the caller knows it: everything past the corridor's +z or -z wall line is another space
    private static bool BeyondTheCorridor(Vector3 here, Vector3 p) => MathF.Abs(p.Z) > 100f;

    [Fact]
    public void RealWay_AfterAShortWall_Told()
    {
        // Haru's ruling (real ways first): the wall began only 1.6 m before the door after open floor — a door into another space
        var clear = Floor(new Rect(-100, -100, 3000, 100), new Rect(-100, 100, 840, 800), Door, Room);
        var got = Walk(new OpeningRules(), clear, 10, 2900, real: (h, p) => p.Z > 100f && p.X > 900f);
        Assert.Equal(new Vector2(0, 1), Assert.Single(got).Dir);
    }

    [Fact]
    public void RealWay_TwoDoorsCloseTogether_BothTold()
    {
        // two doors 1.6 m apart (well inside the 6 m quiet): the quiet that kept one of them out is not for real ways
        var clear = Floor(Corridor, Door, new Rect(1310, 100, 1460, 200), Room);
        Assert.Equal(2, Walk(new OpeningRules(), clear, 10, 2900, real: BeyondTheCorridor).Count);
    }

    [Fact]
    public void RealWay_OneDoor_OneWind()
    {
        Assert.Single(Walk(new OpeningRules(), Floor(Corridor, Door, Room), 10, 2900, real: BeyondTheCorridor));
    }

    [Fact]
    public void SameRoom_PillarGaps_StillQuiet()
    {
        // a hall with pillars; the room cut says the gaps lead back into the same hall: the careful rules
        var pillars = Enumerable.Range(0, 7).Select(i => new Rect(300 + i * 400, 100, 450 + i * 400, 250)).ToArray();
        var clear = Floor((x, z) => x >= -100 && x <= 3000 && z >= -100 && z <= 1500 && !pillars.Any(p => p.Has(x, z)));
        Assert.Empty(Walk(new OpeningRules(), clear, 10, 2900, real: (h, p) => false));
    }

    [Fact]
    public void WallStepsCloser_ThenADoor_Told()
    {
        // the +z wall 4 m off for 6 m, then 1 m off (the space narrows) for 6 m, then a door in that nearer wall
        var clear = Floor(new Rect(-100, -100, 600, 400), new Rect(600, -100, 3000, 100), new Rect(1300, 100, 1450, 200), new Rect(1100, 200, 1700, 400));   // a room 2 m deep: 4 m from him, shallower than the old far line + 1.2 m
        var got = Walk(new OpeningRules(), clear, 10, 2900);
        Assert.Contains(got, g => g.Dir == new Vector2(0, 1) && g.At >= 1300 && g.At <= 1400);
    }

    [Theory]
    [InlineData(40f)]
    [InlineData(55f)]
    public void UpToAnObjectAndBack_NoWind(float step)
    {
        // Haru's west-room run: a 40 cm object 2.2 m to the side at the room's end, the room's wall 5 m off; up to the end and back
        var obj = new Rect(-300, 0, -220, 40);
        var clear = Floor((x, z) => x >= -500 && x <= 50 && z >= -1500 && z <= 60 && !obj.Has(x, z));
        var rules = new OpeningRules();
        var got = new List<Vector2>();
        for (float z = -1000; z <= 50; z += step) got.AddRange(rules.Step(new Vector3(0, 0, z), clear, OpeningRules.Foot));
        for (float z = 50; z >= -1000; z -= step) got.AddRange(rules.Step(new Vector3(0, 0, z), clear, OpeningRules.Foot));
        Assert.DoesNotContain(got, g => g.X < -0.5f);
    }

    [Fact]
    public void PillarRow_NoWind()
    {
        // a hall: square pillars 1.5 m wide every 4 m, 1 m beside the path, the hall going on behind them
        var pillars = Enumerable.Range(0, 7).Select(i => new Rect(300 + i * 400, 100, 450 + i * 400, 250)).ToArray();
        var clear = Floor((x, z) => x >= -100 && x <= 3000 && z >= -100 && z <= 1500 && !pillars.Any(p => p.Has(x, z)));
        Assert.Empty(Walk(new OpeningRules(), clear, 10, 2900));
    }

    [Fact]
    public void NarrowGap_NoWind()
    {
        // a 40 cm slit in the wall: Joker does not fit
        Assert.Empty(Walk(new OpeningRules(), Floor(Corridor, new Rect(1000, 100, 1040, 200), Room), 10, 2900));
    }

    [Fact]
    public void ShallowNook_NoWind()
    {
        // a recess 1 m deep and 1.5 m wide: no way through
        Assert.Empty(Walk(new OpeningRules(), Floor(Corridor, new Rect(1000, 100, 1150, 200)), 10, 2900));
    }

    [Fact]
    public void WideningGradually_NoWind()
    {
        // the +z wall steps back 30 cm at a time (a funnel): never a jump from walled to open
        var rects = new List<Rect> { Corridor };
        for (int i = 0; i < 20; i++) rects.Add(new Rect(1000 + i * 40, 100, 3000, 130 + i * 30));
        Assert.Empty(Walk(new OpeningRules(), Floor(rects.ToArray()), 10, 2900));
    }

    [Fact]
    public void WalkingStraightAtAWall_NeverArms()
    {
        // a dead end: he walks at the end wall, then backs away from it — the wall ahead going away is no opening
        var rules = new OpeningRules();
        var clear = Floor(new Rect(-100, -100, 1000, 100));
        Assert.Empty(Walk(rules, clear, 10, 990));
        for (float x = 990; x >= 10; x -= 40) Assert.Empty(rules.Step(new Vector3(x, 0, 0), clear, OpeningRules.Foot));
    }

    [Fact]
    public void TeleportIntoTheOpen_NoWind()
    {
        var rules = new OpeningRules();
        var clear = Floor(Corridor, Door, Room);
        Assert.Empty(Walk(rules, clear, 10, 900));                                              // walled both sides, armed
        Assert.Empty(rules.Step(new Vector3(1500, 0, 450), clear, OpeningRules.Foot));         // 4.5 m in one poll
        Assert.Empty(Walk(rules, clear, 1500, 2400, z: 450));
    }

    [Fact]
    public void ClimbOrDrop_NoWind()
    {
        var rules = new OpeningRules();
        var clear = Floor(Corridor, Door, Room);
        Assert.Empty(Walk(rules, clear, 10, 970));
        Assert.Empty(rules.Step(new Vector3(1010, 100, 0), clear, OpeningRules.Foot));   // up a ledge (1 m) right at the door
        Assert.Empty(rules.Step(new Vector3(1050, 100, 0), clear, OpeningRules.Foot));
    }

    [Fact]
    public void SlowClimb_AtTheDoor_NoWind()
    {
        // a ledge climbed over five polls (20 cm each, forward along the corridor) right where the door is
        var rules = new OpeningRules();
        var clear = Floor(Corridor, Door, Room);
        Assert.Empty(Walk(rules, clear, 10, 850));
        for (int i = 1; i <= 8; i++)
            Assert.Empty(rules.Step(new Vector3(850 + i * 40, MathF.Min(i, 5) * 20, 0), clear, OpeningRules.Foot));
    }

    [Fact]
    public void Reset_ForgetsTheWalls()
    {
        var rules = new OpeningRules();
        var clear = Floor(Corridor, Door, Room);
        Assert.Empty(Walk(rules, clear, 10, 970));
        rules.Reset();                                                   // a climb, a menu, a load
        Assert.Empty(Walk(rules, clear, 1010, 1130));
    }

    [Fact]
    public void StandingStill_NoWind()
    {
        var rules = new OpeningRules();
        var clear = Floor(Corridor, Door, Room);
        Assert.Empty(Walk(rules, clear, 10, 970));
        for (int i = 0; i < 20; i++) Assert.Empty(rules.Step(new Vector3(970, 0, 0), clear, OpeningRules.Foot));
    }

    [Fact]
    public void QuietAfterAWind()
    {
        // two doors 80 cm apart on the same side: one wind (the wall between is too short, and the side is quiet for 6 m)
        var clear = Floor(Corridor, Door, new Rect(1230, 100, 1380, 200), Room);
        Assert.Single(Walk(new OpeningRules(), clear, 10, 2900));
    }

    [Fact]
    public void TwoDoorsFarApart_TwoWinds()
    {
        var clear = Floor(Corridor, Door, new Rect(1800, 100, 1950, 200), Room);
        Assert.Equal(2, Walk(new OpeningRules(), clear, 10, 2900).Count);
    }

    [Fact]
    public void ARecessShallowerThanAWay_BecomesTheLine_TheDoorAfterItIsTold()
    {
        // the +z side: an object strip 80 cm off for 4 m, then the wall itself at 190 cm (110 cm deeper: no way), then a door into a room
        // (the sweep, F151_014: the line stayed on the objects, the ramp ran out on the recess, the door was never told)
        var clear = Floor((x, z) =>
            (x >= -100 && x <= 3000 && z >= -100 && z <= 190 && !(x >= 0 && x <= 400 && z >= 80))
            || (x >= 1400 && x <= 1550 && z >= 190 && z <= 300) || (x >= 1000 && x <= 2500 && z >= 300 && z <= 800));
        var got = Walk(new OpeningRules(), clear, 10, 2900);
        var only = Assert.Single(got);
        Assert.Equal(new Vector2(0, 1), only.Dir);
        Assert.InRange(only.At, 1400, 1480);
    }

    [Fact]
    public void Directions_EveryFortyFiveDegrees()
    {
        Assert.Equal(8, OpeningRules.Directions.Length);
        Assert.All(OpeningRules.Directions, d => Assert.Equal(1f, d.Length(), 3));
        Assert.Equal(new Vector2(0, 1), OpeningRules.Directions[2]);
    }

    [Fact]
    public void RayToQuad_HitsTheNearEdge()
    {
        var a = new Vector2(500, -100); var b = new Vector2(500, 100); var c = new Vector2(540, -100); var d = new Vector2(540, 100);
        Assert.Equal(500f, OpeningRules.RayToQuad(Vector2.Zero, new Vector2(1, 0), a, b, c, d), 2);
        Assert.Equal(float.PositiveInfinity, OpeningRules.RayToQuad(Vector2.Zero, new Vector2(-1, 0), a, b, c, d));
        Assert.Equal(0f, OpeningRules.RayToQuad(new Vector2(520, 0), new Vector2(0, 1), a, b, c, d));
    }
}
