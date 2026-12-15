namespace p5r.accessibility.Components.Describe;

/// <summary>
/// The pure parts of the describe keys (plan database\plans\2026-11-27-describe-keys.md; modtests check them).
///   <see cref="Portrait"/>: a dialogue page's portrait command, func_4_6 = <c>F6 86</c> + five u16 arguments, each byte stored + 1
///     (as func_2_4's): (0, character, expression, outfit, 0) - outfit 65535 = the game picks it by the date (RE §106, the research note
///     2026-11-27-place-descriptions-research.md).
///   <see cref="LookTable"/>: a <c>key\ttext</c> file (place_looks.txt, speaker_looks.txt): '#' comments, blank lines skipped;
///     <c>key~autumn</c> = what a place adds in that season (<see cref="Seasons"/>).
/// </summary>
internal readonly record struct Portrait(int Character, int Expression, int Outfit)
{
    internal const int ByDate = 0xFFFF;

    /// <summary>The expression GROUP: each hundred of a character's expressions comes with its own clothes (Ann's 500s wear the
    /// cat-ear headband).</summary>
    internal int Group => Expression / 100;

    /// <summary>A BLACK SILHOUETTE: expressions 150 - 159. The game's only black portraits (every one of BASE\BUSTUP's 1,669 files scanned,
    /// 2026-11-27) are B002 - B009_150 and Futaba's 152 / 154 - the thieves before their names, the prologue's "Boy's Voice" / "Girl's
    /// Voice" (FSCR0150_002_100: [bup 0 9 150 0 0]; the same lines later use 100). Their look must not say who they are (the spoiler rule;
    /// a player's report: the prologue described Akechi, Futaba and Makoto).</summary>
    internal bool Silhouette => Expression is >= 150 and <= 159;

    /// <summary>The first func_4_6 in a page's bytes (control tokens are 2 x (b &amp; 0x0F) bytes long; 0x80 - 0xEF a two-byte glyph;
    /// 0 or F1 21 ends the page). Null when the page shows no portrait.</summary>
    internal static Portrait? Find(ReadOnlySpan<byte> page)
    {
        int i = 0;
        while (i < page.Length)
        {
            byte b = page[i];
            if (b == 0) return null;
            if (b >= 0xF0)
            {
                if (b == 0xF1 && i + 1 < page.Length && page[i + 1] == 0x21) return null;
                int len = 2 * (b & 0x0F);
                if (len < 2) return null;
                if (b == 0xF6 && i + 12 <= page.Length && page[i + 1] == 0x86)
                {
                    return new Portrait(Arg(page, i, 1), Arg(page, i, 2), Arg(page, i, 3));
                }
                i += len;
                continue;
            }
            i += b >= 0x80 ? 2 : 1;
        }
        return null;
    }

    private static int Arg(ReadOnlySpan<byte> page, int at, int k) => (byte)(page[at + 2 + k * 2] - 1) | ((byte)(page[at + 3 + k * 2] - 1) << 8);
}

/// <summary>A line's sentence ended before a description follows it (review, 2026-12-11: the French camp said "Utiliser compétence The
/// scene behind ..."): a full stop after a letter or digit, "。" after Japanese or Chinese, nothing after the line's own end - also when a
/// closing quote or bracket follows that end ('... "I am thou."' got a second, 2026-11-06).</summary>
internal static class Sentences
{
    internal static string Ended(string line)
    {
        string head = line.TrimEnd();
        if (head.Length == 0) return head;
        int k = head.Length - 1;
        while (k >= 0 && head[k] is '"' or '\'' or ')' or ']' or '”' or '’' or '」' or '』' or '）') k--;
        if (k < 0 || head[k] is '.' or '?' or '!' or '…' or '。' or '？' or '！') return head;
        char c = head[k];
        bool cjk = c is >= '\u3040' and <= '\u30FF' or >= '\u3400' and <= '\u9FFF' or >= '\uFF00' and <= '\uFFEF';
        return head + (cjk ? "。" : ".");
    }
}

internal static class Seasons
{
    /// <summary>The season the city is dressed for on a day (days since April 1), as the field layout's show test takes it
    /// (FUN_141557B30 → FUN_140B6FE50, RE §141b): spring to June 12, summer to September 22, autumn to November 30, winter
    /// from December 1 to March.</summary>
    internal static string Of(int dayNumber)
    {
        int n = ((dayNumber % 365) + 365) % 365;
        return n <= 72 ? "spring" : n <= 174 ? "summer" : n <= 243 ? "autumn" : "winter";
    }
}

/// <summary>The day as an outdoor scene or street shows it (Haru, 2026-11-27: "if the day is rainy and you are in open the rain will
/// still be in the scene"): rain or snow from the game's weather word, evening from the time slot (5 or 6). Null for a dry daytime -
/// nothing worth saying.</summary>
internal static class DayWords
{
    /// <remarks>Five whole sentences, each said through <see cref="DescWords"/> (desc_lines.py reads the literals) - a sentence put
    /// together from parts would have no line in the tables (review, 2026-12-14: the weather was English in all eight).</remarks>
    internal static string? Line(string? weather, int slot)
    {
        bool evening = slot is 5 or 6;
        return (weather, evening) switch
        {
            ("rain", true) => DescWords.Say("It is evening, and rain is falling."),
            ("snow", true) => DescWords.Say("It is evening, and snow is falling."),
            ("rain", false) => DescWords.Say("Rain is falling."),
            ("snow", false) => DescWords.Say("Snow is falling."),
            (_, true) => DescWords.Say("It is evening."),
            _ => null,
        };
    }
}

/// <summary>The lighting a field has LOADED, as its handle's head qword names it (field work + 0x290, kind 14; read live 2026-12-01,
/// RE §148): bits 20 - 31 the file set (2000 + major for Royal's ENV2 files, the major for ENV0), bits 12 - 19 the variant
/// (hundreds = the division, tens = the TIME, ones = the WEATHER drawn: <c>env2003_002_110</c> = the attic, day, clear), bits 0 - 11
/// the minor.</summary>
internal readonly record struct EnvVariant(int Major, int Minor, int Div, int Time, int Weather);

/// <summary>Evening, night and weather words for a place's variant lines (plan 2026-12-01-evening-weather.md).</summary>
internal static class PlaceVariants
{
    private const int EnvKind = 14;

    /// <summary>The variant a lighting handle's head names; null when the head is not a lighting file's.</summary>
    internal static EnvVariant? FromHead(ulong head)
    {
        if (head >> 58 != EnvKind) return null;
        int set = (int)((head >> 20) & 0xFFF), variant = (int)((head >> 12) & 0xFF), minor = (int)(head & 0xFFF);
        return new EnvVariant(set % 1000, minor, variant / 100, variant / 10 % 10, variant % 10);
    }

    /// <summary>The file's time digit as the word its lines are keyed by. 0 = an area with ONE lighting for every hour but night: Seaside
    /// Park's is a sunset (ENV2020_005_000, seen after school in April and December, 2026-12-02) - its `~allday` line.</summary>
    internal static string? TimeWord(int time) => time switch { 0 => "allday", 1 => "day", 2 => "evening", 3 => "night", _ => null };

    /// <summary>The weather words to look for, most special first: the day's special (CLDWEATHER code: 4 rainy season, 5 typhoon,
    /// 6 / 7 pollen, 8 downpour, 9 heat wave, 10 / 11 flu season, 12 cold wave), then the weather the loaded file DRAWS (its ones
    /// digit, read live: 1 cloudy, 2 rain, 3 snow; 0 clear = none).</summary>
    internal static string[] WeatherWords(int drawn, int code)
    {
        string? special = code switch
        {
            4 => "rainyseason", 5 => "typhoon", 6 or 7 => "pollen", 8 => "downpour", 9 => "heatwave", 10 or 11 => "flu", 12 => "coldwave", _ => null,
        };
        string? basic = drawn switch { 1 => "cloudy", 2 => "rain", 3 => "snow", _ => null };
        return new[] { special, basic }.Where(w => w != null).Select(w => w!).ToArray();
    }
}

/// <summary>Which of a place's variant lines add to its line, and what an arrival says (pure; modtests).</summary>
internal static class PlaceLines
{
    /// <summary>The lines written for now, in the order they are said: the season, the time (<c>~day</c> too, when written), the
    /// weather - per word, the time's own (<c>~night~rain</c>) before the plain one; the first word with a line is taken.</summary>
    internal static List<(string Id, string Text)> Additions(LookTable t, string key, string? season, string? time, string[] weathers)
    {
        var adds = new List<(string Id, string Text)>();
        void Add(string suffix) { if (t.VariantLine(key, suffix) is { } line) adds.Add(($"place:{key}~{suffix}", line)); }
        if (season != null) Add(season);
        // the dusk's glow is drawn only under a clear sky: the snowy After School of 12/15 (ENV 023) was gray, no amber - under clouds,
        // rain or snow the evening says its weather line (`~evening~snow` when written), not the sunset
        bool drawnWeather = weathers.Any(w => w is "cloudy" or "rain" or "snow");
        if (time != null && !(time == "evening" && drawnWeather)) Add(time);   // lang: mod text
        foreach (string w in weathers)
        {
            string? suffix = time != null && t.VariantLine(key, $"{time}~{w}") != null ? $"{time}~{w}"
                           : t.VariantLine(key, w) != null ? w : null;
            if (suffix != null) { Add(suffix); break; }
        }
        return adds;
    }

    private static readonly HashSet<string> Falling = new() { "rain", "snow", "rainyseason", "typhoon", "downpour" };

    /// <summary>Y's plain weather sentence (<see cref="DayWords"/>) after the place's light lines <paramref name="adds"/>: all of it when there
    /// are none; with a time line but no line for falling weather, only the rain or snow ("Rain is falling."); nothing when a line already
    /// says the weather. A night line hid the rain where no rain line is written (the night's review, minor 4, 2026-12-02).</summary>
    internal static string? GenericAfter(IReadOnlyList<(string Id, string Text)> adds, string? weather, int slot)
    {
        if (adds.Count == 0) return DayWords.Line(weather, slot);
        if (adds.Any(a => a.Id.Split('~').Skip(1).Any(Falling.Contains))) return null;
        return DayWords.Line(weather, 0);   // the time is said by its own line: the fall alone
    }

    /// <summary>A story piece laid a moment AFTER the arrival line (the review, 2026-12-02: the Velvet door, laid out once Joker can move):
    /// the texts of the pieces present now that this visit has not said yet and the setting lets speak (<paramref name="take"/> marks them
    /// heard); <paramref name="said"/> keeps this visit's keys.</summary>
    internal static List<string> LatePieces(List<(string Key, string Text)> present, HashSet<string> said, Func<string, bool> take)
    {
        var texts = new List<string>();
        foreach (var (key, text) in present)
            if (said.Add(key) && take(key)) texts.Add(text);
        return texts;
    }

    /// <summary>An arrival: the whole line with every addition when the place is new to the setting, else the additions new to it
    /// (the night city once, even after many days there). Every id is offered to <paramref name="take"/>, so what is said with the whole
    /// line counts as heard. Null = nothing to say.</summary>
    internal static string? OnArrival(string? look, string placeId, List<(string Id, string Text)> adds, Func<string, bool> take)
    {
        bool whole = look != null && take(placeId);
        var said = new List<string>();
        if (whole) said.Add(look!);
        foreach (var (id, text) in adds)
            if (take(id) || whole) said.Add(text);
        return said.Count > 0 ? string.Join(" ", said) : null;
    }
}

/// <summary>A laid-out model's flags (+ 0x18): a story piece is shown when not hidden (0x8) - the run-time ones (0x40: the Velvet door,
/// the seasons' trees) and the STATIC sets the game shows by date (Central Street's Halloween set M001_043 read 0x8 on April 24, 0x0 on
/// October 31; live 2026-12-02), as the attic's pieces already are. Only a keyed model has a line. The low bits 0x1 / 0x2 change while a
/// piece really stands there (the Velvet door read 0x40 - 0x43), so they mark no area: the last area's pieces, still loaded a while (the
/// door in the underground mall after Central Street), are kept out by keying each piece's line to the areas that have it.</summary>
internal static class PieceFlags
{
    internal static bool Shown(ulong flags) => (flags & 0x8) == 0;
}

/// <summary>The key an object's look is written under: the area and the check table's name id (<c>001_001#36</c>).</summary>
internal static class ObjectLooks
{
    internal static string Key(int major, int minor, int id) => $"{major:D3}_{minor:D3}#{id}";
}

/// <summary>A look file: <c>key\ttext</c> lines. A key <c>MMM_NNN@x,y,z</c> is a ROOM's line in a Palace area, anchored at a point of
/// that room (game coordinates): the line whose point lies in the room Joker stands in is the room's (the mod's rooms are cut from the
/// walk map by shape, so they have no fixed number to key on).</summary>
internal sealed class LookTable
{
    private readonly Dictionary<string, string> _lines = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<Anchor>> _anchors = new(StringComparer.OrdinalIgnoreCase);

    internal readonly record struct Anchor(string Key, float X, float Y, float Z, string Text);

    internal int Count => _lines.Count;

    internal static LookTable Parse(string text) => Parse(text, null);

    /// <summary>The same with each look's text passed through <paramref name="say"/> (DescWords.Say: the game's language).</summary>
    internal static LookTable Parse(string text, Func<string, string>? say)
    {
        var t = new LookTable();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            if (tab <= 0 || tab == line.Length - 1) continue;
            string key = line[..tab].Trim(), value = line[(tab + 1)..].Trim();
            if (say != null) value = say(value);
            int at = key.IndexOf('@');
            if (at > 0)
            {
                var xyz = key[(at + 1)..].Split(',');
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var num = System.Globalization.NumberStyles.Float;
                if (xyz.Length == 3 && float.TryParse(xyz[0], num, inv, out float x) && float.TryParse(xyz[1], num, inv, out float y)
                    && float.TryParse(xyz[2], num, inv, out float z))
                {
                    string field = key[..at];
                    if (!t._anchors.TryGetValue(field, out var list)) t._anchors[field] = list = new List<Anchor>();
                    list.Add(new Anchor(key, x, y, z, value));
                }
                continue;
            }
            t._lines[key] = value;
        }
        return t;
    }

    /// <summary>The room lines anchored in this area (empty when none).</summary>
    internal IReadOnlyList<Anchor> Anchors(int major, int minor)
        => _anchors.TryGetValue($"{major:D3}_{minor:D3}", out var l) ? l : Array.Empty<Anchor>();

    internal string? Get(string key) => _lines.TryGetValue(key, out var s) ? s : null;

    /// <summary>A place's line: the field with its division (a field's divisions can be different rooms: Leblanc's café and its
    /// attic), else the field.</summary>
    internal string? Place(int major, int minor, int div) => PlaceKey(major, minor, div) is { } k ? _lines[k] : null;

    /// <summary>The key a place's line is written under (null: none) - a line several divisions share is one description, heard once.</summary>
    internal string? PlaceKey(int major, int minor, int div)
    {
        string withDiv = $"{major:D3}_{minor:D3}_{div}", field = $"{major:D3}_{minor:D3}", group = $"{major:D3}";
        // a Mementos depth's floors are generated (no fixed minor): the depth's own line, keyed by its major alone
        return _lines.ContainsKey(withDiv) ? withDiv : _lines.ContainsKey(field) ? field
             : major is >= 190 and < 200 && _lines.ContainsKey(group) ? group : null;
    }

    /// <summary>What a place adds in a season (<c>key~autumn</c>: the trees turned gold, the vase's flowers), null when nothing.</summary>
    internal string? SeasonLine(string placeKey, string? season) => season is null ? null : VariantLine(placeKey, season);

    /// <summary>What a place adds under a variant: a season, a time (<c>~night</c>), a weather (<c>~rain</c>), a time in a weather
    /// (<c>~night~rain</c>); null when not written.</summary>
    internal string? VariantLine(string placeKey, string suffix) => Get($"{placeKey}~{suffix}");

    /// <summary>An object's look at a check prompt (object_looks.txt, plan 2026-12-02-object-descriptions.md): the area's own line
    /// (<c>MMM_NNN#ID</c>, ID = the check table's name id the prompt carries), else the shared one (<c>*#ID</c>, the real world only: a
    /// Palace's check table has its own ids); the key returned is the line's own - its heard-mark. Null when none is written.</summary>
    internal (string Key, string Text)? Object(int major, int minor, int id)
    {
        if (id <= 0) return null;
        string own = ObjectLooks.Key(major, minor, id), shared = $"*#{id}";
        return Get(own) is { } a ? (own, a) : major < 100 && Get(shared) is { } b ? (shared, b) : null;
    }

    /// <summary>A STORY PIECE's look (piece_looks.txt, phase 3): a model the story lays out at run time - its area's own line
    /// (<c>MMM_NNN+MAJ_MIN</c>), else the line for anywhere in the real world (<c>*+MAJ_MIN</c>); the key returned is its heard-mark.</summary>
    internal (string Key, string Text)? Piece(int major, int minor, int modelMajor, int modelMinor)
    {
        if (major >= 100) return null;
        string model = $"{modelMajor:D3}_{modelMinor:D3}", own = $"{major:D3}_{minor:D3}+{model}", any = $"*+{model}";
        return Get(own) is { } a ? (own, a) : Get(any) is { } b ? (any, b) : null;
    }

    /// <summary>A portrait's look: the character in this group and outfit; null when not written (the caller then has the face).</summary>
    internal string? Look(int character, int group, int outfit) => Get($"{character:D3}_{group}_{outfit:D2}");

    /// <summary>The character's face and hair, whatever they wear: said when the outfit is not known.</summary>
    internal string? Face(int character) => Get($"{character:D3}");
}
