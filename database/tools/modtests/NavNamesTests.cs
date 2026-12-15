using p5r.accessibility.Components;
using p5r.accessibility.Components.Navigation;
using Xunit;

namespace modtests;

// THE SCANNER'S NAMES stay English inside (the code compares them) and are translated where they are SAID (NavNames, review 2026-12-13:
// Say / SayTail / "Door to" / "face" / "by" had no test).
public class NavNamesTests
{
    private static string Line(string key, string english, string text) => $"{key}\tFR\t{ModWords.Fingerprint(english)}\t{text}";

    private static readonly Dictionary<(string Key, string Lang), (string Fp, string Text)> Fr = ModWords.Parse(string.Join("\n",
        Line("nav.name.door", "Door", "Porte"),
        Line("nav.name.bookmark", "Bookmark", "Repère"),
        Line("nav.obj.sofa", "Sofa", "Canapé"),
        Line("nav.name.savage", "Savage", "Sauvage"),
        Line("nav.name.hiding_spot", "Hiding spot", "Cachette"),
        Line("nav.name.door_to", "Door to {s1}", "Porte vers {s1}"),
        Line("nav.name.face", "face {s1}", "vers {s1}"),
        Line("nav.name.by", "by {s1}", "près de {s1}"),
        Line("check.examine", "Examine", "Examiner")));

    [Theory]
    [InlineData("Door", "Porte")]                                       // a whole name of the list
    [InlineData("Hiding spot, face est", "Cachette, vers est")]        // a head and its facing (the compass word comes said already)
    [InlineData("Door to Lobby", "Porte vers Lobby")]                  // a place the game named stays as it is
    [InlineData("Bookmark, by Sofa", "Repère, près de Canapé")]        // the thing after "by" is said too
    [InlineData("Bookmark, by Treasure", "Repère, près de Treasure")]  // a name the list lacks: as it is
    [InlineData("Shadow, Savage", "Shadow, Sauvage")]
    [InlineData("Examine", "Examiner")]                                 // a bare Examine prompt: the prompt's own word (Haru's Japanese game, 2026-12-14)
    [InlineData("", "")]
    public void Say_French(string name, string said) => Assert.Equal(said, NavNames.Say(name, "FR", Fr));

    [Fact]
    public void Say_English_IsTheNameItself()
        => Assert.Equal("Bookmark, by Sofa", NavNames.Say("Bookmark, by Sofa", "EN", ModWords.For("EN")));

    [Theory]
    [InlineData(", Savage", ", Sauvage")]
    [InlineData(", face nord, Savage", ", vers nord, Sauvage")]
    [InlineData("", "")]
    [InlineData(" (2)", " (2)")]   // not a tail of parts: as it is
    public void SayTail_French(string tail, string said) => Assert.Equal(said, NavNames.SayTail(tail, "FR", Fr));
}
