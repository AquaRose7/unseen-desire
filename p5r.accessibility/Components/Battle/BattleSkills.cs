using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle SKILL LIST (BATTLE_PLAN §7b): opening "Cait Sith. Cleave, 11 HP, 2 of 3. Light Phys damage to one
/// foe."; moving "Agi, 4 SP, weak, 1 of 3. Light Fire damage to one foe." The list element = MouseWork slot 0x40
/// of the `battle` node; its rows = the acting member's Persona's active skills (BattleState.PersonaSlot). "weak"
/// = the game's WEAK!!: any living enemy with that element discovered and weak; else "technical" = its TECHNICAL!
/// (BattleState.KnownTechnical). "not enough SP / HP" = the greyed
/// row. HP costs as drawn: ceil(max HP × % / 100). When the rows cannot be matched (accessory-granted skills),
/// the list stays silent and one log line says so. LB / RB = Change Persona: the shared status page, read whole.
/// </summary>
internal unsafe class BattleSkills
{
    private readonly Thread _thread;

    internal BattleSkills()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleSkills" };
        _thread.Start();
    }

    private void Poll()
    {
        string spoken = "";
        int spokenPersona = -1;
        string mismatchLogged = "";
        nint listOwner = 0, listElement = 0;                        // whose list the element in slot 0x40 is
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package == 0) { spoken = ""; spokenPersona = -1; listOwner = listElement = 0; BattleText.ListSkill = null; continue; }
                // The skill list is OPEN in command step 3 (BattleState.CommandPhase). Its target step (4 from 3) and the status
                // page over it (17) keep it but are not its rows: silent there, and the row is read again on coming back. Any
                // other step closes it — menu mode 5 lingers through an action, and after a 1 More it once read the old row
                // again on the command screen. Slot 0x40 also holds the item list and the Order menu: the step tells them apart.
                var (phase, from) = BattleState.CommandPhase(BattleState.Gui(package));
                if (BattleState.MenuMode() != BattleState.SkillMenu
                    || phase is not (BattleState.PhaseSkillList or BattleState.PhaseTarget or BattleState.PhaseStatusPage)
                    || (phase == BattleState.PhaseTarget && from != BattleState.PhaseSkillList))
                { spoken = ""; spokenPersona = -1; BattleText.ListSkill = null; continue; }
                if (phase != BattleState.PhaseSkillList) { spoken = "away"; continue; }

                // The status page over the list: Persona Stats (X) or Change Persona (LB / RB) — the game's state does not
                // tell them apart, so the page is read as itself. ⚠ Never on the ENEMY panel (BTL_ENEMY_ANALYZE): that page
                // holds the enemy's own Persona, and reading it spoke "Mandrake" for a Gallows-Flower the game names by its
                // Shadow name — a spoiler (Haru's play, 2026-09-27). The enemy panel gets its own reader.
                // The page itself is BattlePanels' (the IJKL Persona panel); the list under it is not read, and coming
                // back to the list reads its row again.
                nint status = PersonaStatusPage.Work;
                uint rawFlags = 0;
                if (status != 0 && TryReadRaw(status, &rawFlags, 4) && (rawFlags & 2) != 0) { spoken = "page"; continue; }

                nint node = TaskRegistry.FindNode("battle");
                // A new member's turn can begin with the LAST member's list still in the slot (and the menu mode still 5):
                // a list element is only trusted for the member who had it when it appeared.
                nint mouse = 0, element = 0;
                if (node == 0 || !TryReadRaw(node + 0x50, &mouse, 8) || !TryReadRaw(mouse + 0x40, &element, 8)) continue;
                if (BattleState.Actor(BattleState.Gui(package)) is { } who && who.Participate != listOwner)
                {
                    if (element == listElement) continue;           // the previous member's list — not this member's yet
                    listOwner = who.Participate;
                }
                listElement = element;
                if (VelvetData.MouseList(node, 0x40) is not { } list || BattleState.Actor(BattleState.Gui(package)) is not { } member
                    || BattleState.PersonaSlot(member) is not { } persona)
                { spoken = ""; spokenPersona = -1; continue; }

                if (persona.Skills.Count != list.Count)
                {
                    string m = $"{persona.PersonaId}|{persona.Skills.Count}|{list.Count}";
                    if (m != mismatchLogged)
                    {
                        mismatchLogged = m;
                        Log($"[BattleSkills] rows do not match: Persona {persona.PersonaId} has {persona.Skills.Count} battle skills, the list {list.Count} — silent");
                    }
                    continue;
                }
                int skill = persona.Skills[list.Cursor];
                string key = $"{member.Participate}|{persona.PersonaId}|{list.Cursor}";
                if (key == spoken) continue;

                var (parts, help) = Row(package, member, skill, list.Cursor, list.Count);
                string line = $"{string.Join(", ", parts)}." + (help != null ? " " + help : "");
                string? personaName = ItemText.Name(ItemText.SectionPersona, persona.PersonaId);
                if (persona.PersonaId != spokenPersona && personaName is { } pname)
                    line = $"{pname}. {line}";
                // the row's IJKL (BattlePanels): its words, its description, the Persona
                BattleText.ListSkill = new BattleText.ShownSkill(key, parts, help, personaName);
                spoken = key;
                spokenPersona = persona.PersonaId;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[BattleSkills] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The row's words ("Agi", "4 SP", "weak", "1 of 3") and its description.</summary>
    private static (List<string> Parts, string? Help) Row(nint package, BattleState.Unit member, int skill, int cursor, int count)
    {
        var parts = new List<string> { ItemText.Name(ItemText.SectionSkill, skill) ?? ModWords.Fill("bat.sk.skill", "Skill {s1}", ("s1", skill)) };
        // A level-3 Baton Pass makes every skill free: the list draws 0 SP / 0 HP.
        bool free = BattleText.BatonOf(member.Participate) == 3;
        if (BattleState.SkillCost(skill) is { } cost)
        {
            if (free) parts.Add(cost.Hp ? $"0 {ScreenWords.Hp}" : $"0 {ScreenWords.Sp}");
            else if (!cost.Hp)
            {
                parts.Add($"{cost.Amount} {ScreenWords.Sp}");
                if (member.Sp < cost.Amount) parts.Add(ModWords.Fill("bat.sk.not_enough", "not enough {s1}", ("s1", ScreenWords.Sp)));
            }
            else if (BattleState.Gauge(member.Dat) is { } g)
            {
                int hp = (int)Math.Ceiling(g.MaxHp * cost.Amount / 100.0);
                parts.Add($"{hp} {ScreenWords.Hp}");
                if (member.Hp <= hp) parts.Add(ModWords.Fill("bat.sk.not_enough", "not enough {s1}", ("s1", ScreenWords.Hp)));
            }
            else parts.Add(ModWords.Fill("bat.sk.percent", "{s1} percent {s2}", ("s1", cost.Amount), ("s2", ScreenWords.Hp)));
        }
        // The row's mark as the game draws it: WEAK!! on a living enemy's discovered weakness, else TECHNICAL! on one whose
        // ailment the skill exploits (Skull's Zio, Lunge and Headbutt on a sleeping Gallows-Flower, 2026-10-20 — not read before).
        var foes = BattleState.Foes(package);
        int element = BattleState.Element(skill);
        if (element is >= 0 and <= 10 && foes.Any(e => BattleState.KnownWeak(e, element)))
            parts.Add(BattleText.Drawn("weak"));
        else if (foes.Any(e => BattleState.KnownTechnical(e, skill)))
            parts.Add(BattleText.Drawn("technical"));
        parts.Add($"{ModWords.Of(cursor + 1, count)}");
        return (parts, MessagePanel.ReadMessage(8, skill) is { } help ? BattleText.Spoken(help) : null);
    }
}
