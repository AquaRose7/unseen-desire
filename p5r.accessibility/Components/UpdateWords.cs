namespace p5r.accessibility.Components;

/// <summary>
/// What the mod menu's CHECK FOR UPDATES says (Haru, 2026-12-05): the installed version against the site's two lists, Stable
/// (manifest.json) and Testing (testing/manifest.json; none, or older than Stable after a promote, = no Testing version). Pure: tested in
/// modtests (UpdateWordsTests); <see cref="UpdateCheck"/> fetches the lists.
/// </summary>
internal static class UpdateWords
{
    /// <summary>Negative, 0 or positive as version <paramref name="a"/> is older, the same or newer than <paramref name="b"/>, part by part as
    /// numbers ("0.1.9" before "0.1.10"; a missing part counts 0).</summary>
    internal static int Compare(string a, string b)
    {
        int[] x = Parts(a), y = Parts(b);
        for (int i = 0; i < Math.Max(x.Length, y.Length); i++)
        {
            int p = i < x.Length ? x[i] : 0, q = i < y.Length ? y[i] : 0;
            if (p != q) return p.CompareTo(q);
        }
        return 0;
    }

    private static int[] Parts(string v)
        => v.Trim().TrimStart('v', 'V').Split('.')
            .Select(p => int.TryParse(new string(p.TakeWhile(char.IsDigit).ToArray()), out int n) ? n : 0).ToArray();

    /// <summary>Something newer on the player's OWN track (the title's notice, Haru, 2026-12-05): a newer Stable, or - for a player already ahead
    /// of Stable, on Testing - a newer Testing. A Testing version alone is no notice for a Stable player.</summary>
    internal static bool IsNew(string installed, string? stable, string? testing)
    {
        if (stable == null || !char.IsDigit(installed.Trim().TrimStart('v', 'V').FirstOrDefault())) return false;   // "unknown": no notice
        if (Compare(installed, stable) < 0) return true;
        return testing != null && Compare(installed, stable) > 0 && Compare(installed, testing) < 0;
    }

    /// <summary>A list's "version" from its first bytes (the lists are ~600 KB with the release's files; the version is their first key); null
    /// when there is none.</summary>
    internal static string? VersionIn(string start)
    {
        var m = System.Text.RegularExpressions.Regex.Match(start, "\"version\"\\s*:\\s*\"([^\"]+)\"");   // lang: id
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>The line for the installed version, the site's Stable (null = the site could not be read) and Testing (null = none).</summary>
    /// <param name="testingUnread">The Testing list could not be read (an error - not "there is none"): nothing is claimed about it.</param>
    internal static string Line(string installed, string? stable, string? testing, bool testingUnread = false)
    {
        if (stable == null) return ModWords.Get("upd.unreachable", "Couldn't reach the site.");
        if (testing != null && Compare(testing, stable) <= 0) testing = null;   // a Testing list older than Stable: none
        string Unread = ModWords.Get("upd.testing_unread", " The Testing version couldn't be read.");
        int vsStable = Compare(installed, stable);
        if (vsStable < 0) return ModWords.Fill("upd.new_out", "A new version is out: {s1}. You have {s2}. Open the installer to update.", ("s1", stable), ("s2", installed));
        if (vsStable == 0)
            return testing != null ? ModWords.Fill("upd.stable_testing_out", "You have {s1}, the newest Stable version. A Testing version is out: {s2}.", ("s1", installed), ("s2", testing))
                 : testingUnread ? ModWords.Fill("upd.newest_stable", "You have {s1}, the newest Stable version.", ("s1", installed)) + Unread
                 : ModWords.Fill("upd.newest", "You have {s1}, the newest version.", ("s1", installed));
        if (testing == null) return ModWords.Fill("upd.newer_than_stable", "You have {s1}, newer than the site's Stable {s2}.", ("s1", installed), ("s2", stable)) + (testingUnread ? Unread : "");
        int vsTesting = Compare(installed, testing);
        if (vsTesting < 0) return ModWords.Fill("upd.newer_testing", "You have {s1}. A newer Testing version is out: {s2}. Stable is {s3}.", ("s1", installed), ("s2", testing), ("s3", stable));
        if (vsTesting == 0) return ModWords.Fill("upd.newest_testing", "You have {s1}, the newest Testing version. Stable is {s2}.", ("s1", installed), ("s2", stable));
        return ModWords.Fill("upd.newer_than_both", "You have {s1}, newer than the site's: Stable {s2}, Testing {s3}.", ("s1", installed), ("s2", stable), ("s3", testing));
    }
}
