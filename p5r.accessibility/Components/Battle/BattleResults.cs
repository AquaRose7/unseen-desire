using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// After a won battle (RE_FINDINGS §55e, §55j), each line when its page is ON SCREEN (Haru, 2026-09-27: the reward was read
/// "before its time", during the victory pose):
///   · the money page — task <c>btlResult task</c> (FUN_140B0FDE0): work + 0x00 EXP, + 0x08 money, + 0x10 four u16 item ids,
///     + 0x18 their four u16 counts, + 0xA8 state (3 = the page), + 0xAC its step (1 = this page, FUN_140B0EA90); work + 0x60 → the SCENERY task
///     (node + 0x48 its work) holds the EXP (+ 0x554) and money (+ 0x558) from the moment they pop in on screen.
///     "Results. 72 EXP. 600 yen. Item: Sooty Heavy Armor."
///   · the group "LevelUp!" page (scenery + 0x494 set): the party's levels noted when the battle begins against the level their EXP
///     has reached (Party.LevelByExp — a teammate's level is written only as the pages end): "Level up! Joker, Skull and
///     Panther, level 12." (Joker's card opening, or the money step moving on, are fallbacks).
///   · Joker's card — task <c>STATUS_LEVELUP</c>: each number is a triplet (new, old, the one DRAWN, which counts up from old):
///     level + 0x31 / + 0x32 / + 0x33, HP + 0x48.., max HP + 0x5C new / + 0x58 old / + 0x54 drawn, SP + 0x60.., max SP + 0x74 new /
///     + 0x70 old / + 0x6C drawn; + 0x34 total EXP, + 0xFC EXP to the next level (Haru 11 → 12: 171 → 179, 82 → 86, 626 next —
///     read as the card opened, the drawn ones still said 171 / 82).
///     "Joker: max HP 179, up from 171. Max SP 86, up from 82. Next level in 626 EXP." — his name as Party.BattleName gives it
///     (the real name before the codename scene).
/// </summary>
internal unsafe class BattleResults
{
    private const int PageState = 3, MoneyStep = 1;
    private const int WalletAddress = 0x28551FC;                  // u32 yen, image-relative: the camp menu's (CampMenu.MoneyAddress)
    private static volatile int _walletAtStart = -1;              // the wallet as this battle began (-1: not known)
    private readonly Thread _thread;

    /// <summary>The result pages are up (task <c>btlResult task</c>): the pad's RT speech chords work there (PadKeys).</summary>
    internal static volatile bool Up;

    internal BattleResults()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleResults" };
        _thread.Start();
    }

    private void Poll()
    {
        bool spoken = false, levelsSpoken = false, cardSpoken = false;
        long pageSince = 0;
        string? pending = null;                                         // the money page's line while it waits for its moment
        nint battle = 0;
        var levels = new Dictionary<int, int>();                      // party id → level when the battle began
        bool wasInBattle = false;
        while (true)
        {
            Thread.Sleep(100);
            try
            {
                // the wallet as the battle begins: the results' "You have" is it plus what the battle gave, whenever the game adds the money
                bool inBattle = BattleState.InBattle;
                if (inBattle && !wasInBattle)
                {
                    uint wallet = 0;
                    _walletAtStart = TryReadRaw(BaseAddress + WalletAddress, &wallet, 4) && wallet <= 99_999_999 ? (int)wallet : -1;
                }
                wasInBattle = inBattle;
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package != 0 && package != battle) { battle = package; levels.Clear(); }
                // The party arrives in the battle's list ~2 s after the battle begins (noting them at once found nobody, and no
                // level-up was ever said): note each member the first time it is there — levels change only at the victory.
                if (package != 0 && !BattleState.Fighting(package) || levels.Count == 0)
                    foreach (var u in BattleState.Units(package, enemies: false))
                        if (!levels.ContainsKey(u.Id) && Party.Stats(u.Id) is { } s) levels[u.Id] = s.Level;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("btlResult task"));
                Up = work != 0;
                int state = -1, step = -1;
                if (work == 0 || !TryReadRaw(work + 0xA8, &state, 4))
                {
                    // The pages went before the line had its moment (Next pressed while it waited): it is said now, as they go —
                    // about one won battle in five in the logs since 2026-10-17 had no results line at all (65 of 341, a few of
                    // them other cases), the field back as late as after a read one (a player, 2026-11-15: "you quickly mash the
                    // button ... the money obtained and exp is not read").
                    if (!spoken && pending != null)
                    {
                        spoken = true;
                        Speech.SayAsync(pending, interrupt: !Speech.FeedProtected);
                    }
                    if (spoken && !levelsSpoken) SayLevels(levels);          // the result pages ended
                    // and with them this battle: the next one notes its levels afresh, even when its package lands on this one's
                    // address (a stale baseline would say "Level up!" again: full review, 2026-10-26)
                    if (spoken) levels.Clear();
                    spoken = levelsSpoken = cardSpoken = false;
                    pageSince = 0;
                    pending = null;
                    continue;
                }
                TryReadRaw(work + 0xAC, &step, 4);

                // the page (3) and its closing (4, 5): a pressed-through page can pass 3 between two polls (the evening review)
                if (!spoken && state >= PageState)
                {
                    // The line as the task holds it from the start (+ 0 EXP, + 8 money, the items), kept while it waits.
                    long exp = 0, money = 0;
                    ulong ids = 0, counts = 0;
                    if (TryReadRaw(work, &exp, 8) && TryReadRaw(work + 8, &money, 8)
                        && TryReadRaw(work + 0x10, &ids, 8) && TryReadRaw(work + 0x18, &counts, 8))
                        pending = ModWords.Fill("bat.res.results", "Results. {s1} {s2}. {s3} {s4}. {s5}", ("s1", exp), ("s2", ScreenWords.Exp), ("s3", money), ("s4", ScreenWords.Yen), ("s5", Items(ids, counts)));
                    // Its moment: once the money page's NUMBERS are drawn — the scenery gets them as they pop in (+ 0x554 EXP,
                    // + 0x558 money: 5.7 s after victory with the pose, 1 s when it is skipped; an EXP-and-money-less page, at its
                    // page 3), after a feed line still landing (≤ 3 s: an All-Out's damage came after "Results" and cut it) — and
                    // at the latest as the money page goes (Next: + 0xAC past 1), or as the pages end (above). The hold alone
                    // outlasted a page closed at once, and the results were never said.
                    bool leaving = state > PageState || step > MoneyStep;
                    if (!NumbersShown(work) && !leaving) continue;
                    if (pageSince == 0) pageSince = Environment.TickCount64;
                    if (BattleText.ActionInFlight && Environment.TickCount64 - pageSince < 3000 && !leaving) continue;
                    if (pending == null) continue;
                    spoken = true;
                    Speech.SayAsync(pending, interrupt: !Speech.FeedProtected);
                    continue;
                }

                nint card = TaskRegistry.WorkOf(TaskRegistry.FindNode("STATUS_LEVELUP"));
                if (spoken && !levelsSpoken && (LevelUpShown(work) || card != 0 || step > MoneyStep))
                {
                    levelsSpoken = true;
                    SayLevels(levels);
                }
                if (card != 0 && !cardSpoken && CardLine(card) is { } line)
                {
                    cardSpoken = true;
                    Speech.SayAsync(line, interrupt: false);                 // after the level-up line
                }
            }
            catch (Exception ex)
            {
                LogError($"[BattleResults] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The results page's ITEM banner (BATTLE\RESULT.PAC rslt_item.GMD: OBJET, OGGETTO, GGST., OBJETO - the battle command's
    /// words); English keeps its singular and plural.</summary>
    private static string ItemLabel(int count) => GameLanguage.Code == "EN" ? (count == 1 ? "Item" : "Items") : ScreenWords.Get("battle.cmd.item", "Items");   // lang: id

    /// <summary>"Item: Silk Yarn." / "Items: Bead, 2. Plant Balm, 2." / "Item: none." — the page's FOUR item slots: u16 ids at
    /// work + 0x10, their u16 counts at + 0x18 (live 2026-10-28: 0x3006 Bead × 2 and 0x3070 Plant Balm × 2 — two Disaster
    /// Shadows' drops beside the normal ones — were read as ONE 8-byte id and said "Item: none", Haru: "the item won't list in the
    /// reward while it shown"). A slot whose id the game has no name for is left out.</summary>
    private static string Items(ulong ids, ulong counts)
    {
        var got = ItemList(ids, counts).Select(i => i + ".").ToList();
        return got.Count switch { 0 => ModWords.Fill("bat.res.none", "{s1}: none.", ("s1", ItemLabel(1))), 1 => $"{ItemLabel(1)}: {got[0]}", _ => $"{ItemLabel(2)}: {string.Join(" ", got)}" };
    }

    /// <summary>"Bead, 2", "Plant Balm": the page's items, as Items says them.</summary>
    private static List<string> ItemList(ulong ids, ulong counts)
    {
        var got = new List<string>(4);
        for (int s = 0; s < 4; s++)
        {
            int id = (int)(ids >> (16 * s) & 0xFFFF), count = (int)(counts >> (16 * s) & 0xFFFF);
            if (id == 0 || ItemText.ItemName(id) is not { } name) continue;
            got.Add(count > 1 ? $"{name}, {count}" : name);
        }
        return got;
    }

    /// <summary>THE RESULTS' ROWS for I J K L (Haru, 2026-11-27: "3 rows money EXP and Items; for the money it says you got x money you have
    /// y"), while the results pages are up (from the money page on): "You got 600 yen. You have 12,345 yen." · "You got 72 EXP." · "Items:
    /// Bead, 2. Plant Balm." (J and L one item at a time). "You have" = the wallet as the battle began + the money the page shows (a Hold
    /// Up's talk yen is in it: RE §73c), left out when the battle's start was not seen. Null while no results page is up.</summary>
    internal static List<PanelCursor.Row>? Rows()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("btlResult task"));
        int state = -1;
        long exp = 0, money = 0;
        ulong ids = 0, counts = 0;
        if (work == 0 || !TryReadRaw(work + 0xA8, &state, 4) || state < PageState || !TryReadRaw(work, &exp, 8) || !TryReadRaw(work + 8, &money, 8)
            || !TryReadRaw(work + 0x10, &ids, 8) || !TryReadRaw(work + 0x18, &counts, 8) || exp < 0 || money < 0) return null;
        var moneyParts = new List<string> { ModWords.Fill("bat.res.you_got", "You got {s1} {s2}", ("s1", money), ("s2", ScreenWords.Yen)) };
        if (_walletAtStart >= 0) moneyParts.Add(ModWords.Fill("bat.res.you_have", "You have {s1} {s2}", ("s1", _walletAtStart + money), ("s2", ScreenWords.Yen)));
        string expLine = ModWords.Fill("bat.res.you_got", "You got {s1} {s2}", ("s1", exp), ("s2", ScreenWords.Exp));
        var items = ItemList(ids, counts);
        return new List<PanelCursor.Row>
        {
            new($"{string.Join(". ", moneyParts)}.", moneyParts),
            new($"{expLine}.", new[] { expLine }),
            items.Count == 0 ? new(ModWords.Fill("bat.res.none", "{s1}: none.", ("s1", ItemLabel(2))), new[] { ModWords.Get("bat.res.none_item", "none") }) : new($"{ItemLabel(items.Count)}: {string.Join(". ", items)}.", items),
        };
    }

    /// <summary>The SCENERY task's work (btlResult work + 0x60 → node + 0x48), or 0.</summary>
    private static nint Scenery(nint work)
    {
        nint node = 0, scenery = 0;
        return TryReadRaw(work + 0x60, &node, 8) && node >= 0x10000 && TryReadRaw(node + 0x48, &scenery, 8) && scenery >= 0x10000
            ? scenery : 0;
    }

    /// <summary>The money page's numbers are drawn: the scenery holds the EXP (+ 0x554) and money (+ 0x558) from the moment they
    /// pop in; a page with neither, from its page 3 (+ 0x2D0). (+ 0x2F4 = 2 comes during the pose, and + 0x2D0 is 3 on the money
    /// page with the pose but on the LevelUp page when the pose is skipped — both spoke at the wrong page.)</summary>
    private static bool NumbersShown(nint work)
    {
        nint scenery = Scenery(work);
        int exp = 0, money = 0, page = 0;
        if (scenery == 0 || !TryReadRaw(scenery + 0x554, &exp, 4) || !TryReadRaw(scenery + 0x558, &money, 4)) return false;
        if (exp > 0 || money > 0) return true;
        long gained = 0, earned = 0;
        TryReadRaw(work, &gained, 8);
        TryReadRaw(work + 8, &earned, 8);
        return gained == 0 && earned == 0 && TryReadRaw(scenery + 0x2D0, &page, 4) && page >= 3;
    }

    /// <summary>The group "LevelUp!" page is up: scenery + 0x494 turns non-zero ~0.5 s after it appears (both runs: 29.7 s after my
    /// Next, 5.1 s in Haru's quick run).</summary>
    private static bool LevelUpShown(nint work)
    {
        nint scenery = Scenery(work);
        int flag = 0;
        return scenery != 0 && TryReadRaw(scenery + 0x494, &flag, 4) && flag != 0;
    }

    /// <summary>"Level up! Joker, Skull, Panther and Mona, level 12." — members whose level rose since the battle began.</summary>
    private static void SayLevels(Dictionary<int, int> before)
    {
        var up = new List<(string Name, int Level)>();
        foreach (var (id, was) in before.OrderBy(kv => kv.Key))           // party order: Joker first
            if (Party.LevelByExp(id) is { } now && now > was)
                up.Add((Party.BattleName(id) ?? ModWords.Fill("bat.res.member", "Member {s1}", ("s1", id)), now));
        if (up.Count == 0) return;
        var parts = up.GroupBy(u => u.Level).Select(g =>
        {
            var names = g.Select(u => u.Name).ToList();
            string who = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + names[^1];
            return $"{who}, {ScreenWords.Level} {g.Key}";
        });
        // queued behind the results line it always follows: said as a pressed-through page went, "Results." was cut by this 100 ms
        // later (the evening review, 2026-11-15; Haru's rule: the results are never cut)
        Speech.SayAsync(ModWords.Fill("bat.res.level_up", "Level up! {s1}.", ("s1", string.Join(". ", parts))), interrupt: false);
    }

    /// <summary>Joker's level-up card (STATUS_LEVELUP), or null until its numbers are there.</summary>
    private static string? CardLine(nint card)
    {
        byte level = 0, was = 0;
        int hp = 0, hpWas = 0, sp = 0, spWas = 0, next = 0;
        if (!TryReadRaw(card + 0x31, &level, 1) || !TryReadRaw(card + 0x32, &was, 1) || level is < 2 or > 99 || level <= was
            || !TryReadRaw(card + 0x5C, &hp, 4) || !TryReadRaw(card + 0x58, &hpWas, 4)
            || !TryReadRaw(card + 0x74, &sp, 4) || !TryReadRaw(card + 0x70, &spWas, 4)) return null;
        TryReadRaw(card + 0xFC, &next, 4);
        // his battle name: the real one until the codename scene, as the level-up line before it (Haru, 2026-10-26: "Joker"
        // on the first fights' card)
        string line = ModWords.Fill("bat.res.card", "{s1}: max {s2} {s3}, up from {s4}. Max {s5} {s6}, up from {s7}.", ("s1", Party.BattleName(1) ?? ModWords.Get("nav.fn.joker", "Joker")),
            ("s2", ScreenWords.Hp), ("s3", hp.ToString()), ("s4", hpWas.ToString()), ("s5", ScreenWords.Sp), ("s6", sp.ToString()), ("s7", spWas.ToString()));
        if (next is > 0 and < 10_000_000) line += $" {ScreenWords.NextLevel} {ModWords.Number(next)} {ScreenWords.Exp}.";
        return line;
    }
}
