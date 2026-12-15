namespace p5r.accessibility.Components;

/// <summary>
/// AFFINITIES IN SENTENCES (a player, 2026-11-24: "sometimes when it says stuff like null, fire, gun, resist, phys, ice, with fast text to speech I
/// kinda miss where one starts and one stops ... perhaps ... resistant to fire, ice, and wind. Weak to phys and gun. Null bless and curse"):
/// "Weak to fire and ice. Resistant to electric. Null to gun. Repels bless. Drains curse." - one sentence a kind, the elements joined with "and",
/// weak first (what a battle wants first). The flags are the game's (the affinity's high byte): 0x08 weak, 0x10 resist, 0x01 null, 0x02 repel,
/// 0x04 drain. The Persona pages (VelvetData.Affinities) and the battle panels (BattlePanels) both say them so. Pure.
/// </summary>
internal static class AffinityWords
{
    internal const string Unknown = "unknown", Normal = "normal";

    /// <summary>The ten elements as a sentence names them (VelvetData.Elements' order: Physical ... Curse).</summary>
    internal static string[] Elements => ModWords.List("aff.element", "physical", "gun", "fire", "ice", "electric", "wind", "psychic", "nuclear", "bless", "curse");

    /// <summary>The kinds in the order the sentences take them (Word's ids).</summary>
    private static readonly string[] Order = { "weak", "resistant", "null", "repels", "drains", Unknown };

    /// <summary>A kind's sentence in the game's language: "Weak to fire and ice".</summary>
    private static string Lead(string kind, string names) => kind switch
    {
        "weak" => ModWords.Fill("aff.lead.weak", "Weak to {s1}", ("s1", names)),   // lang: id (Word's ids)
        "resistant" => ModWords.Fill("aff.lead.resistant", "Resistant to {s1}", ("s1", names)),   // lang: id
        "null" => ModWords.Fill("aff.lead.null", "Null to {s1}", ("s1", names)),   // lang: id
        "repels" => ModWords.Fill("aff.lead.repels", "Repels {s1}", ("s1", names)),   // lang: id
        "drains" => ModWords.Fill("aff.lead.drains", "Drains {s1}", ("s1", names)),   // lang: id
        _ => ModWords.Fill("aff.lead.unknown", "Not known yet: {s1}", ("s1", names)),
    };

    /// <summary>A kind as an element's item says it ("weak", "resistant" ...) in the game's language.</summary>
    internal static string Say(string kind) => kind switch
    {
        "weak" => ModWords.Get("aff.weak", "weak"),   // lang: id
        "resistant" => ModWords.Get("aff.resistant", "resistant"),   // lang: id
        "null" => ModWords.Get("aff.null", "null"),   // lang: id
        "repels" => ModWords.Get("aff.repels", "repels"),   // lang: id
        "drains" => ModWords.Get("aff.drains", "drains"),   // lang: id
        Unknown => ModWords.Get("aff.unknown", "unknown"),
        _ => ModWords.Get("aff.normal", "normal"),
    };

    /// <summary>One element's J / L item: "Fire, resistant".</summary>
    internal static string Item(int element, string kind)
    {
        string name = Elements[element];
        return $"{char.ToUpperInvariant(name[0])}{name[1..]}, {Say(kind)}";
    }

    /// <summary>One element's word, as its J / L row says it ("Fire, resistant"): weak, resistant, null, repels, drains or normal.</summary>
    internal static string Word(int flags) =>
        (flags & 0x08) != 0 ? "weak" : (flags & 0x10) != 0 ? "resistant" : (flags & 0x01) != 0 ? "null"
        : (flags & 0x02) != 0 ? "repels" : (flags & 0x04) != 0 ? "drains" : Normal;

    /// <summary>"fire", "fire and ice", "fire, ice, and wind".</summary>
    internal static string Join(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => names[0],
        2 => $"{names[0]}{ModWords.Get("nav.fn.and", " and ")}{names[1]}",
        _ => $"{string.Join(", ", names.Take(names.Count - 1))}{ModWords.Get("aff.and_last", ", and ")}{names[^1]}",
    };

    /// <summary>The sentences of the kinds in <paramref name="groups"/> (kind -> its elements, as <see cref="Word"/> names the kinds; "normal" left out),
    /// without the last full stop: "Weak to fire and ice. Resistant to electric". Null when none.</summary>
    internal static string? Sentences(IReadOnlyDictionary<string, List<string>> groups)
    {
        var parts = new List<string>();
        foreach (var kind in Order)
            if (groups.TryGetValue(kind, out var names) && names.Count > 0) parts.Add(Lead(kind, Join(names)));
        return parts.Count > 0 ? string.Join(". ", parts) : null;
    }

    /// <summary>The kinds of ten flag values (Physical ... Curse) as <see cref="Sentences"/> takes them.</summary>
    internal static Dictionary<string, List<string>> Groups(IReadOnlyList<int> flags)
    {
        var groups = new Dictionary<string, List<string>>();
        for (int e = 0; e < Elements.Length && e < flags.Count; e++)
        {
            string word = Word(flags[e]);
            if (word != Normal) (groups.TryGetValue(word, out var l) ? l : groups[word] = new()).Add(Elements[e]);
        }
        return groups;
    }
}
