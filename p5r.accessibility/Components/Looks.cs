namespace p5r.accessibility;

/// <summary>
/// The LOOK lines — the short authored "what this screen looks like" sentence a screen with its own
/// art gets (Haru: "because it's cool"). Every reader asks <see cref="Take"/> with the look's id
/// instead of keeping its own "already said" flag, so ONE setting in the mod menu decides for all of
/// them: Reading (General until 2026-10-25) → "Menu and animation descriptions" (Haru, 2026-09-27 "Menu descriptions"; renamed 2026-10-18
/// when the All-Out's brawl and finish looks joined it — the key stays "menu_descriptions", the values mean the same).
///   Always            every time the screen (or the look's moment) comes up
///   Once per session  the first time after launch — how every look worked before the menu (default)
///   Once ever         the first time ever; the ids already heard are saved in mod_settings.json
///   Never             not at all
/// </summary>
internal static class Looks
{
    internal const int Always = 0, OncePerSession = 1, OnceEver = 2, Never = 3;
    internal static readonly string[] ModeNames = { "Always", "Once per session", "Once ever", "Never" };

    private const string ModeKey = "menu_descriptions", SeenKey = "looks_seen";
    private static readonly object _lock = new();
    private static readonly HashSet<string> _session = new();
    private static HashSet<string>? _ever;      // every look ever spoken, whatever the mode was then

    internal static int Mode
    {
        get => Math.Clamp(ModSettings.GetInt(ModeKey, Defaults.MenuDescriptions), Always, Never);
        set => ModSettings.SetInt(ModeKey, value);
    }

    /// <summary>The line, then the look when <see cref="Take"/> says so: a screen's description comes AFTER what is chosen on it
    /// (Haru, 2026-10-23: "read item then descriptions so it can be read faster and more comfteable").</summary>
    internal static string After(string line, string id, string look)
        => Take(id) ? $"{p5r.accessibility.Components.Describe.Sentences.Ended(line)} {p5r.accessibility.Components.Describe.DescWords.Say(look)}" : line;   // the look in the game's language

    /// <summary>The look FIRST the very first time it is ever heard, after the line every time after that — for the title menu,
    /// where a new player wants the whole screen before its options (Haru, 2026-10-25: "read it when you first go to the main
    /// menu … only first time, then it reads at last normally").</summary>
    internal static string FirstBefore(string line, string id, string look)
        => Take(id, out bool first) ? first ? $"{p5r.accessibility.Components.Describe.DescWords.Say(look)} {line}" : $"{p5r.accessibility.Components.Describe.Sentences.Ended(line)} {p5r.accessibility.Components.Describe.DescWords.Say(look)}" : line;

    /// <summary>True when the look <paramref name="id"/> should be spoken NOW (and records it as heard).</summary>
    internal static bool Take(string id) => Take(id, out _);

    private static bool Take(string id, out bool firstEver)
    {
        int mode = Mode;
        firstEver = false;
        lock (_lock)
        {
            _ever ??= new HashSet<string>(ModSettings.GetStrings(SeenKey));
            bool speak = mode switch
            {
                Always => true,
                OncePerSession => !_session.Contains(id),
                OnceEver => !_ever.Contains(id),
                _ => false,
            };
            if (!speak) return false;
            _session.Add(id);
            // Written only the first time each look is ever heard (a few dozen ids in all), so
            // switching to "Once ever" later skips what was already heard in any mode.
            if (_ever.Add(id)) { firstEver = true; ModSettings.SetStrings(SeenKey, _ever); }
            return true;
        }
    }
}
