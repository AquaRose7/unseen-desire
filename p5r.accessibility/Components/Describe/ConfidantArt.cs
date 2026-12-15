namespace p5r.accessibility.Components.Describe;

/// <summary>
/// The Confidant details page's PORTRAIT and its rank marks (Haru, 2026-11-27: "describe them all ... the friends' levels appear as
/// stars, girls when you start dating them hearts, Kasumi's panel has different colours"; RE §43i). Pure: modtests check it.
///   The portrait is <c>camp\charaTex\c_chara_NN.dds</c> by the page's profile row (block + 0xCE0), three rows picked by a flag
///   as the game's loader picks them (FUN_140BFE6F0): 9 → 09b once 0x40000110 is set; 22 → 22b ("Becky") while any of
///   0x100006A3 / A5 / A7 / A9 is clear; 32 → 32b until 0x10000884 is set. Each look was written from its texture, the screen as
///   the check (Igor, Ann, Kasumi, Kawakami on 2026-11-27).
/// </summary>
internal static class ConfidantArt
{
    internal const uint AkechiFlag = 0x40000110, SumireFlag = 0x10000884;
    internal static readonly uint[] BeckyFlags = { 0x100006A3, 0x100006A5, 0x100006A7, 0x100006A9 };

    /// <summary>The portrait's key ("04", "09b"), or null when a flag the choice needs cannot be read (silence beats a wrong look).</summary>
    internal static string? Key(int row, Func<uint, bool?> flag)
    {
        switch (row)
        {
            case 9:
                return flag(AkechiFlag) switch { true => "09b", false => "09", _ => null };
            case 22:
                foreach (uint f in BeckyFlags)
                {
                    bool? set = flag(f);
                    if (set is null) return null;
                    if (set == false) return "22b";
                }
                return "22";
            case 32:
                return flag(SumireFlag) switch { true => "32", false => "32b", _ => null };
            default:
                return row is > 0 and < 100 ? row.ToString("D2") : null;
        }
    }

    /// <summary>The portrait's look, or null for a row with no picture of its own.</summary>
    internal static string? Look(string key) => Portraits.TryGetValue(key, out string? look) ? DescWords.Say(look) : null;

    /// <summary>The plate as THIS page draws it (Haru, 2026-11-27: "heart when it appears and stars when not", Kasumi's black plate said as
    /// black): under the white band with the name, a white plate - or a turned one, black with white letters and <paramref name="turned"/>
    /// stars - with the tarot card, the arcana, the rank (MAX beside it at the top) and the row of stars or hearts filled up to the rank;
    /// the doubt state (card 3) greys them.</summary>
    /// <param name="card">The tarot picture's index (c_card%02x: the arcana from 0), -1 or one with no picture written: the plate alone.</param>
    /// <param name="doubt">Card state 2: the texture from camp\cardTex\doubt - the picture all in gray. State 3 (<paramref name="grey"/>) draws
    /// camp\cardTex\broken - upside down, red, shot through with burnt holes (FUN_140C00CF0, card_texture_kinds_1202.out).</param>
    internal static string Plate(string? arcana, int rank, bool max, bool hearts, int turned, bool grey, int card = -1, bool doubt = false)
    {
        string n = rank.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string name = arcana is null ? DescWords.Say("the tarot card") : DescWords.Fill("the {arcana} tarot card", ("arcana", arcana));
        string plate = turned > 0 ? DescWords.Say("a black plate with white letters") : DescWords.Say("a white plate");
        string number = max ? DescWords.Fill("a big {rank} with MAX beside it", ("rank", n)) : DescWords.Fill("a big {rank}", ("rank", n));
        string picture = CardPicture(card, grey, doubt) is { } p ? " " + p : "";
        return DescWords.Fill("At the top right, under a white band with the name, {plate} holds {name}, the arcana and the rank, {number}; "
             + "under it, {marks}.", ("plate", plate), ("name", name), ("number", number), ("marks", Marks(rank, hearts, turned, grey))) + picture;
    }

    /// <summary>The tarot card's picture as drawn, a sentence of its own (the page's and the rank-up card's "Card" row; Haru, 2026-12-02):
    /// <paramref name="broken"/> (card state 3) upside down, red and holed, <paramref name="doubt"/> (state 2) all in gray; null for a card
    /// with no picture written.</summary>
    internal static string? CardPicture(int card, bool broken, bool doubt)
        => Tarot(card) is not { } t ? null
         : broken ? DescWords.Fill("The card hangs upside down, washed red and shot through with burnt holes; under them, {picture}", ("picture", t))
         : doubt ? DescWords.Fill("The card, all in gray, shows {picture}", ("picture", t))
         : DescWords.Fill("The card shows {picture}", ("picture", t));

    /// <summary>The tarot card's PICTURE (Haru, 2026-12-02: "when Sumire open to her rank 6 ... her confidence rank card changes"), said after
    /// "The card shows"; null for a card no Confidant has. Index = camp\cardTex\c_card%02x.dds (EN.CPK) = the arcana from 0 (NAME.TBL
    /// section 0 index - 1): Kasumi's Faith (id 33, arcana 29) is 0x1C, the Councillor 0x1D, Sumire's Faith (id 36, arcana 31) 0x1E - the
    /// game turns the one into the other at her rank 6 (camp\cardTex\change). Every card: black and gray figures with yellow eyes on red
    /// diamonds, its French title in big white letters along the bottom; each written from its own texture.</summary>
    internal static string? Tarot(int card) => Tarots.TryGetValue(card, out string? t) ? DescWords.Say(t) : null;

    private static readonly Dictionary<int, string> Tarots = new()
    {
        [0x00] = DescWords.En("a jester in a belled cap walking with a staff, a bundle on a stick over his shoulder and a black dog leaping at his leg; LE MAT."),
        [0x01] = DescWords.En("a conjurer in a wide-brimmed hat at a little table of cups, dice and a knife, raising a wand; LE BATELEUR."),
        [0x02] = DescWords.En("a veiled woman in a tall papal crown and dark robes, seated before a hanging curtain with an open book on her lap; LA PAPESSE."),
        [0x03] = DescWords.En("a crowned empress on a winged throne, a scepter over her shoulder and a shield with an eagle at her side; L'IMPERATRICE."),
        [0x04] = DescWords.En("a bearded emperor in a crowned helmet, smoke curling from the pipe in his mouth, leaning on his throne with an orb-topped scepter, an eagle shield at his feet; L'EMPEREUR."),
        [0x05] = DescWords.En("a bearded pope in a tall tiara between two pillars, raising his hand and holding a triple cross, two small figures before him; LE PAPE."),
        [0x06] = DescWords.En("three figures standing together under a winged cupid in a burst of light, his arrow aimed down at them; L'AMOUREUX."),
        [0x07] = DescWords.En("a crowned king in armor standing in a canopied chariot with a scepter, drawn by two horses, one gray, one black; LE CHARIOT."),
        [0x08] = DescWords.En("a crowned, faceless judge on a throne holding a sword and a pair of scales with a money bag hanging from them; LA JUSTICE."),
        [0x09] = DescWords.En("a cloaked old man with a long white beard holding up a lantern and leaning on a staff; L'HERMITE."),
        [0x0A] = DescWords.En("a grinning crowned creature with a sword crouched on top of a wheel, small figures clinging to its rim; LA ROUE DE FORTUNE."),
        [0x0B] = DescWords.En("a woman in a wide-brimmed hat and a long cloak holding a lion's jaws open with her hands; LA FORCE."),
        [0x0C] = DescWords.En("a man hanging upside down by one foot from a wooden frame, his white hair hanging toward the ground; LE PENDU."),
        [0x0D] = DescWords.En("a skeleton swinging a scythe over fallen bodies, a crowned head lying among them; this card has no title."),
        [0x0E] = DescWords.En("a winged angel with long white hair pouring from one jug into another, one foot raised; TEMPERANCE."),
        [0x0F] = DescWords.En("a horned, bat-winged devil on a pedestal holding a torch, two small horned figures leashed at its feet; LE DIABLE."),
        [0x10] = DescWords.En("a stone tower with its top blasted off, flames and arrows raining down as two figures fall headfirst; LA MAISON DIEU."),
        [0x11] = DescWords.En("a kneeling woman with long white hair pouring water from two jugs into a stream under big stars; L'ETOILE."),
        [0x12] = DescWords.En("a face in the moon looking down on two towers and two howling dogs, a crayfish crawling from a pond below; LA LUNE."),
        [0x13] = DescWords.En("a grinning black sun with yellow eyes blazing over a brick wall, two skulls lying before it; LE SOLEIL."),
        [0x14] = DescWords.En("a winged angel blowing a trumpet with a banner from the clouds as a skeleton and two figures rise from the ground below; LE JUGEMENT."),
        [0x1C] = DescWords.En("a skull-faced figure in a papal tiara on a throne, holding a triple cross, two goat-horned devils with tridents chained at its feet, the card's border black and torn; LA FOI."),
        [0x1D] = DescWords.En("a round bearded face with yellow eyes beaming rays down on hooded figures raising their hands, others tumbling from the sky above; LE CONSULTANT."),
        [0x1E] = DescWords.En("a veiled figure in a papal tiara with glowing yellow eyes on a throne, raising one hand and holding a triple cross, two small figures chained before it; LA FOI."),
    };

    private static string Marks(int rank, bool hearts, int turned, bool grey)
    {
        int of = turned > 0 ? turned : 10, n = Math.Clamp(rank, 0, of);
        string kind = hearts ? DescWords.Say("hearts") : DescWords.Say("stars"), colour = turned > 0 ? DescWords.Say("white") : DescWords.Say("black");
        if (grey) return DescWords.Fill("{count} {kind}, greyed out", ("count", Words(of)), ("kind", kind));
        string row = n >= of ? DescWords.Fill("{count} {colour} {kind}", ("count", Words(of)), ("colour", colour), ("kind", kind))
                   : n == 0 ? DescWords.Fill("{count} empty {kind}", ("count", Words(of)), ("kind", kind))
                   : DescWords.Fill("{count} {kind}, {lit} of them {colour}", ("count", Words(of)), ("kind", kind), ("lit", Words(n)), ("colour", colour));
        return hearts && n > 0 ? DescWords.Fill("{row}, one pulsing red", ("row", row)) : row;
    }

    /// <summary>The rank as the plate shows it: "rank 10 max, hearts".</summary>
    internal static string Rank(int rank, bool max, bool hearts)
        => (max, hearts) switch
        {
            (true, true) => DescWords.Fill("rank {rank} max, hearts", ("rank", rank.ToString(System.Globalization.CultureInfo.InvariantCulture))),
            (true, false) => DescWords.Fill("rank {rank} max", ("rank", rank.ToString(System.Globalization.CultureInfo.InvariantCulture))),
            (false, true) => DescWords.Fill("rank {rank}, hearts", ("rank", rank.ToString(System.Globalization.CultureInfo.InvariantCulture))),
            _ => DescWords.Fill("rank {rank}", ("rank", rank.ToString(System.Globalization.CultureInfo.InvariantCulture))),
        };

    /// <summary>A Confidant's cmmFormat row as the hearts rule reads it: its arcana, flags (bit 0 = can be romanced) and the rank
    /// from which a romance shows.</summary>
    internal readonly record struct Bond(int Arcana, int Flags, int RomanceRank);

    /// <summary>The game's rule (FUN_140D3A000 + FUN_140D39F70): the arcana's Confidant with the highest rank, ids 1 - 37, an alias
    /// pair's other id counting for the arcana with the first one's rank; hearts when that one can be romanced and its rank has
    /// reached its romance rank. (Temperance's flag is the caller's.)</summary>
    internal static bool Hearts(int arcana, Func<int, Bond> bond, Func<int, int> rank, (int A, int B)[] aliases)
    {
        int best = 0, top = 0;
        for (int id = 1; id <= 0x25; id++)
        {
            if (bond(id).Arcana == arcana && rank(id) is int r && top < r) { best = id; top = r; }
            int other = id;
            foreach (var (a, b) in aliases)
            {
                if (a == id) { other = b; break; }
                if (b == id) { other = a; break; }
            }
            if (bond(other).Arcana == arcana && rank(id) is int r2 && top < r2) { best = id; top = r2; }
        }
        if (best == 0) return false;
        var row = bond(best);
        return (row.Flags & 1) != 0 && rank(best) >= row.RomanceRank;
    }

    // a count in words in English ("ten stars"), in digits in another language (its template orders the words)
    private static string Words(int n) => !Native.GameLanguage.IsEnglish ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : n switch
    {
        1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", 9 => "nine", 10 => "ten",
        _ => n.ToString(),
    };

    private static readonly Dictionary<string, string> Portraits = new()
    {
        ["02"] = DescWords.En("Ryuji leans toward you with a cocky half-grin, his short hair spiked up, his collar open."),
        ["03"] = DescWords.En("Morgana grins out at you: a round cat head with pointed ears, huge ringed eyes and a wide cat smile, a scruffy scarf at his neck."),
        ["04"] = DescWords.En("Ann looks back over her shoulder with a soft, sure gaze, her long twin tails falling in big loose curls."),
        ["05"] = DescWords.En("Yusuke gazes aside with cool, half-closed eyes, his straight hair falling past his ears around a long, fine face."),
        ["06"] = DescWords.En("Makoto faces you with a calm, level look, her short bob cut with neat straight bangs."),
        ["07"] = DescWords.En("Haru looks over her shoulder with a gentle face, her short wavy hair curling out at the sides above a high, soft collar."),
        ["08"] = DescWords.En("Futaba peers out through big round glasses, headphones over her long straight hair and a furry collar on her jacket."),
        ["09"] = DescWords.En("Akechi turns his head to you with a calm, polite look, his soft hair falling over his eyes and down to his collar."),
        ["09b"] = DescWords.En("Akechi in the same pose as always, but his eyes are shaded black now and the look is cold."),
        ["10"] = DescWords.En("Kasumi looks up at you with big bright eyes, a bow tied at one side of her shoulder-length hair and a ribbon tie at her collar."),
        ["16"] = DescWords.En("Sojiro glances sideways with a dry little smile, round glasses on his nose, his hair slicked back from a high forehead and a neat beard on his chin."),
        ["17"] = DescWords.En("Chihaya gazes at you softly, her long hair parted in the middle and a small pendant hanging on a cord at her throat."),
        ["18"] = DescWords.En("The twins stand cheek to cheek in tall black caps marked with white letters, each with a patch over one eye: one wears a long braid, the other her hair in buns."),
        ["20"] = DescWords.En("Iwai eyes you sideways from under a flat cap, stubble on his jaw and a thin stick in the corner of his mouth."),
        ["21"] = DescWords.En("Takemi tilts her head with a cool, half-lidded look, her short choppy bob over her eyes and a choker at her throat."),
        ["22"] = DescWords.En("Kawakami looks up warily with tired, wide eyes, her wavy hair falling messily to her shoulders."),
        ["22b"] = DescWords.En("Kawakami as the maid: twin tails and a frilly headband, a big bow at her collar, and a pink heart reading Becky stuck over her name."),
        ["23"] = DescWords.En("Ohya stares at you flatly, sunglasses pushed up on her short bob with blunt bangs."),
        ["24"] = DescWords.En("Shinya scowls from under a baseball cap that reads GET SMOKED, its peak pushed to one side."),
        ["25"] = DescWords.En("Hifumi gazes coolly past you, her long straight hair cut in blunt bangs, a thin braided cord tied in it at one side."),
        ["26"] = DescWords.En("Mishima looks at you wide-eyed and a little nervous, his hair tousled, in a high-collared top."),
        ["27"] = DescWords.En("Yoshida looks at you with tired, heavy-lidded eyes: an older man with thinning hair swept back and deep lines in his face, in a shirt and tie."),
        ["28"] = DescWords.En("Sae looks at you coolly, her long hair swept to one side with a clip, a drop earring at her ear."),
        ["30"] = DescWords.En("Igor grins wide, his bulging bloodshot eyes staring over a long, long nose, pointed ears, his long-fingered hand draped across his chest."),
        ["31"] = DescWords.En("Maruki smiles warmly through rectangular glasses, his hair a little messy, light stubble on his chin, his collar open."),
        ["32"] = DescWords.En("Sumire looks at you shyly through glasses, her long straight hair falling past her shoulders."),
        ["32b"] = DescWords.En("Sumire looks up with big bright eyes, a bow tied at one side of her long straight hair, no glasses."),
        ["33"] = DescWords.En("Lavenza looks at you with calm, wide eyes: a small girl with a headband, a big bow and a little rose in her hair."),
    };

    /// <summary>The keys with a look (modtests: every texture has one).</summary>
    internal static IEnumerable<string> Keys => Portraits.Keys;
}
