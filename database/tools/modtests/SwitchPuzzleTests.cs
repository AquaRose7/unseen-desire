using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>The switch puzzles' words (plan 2026-12-06-switch-puzzles.md): what a lever changed, where an airlock floats, the goal's airlock.</summary>
public class SwitchPuzzleTests
{
    [Fact]
    public void ChangeLine_both_ways_names_the_kind_once()
        => Assert.Equal("Airlocks 3 and 7 open; 5 and 9 dimmed.", SwitchPuzzle.ChangeLine("Airlock", new[] { 3, 7 }, new[] { 5, 9 }));

    [Fact]
    public void ChangeLine_one_each()
        => Assert.Equal("Airlock 3 opens; 5 dimmed.", SwitchPuzzle.ChangeLine("Airlock", new[] { 3 }, new[] { 5 }));

    [Fact]
    public void ChangeLine_only_dimmed_names_the_kind()
        => Assert.Equal("Airlocks 5 and 9 dimmed.", SwitchPuzzle.ChangeLine("Airlock", new int[0], new[] { 5, 9 }));

    [Fact]
    public void ChangeLine_caps_the_numbers_with_how_many_more()
        => Assert.Equal("Airlocks 1, 2, 3 and 4 open, and 2 more.", SwitchPuzzle.ChangeLine("Airlock", new[] { 1, 2, 3, 4, 5, 6 }, new int[0]));

    [Fact]
    public void ChangeLine_nothing_changed_is_null()
        => Assert.Null(SwitchPuzzle.ChangeLine("Airlock", new int[0], new int[0]));

    [Theory]
    [InlineData("north", 500f, "floats up to the north")]
    [InlineData("south east", -1000f, "floats down to the south east")]
    [InlineData("east", 100f, "floats to the east")]
    [InlineData(null, 2000f, "floats up")]
    public void Floats_words(string? compass, float dy, string expected)
        => Assert.Equal(expected, SwitchPuzzle.Floats(compass, dy));

    [Fact]
    public void LastGate_is_the_last_airlock_of_the_plan()
        => Assert.Equal(12, SwitchPuzzle.LastGate(new[] { -1, 4, -1, 12, -1 }, new HashSet<int> { 4, 12, 20 }));

    // islands 0, 1, 2; the blue flag is bit 1, the green bit 2
    private static readonly SwitchPuzzle.Gate[] Gates =
    {
        new(10, 0, 1, OnMask: 1, OffMask: 0, Fixed: true, ToggleMask: 0),   // 0 -> 1 while blue is on
        new(11, 1, 2, OnMask: 0, OffMask: 2, Fixed: true, ToggleMask: 2),   // 1 -> 2 while green is off, flips green
        new(12, 2, 0, OnMask: 0, OffMask: 0, Fixed: true, ToggleMask: 0),   // 2 -> 0 always
    };

    [Fact]
    public void Route_pulls_the_lever_that_opens_the_way()
    {
        var levers = new[] { new SwitchPuzzle.Lever(20, 0, ToggleMask: 1) };   // the blue lever stands on island 0
        var route = SwitchPuzzle.Route(0, 0, 2, Gates, levers, Array.Empty<(int, int)>());
        Assert.Equal(new[] { new SwitchPuzzle.Step(true, 20), new SwitchPuzzle.Step(false, 10), new SwitchPuzzle.Step(false, 11) }, route);
    }

    [Fact]
    public void Route_on_the_goals_island_is_empty()
        => Assert.Empty(SwitchPuzzle.Route(1, 0, 1, Gates, new SwitchPuzzle.Lever[0], Array.Empty<(int, int)>())!);

    [Fact]
    public void Route_none_when_no_setting_reaches()
        => Assert.Null(SwitchPuzzle.Route(0, 0, 2, Gates, new SwitchPuzzle.Lever[0], Array.Empty<(int, int)>()));

    [Fact]
    public void Route_skips_a_gate_whose_effect_is_not_known()
    {
        var unknown = new[] { Gates[0] with { Fixed = false }, Gates[1], Gates[2] };
        var levers = new[] { new SwitchPuzzle.Lever(20, 0, ToggleMask: 1) };
        Assert.Null(SwitchPuzzle.Route(0, 0, 2, unknown, levers, Array.Empty<(int, int)>()));
    }

    [Fact]
    public void Route_walks_an_always_open_link_without_a_step()
        => Assert.Equal(new[] { new SwitchPuzzle.Step(false, 11) }, SwitchPuzzle.Route(0, 0, 2, Gates, new SwitchPuzzle.Lever[0], new[] { (0, 1) }));

    [Fact]
    public void Route_a_float_that_sets_a_flag_on_opens_the_next()
    {
        // 0 -> 1 sets green (bit 2) on; 1 -> 2 only while green is on
        var gates = new[]
        {
            new SwitchPuzzle.Gate(30, 0, 1, OnMask: 0, OffMask: 0, Fixed: true, ToggleMask: 0, SetMask: 2),
            new SwitchPuzzle.Gate(31, 1, 2, OnMask: 2, OffMask: 0, Fixed: true, ToggleMask: 0),
        };
        Assert.Equal(new[] { new SwitchPuzzle.Step(false, 30), new SwitchPuzzle.Step(false, 31) },
            SwitchPuzzle.Route(0, 0, 2, gates, new SwitchPuzzle.Lever[0], Array.Empty<(int, int)>()));
    }

    [Fact]
    public void LastGate_none_is_minus_one()
        => Assert.Equal(-1, SwitchPuzzle.LastGate(new[] { -1, 7 }, new HashSet<int> { 4 }));
}
