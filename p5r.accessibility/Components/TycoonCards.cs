namespace p5r.accessibility.Components;

/// <summary>
/// Tycoon's cards in words (RE_FINDINGS §100): a card is (rank, suit) as the table keeps it — rank 1..11 = 3..King, 12 Ace,
/// 13 the 2 (the strongest), 14 the Joker (suit 0); suit 1 Clubs, 2 Diamonds, 3 Hearts, 4 Spades (matched card by card against
/// the screen, 2026-10-22). Pure (modtests).
/// </summary>
internal static class TycoonCards
{
    internal const int Joker = 14;

    // the words in the game's language (index 0 unused)
    private static string[] Ranks => _ranks.Value;
    private static readonly PerLanguage<string[]> _ranks = new(() => new[] { "" }.Concat(ModWords.List("ty.rank", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King", "Ace", "2", "Joker")).ToArray());
    private static string[] Plurals => _plurals.Value;
    private static readonly PerLanguage<string[]> _plurals = new(() => new[] { "" }.Concat(ModWords.List("ty.plural", "3s", "4s", "5s", "6s", "7s", "8s", "9s", "10s", "Jacks", "Queens", "Kings", "Aces", "2s", "Jokers")).ToArray());
    private static string[] Suits => _suits.Value;
    private static readonly PerLanguage<string[]> _suits = new(() => new[] { "" }.Concat(ModWords.List("ty.suit", "Clubs", "Diamonds", "Hearts", "Spades")).ToArray());
    private static string[] Counts => _counts.Value;
    private static readonly PerLanguage<string[]> _counts = new(() => new[] { "" }.Concat(ModWords.List("ty.count", "one", "two", "three", "four", "five", "six", "seven", "eight")).ToArray());

    internal static bool Valid(int rank, int suit) => rank is >= 1 and <= Joker && (rank == Joker ? suit is >= 0 and <= 4 : suit is >= 1 and <= 4);

    /// <summary>"8 of Diamonds", "Jack of Hearts", "Joker".</summary>
    internal static string Card(int rank, int suit)
        => !Valid(rank, suit) ? ModWords.Get("ty.a_card", "a card") : rank == Joker ? Ranks[Joker] : ModWords.Fill("ty.card", "{s1} of {s2}", ("s1", Ranks[rank]), ("s2", Suits[suit]));

    /// <summary>A play as the table shows it: "the 8 of Diamonds" · "a Joker" · "a pair of 4s" · "three 9s" · "four Kings" ·
    /// "three 4s, one of them a Joker" (the Joker counts as a 4) · a run of one suit "a sequence of Hearts: 5, 6, 7".</summary>
    internal static string Play(IReadOnlyList<(int Rank, int Suit)> cards)
    {
        cards = cards.Where(c => Valid(c.Rank, c.Suit)).ToList();   // a value read mid-deal never indexes past the names
        if (cards.Count == 0) return ModWords.Get("camp.eq.nothing", "nothing");
        if (cards.Count == 1)
            return cards[0].Rank == Joker ? ModWords.Get("ty.a_joker", "a Joker") : ModWords.Fill("ty.the", "the {s1}", ("s1", Card(cards[0].Rank, cards[0].Suit)));
        var plain = cards.Where(c => c.Rank != Joker).ToList();
        int jokers = cards.Count - plain.Count;
        if (plain.Count == 0) return ModWords.Fill("ty.n_jokers", "{s1} Jokers", ("s1", Number(cards.Count)));
        bool oneRank = plain.All(c => c.Rank == plain[0].Rank);
        if (oneRank)
        {
            string set = cards.Count == 2 ? ModWords.Fill("ty.pair", "a pair of {s1}", ("s1", Plurals[plain[0].Rank]))
                                          : ModWords.Fill("ty.n_rank", "{s1} {s2}", ("s1", Number(cards.Count)), ("s2", Plurals[plain[0].Rank]));
            return jokers == 0 ? set : jokers == 1 ? ModWords.Fill("ty.one_joker", "{s1}, one of them a Joker", ("s1", set))
                                                   : ModWords.Fill("ty.n_of_them", "{s1}, {s2} of them Jokers", ("s1", set), ("s2", Number(jokers)));
        }
        // a sequence: one suit, ranks in a row (a Joker can fill a gap)
        var ordered = plain.OrderBy(c => c.Rank).ToList();
        string ranks = string.Join(", ", ordered.Select(c => Ranks[c.Rank]));
        string suit = plain.All(c => c.Suit == plain[0].Suit) ? ModWords.Fill("ty.of_suit", " of {s1}", ("s1", Suits[plain[0].Suit])) : "";
        return ModWords.Fill("ty.sequence", "a sequence{s1}: {s2}", ("s1", suit), ("s2", ranks))
            + (jokers == 0 ? "" : jokers == 1 ? ModWords.Get("ty.with_joker", ", with a Joker") : ModWords.Fill("ty.with_jokers", ", with {s1} Jokers", ("s1", Number(jokers))));
    }

    /// <summary>The hand grouped by rank, weakest first as the game sorts it: "7, 9, 10, three Jacks, Queen, two Aces, two 2s,
    /// two Jokers".</summary>
    internal static string Hand(IEnumerable<(int Rank, int Suit)> cards)
    {
        var groups = cards.Where(c => Valid(c.Rank, c.Suit)).GroupBy(c => c.Rank).OrderBy(g => g.Key);
        var parts = groups.Select(g => g.Count() == 1 ? Ranks[g.Key] : ModWords.Fill("ty.n_rank", "{s1} {s2}", ("s1", Number(g.Count())), ("s2", Plurals[g.Key]))).ToList();
        return parts.Count == 0 ? ModWords.Get("ty.no_cards", "no cards") : string.Join(", ", parts);
    }

    /// <summary>"the 3 of Hearts and the 4 of Clubs" — cards given or taken in the exchange.</summary>
    internal static string List(IEnumerable<(int Rank, int Suit)> cards)
    {
        var names = cards.OrderBy(c => c.Rank).Select(c => c.Rank == Joker ? ModWords.Get("ty.a_joker", "a Joker") : ModWords.Fill("ty.the", "the {s1}", ("s1", Card(c.Rank, c.Suit)))).ToList();
        return names.Count switch
        {
            0 => ModWords.Get("camp.eq.nothing", "nothing"),
            1 => names[0],
            _ => string.Join(", ", names.Take(names.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + names[^1],
        };
    }

    /// <summary>A player's title as the plates show it: 0 Beggar, 1 Poor, 2 Commoner (everyone before the first round ends),
    /// 3 Rich, 4 Tycoon; null for anything else (5 = still playing this round).</summary>
    internal static string? Title(int title) => title switch { 0 => "Beggar", 1 => "Poor", 2 => "Commoner", 3 => "Rich", 4 => "Tycoon", _ => null } is { } english
        ? ScreenWords.Get($"tycoon.title.{title}", english) : null;   // the titles as drawn (MINIGAME\FUGOU\DAIHUGO_01.SPD 16 - 20; RE §153)

    internal static string Ordinal(int n) => Native.GameLanguage.Code switch   // lang: id
    {
        "EN" => (n % 100) switch
        {
            11 or 12 or 13 => $"{n}th",
            _ => (n % 10) switch { 1 => $"{n}st", 2 => $"{n}nd", 3 => $"{n}rd", _ => $"{n}th" },
        },
        "FR" when n == 1 => "1er",   // lang: id
        _ => ModWords.Fill("ty.ordinal", "{s1}th", ("s1", n)),
    };

    /// <summary>The results table as the game draws it — most points first, seat order among ties, a tie shares its place:
    /// "1st, You, Tycoon, 60 points. 2nd, Ann, Rich, 40 points. 3rd, Morgana, Beggar, 10 points. 3rd, Ryuji, Poor, 10 points."</summary>
    internal static string Results(IReadOnlyList<(string Name, int Title, int Points)> players)
    {
        var parts = players.Select((p, seat) => (p, seat)).OrderByDescending(x => x.p.Points).ThenBy(x => x.seat).Select(x =>
        {
            int place = 1 + players.Count(o => o.Points > x.p.Points);
            string title = Title(x.p.Title) is { } t ? $"{t}, " : "";
            return $"{Ordinal(place)}, {x.p.Name}, {title}{ModWords.Fill("ty.points", "{s1} points", ("s1", x.p.Points))}.";
        });
        return string.Join(" ", parts);
    }

    private static string Number(int n) => n >= 0 && n < Counts.Length ? Counts[n] : n.ToString();
}
