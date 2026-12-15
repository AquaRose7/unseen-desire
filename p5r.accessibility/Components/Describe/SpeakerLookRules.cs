using System.Text.RegularExpressions;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// When a portrait's first LOOK and a scene's own description meet on one line (Haru, 2026-12-02: "if a scene comes with the portrait
/// description let only the full description read ... the issue if they come together"): a scene line said ahead of the same line that
/// NAMES the speaker covers the look - the look is marked heard and not said. On different lines both are said, as before. Pure:
/// modtests check it.
/// </summary>
internal static class SpeakerLookRules
{
    /// <summary>Words of a speaker's label that are no NAME: titles, and the generic words of a label a scene line uses for anyone ("A
    /// Shadow lunges" is no description of Shadow Kamoshida; the session review, 2026-12-02).</summary>
    private static readonly HashSet<string> NotNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Mr", "Mrs", "Ms", "Miss", "Dr", "Sir", "Lady", "Coach", "Principal", "Detective", "The",
        "Shadow", "Old", "Young", "Man", "Woman", "Men", "Women", "Boy", "Girl", "Guy", "Kid", "Child", "Male", "Female",
        "Student", "Students", "Teacher", "Officer", "Police", "Policeman", "Guard", "Staff", "Clerk", "Employee", "Worker",
        "Customer", "Owner", "Doctor", "Nurse", "Voice", "Mysterious", "Masked", "Boss", "Chief", "Manager", "President",
        "Announcer", "Reporter", "Host", "Waiter", "Waitress", "Maid", "Butler", "Attendant", "Stranger", "Person", "People",
        "Someone", "Everyone", "All", "Crowd", "Big", "Little", "Brother", "Sister", "Mother", "Father", "Mom", "Dad",
    };

    /// <summary>Does one of <paramref name="sceneLines"/> name <paramref name="speaker"/>? A name word (3 letters or more, not in
    /// <see cref="NotNames"/>, a capital first) as a whole word written the SAME way - a name is a proper noun: "brown hair" never
    /// names the Brown-Haired Student; a speaker with no such word ("???", "Student") never.</summary>
    internal static bool CoveredByScene(string? speaker, IReadOnlyList<string> sceneLines)
    {
        if (string.IsNullOrWhiteSpace(speaker) || sceneLines.Count == 0) return false;
        var words = Regex.Split(speaker, @"[^\p{L}]+").Where(w => w.Length >= 3 && char.IsUpper(w[0]) && !NotNames.Contains(w)).ToArray();
        if (words.Length == 0) return false;
        foreach (string line in sceneLines)
            foreach (string w in words)
                if (Regex.IsMatch(line, $@"\b{Regex.Escape(w)}\b")) return true;
        return false;
    }
}
