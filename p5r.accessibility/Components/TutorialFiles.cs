namespace p5r.accessibility.Components;

/// <summary>
/// THE TUTORIAL FILES OF A LANGUAGE (2026-12-10, all the game's languages): database\tutorial\build_tutorial.py builds, for each of the
/// game's nine languages, the game's tutorial scripts with our pages after theirs, our own tutorials SYSTEM 15 - 18 and that language's
/// INIT\TTRTABLE.BIN, into GameFiles\Tutorials\&lt;CODE&gt;\ (the mod folder's Tutorials\&lt;CODE&gt;\). CriFs binds a file at the route
/// R2\&lt;its path in the CPK&gt; whatever CPK folder a mod puts it under (the folder's name is replaced by R2 - so EN.CPK\ files reached
/// every language): TutorialBinds hands it these routes for the game's language. A language with no set has none. Pure (modtests).
/// </summary>
internal static class TutorialFiles
{
    internal const string Folder = "Tutorials";

    /// <summary>(the CriFs route, the file) of every file in &lt;modDir&gt;\Tutorials\&lt;code&gt;\.</summary>
    internal static IEnumerable<(string Route, string Path)> Routes(string modDir, string code)
    {
        string root = Path.Combine(modDir, Folder, code);
        if (!Directory.Exists(root)) yield break;
        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            yield return ("R2\\" + Path.GetRelativePath(root, file).Replace('/', '\\'), file);
    }
}
