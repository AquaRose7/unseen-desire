namespace p5r.accessibility.Components.Battle;

/// <summary>
/// What the ALL-OUT ATTACK shows (RE_FINDINGS §73, authored from burst captures of the live game, 2026-10-18 night): the
/// brawl every All-Out plays, and — when it ends the battle — the leader's FINISH: a pose on a red and black stage, then a
/// 2D card with a caption. The caption is the card's own text (read every time); the looks go through
/// <see cref="Looks.Take"/> like every other description. A member whose finish was not seen yet has no entry: only
/// "Mona's finish." is said (silence beats a wrong picture). The looks name the member as the line does (`{name}`: the battle's
/// name, the real one until the codename scene — Haru, 2026-10-27: "the all-out-attack ending show the codename … show the
/// name as long as the codename didn't appear yet"; "Haru's finish. … Joker drops in" came in the first Palace).
/// </summary>
internal static class AllOutLooks
{
    /// <summary>The All-Out Attack's brawl, in the game's language (DescWords).</summary>
    internal static string Brawl => Describe.DescWords.Say(BrawlEn);

    private static readonly string BrawlEn = Describe.DescWords.En("The party leaps over the fallen foes as black silhouettes on a red screen that cracks like "
        + "glass, their portraits flash by in red shards, then a dark red cloud of slashes and sparks swallows the enemies.");

    /// <summary>By party id (Party.Codename's order): the finish's look ({name} = the member's name; DescWords) and the card's caption -
    /// DRAWN IN ENGLISH in every game (the finish files are language-neutral BASE; seen live in Japanese, 2026-12-14: Skull's card
    /// reads FREAKIN' BORING), so said as drawn in every language, as the looks' tables quote it.</summary>
    private static readonly Dictionary<int, (string Look, string Caption)> Finishes = new()
    {
        [1] = (Describe.DescWords.En("On a red and black stage, the foes' silhouettes far behind him, {name} drops in, rises and pulls his red glove "
            + "tight. The card: {name} smirking behind his mask, tugging at his glove, over a cracked grey star splashed with red, "
            + "with the words: The show's over."), "The show's over."),
        [2] = (Describe.DescWords.En("On a red and black stage, {name} drops in head first, spins on his head in a breakdance freeze, springs up and "
            + "throws the horns with a wink. The card: {name} grinning in his skull mask, his yellow glove making the horns, on a "
            + "pop-art sky of blue and yellow dots with smoke puffs, paint splashes and caution tape, graffiti letters shouting: "
            + "Freakin' boring."), "Freakin' boring."),
        [3] = (Describe.DescWords.En("On a red and black stage, a black swivel chair drops from above; {name} lands on its back, slides into the seat "
            + "and spins round to face you, lounging like a movie boss. The card: {name} grinning ear to ear in the chair, a "
            + "cigar in his paw, over strips of film and a spotlight, as a red rubber stamp with a paw print slams down: "
            + "Mission accomplished."), "Mission accomplished."),
        [4] = (Describe.DescWords.En("On a red and black stage, {name} drops in, spins with her whip-tail swishing, then strikes a pose, one hand "
            + "raised high and the other on her hip. The card: {name} in her cat mask flashing a peace sign, blonde pigtails "
            + "flying, over pink and white stripes covered in cute doodles of hearts, bows, a cat face and a handbag, teal "
            + "lettering squealing: OMG! We are so awesome."), "OMG! We are so awesome."),
        // Haru's hold-up of 2026-11-04 (burst_fox_finish): the finish after Fox's Stun Gun took the last Apsaras
        [5] = (Describe.DescWords.En("On a red and black stage, the foes' silhouettes far behind him, {name} drops in to a crouch, rises bent low as if "
            + "bowing, then straightens, folds his arms and tilts his head back in his fox mask. The card: {name} in his white fox "
            + "mask, one blue glove spread before his face and the other pointing, a black and white dragon coiling behind him "
            + "among cherry blossoms, red flames streaming from the mask, his name brushed in ink beside a red seal, with the "
            + "words: It was fun while it lasted, goodbye."), "It was fun while it lasted, goodbye."),
        // Haru's All-Out in Kaneshiro's Palace, 2026-11-11 (burst_allout_new_142626)
        [6] = (Describe.DescWords.En("On a red and black stage, the foes' silhouettes far behind her, {name} lands with her fists raised, sweeps low "
            + "into a crouch, rises and turns her back on them, one knee lifted and her hands at her head, her scarf swirling. "
            + "The card: {name} glancing back over her shoulder, one red eye behind her pale mask, brown hair blown back, the gold "
            + "spikes on the shoulders of her black rider's suit, against a steel plate splashed with dark red and torn by "
            + "black skid marks, with the words: Justice has prevailed."), "Justice has prevailed."),
        // the prologue's casino, the Mysterious Girl's All-Out (Haru, 2026-11-27; screenshots\burst_allout_violet_222854, the pose 7.7 - 9.9 s,
        // the card 10 - 11.5 s). Seen there only: her later finishes are taken to be the same
        [10] = (Describe.DescWords.En("On a red and black stage, the foes' silhouettes far behind her, {name} leaps in with a split in midair, lands on one leg, "
            + "cartwheels with a long blue ribbon swirling from her rapier, rises and spins it around her like a ribbon gymnast, then kicks "
            + "one leg straight up beside her head, her arms raised. The card: {name} lunging toward you with her rapier, a red glove reaching "
            + "out, long red hair streaming, one pink eye behind her black mask, a blue ribbon across her, among pink roses and a pink "
            + "diamond pattern, with the words in gothic letters on a black banner: Beauty is devotion."), "Beauty is devotion."),
    };

    /// <summary>"Joker's finish: The show's over." — with the look the first time (the Looks setting decides).</summary>
    internal static string FinishLine(int id, string name)
    {
        string head = ModWords.Fill("bat.allout.finish_of", "{s1}'s finish.", ("s1", name));
        if (!Finishes.TryGetValue(id, out var f)) return head;
        return Looks.Take($"battle.allout.finish.{id}") ? $"{head} {Describe.DescWords.Fill(f.Look, ("name", name))}"
             : ModWords.Fill("bat.allout.finish_caption", "{s1}'s finish: {s2}", ("s1", name), ("s2", f.Caption));   // lang: drawn English - the card's own words, one picture in all nine games
    }
}
