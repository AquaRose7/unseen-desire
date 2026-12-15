using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The Persona STATUS PAGE read as one line — task <c>shdPersonaStatusDraw</c>, the same page wherever
/// it opens (RE_FINDINGS §51c): the fusion preview (<see cref="FusionScreens"/>) and the details of the
/// Persona-stock-full list after a battle (<see cref="PersonaStockFull"/>). Its work:
///   + 0x00 u32 flags: 0x2 page shown · 0x02000000 X Skills browsing (<see cref="PersonaSkillCursor"/>
///          speaks then) · 0x08000000 LT Background · 0x10000000 an unregistered compendium entry
///          ("?????" for the name, next EXP and next skill)
///   + 0x40 the Persona (id + 2, its TRAIT u16 + 4: <see cref="PersonaData.TraitLine"/>, level byte + 7, stats + 0xA) · + 0x68 affinities · + 0xAC next-level EXP
///   + 0x132 + i*0xC skills (count u16 + 0x190) · + 0x35E the ACCESSORY skill box ("+15% EXP")
/// </summary>
internal static unsafe class PersonaStatusPage
{
    private static int _mythSlot = -1;

    internal static nint Work => TaskRegistry.WorkOf(TaskRegistry.FindNode("shdPersonaStatusDraw"));

    /// <summary>The page's trait line, or null (<see cref="PersonaData.TraitLine"/>; an unregistered entry shows none).</summary>
    internal static string? Trait(nint status, uint flags)
    {
        ushort trait = 0;
        return !Unregistered(flags) && TryReadRaw(status + 0x44, &trait, 2) ? PersonaData.TraitLine(trait) : null;
    }

    /// <summary>The page's flags while it is shown and not browsing skills, else null.</summary>
    internal static uint? ShownFlags(nint status)
    {
        uint flags = 0;
        if (status == 0 || !TryReadRaw(status, &flags, 4) || (flags & 2) == 0) return null;
        return (flags & 0x02000000) != 0 ? null : flags;
    }

    /// <summary>Whose Persona the page shows, as <see cref="PersonaData.NextSkill"/> takes it: the owner at + 0x40 (2 Ryuji … the
    /// page draws a teammate's name above it; PersonaLevelUp reads the same), else 1 — Joker's own, a fusion preview, the
    /// compendium. A teammate's next skill came from Joker's table before (the review of 2026-10-20).</summary>
    internal static int Member(nint status)
    {
        ushort owner = 0;
        return status != 0 && TryReadRaw(status + 0x40, &owner, 2) && owner is >= 2 and <= 12 ? owner : 1;
    }

    /// <summary>The page's fields one by one (the IJKL Persona panel builds its rows from them): (Persona id, level, the
    /// five stats, next-level EXP or 0, skill ids, the accessory skill or 0), or null.</summary>
    internal static (int Id, int Level, int[] Stats, uint NextExp, List<int> Skills, int Accessory)? Fields(nint status)
    {
        byte* p = stackalloc byte[0x10];
        if (status == 0 || !TryReadRaw(status + 0x40, p, 0x10)) return null;
        int id = *(ushort*)(p + 2), level = p[7];
        if (id <= 0 || level is < 1 or > 99) return null;
        var stats = new int[5];
        for (int i = 0; i < 5; i++) stats[i] = p[0xA + i];
        uint next = 0;
        TryReadRaw(status + 0xAC, &next, 4);
        if (next >= 10_000_000) next = 0;
        var skills = new List<int>();
        ushort count = 0;
        if (TryReadRaw(status + 0x190, &count, 2) && count <= 8)
            for (int i = 0; i < count; i++)
            {
                ushort s = 0;
                if (TryReadRaw(status + 0x132 + i * 0xC, &s, 2) && s > 0) skills.Add(s);
            }
        ushort box = 0;
        TryReadRaw(status + 0x35E, &box, 2);
        return (id, level, stats, next, skills, box);
    }

    /// <summary>The page's ten affinity words (Physical … Curse): the flags byte of each (0x08 weak, 0x10 strong, 0x01 null,
    /// 0x02 repel, 0x04 drain; 0 normal), or null.</summary>
    internal static int[]? Affinities(nint status)
    {
        uint* a = stackalloc uint[10];
        if (status == 0 || !TryReadRaw(status + 0x68, a, 40)) return null;
        var flags = new int[10];
        for (int i = 0; i < 10; i++) flags[i] = (int)(a[i] >> 24) & 0x1F;
        return flags;
    }

    /// <summary>
    /// The five stats' BOOST — what the page draws as a cyan bar past the stat (Haru, 2026-10-21: a Fusion Alarm fusion's
    /// "stats got a buff"): + 0x4A the stats drawn, + 0x4F the Persona's own, + 0x54 the boost — Slime 9 6 11 6 5 + 5 2 4 1 3 =
    /// 14 8 15 7 8. Null when there is none, or when the three do not add up.
    /// </summary>
    internal static int[]? StatBonus(nint status)
    {
        byte* p = stackalloc byte[15];
        if (status == 0 || !TryReadRaw(status + 0x4A, p, 15)) return null;
        var bonus = new int[5];
        bool any = false;
        for (int i = 0; i < 5; i++)
        {
            if (p[i] != p[5 + i] + p[10 + i]) return null;
            bonus[i] = p[10 + i];
            any |= bonus[i] > 0;
        }
        return any ? bonus : null;
    }

    /// <summary>
    /// A FUSION ALARM's SKILL CHANGE (Haru, 2026-10-21): Igor's "Something is about to happen to a skill… Will you permit this?",
    /// the result page draws the skill in red, then "CHANGE!" and the new one (Slime's Evil Touch → Evil Smile). The fusion keeps
    /// the list: <c>fclCombine</c> work + 0x28 → data + 0x7B0 short count, then eight shorts each at + 0x7B2 (a flag), + 0x7C2 (the
    /// OLD skill) and + 0x7D2 (the NEW one) — FUN_140ED4AC0 copies the 0x32 bytes and plays the changes one by one
    /// (FUN_1415ED9F0, C:\p5r_re\scripts\skill_change.out). Read only on the result page (mode + 8 = 3, FUN_1415F0040) while it shows
    /// the fusion's own result (data + 0x22); empty otherwise.
    /// </summary>
    internal static List<(int Old, int New)> SkillChanges(nint status)
    {
        var list = new List<(int, int)>();
        nint combine = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCombine")), data = 0;
        int mode = 0;
        short n = 0;
        ushort result = 0, shown = 0;
        if (status == 0 || combine == 0 || !TryReadRaw(status + 8, &mode, 4) || mode != 3
            || !TryReadRaw(combine + 0x28, &data, 8) || data < 0x10000 || !TryReadRaw(data + 0x7B0, &n, 2) || n is < 1 or > 8
            || !TryReadRaw(data + 0x22, &result, 2) || !TryReadRaw(status + 0x42, &shown, 2) || result == 0 || result != shown) return list;
        ushort* olds = stackalloc ushort[8];
        ushort* news = stackalloc ushort[8];
        if (!TryReadRaw(data + 0x7C2, olds, 16) || !TryReadRaw(data + 0x7D2, news, 16)) return list;
        for (int i = 0; i < n; i++)
            if (olds[i] is > 0 and < 1100 && news[i] is > 0 and < 1100) list.Add((olds[i], news[i]));
        return list;
    }

    /// <summary>A skill on the result page with a skill change, as the page draws it (Haru, 2026-10-21): "in red, will change"
    /// (the old one, drawn red) or "new, changed from Evil Touch" (the new one, tagged "CHANGE!"); null for any other skill.</summary>
    internal static string? ChangeMark(int skill, List<(int Old, int New)> changes, ICollection<int> onPage)
    {
        foreach (var (o, n) in changes)
        {
            if (skill == n && onPage.Contains(n)) return ModWords.Fill("ps.changed_from", "new, changed from {s1}", ("s1", ItemText.Name(ItemText.SectionSkill, o) ?? ModWords.Get("ps.another_skill", "another skill")));
            if (skill == o && !onPage.Contains(n)) return ModWords.Get("ps.will_change_red", "in red, will change");
        }
        return null;
    }

    /// <summary>The first row's word for the changes: "Evil Touch will change" / "Evil Touch changed to Evil Smile".</summary>
    internal static IEnumerable<string> ChangeNotes(List<(int Old, int New)> changes, ICollection<int> onPage)
    {
        foreach (var (o, n) in changes)
        {
            string old = ItemText.Name(ItemText.SectionSkill, o) ?? ModWords.Get("ps.a_skill", "a skill"), now = ItemText.Name(ItemText.SectionSkill, n) ?? ModWords.Get("ps.another_skill", "another skill");
            if (onPage.Contains(n)) yield return ModWords.Fill("ps.changed_to", "{s1} changed to {s2}", ("s1", old), ("s2", now));
            else if (onPage.Contains(o)) yield return ModWords.Fill("ps.will_change", "{s1} will change", ("s1", old));
        }
    }

    /// <summary>"Strength 14 up 5" — "Strength 9" without a boost.</summary>
    internal static string StatWord(string name, int value, int boost) => boost > 0 ? ModWords.Fill("ps.stat_up", "{s1} {s2} up {s3}", ("s1", name), ("s2", value), ("s3", boost)) : $"{name} {value}";

    /// <summary>The BACKGROUND view while it is up — the camp's Stats and Persona menus open it too (Haru's Ctrl; the camp's
    /// readers ask here, the Velvet Room's read it through <see cref="Read"/>): (a key — the Persona shown, and whether its lore
    /// was there yet —, "Background. Captain Kidd, Chariot. A 17th century privateer …"), else null.</summary>
    internal static (int Key, string Line)? Background()
    {
        nint status = Work;
        ushort shown = 0;
        if (ShownFlags(status) is not { } flags || (flags & BackgroundFlag) == 0 || !TryReadRaw(status + 0x42, &shown, 2)) return null;
        if (Read(status, flags) is not { } page) return null;
        // a line said before the lore's file loaded is said again, whole, once it has (review, 2026-10-27)
        return (shown * 2 + (page.Key.EndsWith("|lore") ? 1 : 0), page.Line);   // lang: mod text
    }

    private const uint BackgroundFlag = 0x08000000;

    /// <summary>True when the page shows an unregistered compendium entry (the game draws "?????" for its name).</summary>
    internal static bool Unregistered(uint flags) => (flags & 0x10000000) != 0;

    /// <summary>
    /// (a key that changes with what is shown, the line). <paramref name="head"/> prefixes the name
    /// ("Result"); <paramref name="afterNext"/> may add a part after "Next level in N EXP" (it gets N);
    /// <paramref name="accessory"/> reads the accessory skill box above the skills.
    /// </summary>
    internal static (string Key, string Line)? Read(nint status, uint flags, string head = "",
        Func<uint, string?>? afterNext = null, bool accessory = false)
    {
        byte* p = stackalloc byte[0x10];
        if (!TryReadRaw(status + 0x40, p, 0x10)) return null;
        int id = *(ushort*)(p + 2), level = p[7];
        string? name = ItemText.Name(ItemText.SectionPersona, id);
        if (name is null || level is < 1 or > 99) return null;
        bool unknown = (flags & 0x10000000) != 0;
        if (unknown) name = ModWords.Get("ps.unregistered", "Unregistered Persona");
        string arcana = PersonaData.Arcana(id) is { } a ? $", {a}" : "";

        // LT: the BACKGROUND page — the Persona's lore, message id of facility/datmyth.bmd ("myth_NNN").
        if ((flags & 0x08000000) != 0)
        {
            string lore = "";
            if (!unknown)
            {
                _mythSlot = VelvetData.FindMessageSlot("myth_000", 0, _mythSlot);
                if (_mythSlot >= 0 && MessagePanel.ReadMessage(_mythSlot, id) is { } text) lore = " " + text;
            }
            // the key knows whether the lore was there: its file can load after the view opens, and the line comes again whole
            return ($"background|{id}|{unknown}{(lore.Length > 0 ? "|lore" : "")}", ModWords.Fill("ps.background", "Background. {s1}{s2}.{s3}", ("s1", name), ("s2", arcana), ("s3", lore)));
        }

        var parts = new List<string>();
        parts.Add($"{(head.Length > 0 ? head + ": " : "")}{name}{arcana}, {ScreenWords.Level} {level}");
        if (!unknown)
        {
            ushort trait = 0;
            if (TryReadRaw(status + 0x44, &trait, 2) && PersonaData.TraitLine(trait) is { } traitLine) parts.Add(traitLine.TrimEnd('.'));
        }
        uint next = 0;
        if (!unknown && TryReadRaw(status + 0xAC, &next, 4) && next is > 0 and < 10_000_000) parts.Add($"{ScreenWords.NextLevel} {ModWords.Number(next)} {ScreenWords.Exp}");
        if (afterNext?.Invoke(next) is { } extra) parts.Add(extra);
        if (VelvetData.Affinities(status + 0x68) is { } aff) parts.Add(aff);
        ushort box = 0;
        if (accessory && TryReadRaw(status + 0x35E, &box, 2) && box > 0 && ItemText.Name(ItemText.SectionSkill, box) is { } boxName)
            parts.Add(ModWords.Fill("bat.pan.accessory_skill", "Accessory skill: {s1}", ("s1", boxName)));
        var skills = new List<string>();
        var ids = new List<int>();
        ushort count = 0;
        if (TryReadRaw(status + 0x190, &count, 2) && count <= 8)
            for (int i = 0; i < count; i++)
            {
                ushort skill = 0;
                if (TryReadRaw(status + 0x132 + i * 0xC, &skill, 2) && ItemText.Name(ItemText.SectionSkill, skill) is { } sn)
                {
                    skills.Add(sn);
                    ids.Add(skill);
                }
            }
        var changes = SkillChanges(status);
        if (changes.Count > 0)
            for (int i = 0; i < skills.Count; i++)
                if (ChangeMark(ids[i], changes, ids) is { } mark) skills[i] += $" ({mark})";
        if (skills.Count > 0) parts.Add(ModWords.Fill("ps.skills", "Skills: {s1}", ("s1", string.Join(", ", skills))));
        if (!unknown && PersonaData.NextSkill(id, level, Member(status)) is { } ns) parts.Add($"{ScreenWords.NextSkill} {ScreenWords.Level} {ns.Level}: {ns.Name}");
        string[] statNames = ScreenWords.StatNames;
        var boost = StatBonus(status);
        parts.Add(string.Join(", ", Enumerable.Range(0, 5).Select(i => StatWord(statNames[i], p[0xA + i], boost?[i] ?? 0))));

        // the skills' ids in the key: a skill CHANGE on the result page is a new page to say
        return ($"{id}|{level}|{string.Join(",", ids)}|{unknown}", string.Join(". ", parts) + ".");
    }
}
