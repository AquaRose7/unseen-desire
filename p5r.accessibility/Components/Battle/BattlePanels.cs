using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The ENEMY and PERSONA panels read with the IJKL cursor (Haru's brief, BATTLE_PLAN §5 answer 4; P4G's ProfileNav /
/// PersonaNav): when a panel opens its first row is read; I / K move between rows, J / L step through a row's items.
///   ENEMY panel (Analyze — LB / Q; task BTL_ENEMY_ANALYZE, BattleState.EnemyPanel): 1 name (as the game draws it), arcana,
///     level · 2 max HP and SP · 3 affinities — only DISCOVERED ones, the rest "unknown" (the panel draws "?") · 4 the skills
///     (each with its cost and description on J / L) and 5 the item drop, each only when the panel shows it (Makoto's Shadow
///     Calculus: BattleState.PanelHides). In a Challenge Battle the panel draws only the name and the affinities, so only those
///     are read. LB / RB (another enemy) reads the new one's first row with "N of M".
///   PERSONA panel (the status page over the skill list: Persona Stats X, Change Persona LB / RB): 1 name, arcana, level,
///     next level · 2 affinities · 3 stats · 4 skills (each with its cost and description on J / L) · 5 the next skill.
///   The TARGET (no panel open, one unit chosen — BattleText.Aimed): 1 name, HP, the mark of what is aimed (weak / technical)
///     · 2 down and ailments · 3 every state with its turns (BattleText.Rows). Silent until a key: the target line is said.
///   A DIALOGUE window (a Hold Up's talk, a teammate's line; while no target is chosen — the target comes first, Haru
///     2026-11-04): 1 the speaker · 2 the line (DialoguePanel).
/// The keys fire only in a battle (Hotkeys battle scope); outside one I / J / K / L stay the game's camera keys.
/// </summary>
internal unsafe class BattlePanels
{
    private static readonly PanelCursor Cursor = new();
    private const long RowsEveryMs = 500;     // a panel that stays up: its rows rebuilt twice a second
    private readonly Thread _thread;

    internal BattlePanels()
    {
        Hotkeys.Register("panel row up", Hotkeys.VkI, () => Say(Cursor.Move(-1, out bool e), e), battle: true);
        Hotkeys.Register("panel row down", Hotkeys.VkK, () => Say(Cursor.Move(+1, out bool e), e), battle: true);
        Hotkeys.Register("panel item left", Hotkeys.VkJ, () => Say(Cursor.Step(-1, out bool e), e), battle: true);
        Hotkeys.Register("panel item right", Hotkeys.VkL, () => Say(Cursor.Step(+1, out bool e), e), battle: true);
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattlePanels" };
        _thread.Start();
    }

    /// <param name="edge">Pressed past the panel's first / last row or item: the END OF LIST sound first (Haru, 2026-10-18).</param>
    private static void Say(string? line, bool edge = false)
    {
        if (line == null) return;
        if (edge) Audio.UiSounds.Edge?.Play();
        Speech.SayAsync(line);
    }

    private void Poll()
    {
        string targetKey = "";                                     // the target rows last built, and when
        long targetAt = 0;
        // the enemy panel's and the Persona page's rows: rebuilt when the panel changes, else twice a second — they were
        // built every 40 ms poll, each a message read per skill (full review, 2026-10-26)
        string enemyKey = "", personaKey = "";
        long enemyAt = 0, personaAt = 0;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                if (!BattleState.InBattle) { Cursor.Clear(); targetKey = ""; continue; }

                if (BattleState.EnemyPanel() is { } shown)
                {
                    targetKey = "";                                 // the target rows are built again when it closes
                    string key = $"enemy|{shown.Enemy.Participate}";
                    long now = Environment.TickCount64;
                    if (key == enemyKey && now - enemyAt < RowsEveryMs) continue;
                    (enemyKey, enemyAt) = (key, now);
                    var rows = EnemyRows(shown.Enemy);
                    // The first row straight away (Haru: no key hint or label first).
                    if (Cursor.Set(key, rows))
                    {
                        // what it looks like, last (Haru, 2026-11-05) — by the model the game draws for it, whatever its name
                        Speech.SayAsync(PersonaLooks.After($"{rows[0].Text} {ModWords.Of(shown.Index + 1, shown.Count)}.", PersonaDescriptions.Enemy(shown.Enemy.Id)));
                    }
                    continue;
                }
                enemyKey = "";

                nint status = PersonaStatusPage.Work;
                uint flags = 0;
                // the battle's skill menu — or the results' Persona level-up page (PersonaLevelUp: still inside the battle task)
                if (status != 0 && TryReadRaw(status, &flags, 4) && (flags & 2) != 0
                    && (BattleState.MenuMode() == BattleState.SkillMenu || PersonaLevelUp.Sequence != 0)
                    && TaskRegistry.FindNode("BTL_ENEMY_ANALYZE") == 0 && TaskRegistry.FindNode("BTL_PERSONA_STOCK_FULL") == 0)
                {
                    // The BACKGROUND view (Ctrl on the keyboard, LT on a pad): the Persona's lore, said as it opens and as one row —
                    // it was silent in a battle (Haru, 2026-11-04: "ctrl for the description at that time it doesn't read"); the
                    // camp and the Velvet Room read it already. Leaving it says the page's first row again.
                    if (PersonaStatusPage.Background() is { } bg)
                    {
                        string bkey = $"background|{bg.Key}";
                        if (bkey != personaKey)
                        {
                            (personaKey, personaAt) = (bkey, Environment.TickCount64);
                            targetKey = "";
                            Cursor.Set(bkey, new List<PanelCursor.Row> { new(bg.Line, new[] { bg.Line }) });
                            Speech.SayAsync(bg.Line);
                        }
                        continue;
                    }
                    var f = PersonaStatusPage.Fields(status);
                    string key = $"persona|{f?.Id}|{f?.Level}|{f?.Skills.Count}";
                    long now = Environment.TickCount64;
                    if (key == personaKey && now - personaAt < RowsEveryMs) continue;
                    if (PersonaRows(status, flags) is { } prows)
                    {
                        targetKey = "";
                        (personaKey, personaAt) = (key, now);
                        // on the level-up page PersonaLevelUp's line is the announcement: the rows wait for I J K L (the panel's own
                        // first row said "Zorro. Magician, level 13 …" before "Morgana's Zorro, level 13. Magic 10, up 1 …", 2026-10-20)
                        if (Cursor.Set(key, prows) && PersonaLevelUp.Sequence == 0)
                        {
                            Speech.SayAsync(PersonaLooks.After(prows[0].Text, PersonaDescriptions.OnPage(status, flags)));
                        }
                        continue;
                    }
                }
                personaKey = "";

                // The battle ITEM LIST (BattleText.ListItem, BattleItems'): 1 the item, how many, its place · 2 its description
                // (Haru, 2026-10-20: "two rows, one for the item and count, the other for the description").
                if (BattleText.ListItem is { } listed && BattleState.CommandPhase(BattleState.Gui(BattleState.Package)).Phase == BattleState.PhaseItemList)
                {
                    string key = $"item|{listed.Item}|{listed.Index}";
                    if (key != targetKey && ItemText.ItemName(listed.Item) is not { } _) { Cursor.Clear(); targetKey = ""; continue; }
                    if (key != targetKey && ItemText.ItemName(listed.Item) is { } itemName)
                    {
                        var head = new List<string> { itemName, ModWords.Fill("bat.pan.owned", "{s1} owned", ("s1", listed.Owned)), $"{ModWords.Of(listed.Index + 1, listed.Count)}" };
                        var rows = new List<PanelCursor.Row> { new($"{itemName} ×{listed.Owned}, {ModWords.Of(listed.Index + 1, listed.Count)}.", head) };
                        if (ItemText.ItemDescription(listed.Item) is { Length: > 0 } help)
                        {
                            string text = BattleText.Spoken(help);
                            rows.Add(new(text, new[] { text }));
                        }
                        Cursor.Set(key, rows);
                        targetKey = key;
                    }
                    continue;
                }

                // The battle SKILL LIST (BattleText.ListSkill, BattleSkills'): 1 the skill, its cost, the game's marks, its place · 2 its
                // description · 3 the Persona (Haru, 2026-11-09: "in the skill list … we want IJKL to work as well").
                if (BattleText.ListSkill is { } skill && BattleState.CommandPhase(BattleState.Gui(BattleState.Package)).Phase == BattleState.PhaseSkillList)
                {
                    string key = $"skill|{skill.Key}";
                    if (key != targetKey)
                    {
                        var rows = new List<PanelCursor.Row> { new($"{string.Join(", ", skill.Parts)}.", skill.Parts.ToArray()) };
                        if (skill.Help is { Length: > 0 } help) rows.Add(new(help, new[] { help }));
                        if (skill.Persona is { Length: > 0 } persona) rows.Add(new(ModWords.Fill("bat.pan.persona", "Persona: {s1}.", ("s1", persona)), new[] { persona }));
                        Cursor.Set(key, rows);
                        targetKey = key;
                    }
                    continue;
                }

                // THE RESULTS after a won battle (BattleResults.Rows; Haru, 2026-11-27): the money - what it gave and what you have -, the EXP,
                // the items. Before a dialogue: a teammate's victory line must not take the keys from them.
                if (!BattleState.ChallengeEnded(BattleState.Package) && BattleResults.Rows() is { } won)
                {
                    long at = Environment.TickCount64;
                    if (targetKey != "results" || at - targetAt >= RowsEveryMs)   // lang: mod text
                    {
                        Cursor.Set("results", won);
                        targetKey = "results";
                        targetAt = at;
                    }
                    continue;
                }

                // A Challenge Battle's RESULT page (ChallengeResult says it): its rows — the score and high score, the rewards.
                if (BattleState.ChallengeEnded(BattleState.Package))
                {
                    long at = Environment.TickCount64;
                    if (targetKey != "clgresult" || at - targetAt >= 500)   // lang: mod text
                    {
                        if (BattleText.ChallengeResultRows() is { Count: > 0 } result) Cursor.Set("clgresult", result);
                        else Cursor.Clear();                            // nothing readable yet: no stale rows
                        targetKey = "clgresult";
                        targetAt = at;
                    }
                    continue;
                }

                // The TARGET the member is pointing at (BattleText.Aimed, BattleCommand's): 1 name, HP and the game's mark for
                // what is aimed · 2 down and ailments · 3 buffs, debuffs, walls, Charge … with their turns (Haru, 2026-10-20).
                // Silent here — BattleCommand says the target; a new target or aim starts at row 1 again. It comes BEFORE a
                // dialogue: a teammate's bubble ("Looking cool, Joker!") over the command screen took the keys from the enemy
                // (Haru, 2026-11-04: "IJKL to read the enemy info not the dialog, so it's the priority").
                if (BattleText.Aimed is { } aim)
                {
                    // fresh rows for a new target at once, else four times a second (HP and states move during the turn)
                    string key = $"target|{aim.Participate}|{aim.Skill}|{aim.Gun}|{aim.Melee}|{aim.Baton}";
                    long now = Environment.TickCount64;
                    if ((key != targetKey || now - targetAt >= 250) && BattleState.UnitOf(aim.Participate) is { } target)
                    {
                        // the Baton Pass: the game's WEAK!! on a member with a skill for a known weakness - in the first row too, as the list
                        // line says it (Haru, 2026-11-25: "the weak mark ... doesn't appear in their buffer, we want to add it to the first row")
                        string? mark = aim.Baton
                            ? (!target.IsEnemy && target.StillToAct && BattleState.CanHitWeakness(BattleState.Package, target) ? "weak" : null)
                            : BattleText.Mark(target, aim.Skill, aim.Gun, aim.Melee);
                        Cursor.Set(key, BattleText.Rows(target, mark));
                        targetKey = key;
                        targetAt = now;
                    }
                    continue;
                }

                // A DIALOGUE window — a Hold Up's talk, a teammate's line (Haru, 2026-10-28: "make it work in battle as well"):
                // its speaker on I, its line on K, as outside battle (DialoguePanel); silent until a key. With no target chosen:
                // during the animations, the talk, an enemy's turn.
                if (DialogueReader.DialogueOnScreen && DialogueReader.Current is { } line)
                {
                    string key = $"dialogue|{line.Serial}";
                    if (key != targetKey)
                    {
                        var rows = DialoguePanel.Rows(line);
                        Cursor.Set(key, rows, DialoguePanel.TextRow(rows), quietEdges: true);
                        targetKey = key;
                    }
                    continue;
                }

                targetKey = "";
                Cursor.Clear();
            }
            catch (Exception ex)
            {
                LogError($"[BattlePanels] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }


    private static List<PanelCursor.Row> EnemyRows(BattleState.Unit enemy)
    {
        string name = BattleState.Name(enemy) ?? ModWords.Get("bat.pan.unknown", "Unknown");
        var rows = new List<PanelCursor.Row>();
        bool challenge = BattleState.IsChallenge;
        var rec = challenge ? null : BattleState.EnemyRecord(enemy.Id);
        // A boss's panel (BattleState.StatsHidden) draws its name and the affinities only — no arcana, level, HP, SP or item
        // drop (Kamoshida's, screenshot 2026-10-20): the rows mirror that.
        bool hidden = BattleState.StatsHidden(enemy);
        if (rec is { } r && !hidden)
        {
            string? arcana = ItemText.Name(0, r.Arcana);
            var first = new List<string>();
            if (arcana != null) first.Add(arcana);
            first.Add($"{ScreenWords.Level} {r.Level}");
            rows.Add(new($"{name}. {string.Join(", ", first)}.", first));
            var hpsp = new List<string> { ModWords.Fill("bat.pan.max", "max {s1} {s2}", ("s1", ScreenWords.Hp), ("s2", r.MaxHp)), ModWords.Fill("bat.pan.max", "max {s1} {s2}", ("s1", ScreenWords.Sp), ("s2", r.MaxSp)) };
            rows.Add(new($"{Capital(string.Join(", ", hpsp))}.", hpsp));      // "Max HP 148, max SP 81."
        }
        else rows.Add(new($"{name}.", new[] { name }));

        // Affinities: the ten the panel draws (Almighty is not drawn); an undiscovered one is "?" there.
        var items = new List<string>();
        var groups = new Dictionary<string, List<string>>();
        for (int e = 0; e < 10; e++)
        {
            string word = BattleState.EnemyAffinity(enemy, e) is { } f ? AffinityWords.Word(f) : AffinityWords.Unknown;
            items.Add(AffinityWords.Item(e, word));
            if (word != AffinityWords.Normal) (groups.TryGetValue(word, out var l) ? l : groups[word] = new()).Add(AffinityWords.Elements[e]);
        }
        rows.Add(new(AffinitySummary(groups), items));

        // The SKILLS and the ITEM DROP only as the panel shows them (BattleState.PanelHides — the game's own decision: Makoto's
        // Shadow Calculus shows both; without it the skills are hidden and the drop is shown only for some enemies).
        uint hides = BattleState.PanelHides() ?? (BattleState.PanelHidesSkills | BattleState.PanelHidesDrop);
        if (rec is { } k && !hidden && (hides & BattleState.PanelHidesSkills) == 0 && k.Skills.Count > 0)
        {
            var names = k.Skills.Select(s => ItemText.Name(ItemText.SectionSkill, s) ?? ModWords.Fill("bat.pan.skill", "Skill {s1}", ("s1", s))).ToList();
            var skillItems = new List<string>();
            for (int i = 0; i < k.Skills.Count; i++)
            {
                string item = names[i];
                if (PersonaSkillCursor.Cost(k.Skills[i]) is { } cost) item += $", {cost}";
                if (MessagePanel.ReadMessage(8, k.Skills[i]) is { } help) item += $". {BattleText.Spoken(help)}";
                skillItems.Add(item);
            }
            rows.Add(new(ModWords.Fill("bat.pan.skills", "Skills. {s1}.", ("s1", string.Join(", ", names))), skillItems));
        }
        // (without it the skills box is not drawn at all, and the drop box draws "???": 2026-10-24)
        if (rec is { } d && !hidden && (hides & BattleState.PanelHidesDrop) == 0)
        {
            var drops = d.Drops.Select(i => ItemText.ItemName(i) ?? ModWords.Fill("bat.pan.item", "item {s1}", ("s1", i.ToString("X4")))).ToList();
            rows.Add(new(drops.Count > 0 ? $"{ItemDrop}. {string.Join(", ", drops)}." : ModWords.Fill("bat.pan.none", "{s1}. None.", ("s1", ItemDrop)), drops));
        }
        else if (rec != null && !hidden) rows.Add(new($"{ItemDrop}. {ScreenWords.Get("battle.panel.unknown", "Unknown")}.", new[] { "unknown" }));
        if (PersonaDescriptions.Row(PersonaDescriptions.Enemy(enemy.Id)) is { } look) rows.Add(look);   // before the goals (Haru, 2026-11-05)
        if (BattleGoals.Row() is { } goals) rows.Add(goals);        // the fight's goals and time left, always last
        return rows;
    }

    /// <summary>The enemy panel's drop box title as drawn (BTL_BTN.SPD 83: BUTIN in French; RE §153).</summary>
    private static string ItemDrop => ScreenWords.Get("battle.panel.itemdrop", "Item drop");

    /// <summary>The Persona status page as IJKL rows — in a battle, and in the Velvet Room's previews and compendium
    /// (<see cref="FusionScreens"/>, Haru 2026-10-18: "like battle"). <paramref name="head"/> prefixes the name ("Result");
    /// <paramref name="extra"/> joins the first row (the Confidant bonus).</summary>
    internal static List<PanelCursor.Row>? PersonaRows(nint status, uint flags, string head = "", Func<uint, string?>? extra = null,
        string? afterLevel = null, bool look = true)
    {
        if (PersonaStatusPage.Fields(status) is not { } f) return null;
        bool unknown = PersonaStatusPage.Unregistered(flags);
        string name = unknown ? ModWords.Get("bat.pan.unregistered_persona", "Unregistered Persona") : ItemText.Name(ItemText.SectionPersona, f.Id) ?? ModWords.Fill("bat.pan.persona_id", "Persona {s1}", ("s1", f.Id.ToString()));
        if (head.Length > 0) name = $"{head}: {name}";
        var rows = new List<PanelCursor.Row>();

        var first = new List<string>();
        if (PersonaData.Arcana(f.Id) is { } arcana) first.Add(arcana);
        first.Add($"{ScreenWords.Level} {f.Level}");
        if (afterLevel != null) first.Add(afterLevel);        // a fusion Result: "3 skills to inherit" (Haru, 2026-10-21)
        var boost = PersonaStatusPage.StatBonus(status);      // the cyan bars: boosted stats
        var changes = PersonaStatusPage.SkillChanges(status); // a Fusion Alarm's skill change, on its result page
        first.AddRange(PersonaStatusPage.ChangeNotes(changes, f.Skills));
        if (!unknown && f.NextExp > 0) first.Add($"{ScreenWords.NextLevelLower} {ModWords.Number(f.NextExp)} {ScreenWords.Exp}");
        if (extra?.Invoke(f.NextExp) is { } more) first.Add(more);
        rows.Add(new($"{name}. {Capital(string.Join(", ", first))}.", first));

        if (PersonaStatusPage.Trait(status, flags) is { } trait) rows.Add(new(trait, new[] { trait }));

        if (PersonaStatusPage.Affinities(status) is { } aff)
        {
            var items = new List<string>();
            var groups = new Dictionary<string, List<string>>();
            for (int e = 0; e < 10; e++)
            {
                string word = AffinityWords.Word(aff[e]);
                items.Add(AffinityWords.Item(e, word));
                if (word != AffinityWords.Normal) (groups.TryGetValue(word, out var l) ? l : groups[word] = new()).Add(AffinityWords.Elements[e]);
            }
            rows.Add(new(AffinitySummary(groups), items));
        }

        string[] statNames = ScreenWords.StatNames;
        var stats = f.Stats.Select((v, i) => PersonaStatusPage.StatWord(statNames[i], v, boost?[i] ?? 0)).ToList();
        rows.Add(new(ModWords.Fill("bat.pan.stats", "Stats. {s1}.", ("s1", string.Join(", ", stats))), stats));

        var skillItems = new List<string>();
        int? maxHp = PersonaSkillCursor.OwnerMaxHp(status, out _);   // an HP cost as the number the page draws (rebuilt when it answers)
        foreach (int s in f.Skills)
        {
            string item = ItemText.Name(ItemText.SectionSkill, s) ?? ModWords.Fill("bat.pan.skill", "Skill {s1}", ("s1", s));
            if (PersonaStatusPage.ChangeMark(s, changes, f.Skills) is { } mark) item += $", {mark}";
            if (PersonaSkillCursor.Cost(s, maxHp) is { } cost) item += $", {cost}";
            if (MessagePanel.ReadMessage(8, s) is { } help) item += $". {BattleText.Spoken(help)}";
            skillItems.Add(item);
        }
        if (f.Accessory > 0 && ItemText.Name(ItemText.SectionSkill, f.Accessory) is { } acc)
            skillItems.Add(ModWords.Fill("bat.pan.accessory_skill", "Accessory skill: {s1}", ("s1", acc)));
        var skillNames = f.Skills.Select(s => ItemText.Name(ItemText.SectionSkill, s) is { } n
            ? PersonaStatusPage.ChangeMark(s, changes, f.Skills) is { } m ? $"{n} ({m})" : n : null).Where(n => n != null);
        rows.Add(new(ModWords.Fill("bat.pan.skills", "Skills. {s1}.", ("s1", string.Join(", ", skillNames))), skillItems));

        // The next skill with its cost and description, like the skills (Haru, 2026-10-20: "the next skill doesn't show the
        // description when stopping at it").
        if (!unknown && PersonaData.NextSkill(f.Id, f.Level, PersonaStatusPage.Member(status)) is { } ns)
        {
            string detail = PersonaSkillCursor.Cost(ns.Skill, maxHp) is { } nc ? $", {nc}" : "";
            if (MessagePanel.ReadMessage(8, ns.Skill) is { } nh) detail += $". {BattleText.Spoken(nh)}";
            string row = $"{ScreenWords.NextSkill} {ScreenWords.Level} {ns.Level}: {ns.Name}{detail}";
            rows.Add(new(row.EndsWith('.') ? row : row + ".", new[] { ModWords.Fill("bat.pan.at", "{s1}, at {s2} {s3}{s4}", ("s1", ns.Name), ("s2", ScreenWords.Level), ("s3", ns.Level), ("s4", detail)) }));
        }
        // what it looks like, last; J / L a sentence at a time (Haru, 2026-11-05)
        if (look && !unknown && PersonaDescriptions.Row(PersonaDescriptions.Persona(f.Id)) is { } lookRow) rows.Add(lookRow);
        return rows;
    }

    /// <summary>"Affinities. Weak to fire. Resistant to electric. Not known yet: wind and psychic." (AffinityWords: in sentences, a player's ask,
    /// 2026-11-24) — "Affinities. All normal." when none.</summary>
    private static string AffinitySummary(Dictionary<string, List<string>> groups)
    {
        if (groups.Count == 1 && groups.TryGetValue(AffinityWords.Unknown, out var all) && all.Count == 10) return ModWords.Get("bat.pan.affinities_all_unknown", "Affinities. All unknown.");
        return AffinityWords.Sentences(groups) is { } said ? ModWords.Fill("bat.pan.affinities", "Affinities. {s1}.", ("s1", said)) : ModWords.Get("bat.pan.affinities_all_normal", "Affinities. All normal.");
    }

    private static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
}
