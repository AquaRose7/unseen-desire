namespace p5r.accessibility.Components.Describe;

/// <summary>
/// outfit_looks.txt, PURE (the tests compile it): what a party member looks like in an OUTFIT (Haru, 2026-11-27: "you can change their
/// outfit, and there are a lot of DLC outfits ... only the character on screen in the Metaverse wears what you gave them").
///   C0004_165&lt;TAB&gt;the look   (member 4 = Ann, model 165 = her Christmas Outfit: model\character\0004\c0004_165_00.GMD)
/// An outfit ITEM (type 7, index i: ITEM.TBL's outfit section, NAME.TBL section 13) is drawn as model <see cref="Model"/>: the
/// items come ten to a set, one per member in a fixed order, from index 26 (Summer Uniform) - and the costume models follow the same
/// order from 151, one number a set: 151 + (i - 26) / 10. Checked by the models' own textures (2026-11-27): 155 is the tracksuit's
/// (t61, the everyday tracksuit model 061's), 156 the swimsuit's ("mizugi"), 157 the loungewear's (only Joker and Futaba, who alone
/// have a Loungewear item), 158 Gekkoukan's (the P3 Evoker and gun holder), 165 the Christmas set's ("xmas"), 173 Featherman's (a whole
/// helmet), 174 the Demonica Head (a head only) and 175 the Demonica Suit (the body with the member's own face). The thief attire
/// items before them (13 - 25) are drawn as the member's thief model, 051 - but index 13, the Dark Suit, as 052 (Akechi's black mask).
/// </summary>
internal sealed class OutfitLookTable
{
    internal const int ThiefModel = 51, DarkSuitModel = 52;
    private readonly Dictionary<(int Member, int Model), string> _looks = new();

    internal int Count => _looks.Count;

    /// <summary>The model an outfit item is drawn as, null for an item that is no outfit or has no model of its own (the starter clothes).</summary>
    internal static int? Model(int itemId)
    {
        if (((itemId >> 12) & 0xF) != 7) return null;
        int i = itemId & 0xFFF;
        if (i == 13) return DarkSuitModel;
        if (i is >= 14 and <= 25) return ThiefModel;
        if (i is >= 26 and < 286) return 151 + (i - 26) / 10;
        return null;
    }

    /// <summary>The PORTRAIT character (speaker_looks.txt) a field model's character number stands for, -1 when none: the party's model
    /// numbers are their portraits' (1 - 10); a Confidant's model folder is 1000 + their portrait's number less 100 (1003 Sojiro, portrait
    /// 103; RE §142). The 2000s do not follow it (2002 is the black-mask Akechi, portrait 202 Kamoshida).</summary>
    internal static int PortraitOf(int modelCharacter) => modelCharacter switch
    {
        >= 1 and <= 10 => modelCharacter,
        >= 1001 and <= 1013 => modelCharacter - 900,
        _ => -1,
    };

    internal static OutfitLookTable Parse(string text) => Parse(text, null);

    /// <summary>The same with each look passed through <paramref name="say"/> (DescWords.Say: the game's language).</summary>
    internal static OutfitLookTable Parse(string text, Func<string, string>? say)
    {
        var t = new OutfitLookTable();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            if (tab != 9 || line[0] != 'C' || line[5] != '_'
                || !int.TryParse(line.AsSpan(1, 4), out int member) || !int.TryParse(line.AsSpan(6, 3), out int model)) continue;
            string look = line[(tab + 1)..].Trim();
            if (look.Length > 0) t._looks[(member, model)] = say != null ? say(look) : look;
        }
        return t;
    }

    /// <summary>The look of <paramref name="member"/> in model <paramref name="model"/>, null when none is written.</summary>
    internal string? Look(int member, int model) => _looks.TryGetValue((member, model), out var l) ? l : null;
}
