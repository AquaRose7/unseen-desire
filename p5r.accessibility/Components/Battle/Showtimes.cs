namespace p5r.accessibility.Components.Battle;

/// <summary>
/// SHOWTIME — which pair's attack plays, and its description (Haru, 2026-10-21: "make the showtime description, use the
/// characters codenames"). Pure (modtests).
/// The Showtimes are the skills 780 – 789 in the game's own table, named "Mona/Ryuji Unison Attack" … "Protag/Kasumi Unison
/// Attack" (790 – 799 repeat the pairs — the version where the enemy SURVIVES, Haru; 788 is "UNUSED: Akechi Unison Attack").
/// The pairs and their UNLOCK flags are the game's own table (FUN_140D7F5D0, which finds the pair of two party members, and
/// FUN_140D7B440: eight entries of two party ids and a flag, 0x30000105 … 0x3000010B = 11525 … 11531, then Joker and Violet
/// 0x30000116 = 11542; RE_FINDINGS §88c). BTL_0342 sets 11525 (Mona and Panther); the hideout announces "Ann and Yusuke's
/// Showtime has been unlocked" after BIT_CHK(11527).
/// The playing Showtime's skill was NOT found in the battle's data (Package, every Participate, btl::Unit and datUnit scanned
/// through the animation, 2026-10-21), so the pair is told the way the player sees it: the member offered it (their turn) and
/// the partners in the line-up whose pair is unlocked — when two could be meant, nothing is guessed.
/// </summary>
internal static partial class Showtimes
{
    internal sealed record Pair(int Skill, int A, int B, int Flag, string Names);

    // (skill from the skill names, the two party ids and the unlock flag from the game's table); codenames as the battle says
    // them (Party.Codename). 780 "Mona/Ryuji Unison Attack" is a skill name only: the game's table has no Mona and Skull pair
    // (Haru remembers none either, 2026-10-21) — like 788, the unused Akechi one.
    private static readonly Pair[] Pairs =
    {
        new(781, 3, 4, 11525, "Mona and Panther"), new(782, 3, 7, 11526, "Mona and Noir"),
        new(783, 5, 4, 11527, "Fox and Panther"), new(784, 2, 5, 11528, "Skull and Fox"),
        new(785, 2, 6, 11529, "Skull and Queen"), new(786, 1, 9, 11530, "Joker and Crow"),
        new(787, 6, 7, 11531, "Queen and Noir"), new(789, 1, 10, 11542, "Joker and Violet"),
    };

    internal static int UnlockFlag(int skill) => Pairs.First(p => p.Skill == skill).Flag;

    /// <summary>The pairs <paramref name="member"/> is in (party id), in the table's order: the camp's Stats page draws a SHOWTIME badge on a
    /// member with one unlocked (Morgana's, with Mona and Panther's; the night of 2026-11-11).</summary>
    internal static IEnumerable<Pair> Of(int member) => Pairs.Where(p => p.A == member || p.B == member);

    /// <summary>The unlock flag as the game's table writes it (section 3: 0x30000000 | bit, flat 11264 on): what
    /// <c>GameFlags.IsSet</c> takes — a flat id read right only because the sections lie end to end.</summary>
    internal static uint UnlockBit(int skill) => 0x30000000u | (uint)(UnlockFlag(skill) - 11264);

    /// <summary>The pair whose Showtime <paramref name="offeredTo"/> was offered: the one unlocked pair with them whose partner is in
    /// <paramref name="lineUp"/>; null when none or more than one could be meant.</summary>
    internal static Pair? Identify(int offeredTo, IReadOnlyCollection<int> lineUp, Func<int, bool> unlocked)
    {
        var fits = Pairs.Where(p => (p.A == offeredTo && lineUp.Contains(p.B) || p.B == offeredTo && lineUp.Contains(p.A))
                                    && unlocked(p.Skill)).ToList();
        if (fits.Count != 1) return null;
        // said with the member who offered it first ("Skull and Mona" on Skull's turn)
        var pair = fits[0];
        return pair.A == offeredTo ? pair : pair with { A = pair.B, B = pair.A, Names = string.Join(" and ", pair.Names.Split(" and ").Reverse()) };   // lang: id (the English names)
    }

    // What the animation shows, from its recording (database\screenshots\showtime\<pair>; frida\showtime_cycle.py), in codenames.
    // Recorded against a Jack-o'-Lantern (the version that KILLS): no line says the enemy dies — the battle's own line after it
    // says "Defeated." or not, and the version where the enemy survives (790 – 799) is not recorded yet.
    private static readonly Dictionary<int, string> Descriptions = new()
    {
        [781] = Describe.DescWords.En("A paw-shaped wipe opens on a storybook field of flowers. Mona offers Panther a bouquet of red roses with a "
              + "wink; she reaches into it and draws two submachine guns; for a moment both are drawn like a sparkling girls' "
              + "comic. Back to back they spin up through the petals, Panther firing down as Mona drops a huge cartoon bomb "
              + "with a lit fuse, and the field erupts in an explosion behind them as they pose, Mona grinning."),
        [782] = Describe.DescWords.En("A purple paw-shaped wipe, then a spotlight finds Mona and Noir on a dark stage. On a rooftop under a golden "
              + "sunset sky Noir readies her gun as Mona leaps into a puff of smoke and becomes the Mona bus; she rides on its "
              + "roof down a city street at dusk, then stands in the road and fires her grenade launcher; the bus charges back "
              + "with her on top, and she leaps clear of a huge explosion. Mona ends up flattened on the asphalt, and Noir "
              + "kneels to scoop him up."),
        [783] = Describe.DescWords.En("A wipe opens on a kabuki stage: gold folding screens painted with pine trees, paper lanterns, tatami mats. "
              + "Panther dances with a red paper parasol while Fox kneels behind her; she cracks her whip and the tatami fly "
              + "up around the enemy. In the dark, Fox draws his katana and cuts once. Cherry petals fall. Panther, hands "
              + "clasped, poses under her parasol; Fox sheathes his blade as she kneels at his feet, and flowers burst around "
              + "the enemy."),
        [784] = Describe.DescWords.En("A wipe to a late-night beef bowl shop. Skull slumps at the counter; Fox, behind it, ladles sauce over "
              + "a bowl and piles it high with red pickled ginger. Outside, a round pink neon sign over the doors reads Fox's "
              + "Beef Bowl. Skull digs in; as the "
              + "enemy drifts past the window behind him, his eyes go wide. Skull grabs a shotgun, Fox an assault rifle, and "
              + "they shoot up the neon street. Skull pulls the pin on a grenade and throws it, and in front of the huge "
              + "explosion the two clasp hands. Afterward Fox heaps more ginger onto Skull's bowl, and Skull keeps eating."),
        [785] = Describe.DescWords.En("A wipe to a desert at sunset: cacti and a wanted poster against a huge setting sun. Skull and Queen stand "
              + "back to back; Queen races in with a flying kick, and Skull leaps high to slam his spiked bat down in a burst "
              + "of dust. Queen bursts into flames, throws a blur of punches, then charges through the enemy in a streak of "
              + "dust. Afterward Skull offers her a can of grape soda, and ends up doubled over beside her."),
        [786] = Describe.DescWords.En("A wipe to a rainy night rooftop in a black-and-white city, under billboards reading Justice, Murder of Crows, "
              + "Prodigal Sons and Two Sides Same Coin. Down on the roof Crow, in a black helmet with glowing red eyes and a "
              + "dark striped suit, cuts at the enemy with his glowing red beam saber; Joker tugs at his mask on a rooftop "
              + "vent, leaps down and slashes with his knife, then flips high through the rain. Lightning, and the screen "
              + "floods red as their two silhouettes tear through the enemy. Joker draws his pistol and fires; a burst of "
              + "red, and Crow's black helmet turns to face us, its eyes glowing red."),
        [787] = Describe.DescWords.En("A wipe to a pro wrestling arena: a roaring crowd, confetti, and banners for Queen and Noir around the ring. "
              + "Queen vaults over the ropes, Noir climbs in, and they point to the crowd. Noir slams down on the enemy, Queen "
              + "lifts a folding chair over her head and smashes it down, and the screen cracks like glass; Noir's hands fly "
              + "to her mouth. Noir climbs the top turnbuckle and leaps high into the lights with Queen after her; they come "
              + "down on the enemy together in a blinding hit, then pose: Noir makes a heart with her hands, Queen raises a "
              + "fist."),
        [789] = Describe.DescWords.En("A wipe to a dark cathedral. Violet waits in the shadows with her rapier, Joker beside her; they dash down the "
              + "aisle between the pews, cutting through the enemy, and leap toward a great rose window. In Violet's eye a "
              + "dream opens: red roses floating on still water, framed in stained glass, where Violet dances with her sister "
              + "Kasumi, a gymnast with a short brown bob in a white leotard traced with pink. The two leap and slash in "
              + "ballet poses, hand in hand, then meet face to face, palm to palm. Back in the cathedral the glass shatters "
              + "into rose petals as Violet slashes through the enemy, and Joker catches her in a dancer's dip, his pistol "
              + "raised."),
    };

    /// <summary>"Showtime: Mona and Panther. A paw-shaped wipe …" — the pair's <paramref name="names"/> (<c>Said</c>), then the description
    /// when it is written.</summary>
    internal static string Line(Pair pair, string names, bool describe = true)
    {
        string head = ModWords.Fill("bat.showtime_line", "Showtime: {s1}.", ("s1", names));
        return describe && Descriptions.TryGetValue(pair.Skill, out var text) ? $"{head} {Describe.DescWords.Say(text)}" : head;
    }
}
