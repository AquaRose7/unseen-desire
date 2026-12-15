namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// A GUIDED STORY DAY's ways, pure (modtests). While the game's flag 96 is on, the real world's hit scripts branch on the story event
/// (COUNT[16] / 100: 1092 = the first school morning) and REFUSE some ways with a "wrong way" line - Shibuya's walkway that morning: the
/// Underground Mall, Central Street, the Inogami side's "Go Outside Ticket Gate" ("I'm on the wrong side") - while a few play the story's
/// next scene. navmesh\story_ways.txt (tools\story_ways.py, from the scripts): "refuse 1092 F001_002_00 14" = a way the routes do not go
/// through that day; "mark 1092 F001_002_00 0" = a BOOKMARK that day (only the confusing ones Haru chose: the walkway's "Station Square",
/// the way on to the Ginza Line, whose exit does not name it - a player's report and Haru, 2026-11-27).
/// </summary>
internal sealed class StoryWays
{
    private readonly HashSet<(int Event, string Stem, int Hit)> _refused = new(), _marks = new();

    internal static StoryWays Parse(IEnumerable<string> lines)
    {
        var ways = new StoryWays();
        foreach (string line in lines)
        {
            if (line.StartsWith('#')) continue;
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 4 || !int.TryParse(p[1], out int ev) || !int.TryParse(p[3], out int hit)) continue;
            if (p[0] == "refuse") ways._refused.Add((ev, p[2], hit));   // lang: id
            else if (p[0] == "mark") ways._marks.Add((ev, p[2], hit));   // lang: id
        }
        return ways;
    }

    /// <summary>The game refuses this hit on this story event (0 = no guided event now: nothing is refused).</summary>
    internal bool Refused(int storyEvent, string stem, int hit) => storyEvent != 0 && _refused.Contains((storyEvent, stem, hit));

    /// <summary>The hits of this field division bookmarked on this story event.</summary>
    internal IEnumerable<int> Marks(int storyEvent, string stem)
        => storyEvent == 0 ? Enumerable.Empty<int>() : _marks.Where(m => m.Event == storyEvent && m.Stem == stem).Select(m => m.Hit);

    /// <summary>The guided story event from the game's flag 96 and COUNT[16] (0 when the flag is off or either is unknown).</summary>
    internal static int EventOf(bool? guided, int? count) => guided == true && count is > 0 and var c ? c / 100 : 0;
}
