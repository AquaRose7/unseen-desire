namespace p5r.accessibility.Native;

/// <summary>
/// A party member's MAX HP outside battle, as the game itself computes it: the builtin GET_MAXHP(member) (FUN_141576DD0,
/// C:\p5r_re\scripts\get_maxhp.out) = FUN_14C4EDF30 over the member's record at 0x142851A90 + member × 0x2A0 — the table value
/// plus the passive skills' bonuses that run through Denuvo-obfuscated code (CampStats could not read them). It always returns
/// at once (1, the value in the script's result). Asked through the Flow worker when a screen that shows an HP cost opens
/// (one call, one frame); a screen uses the answer only if it came AFTER its opening, so a level-up since is never missed.
/// The camp menu asks for the whole party, HP and SP, each time its list comes up (<see cref="AskAll"/>): a Persona or an accessory changed in a command's screen can change them.
/// </summary>
internal static class PartyMaxHp
{
    private static readonly int[] Known = new int[11];
    private static readonly long[] AnsweredAt = new long[11];
    private static readonly int[] KnownSp = new int[11];
    private const int LastMember = 10, MaxValue = 100000;

    /// <summary>Ask the game for the member's max HP (1 Joker … 10); the answer lands a frame or two later.</summary>
    internal static void Ask(int member)
    {
        if (member is < 1 or > 10) return;
        Flow.TryPostQuiet(f =>
        {
            int hp = f.GET_MAXHP(member); Flow.Settle();
            if (hp is <= 0 or >= 100000) return;
            Volatile.Write(ref Known[member], hp);
            Volatile.Write(ref AnsweredAt[member], Environment.TickCount64);
        });
    }

    /// <summary>Ask for every member who has joined, HP and SP: one job of a few frames, while no command's screen is up (CampMenu).</summary>
    internal static void AskAll()
    {
        Flow.TryPostQuiet(f =>
        {
            for (int member = 1; member <= LastMember; member++)
            {
                if (Party.Stats(member) is null) continue;
                int hp = f.GET_MAXHP(member); Flow.Settle();
                int sp = f.GET_MAXSP(member); Flow.Settle();
                if (hp is > 0 and < MaxValue) { Volatile.Write(ref Known[member], hp); Volatile.Write(ref AnsweredAt[member], Environment.TickCount64); }
                if (sp is > 0 and < MaxValue) Volatile.Write(ref KnownSp[member], sp);
            }
        });
    }

    /// <summary>" of 186" while <paramref name="now"/> fits what the game last answered, else nothing: silence beats a wrong number.</summary>
    internal static string OfHp(int member, int now) => Of(Known, member, now);
    internal static string OfSp(int member, int now) => Of(KnownSp, member, now);

    private static string Of(int[] known, int member, int now)
        => member is >= 1 and <= LastMember && Volatile.Read(ref known[member]) is > 0 and var max && now <= max ? Components.ModWords.Fill("party.of_max", " of {s1}", ("s1", max)) : "";

    /// <summary>The member's max HP if the game answered at or after <paramref name="since"/> (Environment.TickCount64), else null.</summary>
    internal static int? Since(int member, long since)
        => member is >= 1 and <= 10 && Volatile.Read(ref AnsweredAt[member]) >= since && Volatile.Read(ref Known[member]) is > 0 and var hp
            ? hp : null;
}
