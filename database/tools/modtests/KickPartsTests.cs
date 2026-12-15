using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

/// <summary>A Kick Down that opens a way (navmesh\kick_parts.txt): which parts belong to a field, and the pose the walk map plans with.</summary>
public class KickPartsTests
{
    private static readonly List<KickParts.Part> Parts = KickParts.Parse(new[]
    {
        "# comment",
        "F155_003_00 24 1605 1 7602",
        "F155_006_00 21 54 1 10966",
        "F155_006_00 x 54 1 10966",   // not a number: left out
    });

    [Fact]
    public void ParsesAndFindsAFieldsParts()
    {
        Assert.Equal(2, Parts.Count);
        Assert.Equal(new KickParts.Part("F155_003_00", 24, 1605, 1, 7602), Assert.Single(KickParts.In(Parts, 155, 3)));
        Assert.Empty(KickParts.In(Parts, 155, 30));
    }

    [Fact]
    public void NotKickedYetPlansWithTheKickedPoseOtherwiseTheGamesOwn()
    {
        var part = Parts[0];
        Assert.Equal(1, KickParts.PlannedPose(part, kicked: false));
        Assert.Null(KickParts.PlannedPose(part, kicked: true));
        Assert.Null(KickParts.PlannedPose(part, kicked: null));
    }
}
