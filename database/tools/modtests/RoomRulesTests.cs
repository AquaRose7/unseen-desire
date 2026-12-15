using p5r.accessibility.Components.Navigation;
using Xunit;
using static p5r.accessibility.Components.Navigation.RoomRules;

namespace modtests;

// The numbers are walktest --rooms measurements of West Building 2F (151_3) and Futaba's 155_4, 2026-10-17.
public class RoomRulesTests
{
    private static readonly Outline Tower = new(15.5f, 15.3f, 144, 0.79f, 0.024f, 227, Levels: 2);
    private static readonly Outline PillaredHall = new(23.5f, 20.5f, 87, 0.90f, 0.117f, 386);
    private static readonly Outline LCorner = new(12.0f, 11.8f, 90, 0.59f, 0.323f, 84);

    [Fact] public void Tower_IsRound() => Assert.Equal(Shape.Round, ShapeOf(Tower));
    [Fact] public void PillaredHall_IsSquare() => Assert.Equal(Shape.Square, ShapeOf(PillaredHall));
    [Fact] public void LCorner_IsOdd() => Assert.Equal(Shape.Odd, ShapeOf(LCorner));
    [Fact] public void Rectangle() => Assert.Equal("Room, 14 by 9 meters, north to south.", ShapeWords(new(14f, 9f, 2, 0.92f, 0.15f, 120)));
    [Fact] public void LongHall() => Assert.Equal("Long hall, 30 by 8 meters, east to west.", ShapeWords(new(30f, 8f, 91, 0.9f, 0.3f, 230)));
    [Fact] public void NarrowLong_IsACorridor() => Assert.Equal("Corridor, 23 meters, north to south.", ShapeWords(new(22.6f, 4.6f, 179, 0.83f, 0.46f, 105)));
    [Fact] public void DiagonalAxis() => Assert.Equal("Room, 14 by 9 meters, north east to south west.", ShapeWords(new(14f, 9f, 44, 0.92f, 0.15f, 120)));
    [Fact] public void Odd_GivesItsSize() => Assert.Equal("Odd-shaped room, about 12 by 12 meters.", ShapeWords(LCorner));
    [Fact] public void TwoLevels() => Assert.Equal("Round room, 15 meters across, on two levels.", ShapeWords(Tower));

    [Fact]
    public void Tower_Line_StairsInside_ThenWaysOut()
        => Assert.Equal("Round room, 15 meters across, on two levels. Stairs up on the east side. 2 ways out: south, on the upper level; south, door to West Building 1F.",
                        Line(Tower, new Way[] { new(25, 850, "door to West Building 1F"), new(700, 0, "stairs up", Inside: true), new(25, 743, "on the upper level") }));

    // live, 2026-10-17: "Stairs up, south." (from the room's centre) next to CorridorGuide's "Stairs up, north east, 2 meters."
    // (from Joker) sounded like two different stairs — the room's own stairs are named by the SIDE they are on
    [Fact]
    public void StairsInside_AreNamedByTheSide()
        => Assert.Equal("Round room, 15 meters across, on two levels. Stairs down on the north side; stairs up on the south side.",
                        Line(Tower, new Way[] { new(0, -600, "stairs down", Inside: true), new(0, 600, "stairs up", Inside: true) }));

    [Fact]
    public void OneWayOut()
        => Assert.Equal("Square room, 22 meters. One way out: east, stairs up.", Line(PillaredHall, new Way[] { new(900, 0, "stairs up") }));

    [Fact]
    public void WaysOut_Clockwise_FromNorth()
        => Assert.Equal("Square room, 22 meters. 3 ways out: north, door; east; south west, wide open.",
                        Line(PillaredHall, new Way[] { new(-700, 700, "wide open"), new(0, -900, "door"), new(900, 0, null) }));

    // offline, West Building 1F: "6 ways out: east; east; south east; south west; west; west."
    [Fact]
    public void SameWays_AreCountedOnce()
        => Assert.Equal("Square room, 22 meters. 6 ways out: 2 ways east; south east; south west; 2 ways west, door.",
                        Line(PillaredHall, new Way[] { new(900, 0, null), new(900, 300, null), new(700, 700, null), new(-700, 700, null), new(-900, 0, "door"), new(-900, -100, "door") }));

    // Haru's new game, Leblanc's attic (2026-10-26): "2 ways out: 2 ways north east, Inside." read as if both ways were named —
    // a place's name is said once, the other way by its direction alone
    [Fact]
    public void SameWays_NamedPlace_SaidOnce()
        => Assert.Equal("Square room, 22 meters. 2 ways out: north east, Inside; north east.",
                        Line(PillaredHall, new Way[] { new(700, -700, "Inside"), new(720, -680, "Inside") }));

    [Fact] public void NoWays_IsTheShapeAlone() => Assert.Equal("Square room, 22 meters.", Line(PillaredHall, Array.Empty<Way>()));

    // Haru, 2026-10-18: "U shaped T etc might be better wording" — the NOTCHES the room leaves in its smallest rectangle,
    // each by the rectangle's sides it touches (compass bearings of their outward sides): a corner notch = two, a side one = one
    private static Outline Notched(params float[][] notches)
        => new(14f, 9f, 0, 0.7f, 0.3f, 90, Notches: notches.Select(n => new Notch(n)).ToArray());

    [Fact] public void OneCornerNotch_IsL() => Assert.Equal("L-shaped room, about 14 by 9 meters.", ShapeWords(Notched(new[] { 0f, 90f })));
    [Fact] public void TwoCornersOnOneSide_IsT() => Assert.Equal("T-shaped room, about 14 by 9 meters.", ShapeWords(Notched(new[] { 180f, 270f }, new[] { 90f, 180f })));
    [Fact] public void OneSideNotch_IsU_OpenThatWay() => Assert.Equal("U-shaped room, about 14 by 9 meters, open to the north.", ShapeWords(Notched(new[] { 0f })));
    [Fact] public void OppositeSideNotches_IsH() => Assert.Equal("H-shaped room, about 14 by 9 meters.", ShapeWords(Notched(new[] { 0f }, new[] { 180f })));
    [Fact] public void FourCorners_IsACross() => Assert.Equal("Cross-shaped room, about 14 by 9 meters.",
        ShapeWords(Notched(new[] { 0f, 90f }, new[] { 90f, 180f }, new[] { 180f, 270f }, new[] { 270f, 0f })));
    // Haru, 2026-10-18 (West Building 1F): "L shaped, but not really an L" — a rectangle whose walls step in a little; with no
    // real notch it is a rectangle once it fills three quarters of its rectangle
    [Fact] public void NoNotch_ThreeQuartersFull_IsARectangle()
        => Assert.Equal("Room, 17 by 13 meters, north to south.", ShapeWords(new(16.8f, 13.2f, 0, 0.83f, 0.165f, 159)));
    [Fact] public void NoNotch_HalfFull_StaysOdd() => Assert.Equal(Shape.Odd, ShapeOf(new(16.8f, 13.2f, 0, 0.6f, 0.3f, 130)));

    // a sprawling open space (offline: F153_003, 119 by 111 meters filling 30 % of its rectangle, 12 openings) is not a room
    [Fact]
    public void BigSprawl_IsAnOpenArea_WithoutItsWays()
        => Assert.Equal("Open area, about 119 by 111 meters.",
                        Line(new(119f, 111f, 0, 0.30f, 0.4f, 3741), new Way[] { new(900, 0, null), new(-900, 0, "door") }));
    [Fact] public void BigButFull_StaysARoom() => Assert.Equal(Shape.Rectangle, ShapeOf(new(192f, 77f, 90, 0.84f, 0.4f, 12013)));

    [Fact] public void DiagonalCorners_StayOdd() => Assert.Equal(Shape.Odd, ShapeOf(Notched(new[] { 0f, 90f }, new[] { 180f, 270f })));
    [Fact] public void ATiltedRectangle_FindsItsCompassSides() => Assert.Equal(Shape.LShape, ShapeOf(Notched(new[] { 44f, 136f })));

    // ...and corridors (Haru: "in corridors saying corridor south north"): the way it runs, nothing more
    private static Outline Corridor(float length, float width, float axis, float fill, params float[][] notches)
        => new(length, width, axis, fill, 0.4f, length * width * fill, Notches: notches.Select(n => new Notch(n)).ToArray(), Corridor: true);

    [Fact] public void StraightCorridor() => Assert.Equal("Corridor, north to south, 23 meters.", ShapeWords(Corridor(22.6f, 4.6f, 179, 0.83f)));
    [Fact] public void CorridorTurning() => Assert.Equal("Corridor, north and east.", ShapeWords(Corridor(34f, 27f, 0, 0.26f, new[] { 0f, 90f })));
    [Fact] public void CorridorT() => Assert.Equal("Corridor, east, south and west.", ShapeWords(Corridor(30f, 20f, 90, 0.4f, new[] { 180f, 270f }, new[] { 90f, 180f })));
    [Fact] public void CorridorOfNoShape_IsJustACorridor() => Assert.Equal("Corridor.", ShapeWords(Corridor(20f, 18f, 0, 0.3f)));
    // ── part 2 (Haru, 2026-10-18: "1 and 2 is good, but won't that make it spammy"): counts on entry, details on request ──
    private static readonly Thing[] RoomThings =
    {
        new("treasure", "Chest", 500, 0), new("treasure", "Vase", -400, -400), new("treasure", "Vase", 0, 500),
        new("Shadow", "Shadow", 0, 600, "facing away"),
        new("hiding spot", "hiding spot", 600, 0), new("hiding spot", "hiding spot", 0, 700), new("hiding spot", "hiding spot", -700, 0),
        new("action", "Climb", 0, -800),
    };

    [Fact] public void Contents_Short_IsCounts()
        => Assert.Equal("In it: 3 treasures, 1 Shadow, 3 hiding spots. Actions: climb.", Contents(RoomThings, full: false));

    [Fact] public void Contents_Full_NamesEachWithItsDirections()
        => Assert.Equal("In it: a chest, east; 2 vases, south and north west; a Shadow, south, facing away; 3 hiding spots, east, south and west. Actions: climb, north.",
                        Contents(RoomThings, full: true));

    // live, 2026-10-18 (the safe room): "In it: 1 consult." — actions are verbs (Consult, Pull Lever, Jump Down): named, not counted
    [Fact] public void Contents_ActionsOnly_AreNamed()
        => Assert.Equal("Actions: consult, pull lever.", Contents(new Thing[] { new("action", "Consult", 0, 500), new("action", "Pull Lever", 0, -500), new("action", "Consult", 100, 500) }, full: false));
    // the REAL WORLD (Haru's list, 2026-10-18): people and things to examine; a person keeps their own name, no article
    private static readonly Thing[] Cafe =
    {
        new("person", "Sojiro", 0, 300), new("person", "Customer", 300, 0), new("thing", "Coffee Siphon", 0, -200),
    };
    [Fact] public void Contents_People_AreCountedAsPeople() => Assert.Equal("In it: 2 people, 1 thing.", Contents(Cafe, full: false));
    [Fact] public void Contents_OnePerson() => Assert.Equal("In it: 1 person.", Contents(new Thing[] { new("person", "Sojiro", 0, 300) }, full: false));
    [Fact] public void Contents_Full_PeopleByTheirOwnNames()
        => Assert.Equal("In it: Sojiro, south; Customer, east; a coffee siphon, north.", Contents(Cafe, full: true));

    [Fact] public void Contents_None_IsNothing() => Assert.Equal("", Contents(Array.Empty<Thing>(), full: true));

    [Fact]
    public void Ways_SayUnexplored_AndInFullWhatLiesBeyond()
    {
        var ways = new Way[] { new(0, -900, "door", Beyond: "a corridor", Unexplored: true), new(900, 0, null, Beyond: "a round room") };
        Assert.Equal("Square room, 22 meters. 2 ways out: north, door, unexplored; east.", Line(PillaredHall, ways));
        Assert.Equal("Square room, 22 meters. 2 ways out: north, door, unexplored; east, to a round room.", Line(PillaredHall, ways, full: true));   // fog: no "to …"
    }

    // review, 2026-10-18 (the spoiler rule): a way into FOG never names what lies beyond it — "to a round room, unexplored"
    // told the shape of a room the minimap still hides
    [Fact]
    public void UnexploredWay_DoesNotSayWhatLiesBeyond()
        => Assert.Equal("Square room, 22 meters. One way out: east, unexplored.",
                        Line(PillaredHall, new Way[] { new(900, 0, null, Beyond: "a round room", Unexplored: true) }, full: true));

    [Fact] public void Brief_ForWhatLiesBeyond() => Assert.Equal("an L-shaped room", Brief(Notched(new[] { 0f, 90f })));
    [Fact] public void Brief_Corridor() => Assert.Equal("a corridor", Brief(Corridor(22.6f, 4.6f, 179, 0.83f)));
    [Fact] public void Again_IsTheShapeAlone() => Assert.Equal("L-shaped room again.", Again(Notched(new[] { 0f, 90f })));
    [Fact] public void Again_Round() => Assert.Equal("Round room again.", Again(Tower));

    [Fact] public void CorridorLine_SaysNoWaysOut() => Assert.Equal("Corridor, north to south, 23 meters.", Line(Corridor(22.6f, 4.6f, 179, 0.83f), new Way[] { new(0, -900, "door") }));

    // Plurals of the game's own names (FLDDNGCHECKNAME / FLDCHECKNAME, 2026-10-19): most names ending in s are already plural
    // ("Scissorses" was heard); "-ss" takes "es"; Kamoshida's "Shelf" and "Wooden Shelf" take "ves".
    private static string Two(string name) => Contents(new Thing[] { new("treasure", name, 0, 500), new("treasure", name, 0, -500) }, full: true);
    [Fact] public void Plural_AlreadyPlural_StaysAsItIs() => Assert.Equal("In it: 2 scissors, north and south.", Two("Scissors"));
    [Fact] public void Plural_AlreadyPlural_TwoWords() => Assert.Equal("In it: 2 iron bars, north and south.", Two("Iron Bars"));
    [Fact] public void Plural_DoubleS_TakesEs() => Assert.Equal("In it: 2 hydraulic presses, north and south.", Two("Hydraulic Press"));
    [Fact] public void Plural_Shelf_TakesVes() => Assert.Equal("In it: 2 wooden shelves, north and south.", Two("Wooden Shelf"));
    [Fact] public void Plural_Box_TakesEs() => Assert.Equal("In it: 2 boxes, north and south.", Two("Box"));
    [Fact] public void Plural_Vase_TakesS() => Assert.Equal("In it: 2 vases, north and south.", Two("Vase"));
    // A name is as plural as its HEAD, the noun before its first joining word (the game's "Shelf with Old Books", "Door to the
    // Ruins", "Wall with Chains"); -is / -us is one thing ("Oasis") — review minors, 2026-10-19.
    private static string One(string name) => Contents(new Thing[] { new("thing", name, 0, 500) }, full: true);
    [Fact] public void Plural_Head_WithAPluralTail_IsOne() => Assert.Equal("In it: a shelf with old books, south.", One("Shelf with Old Books"));
    [Fact] public void Plural_Head_TwoOfThem() => Assert.Equal("In it: 2 shelves with old books, north and south.", Two("Shelf with Old Books"));
    [Fact] public void Plural_Head_DoorToThePlace() => Assert.Equal("In it: a door to the ruins, south.", One("Door to the Ruins"));
    [Fact] public void Plural_Head_DoorAtTheTop() => Assert.Equal("In it: a door at top of the stairs, south.", One("Door at Top of the Stairs"));
    [Fact] public void Plural_Head_PluralHead_StaysPlural() => Assert.Equal("In it: books, south.", One("Books"));
    [Fact] public void Plural_EndsInIs_IsOne() => Assert.Equal("In it: an oasis, south.", One("Oasis"));
    [Fact] public void Plural_EndsInUs_TakesEs() => Assert.Equal("In it: 2 buses, north and south.", Two("Bus"));

    // Leblanc, live 2026-10-19: "a tv" — a word the game writes in capitals stays so
    [Fact] public void Contents_Acronym_KeepsItsCapitals()
        => Assert.Equal("In it: a TV, south.", Contents(new Thing[] { new("thing", "TV", 0, 500) }, full: true));
    [Fact] public void Contents_Acronym_Plural()
        => Assert.Equal("In it: 2 TVs, east and west.", Contents(new Thing[] { new("thing", "TV", 500, 0), new("thing", "TV", -500, 0) }, full: true));
    // Leblanc, live 2026-10-19: "a books" — a name that is already plural takes no article
    [Fact] public void Contents_PluralName_TakesNoArticle()
        => Assert.Equal("In it: books, south; a vase, north.", Contents(new Thing[] { new("thing", "Books", 0, 500), new("thing", "Vase", 0, -500) }, full: true));
    [Fact] public void Contents_DoubleS_KeepsItsArticle() => Assert.Equal("In it: a glass, south.", Contents(new Thing[] { new("thing", "Glass", 0, 500) }, full: true));
    [Fact] public void Contents_Acronym_InAName() => Assert.Equal("In it: a TV stand, south.", Contents(new Thing[] { new("thing", "TV Stand", 0, 500) }, full: true));
    [Fact] public void Contents_ThreeLetterAcronym_KeepsItsCapitals() => Assert.Equal("In it: an ATM, south.", One("ATM"));
    // every capitalised word in the game's name tables has 2 or 3 letters: a longer one is shouted, said plainly
    [Fact] public void Contents_LongCapitalWord_IsLowered() => Assert.Equal("In it: a save point, south.", One("SAVE POINT"));

    // A name the game left empty: said by its kind ("a treasure"), never "a , south" — and never a throw that loses the line.
    [Fact] public void Contents_EmptyName_IsSaidByItsKind()
        => Assert.Equal("In it: a treasure, south.", Contents(new Thing[] { new("treasure", "", 0, 500) }, full: true));

    // ANOTHER LANGUAGE'S NAMES (2026-12-10): the things' names are the game's, in its language - English grammar on them made "2 Truhes",
    // "a Truhe", and took a French "Livres" for a plural; outside English a name is said as the game writes it. The mod's own kind words
    // (treasure, Shadow, hiding spot) keep their English plurals.
    [Fact]
    public void Contents_GameNamesOutsideEnglish_AsTheGameWritesThem()
    {
        var things = new List<RoomRules.Thing>
        {
            new("treasure", "Truhe", 0, -300), new("treasure", "Truhe", 300, 0), new("treasure", "Kiste", 0, 300),
        };
        Assert.Equal("In it: 2 Truhe, north and east; Kiste, south.", RoomRules.Contents(things, full: true, englishNames: false));
        Assert.Equal("In it: 3 treasures.", RoomRules.Contents(things, full: false, englishNames: false));
        Assert.Equal("In it: 2 truhes, north and east; a kiste, south.", RoomRules.Contents(things, full: true));   // English as before
    }
}
