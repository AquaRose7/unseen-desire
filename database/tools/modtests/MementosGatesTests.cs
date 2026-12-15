using System.Numerics;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>Aiyatsbus' story wall (191_61, RE §116): its box in F091_020, the piece turned twice (as the game laid it, "[Floor] F091_020 2 0 0 0"),
/// so the wall stands across the hall at z -1899 .. -1801 — the minimap's Locked Door at (-94, -1962), the Examine before it at z -1550.</summary>
public class MementosGatesTests
{
    private const string Line = "F191_061 10106 F091_020 -703 1801 703 1899 -0 1500";
    private static readonly MementosGates.Piece Piece = new(91, 20, 2, 0f, 0f, 0f);

    [Fact]
    public void The_line_reads()
    {
        var g = MementosGates.Parse(Line)!.Value;
        Assert.Equal((191, 61, 10106, 91, 20), (g.Major, g.Minor, g.Flag, g.ModelMajor, g.ModelMinor));
    }

    [Fact]
    public void Script_flags_become_the_games_ids()
    {
        Assert.Equal(0x20000259u, MementosGates.FullId(6745));
        Assert.Equal(0x20000F7Au, MementosGates.FullId(10106));
        Assert.Equal(0x10000000u, MementosGates.FullId(3072));
        Assert.Equal(5u, MementosGates.FullId(5));
    }

    [Fact]
    public void Turned_twice_the_wall_crosses_the_hall_north_of_the_examine()
    {
        var g = MementosGates.Parse(Line)!.Value;
        var corners = new[] { (g.X0, g.Z0), (g.X1, g.Z0), (g.X0, g.Z1), (g.X1, g.Z1) }.Select(c => MementosGates.Place(new Vector3(c.Item1, 0, c.Item2), Piece)).ToList();
        Assert.Equal(-1899f, corners.Min(c => c.Z), 0);
        Assert.Equal(-1801f, corners.Max(c => c.Z), 0);
        Assert.Equal(-703f, corners.Min(c => c.X), 0);
    }
}
