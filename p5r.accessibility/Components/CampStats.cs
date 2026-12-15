using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → STATS (command 4): tabs Stats / Tactics (LB / RB) over the party, a member's details (A)
/// and the protagonist's Social Stats (d-pad Left in the details). Handler FUN_140CE3BB0; block =
/// CAMP_MAIN work + 0x4D8D0 (RE_FINDINGS §43h). The camp's list state (work + 0x04):
///
///   5   member list   cursor block+0x32 → party id at block+0x1F0[cursor], count block+0x204;
///                     TAB block+0x34 (0 Stats, 1 Tactics)
///   8   details       same cursor (LB / RB step through the party)
///   11  Social Stats
///   13  the member's PERSONA page (d-pad Right in the details): the protagonist's in-use Persona,
///       everyone else's own (unit + 0x44, the stock's 0x30 layout)
///   15  its BACKGROUND (the Velvet Room's LT; Haru's Ctrl): the status page's flag 0x08000000, the lore read as there
///       (<see cref="PersonaStatusPage.Read"/>; Haru, 2026-10-27: "in the party you can see the description for the
///       persona for your partymate, please make it read")
///   17  ORDERS (A on the Tactics tab): cursor short block + 0x36 (+ 0x3C the previous one) over the
///       five tactics in value order — found by two single Up presses, checked on screen
///
/// Tactics: byte at unit+0x292 (0 Act Freely … 4 Direct Commands); the leader's row is drawn "Change
/// All". ⚠ The tactic names are ARTWORK, authored from the Orders screenshot: the camp string table
/// (static 0x1428C4460, entries 14–18) says "Prioritize HP" where the screen draws "Heal/Support", and
/// "Heal/Support" exists nowhere in memory as text. Other captions (tabs, stat names, "Melee Atk")
/// are artwork too.
/// Not read yet: max HP / SP (FUN_14C4EDF30 adds Denuvo-obfuscated passive-skill bonuses to the
/// table value — silence beats a wrong number), and on the Persona page the affinities. (The box
/// above its skills is the equipped accessory's skill — <see cref="Party.AccessorySkill"/>.)
/// </summary>
internal unsafe class CampStats
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandStats = 4;
    private const int ListInput = 5, Details = 8, Social = 11, PersonaPage = 13, PersonaArrange = 14, Background = 15, Orders = 17;
    private const int Block = 0x4D8D0;

    private const string Look =
        "Joker swoops in and leans down from the top right, his black coat sweeping across the screen over a star collage; " +
        "the party list runs across the middle with level, HP and SP, the Stats and Tactics tabs above it, and COMMAND in " +
        "ransom-note letters at the bottom right.";

    // Social stats in the order the star diagram draws them, clockwise from the top.
    private static readonly int[] SocialOrder = { 0, 3, 2, 4, 1 };

    private readonly Thread _thread;

    internal CampStats()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampStats" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        (int step, int tab, int cursor) spoken = (-1, -1, -1);
        bool entering = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x10)
                    || *(int*)w != StateCommand || *(short*)(w + 0x0A) != CommandStats)
                {
                    spoken = (-1, -1, -1);
                    entering = true;
                    Panel(null, 0);
                    continue;
                }

                int step = *(int*)(w + 0x04);
                if (step == PersonaArrange) { Panel(null, 0); continue; }   // PersonaSkillCursor reads it; coming back is not news
                if (step is not (ListInput or Details or Social or PersonaPage or Background or Orders)) { spoken = (-1, -1, -1); Panel(null, 0); continue; }
                var background = step == Background ? PersonaStatusPage.Background() : null;
                if (step == Background && background is null) continue;     // the page not up yet

                nint block = work + Block;
                short cursor = 0, count = 0, tab = 0, id = 0, order = 0;
                if (!TryReadRaw(block + 0x32, &cursor, 2) || !TryReadRaw(block + 0x34, &tab, 2)
                    || !TryReadRaw(block + 0x204, &count, 2)) continue;
                if (step == Orders && (!TryReadRaw(block + 0x36, &order, 2) || (uint)order > 4)) continue;
                if (count <= 0 || count > 12 || (uint)cursor >= (uint)count) continue;
                if (!TryReadRaw(block + 0x1F0 + cursor * 2, &id, 2)) continue;
                // the Orders cursor moves alone; the Background follows the Persona it shows; the list's row is said again when its member joins or leaves the line-up
                int sub = step == Orders ? cursor * 8 + order : step == Background ? background!.Value.Key
                        : step == ListInput ? cursor * 2 + (Picked(block, cursor) == true ? 1 : 0) : cursor;
                // the I J K L rows: a member on the Stats tab and their details, the social stats (the Persona page is the
                // status page's own: StatusPagePanel)
                Panel(step is Details || step == ListInput && tab == 0 ? $"member|{id}" : step == Social ? "social" : null, id);
                if (spoken == (step, tab, sub)) continue;

                string? line = step switch
                {
                    ListInput => ListLine(id, cursor, count, tab, spoken, Picked(block, cursor)),
                    Details => DetailLine(id),
                    PersonaPage => PersonaLine(id),
                    Background => background!.Value.Line,
                    Orders => (spoken.step == Orders ? "" : ScreenWords.Get("camp.stats.orders", "Orders") + ". ") + $"{ScreenWords.Tactic(order)}, {order + 1} of 5",
                    _ => SocialLine(),
                };
                if (line is null) continue;
                spoken = (step, tab, sub);

                if (entering)
                {
                    entering = false;
                    // the screen's name, unless the tab says the same word (French: "Stats. Stats." - review, 2026-12-11)
                    string screen = ScreenWords.Get("camp.name.4", "Stats");
                    string opening = line.StartsWith(screen + ". ", StringComparison.Ordinal) ? line : $"{screen}. {line}";
                    line = KeyHelp.WithKeys(Looks.After(opening, "camp.stats", Look), "camp.stats", rows: true);
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Stats] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The screen's OWN pick for the row (block + 0x20B8 + row, a byte; how many at + 0x20C2): the party toggle
    /// (FUN_140CCB8F0, C:\p5r_re\scripts\camp_party_toggle.out) flips it, and the game's line-up (Party.LineUp) is written only
    /// when the screen is left — read there, every pick past the leader said "Not in party" (Haru, 2026-11-04, five members).
    /// Null when unreadable.</summary>
    private static bool? Picked(nint block, int row)
    {
        byte pick = 0;
        return row is >= 0 and < 12 && TryReadRaw(block + 0x20B8 + row, &pick, 1) ? pick != 0 : null;
    }

    private string _panelKey = "";
    private long _panelAt;

    /// <summary>Offer this screen's I J K L rows (<see cref="MenuPanel"/>; Haru, 2026-10-20: "build the IJKL cursor in the rest of
    /// the camp menu's long items, like in party it says name, HP, SP … to make it more readable"), or withdraw them (null).
    /// Rebuilt at once for another member, else twice a second.</summary>
    private void Panel(string? key, int id)
    {
        if (key is null)
        {
            if (_panelKey.Length > 0) { MenuPanel.Clear(this); _panelKey = ""; }
            return;
        }
        long now = Environment.TickCount64;
        if (key == _panelKey && now - _panelAt < 500) return;
        var rows = key == "social" ? CampText.SocialRows(SocialOrder) : CampText.MemberRows(id);   // lang: mod text
        if (rows.Count == 0) return;
        MenuPanel.Set(this, key, rows);
        _panelKey = key;
        _panelAt = now;
    }

    private static string? ListLine(int id, int cursor, int count, int tab, (int step, int tab, int cursor) spoken, bool? picked)
    {
        // the screen's own pick (Picked): it draws PARTY beside the members picked and nothing beside the others (Haru, 2026-11-04: "when you
        // get Yusuke or other members later you need to choose between them the mod doesn't say selected or unselected"). Futaba (8) is never
        // picked (the toggle refuses her) and what is drawn beside her was not seen: no word (silence beats a wrong one), as for an unread pick.
        string? role = cursor == 0 ? ScreenWords.Get("camp.stats.leader", "Leader") : id == 8 || picked is null ? null : picked.Value ? ModWords.Get("camp.stats.party", "Party") : ModWords.Get("camp.stats.not_in_party", "Not in party");
        string lead = role is null ? "" : $"{role}, ";
        string? body;
        if (tab == 0)
            body = Party.Describe(id) is { } who ? $"{lead}{who}, {ModWords.Of(cursor + 1, count)}" : null;
        else
        {
            string? name = Party.Name(id);
            string? tactic = cursor == 0 ? ScreenWords.Get("tactic.changeall", "Change All") : Tactic(id);
            body = name is null ? null : $"{lead}{name}, {tactic ?? "unknown"}, {ModWords.Of(cursor + 1, count)}";
        }
        if (body is null) return null;

        bool newTab = spoken.step != ListInput || spoken.tab != tab;
        if (!newTab) return body;
        return tab == 0 ? $"{ScreenWords.Get("camp.stats.tab.0", "Stats tab")}. {ScreenWords.Get("camp.q.stats", "Whose stats do you want to view?")} {body}"
                        : $"{ScreenWords.Get("camp.stats.tab.1", "Tactics tab")}. {ScreenWords.Get("camp.q.tactics", "Whose tactics do you want to change?")} {body}";
    }

    private static string? Tactic(int id)
    {
        byte t = 0;
        nint unit = BaseAddress + 0x2851D30 + (nint)(id - 1) * 0x2A0;
        return id >= 1 && TryReadRaw(unit + 0x292, &t, 1) && t <= 4 ? ScreenWords.Tactic(t) : null;
    }

    private static string? DetailLine(int id)
    {
        string? who = Party.Describe(id);
        if (who is null) return null;
        var parts = new List<string> { who };
        var exp = Party.Exp(id);
        if (exp?.ToNext is { } toNext) parts.Add($"{ScreenWords.NextLevel} {N(toNext)} {ScreenWords.Exp}");

        // The Persona drawn here: the protagonist's in-use one; everyone else's own (unit + 0x44).
        if (id == 1)
        {
            if (PersonaData.SlotInUse() is var slot and >= 0 && PersonaData.Get(slot) is { } p)
                parts.Add(ModWords.Fill("camp.st.persona", "Persona: {s1}, {s2}, {s3} {s4}", ("s1", p.Name), ("s2", p.Arcana), ("s3", ScreenWords.Level), ("s4", p.Level)));
        }
        else
        {
            ushort* pe = stackalloc ushort[3];
            nint unit = BaseAddress + 0x2851D30 + (nint)(id - 1) * 0x2A0;
            if (TryReadRaw(unit + 0x44, pe, 6) && pe[1] > 0 && ItemText.Name(ItemText.SectionPersona, pe[1]) is { } pn)
                parts.Add(ModWords.Fill("camp.st.persona", "Persona: {s1}, {s2}, {s3} {s4}", ("s1", pn), ("s2", PersonaData.Arcana(pe[1])), ("s3", ScreenWords.Level), ("s4", pe[2])));
        }

        int melee = Party.Equipped(id, 0), ranged = Party.Equipped(id, 1), armor = Party.Equipped(id, 2);
        var m = melee > 0 ? ItemData.Stats(melee) : null;
        var r = ranged > 0 ? ItemData.Stats(ranged) : null;
        var a = armor > 0 ? ItemData.Stats(armor) : null;
        if (m is { Count: > 0 }) parts.Add($"{ScreenWords.Get("gear.melee", "Melee attack")} {m[0].Value}");   // INIT_P5CAMP 591 592 100 (RE §153)
        if (r is { Count: > 2 }) parts.Add(ModWords.Fill("camp.stats.ranged_times", "{s1} {s2} times {s3}", ("s1", ScreenWords.Get("gear.ranged", "Ranged attack")), ("s2", r[0].Value), ("s3", r[2].Value)));
        if (a is { Count: > 0 }) parts.Add($"{ScreenWords.Get("gear.defense", "Defense")} {a[0].Value}");

        if (exp is { } e) parts.Add($"{ScreenWords.TotalExp} {N(e.Total)}");
        parts.AddRange(CampText.Badges(id));   // the Baton Pass rank and the Showtime (CampText)
        return string.Join(". ", parts) + (id == 1 ? ModWords.Get("camp.st.left_right", ". Left: social stats. Right: Persona.") : ModWords.Get("camp.st.right", ". Right: Persona."));
    }

    /// <summary>State 13: "Morgana's Persona: Zorro, Magician, level 11. Next level in 441 EXP. Skills… Strength…"</summary>
    private static string? PersonaLine(int id)
    {
        PersonaData.Entry? p = id == 1
            ? PersonaData.Get(PersonaData.SlotInUse())
            : PersonaData.At(BaseAddress + 0x2851D30 + (nint)(id - 1) * 0x2A0 + 0x44);
        if (p is not { } persona || Party.Name(id) is not { } who) return null;
        string line = ModWords.Fill("camp.st.whose_persona", "{s1}'s Persona: {s2}{s3}, {s4} {s5}.", ("s1", who), ("s2", persona.Name),
            ("s3", persona.Arcana is null ? "" : $", {persona.Arcana}"), ("s4", ScreenWords.Level), ("s5", persona.Level));
        if (PersonaData.TraitLine(PersonaData.TraitOf(persona.Id, id)) is { } trait) line += $" {trait}";
        if (id != 1 && Party.Exp(id)?.ToNext is { } toNext) line += $" {ScreenWords.NextLevel} {N(toNext)} {ScreenWords.Exp}.";
        // only the status page holds them; while it still shows another Persona the poll asks again, for half a second at most: a page left on another
        // Persona must not leave this one silent
        nint status = PersonaStatusPage.Work;
        ushort shown = 0;
        bool read = status != 0 && TryReadRaw(status + 0x42, &shown, 2);
        long now = Environment.TickCount64;
        if (read && shown != persona.Id)
        {
            if (_pageWaitSince == 0) _pageWaitSince = now;
            if (now - _pageWaitSince < PageWaitMs) return null;
        }
        _pageWaitSince = 0;
        if (read && shown == persona.Id && VelvetData.Affinities(status + 0x68) is { } aff) line += $" {aff}.";
        line += $"{Party.AccessorySkill(id)} {PersonaData.SkillLine(persona.Skills)}";
        if (PersonaData.NextSkill(persona.Id, persona.Level, id) is { } next) line += $" {ScreenWords.NextSkill} {ScreenWords.Level} {next.Level}: {next.Name}.";
        return PersonaLooks.After($"{line} {PersonaData.StatLine(persona.Stats)}{ModWords.Get("camp.st.left_stats", " Left: stats.")}", PersonaDescriptions.Persona(persona.Id));
    }

    private static long _pageWaitSince;
    private const long PageWaitMs = 500;

    private static string N(uint v) => ModWords.Number(v);

    private static string SocialLine()
    {
        var parts = new List<string>();
        foreach (int s in SocialOrder)
            if (SocialStats.Get(s) is { } st)
                parts.Add(ModWords.Fill("camp.st.social", "{s1} rank {s2}, {s3}", ("s1", SocialStats.Name(s)), ("s2", st.Rank), ("s3", st.Title)));
        return ModWords.Fill("camp.st.social_stats", "Social stats. {s1}.", ("s1", string.Join(". ", parts)));
    }
}
