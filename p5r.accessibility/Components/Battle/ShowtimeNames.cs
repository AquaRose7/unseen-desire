namespace p5r.accessibility.Components.Battle;

internal static partial class Showtimes
{
    /// <summary>The pair as the battle names them, in the game's language: the codenames (Party.Codename), the first the one who offered it
    /// (Identify swaps them). Apart from Showtimes.cs, which the tests compile without the party's tables.</summary>
    internal static string Said(Pair pair)
        => Native.Party.Codename(pair.A) is { } a && Native.Party.Codename(pair.B) is { } b ? $"{a}{ModWords.Get("nav.fn.and", " and ")}{b}" : pair.Names;
}
