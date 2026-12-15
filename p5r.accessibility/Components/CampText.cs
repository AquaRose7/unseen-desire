using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>The camp's shared I J K L rows (<see cref="MenuPanel"/>): a party member (Stats, Equip) and the social stats.
/// Haru, 2026-10-20: "build the IJKL cursor in the rest of the camp menu's long items".</summary>
internal static unsafe class CampText
{
    /// <summary>The Stats page's two BADGES — "Baton Pass rank 2" (bottom left) and "Showtime: Mona and Panther" (bottom right), the latter for each
    /// pair with the member whose Showtime is unlocked (the game's own table, <see cref="Battle.Showtimes"/>). Haru, the night of 2026-11-11: "you can
    /// check their level of baton pass and the show time thing now, we don't read it".</summary>
    internal static List<string> Badges(int id)
    {
        var badges = new List<string>();
        if (BatonRank(id) is int rank) badges.Add(ModWords.Fill("camp.baton_rank", "Baton Pass rank {s1}", ("s1", rank)));
        foreach (var pair in Battle.Showtimes.Of(id).Where(p => GameFlags.IsSet(Battle.Showtimes.UnlockBit(p.Skill)) == true))
            badges.Add(ModWords.Fill("camp.showtime", "Showtime: {s1}", ("s1", Battle.Showtimes.Said(pair))));
        return badges;
    }

    /// <summary>A member's Baton Pass rank as the badge draws it: the game's FUN_141417040 — COUNT[288 + id - 1] (party id 1 Joker … 10), 0 = rank 1
    /// (RE_FINDINGS §89d; Joker's and Ryuji's 1 drew "RANK 2", Morgana's 0 "RANK 1", read live). Null when it cannot be read.</summary>
    private static int? BatonRank(int id)
        => id is >= 1 and <= 10 && GameFlags.Count(BatonCounts + id - 1) is int c and >= 0 and < 3 ? c + 1 : null;
    private const int BatonCounts = 288;

    /// <summary>A member as rows: 1 name, level, HP, SP · 2 EXP · 3 their Persona · 4 the equipment, each piece with its numbers.</summary>
    internal static List<Battle.PanelCursor.Row> MemberRows(int id)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        if (Party.Describe(id) is not { } who) return rows;
        var head = who.Split(", ").ToList();
        rows.Add(new($"{who}.", head));

        var exp = new List<string>();
        if (Party.Exp(id) is { } e)
        {
            if (e.ToNext is { } toNext) exp.Add($"{ScreenWords.NextLevel} {ModWords.Number(toNext)} {ScreenWords.Exp}");
            exp.Add($"{ScreenWords.TotalExp} {ModWords.Number(e.Total)}");
        }
        if (exp.Count > 0) rows.Add(new($"{string.Join(". ", exp)}.", exp));
        if (Badges(id) is { Count: > 0 } badges) rows.Add(new($"{string.Join(". ", badges)}.", badges));

        PersonaData.Entry? p = id == 1
            ? PersonaData.Get(PersonaData.SlotInUse())
            : PersonaData.At(BaseAddress + 0x2851D30 + (nint)(id - 1) * 0x2A0 + 0x44);
        if (p is { } persona)
        {
            var items = new List<string> { persona.Name };
            if (persona.Arcana != null) items.Add(persona.Arcana);
            items.Add($"{ScreenWords.Level} {persona.Level}");
            rows.Add(new(ModWords.Fill("bat.pan.persona", "Persona: {s1}.", ("s1", string.Join(", ", items))), items));
        }

        var gear = new List<string>();
        for (int slot = 0; slot < Party.SlotNames.Length; slot++)
        {
            int item = Party.Equipped(id, slot);
            if (item <= 0 || ItemText.ItemName(item) is not { } name) continue;
            string numbers = string.Join(", ", ItemData.Stats(item).Select(st => $"{st.Label} {st.Value}"));
            string effect = ItemData.Effect(item) is { } fx ? $", {fx}" : "";
            gear.Add($"{Party.SlotNames[slot]}: {name}{(numbers.Length > 0 ? ", " + numbers : "")}{effect}");
        }
        if (gear.Count > 0) rows.Add(new(ModWords.Fill("camp.equipment", "Equipment. {s1}.", ("s1", string.Join(". ", gear))), gear));
        return rows;
    }

    /// <summary>The social stats as rows, one each: "Knowledge rank 2, Learned".</summary>
    internal static List<Battle.PanelCursor.Row> SocialRows(int[] order)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        foreach (int s in order)
            if (SocialStats.Get(s) is { } st)
            {
                var items = new List<string> { ModWords.Fill("camp.stat_rank", "{s1} rank {s2}", ("s1", SocialStats.Name(s)), ("s2", st.Rank)) };
                if (st.Title is { } title) items.Add(title);
                rows.Add(new($"{string.Join(", ", items)}.", items));
            }
        return rows;
    }
}
