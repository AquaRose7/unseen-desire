using p5r.accessibility.Components;
using Xunit;
using Board = p5r.accessibility.Components.PicturePuzzleRules.Board;
using R = p5r.accessibility.Components.PicturePuzzleRules;

namespace modtests;

/// <summary>Futaba's picture puzzles: the words for each change of the board and the I J K L rows (the Great Corridor's first mural, puzzle 10,
/// as Haru found it: pieces 3 1 4 0 2 in slots 0 - 4).</summary>
public class PicturePuzzleRulesTests
{
    private static readonly R.Mural Mural = R.Murals[10];
    private static Board B(int state, int cursor, int held, params int[] pieceAt) => new(state, 10, cursor, pieceAt, held);

    [Fact]
    public void OpeningSaysTheCountHowManyAreHomeAndTheStripUnderTheCursor()
        => Assert.Equal("Picture puzzle, 5 strips, 1 in place. <I> <J> <K> <L> for the details. Slot 1: two men in suits.",
                        R.Line(null, B(R.Choosing, 0, -1, 3, 1, 4, 0, 2), Mural));

    [Fact]
    public void MovingTheCursorIsShort()
    {
        var a = B(R.Choosing, 0, -1, 0, 1, 4, 3, 2);
        Assert.Equal("Slot 2: the throne. Joins the left. In place.", R.Line(a, B(R.Choosing, 1, -1, 0, 1, 4, 3, 2), Mural));
    }

    [Fact]
    public void Seams()
    {
        Assert.Equal("Joins both sides.", R.Seams(new[] { 0, 1, 2, 4, 3 }, 1));
        Assert.Equal("Joins the right.", R.Seams(new[] { 2, 0, 1, 4, 3 }, 1));
        Assert.Equal("", R.Seams(new[] { 3, 1, 4, 0, 2 }, 0));
    }

    [Fact]
    public void HoldingAndMovingAndPuttingDown()
    {
        var choose = B(R.Choosing, 3, -1, 3, 1, 4, 0, 2);
        var hold = B(R.Holding, 3, 0, 3, 1, 4, 0, 2);
        Assert.Equal("Holding the bird.", R.Line(choose, hold, Mural));
        var moved = B(R.Holding, 4, 0, 3, 1, 4, 2, 0);
        Assert.Equal("Slot 5.", R.Line(hold, moved, Mural));
        Assert.Equal("Put down. 1 of 5 in place.", R.Line(moved, B(R.Choosing, 4, -1, 3, 1, 4, 2, 0), Mural));
    }

    [Fact]
    public void TheWholePictureOnceSolved()
    {
        var last = B(R.Holding, 1, 1, 0, 1, 2, 3, 4);
        Assert.StartsWith("Picture complete. A woman", R.Line(last, B(R.Solved, 1, -1, 0, 1, 2, 3, 4), Mural));
        Assert.StartsWith("Picture complete.", R.Line(last, B(11, 1, -1, 0, 1, 2, 3, 4), Mural));      // a moment's state: the board says it
        Assert.Null(R.Line(B(R.Solved, 1, -1, 0, 1, 2, 3, 4), B(R.Solved, 1, -1, 0, 1, 2, 3, 4), Mural));
    }

    [Fact]
    public void AStateBetweenSaysNothing() => Assert.Null(R.Line(B(R.Choosing, 3, -1, 3, 1, 4, 0, 2), B(11, 3, 0, 3, 1, 4, 0, 2), Mural));

    [Fact]
    public void TheRowsShowEdgesFitAndThePictureSoFar()
    {
        var rows = R.PanelRows(B(R.Choosing, 1, -1, 0, 1, 4, 3, 2), Mural);
        Assert.Equal(4, rows.Count);
        Assert.StartsWith("A woman with long orange hair", rows[0].Text);
        Assert.Equal(new[] { "Left edge: columns of hieroglyphs, the throne's red back just inside.", "Right edge: her hands held out, the white step going on." }, rows[1].Items);
        Assert.Equal("Slot 2: the throne. Joins the left. In place.", rows[2].Text);
        Assert.Equal("So far: the bird, the throne, one man in a suit, two men in suits, the staff. 3 of 5 in place.", rows[3].Text);
    }

    [Fact]
    public void AMuralNotDescribedYetStillGivesSlotsAndSeams()
    {
        Assert.Equal("Slot 2. Joins the left. In place.", R.Line(B(R.Choosing, 0, -1, 0, 1, 3, 2), B(R.Choosing, 1, -1, 0, 1, 3, 2), null));
        Assert.Equal(2, R.PanelRows(B(R.Choosing, 1, -1, 0, 1, 3, 2), null).Count);
    }

    // ── the second mural (puzzle 11): eight slanted strips, some upside down; the harder words (joins and turns, no "in place", no counts) ──

    private static readonly R.Mural Second = R.Murals[11];
    private static readonly int[] Upright8 = new int[8];
    private static Board S(int state, int cursor, int held, int[] pieceAt, int[] turn) => new(state, 11, cursor, pieceAt, held, turn);

    [Fact]
    public void TheSecondMuralSaysNoCountAndNoInPlace()
    {
        var home = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        var turned = new[] { 0, 2, 0, 0, 0, 0, 0, 0 };   // the girl's head upside down
        Assert.Equal("Picture puzzle, 8 strips. <I> <J> <K> <L> for the details. Slot 1: the girl's back.", R.Line(null, S(R.Choosing, 0, -1, home, turned), Second));
        Assert.Equal("Slot 2: the girl's head. Upside down.", R.Line(S(R.Choosing, 0, -1, home, turned), S(R.Choosing, 1, -1, home, turned), Second));
        Assert.Equal("Slot 3: the high heels. Joins the right.", R.Line(S(R.Choosing, 1, -1, home, turned), S(R.Choosing, 2, -1, home, turned), Second));
        Assert.Equal("Put down.", R.Line(S(R.Holding, 2, 2, home, turned), S(R.Choosing, 2, -1, home, turned), Second));
    }

    [Fact]
    public void AnUpsideDownStripIsNotHomeAndTheWholeWaitsForIt()
    {
        var home = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        var b = S(R.Choosing, 0, -1, home, new[] { 0, 0, 0, 0, 2, 0, 0, 0 });
        Assert.Equal(7, R.InPlace(b));
        Assert.False(R.IsWhole(b));
        Assert.Null(R.Line(S(R.Holding, 4, 4, home, b.Turn!), S(R.Solved, 4, -1, home, b.Turn!), Second));
        Assert.StartsWith("Picture complete. A small girl", R.Line(S(R.Holding, 4, 4, home, Upright8), S(R.Solved, 4, -1, home, Upright8), Second));
    }

    // ── the third mural (puzzle 12): ten tiles in two rows of five, turned by quarters ──

    private static readonly R.Mural Third = R.Murals[12];
    private static readonly int[] Home10 = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 };
    private static Board T(int state, int cursor, int held, int[] pieceAt, int[] turn) => new(state, 12, cursor, pieceAt, held, turn);

    [Fact]
    public void TheThirdMuralNamesRowsAndJoinsAboveAndBelow()
    {
        var upright = new int[10];
        Assert.Equal("Top row, 1", R.SlotName(Third, 0, 10));
        Assert.Equal("Bottom row, 3", R.SlotName(Third, 7, 10));
        Assert.StartsWith("Picture puzzle, 10 tiles in 2 rows. <I> <J> <K> <L> for the details. Top row, 1: the rainbow wing's tip.", R.Line(null, T(R.Choosing, 0, -1, Home10, upright), Third));
        Assert.Equal("Joins the left, the right and below.", R.Seams(T(R.Choosing, 1, -1, Home10, upright), 1, 5));
        // the top row's last tile and the bottom row's first are not neighbours, side by side or not
        Assert.Equal("", R.Seams(T(R.Choosing, 3, -1, new[] { 0, 1, 2, 4, 5, 3, 6, 7, 8, 9 }, upright), 3, 5));
    }

    [Fact]
    public void TurningATileSaysItsTurnAndWhatItJoinsNow()
    {
        var right = new[] { 0, 0, 0, 0, 3, 0, 0, 0, 0, 0 };   // the purple wing's end a quarter to the right
        var before = T(R.Holding, 4, 4, Home10, right);
        Assert.Equal("Top row, 5. Turned right.", R.SlotLine(Third, before, 4, withTitle: false));
        Assert.Equal("Upside down.", R.Line(before, T(R.Holding, 4, 4, Home10, new[] { 0, 0, 0, 0, 2, 0, 0, 0, 0, 0 }), Third));
        Assert.Equal("Upright. Joins the left and below.", R.Line(before, T(R.Holding, 4, 4, Home10, new int[10]), Third));
    }

    [Fact]
    public void TheThirdMuralsRowsGiveFourEdgesAndTheRowsSoFar()
    {
        var turned = new[] { 0, 0, 0, 0, 0, 0, 0, 1, 0, 0 };
        var rows = R.PanelRows(T(R.Choosing, 7, -1, Home10, turned), Third);
        Assert.StartsWith("Turned left. Upright, it shows: The girl's wide white sleeve", rows[0].Text);
        Assert.Equal(4, rows[1].Items.Length);
        Assert.StartsWith("Top edge: the woman's waist", rows[1].Items[2]);
        Assert.Equal("Bottom row, 3: the dark trousers. Turned left.", rows[2].Text);
        Assert.StartsWith("So far, top row: the rainbow wing's tip, the girl's head", rows[3].Text);
        Assert.Contains("Bottom row: the computer, the girl, the dark trousers, turned left, the office chair, the desk.", rows[3].Text);
        Assert.DoesNotContain("in place", rows[3].Text);
    }
}
