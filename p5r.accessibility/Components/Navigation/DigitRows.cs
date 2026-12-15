namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// ROWS OF PEDESTALS THAT SPELL A CODE (Futaba's Chamber of Guilt, 155_3; RE_FINDINGS §131), pure (modtests). Haru, 2026-11-14: "this puzzle needs us
/// to turn off and on places to make 0 1 ... we need to do them from the start to finish so we need to sort them ... if we put them in a category for the
/// puzzle here will be cleaner". Each row is a five-digit number the game keeps in one flowscript COUNT, a leading 1 before the digits once the row is
/// dealt (101010 = "B01010"); a pedestal flips one digit, the row's check (its Shining Coffin) has none. navmesh\digit_rows.txt (tools\digit_rows.py, from
/// the game's scripts): "F155_003_00 17 B 1 160 10000 3258" = HTB stem, hit, the row's letter (the code's own: B01010, R01100), the digit's place in the
/// code (0 = the check), the COUNT, the digit's place value, the pedestal's laid-out model.
/// WHAT IS SAID IS THE LIGHT (Haru, 2026-11-14: "the mod says off/on when I just press on it not when I change it"): the press flips the COUNT at once,
/// before the game's first-time question ("Should we try fiddling with the control panel?") - and "Not now" leaves it flipped with the light unchanged.
/// The pedestal's model plays the light: animation 1 then 2 lit, 3 then 0 dark (FSCR0155_003_125's B_MAIN); lit = digit 1 (Haru's game at B01010:
/// 3256 / 3252 at 2, the others at 0). So "on" / "off" and the row's words come from the lights, and a change is said when the light starts to change.
/// </summary>
internal static class DigitRows
{
    internal readonly record struct Row(string Stem, int Hit, char Letter, int Place, int Count, int Value, int Model = -1);

    internal static List<Row> Parse(IEnumerable<string> lines)
    {
        var rows = new List<Row>();
        foreach (string line in lines)
        {
            if (line.StartsWith('#')) continue;
            string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 6 || p[2].Length != 1 || !int.TryParse(p[1], out int hit) || !int.TryParse(p[3], out int place)
                || !int.TryParse(p[4], out int count) || !int.TryParse(p[5], out int value)) continue;
            int model = p.Length > 6 && int.TryParse(p[6], out int m) ? m : -1;
            rows.Add(new Row(p[0], hit, p[2][0], place, count, value, model));
        }
        return rows;
    }

    /// <summary>The row's colour as the game names its coffins ("Blue Shining Coffin"): B blue, R red.</summary>
    internal static string Colour(char letter) => letter switch { 'B' => "Blue", 'R' => "Red", _ => letter.ToString() };

    /// <summary>The row is dealt: its COUNT has the leading 1 (the red row's is 0 until the game deals it).</summary>
    internal static bool IsDealt(int? count) => count is >= 100000 and < 200000;

    /// <summary>A pedestal's light from its model's animation: 1 (lighting) and 2 lit, 3 (going dark) and 0 dark; anything else not known.</summary>
    internal static bool? Lit(int anim) => anim switch { 1 or 2 => true, 0 or 3 => false, _ => null };

    /// <summary>The row's five digits as its lights read, in the code's order ("0 1 0 1 0"); null when one is not known.</summary>
    internal static string? Code(IReadOnlyList<bool?> litInOrder)
        => litInOrder.Count > 0 && litInOrder.All(l => l != null) ? string.Join(" ", litInOrder.Select(l => l == true ? "1" : "0")) : null;

    /// <summary>The order the Puzzle category lists them: row by row (B before R: the game's first code is blue), each row's digits in the code's order, its
    /// check last.</summary>
    internal static int Order(Row r) => r.Letter * 10 + (r.Place == 0 ? 9 : r.Place);

    /// <summary>What the list says for one: "Blue 2, on" (lit = digit 1; nothing while the row is not dealt or the light not known); the check by the game's
    /// own name, with the row: "Blue Shining Coffin, row reads 0 1 0 1 0".</summary>
    internal static string Label(Row r, bool dealt, bool? lit, string? code, string gameName)
    {
        if (r.Place == 0) return dealt && code != null ? ModWords.Fill("nav.digit.row_reads", "{s1}, row reads {s2}", ("s1", gameName), ("s2", code)) : gameName;
        string head = Head(r);
        return dealt && lit is { } on ? OnOff(head, on) : head;
    }

    /// <summary>The words when a pedestal's light starts to change: "Blue 2, off. Blue row: 1 0 1 1 1." (the row as its lights now read).</summary>
    internal static string Change(Row r, bool lit, string? code)
        => OnOff(Head(r), lit) + "." + (code != null ? ModWords.Fill("nav.digit.row", " {s1} row: {s2}.", ("s1", ColourSaid(r.Letter)), ("s2", code)) : "");

    /// <summary>"Blue 2" in the game's language.</summary>
    private static string Head(Row r) => ModWords.Fill("nav.digit.head", "{s1} {s2}", ("s1", ColourSaid(r.Letter)), ("s2", r.Place));

    private static string OnOff(string head, bool on)
        => on ? ModWords.Fill("nav.digit.on", "{s1}, on", ("s1", head)) : ModWords.Fill("nav.digit.off", "{s1}, off", ("s1", head));

    /// <summary>The colour as said (Colour: the log's English).</summary>
    private static string ColourSaid(char letter)
        => letter switch { 'B' => ModWords.Get("nav.digit.blue", "Blue"), 'R' => ModWords.Get("nav.digit.red", "Red"), _ => letter.ToString() };
}
