namespace modtests;

/// <summary>The mod's shipped files, found by walking up from the test assembly to the repository.</summary>
internal static class TestPaths
{
    internal static string Repo
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (Directory.Exists(Path.Combine(d.FullName, "p5r.accessibility"))) return d.FullName;
            throw new DirectoryNotFoundException("p5r.accessibility not found above " + AppContext.BaseDirectory);
        }
    }

    internal static string Grid => Path.Combine(Repo, "p5r.accessibility", "hrtf", "ku100.p5rh");
}
