namespace p5r.accessibility.Native;

/// <summary>
/// THE GAME'S TEXT LANGUAGE (Haru, 2026-12-09: "make the game playable with all its langs"). The game asks Steam
/// (FUN_148007F80: ISteamApps + 0x20, GetCurrentGameLanguage) and maps the name through its own table at 0x1417E76C0 - english 0,
/// french 1, italian 2, german 3, spanish 4, brazilian 5, russian 6, japanese 7, tchinese 8, schinese 9, koreana 10; a name not in it
/// is 0, English - then reads CPK\&lt;code&gt;.CPK beside BASE.CPK. The PC game ships nine (Steam depots 1687952 - 1687959, 1753980).
/// The mod's code is that CPK's name (EN FR IT DE ES JP KR SC TC); every language-tied thing asks <see cref="Code"/>: the extracted
/// data's folder, the font table (<see cref="FontTable"/>), the tutorial files, which scene cues may match by English text.
/// Where it comes from (GameLanguageSetup): the Localisation Framework (p5rpc.modloader's own source, Steam's answer), else the one
/// language CPK beside the game, else English (RE_FINDINGS §151). Plain C# 10 (modtests).
/// </summary>
internal static class GameLanguage
{
    /// <summary>The hidden test switch in mod_settings.json: a code ("FR") makes Steam answer that language to the game and the mod.</summary>
    internal const string TestKey = "test_language";

    /// <summary>The nine, English first.</summary>
    internal static readonly string[] Codes = { "EN", "FR", "IT", "DE", "ES", "JP", "KR", "SC", "TC" };

    private static readonly (string Steam, string Code)[] SteamNames =
    {
        ("english", "EN"), ("french", "FR"), ("italian", "IT"), ("german", "DE"), ("spanish", "ES"),
        ("japanese", "JP"), ("koreana", "KR"), ("schinese", "SC"), ("tchinese", "TC"),
    };

    private static readonly (string Id, string Code)[] FrameworkIds =
    {
        ("en", "EN"), ("fr", "FR"), ("it", "IT"), ("de", "DE"), ("es", "ES"),
        ("ja", "JP"), ("ko", "KR"), ("zh-Hans", "SC"), ("zh-Hant", "TC"),
    };

    private static volatile string _code = "EN";

    /// <summary>The language the game shows, as its CPK's name; never null (English until GameLanguageSetup ran).</summary>
    internal static string Code => _code;

    internal static bool IsEnglish => _code == "EN";   // lang: id

    /// <summary>The font table of <see cref="Code"/> (a file stem in charsets).</summary>
    internal static string FontTable => FontTableOf(_code);

    internal static void Set(string code) => _code = Array.IndexOf(Codes, code) >= 0 ? code : "EN";

    /// <summary>Steam's name for a language as the game maps it; anything outside the nine is English (the game's default 0).</summary>
    internal static string FromSteamName(string? steam)
    {
        foreach (var (s, c) in SteamNames)
            if (string.Equals(s, steam, StringComparison.OrdinalIgnoreCase)) return c;
        return "EN";
    }

    internal static string SteamNameOf(string code)
    {
        foreach (var (s, c) in SteamNames)
            if (c == code) return s;
        return "english";
    }

    /// <summary>The Localisation Framework's language id; null outside the nine.</summary>
    internal static string? FromFrameworkId(string? id)
    {
        foreach (var (i, c) in FrameworkIds)
            if (string.Equals(i, id, StringComparison.OrdinalIgnoreCase)) return c;
        return null;
    }

    internal static string FrameworkIdOf(string code)
    {
        foreach (var (i, c) in FrameworkIds)
            if (c == code) return i;
        return "en";
    }

    /// <summary>The framework's answer when it is one of the nine; else the ONE language CPK beside the game (names without .CPK);
    /// else English (two or more language CPKs cannot tell which the game reads).</summary>
    /// <summary>The framework's answer; else Steam's own, as its app manifest keeps it (<paramref name="steamLanguage"/>, the name
    /// Steam gives the game too, mapped as the game maps it - FUN_148007F80: a language outside the nine is English); else the one
    /// language CPK; else English.</summary>
    internal static string Resolve(string? frameworkId, IEnumerable<string> cpksPresent, string? steamLanguage = null)
    {
        if (FromFrameworkId(frameworkId) is { } fromFramework) return fromFramework;
        if (steamLanguage is { Length: > 0 }) return FromSteamName(steamLanguage);
        var languages = cpksPresent.Where(c => Array.IndexOf(Codes, c.ToUpperInvariant()) >= 0).ToList();
        return languages.Count == 1 ? languages[0].ToUpperInvariant() : "EN";
    }

    /// <summary>The language in a Steam app manifest (appmanifest_&lt;app&gt;.acf): the MOUNTED one (the files installed), else the one
    /// chosen; null when it has neither.</summary>
    internal static string? ManifestLanguage(string acf)
    {
        foreach (string block in new[] { "MountedConfig", "UserConfig" })
        {
            var m = System.Text.RegularExpressions.Regex.Match(acf, "\"" + block + "\"\\s*\\{[^}]*?\"language\"\\s*\"([^\"]*)\"");   // lang: id (Steam's manifest keys)
            if (m.Success && m.Groups[1].Value.Length > 0) return m.Groups[1].Value;
        }
        return null;
    }

    /// <summary>The game's font table for a language: the Western five share EFIGS; Korean's is Persona 5's with the Royal's own block of
    /// symbols, digits and letters and its five added hanja (database\tools\lang\kr_table.py writes it from the game's files).</summary>
    internal static string FontTableOf(string code) => code switch
    {
        "JP" => "P5R_Japanese",
        "SC" => "P5R_CHS",
        "TC" => "P5R_CHT",
        "KR" => "P5R_Korean",
        _ => "P5R_EFIGS",
    };
}
