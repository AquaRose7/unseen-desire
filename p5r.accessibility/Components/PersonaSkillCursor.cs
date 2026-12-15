using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The skill CURSOR of the Persona status page — Arrange (X on a pad / M on the keyboard) in the
/// camp's Persona Stats view and on a party member's Persona page, and the skill-card screen.
/// RE_FINDINGS §46. The page is task <c>shdPersonaStatusDraw</c>; its work is the status object,
/// whose selected skill the game reads with FUN_1415CBE40:
///
///   status + 0x128 short CURSOR: 0..7 a skill row (id at + 0x132 + row * 0xC, count u16 + 0x190)
///                  · 8 the NEXT skill (+ 0x196) · 9 the accessory skill box (+ 0x35E)
///                  · 10 the skill a card is teaching (+ 0x3950, while bit 0x200000 of + 0x00 is set)
///   the cursor is live while Arrange runs (task <c>skill_swap_seq</c>) or a card is being taught;
///   byte + 0x2D2C bit 2 set = no selection
///
/// Cost: SKILL.TBL's active-skill table at image + 0x2310C08 + id * 0x30 — u16 cost, the byte two
/// before it the kind (2 SP, 1 = % of HP; 0 = passive). Checked: Agi 4 SP, Cleave 6% HP, Lunge
/// 5% HP, Tarukaja / Sukukaja 8 SP, Dia 3 SP. Description: message-window slot 8, message = skill
/// id ("+15% EXP": "EXP gained in battle increased by 15%.").
/// </summary>
internal unsafe class PersonaSkillCursor
{
    private const int CostTable = 0x2310C08;     // Agi (10) at image + 0x2310DE8

    private readonly Thread _thread;

    /// <summary>True while this cursor offers its I J K L rows (the skill, then its description): the status page's own rows
    /// (<see cref="StatusPagePanel"/>) wait meanwhile.</summary>
    internal static volatile bool Active;
    private static readonly object PanelOwner = new();

    private static void EndPanel()
    {
        if (!Active) return;
        Active = false;
        MenuPanel.Clear(PanelOwner);
    }

    internal PersonaSkillCursor()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PersonaSkillCursor" };
        _thread.Start();
    }

    private void Poll()
    {
        (int cursor, int skill) spoken = (-1, -1);
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint status = TaskRegistry.WorkOf(TaskRegistry.FindNode("shdPersonaStatusDraw"));
                if (status == 0) { spoken = (-1, -1); EndPanel(); continue; }

                uint flags = 0;
                byte locked = 0;
                if (!TryReadRaw(status, &flags, 4) || !TryReadRaw(status + 0x2D2C, &locked, 1)) continue;
                bool card = (flags & 0x200000) != 0;
                bool arranging = TaskRegistry.FindNode("skill_swap_seq") != 0;
                bool browsing = (flags & 0x02000000) != 0;   // X Skills on a fusion preview (§51c)
                // On the Persona-stock-full details page only X Skills counts: opening that page spoke
                // "Zio, 1 of 2 … Dia, 2 of 2" by itself (2026-09-27, which gate opened is logged below).
                if (!browsing && TaskRegistry.FindNode("BTL_PERSONA_STOCK_FULL") != 0) { spoken = (-1, -1); EndPanel(); continue; }
                if ((!card && !arranging && !browsing) || (locked & 4) != 0) { spoken = (-1, -1); EndPanel(); continue; }

                short cursor = 0;
                ushort count = 0;
                if (!TryReadRaw(status + 0x128, &cursor, 2) || !TryReadRaw(status + 0x190, &count, 2) || count > 8) continue;
                int offset = cursor switch
                {
                    10 when card => 0x3950,
                    8 => 0x196,
                    9 => 0x35E,
                    >= 0 and < 8 when cursor < count => 0x132 + cursor * 0xC,
                    _ => -1,
                };
                // a position without a skill (an empty slot) withdraws the last skill's rows (review, 2026-10-21)
                if (offset < 0) { spoken = (-1, -1); EndPanel(); continue; }
                ushort skill = 0;
                if (!TryReadRaw(status + offset, &skill, 2)) continue;
                if (skill == 0 || skill > 1100) { spoken = (-1, -1); EndPanel(); continue; }
                if (spoken == (cursor, skill)) continue;
                // an HP cost waits a moment for the owner's max HP, so it is said as the number the page draws
                int? maxHp = OwnerMaxHp(status, out bool waiting);
                if (maxHp == null && waiting && CostsHp(skill)) continue;
                spoken = (cursor, skill);

                string? name = ItemText.Name(ItemText.SectionSkill, skill);
                if (name is null) { EndPanel(); continue; }
                string label = cursor switch
                {
                    8 => ModWords.Fill("ps.next_skill", "Next skill: {s1}", ("s1", name)),
                    9 => ModWords.Fill("bat.pan.accessory_skill", "Accessory skill: {s1}", ("s1", name)),
                    10 => ModWords.Fill("ps.new_skill", "New skill: {s1}", ("s1", name)),
                    _ => $"{name}, {ModWords.Of(cursor + 1, count)}",
                };
                // a Fusion Alarm's skill change on the result page: "Evil Touch, 2 of 8, will change" (drawn red)
                string? mark = null;
                if (cursor is >= 0 and < 8 && PersonaStatusPage.SkillChanges(status) is { Count: > 0 } changes
                    && PersonaStatusPage.Fields(status) is { } page)
                    mark = PersonaStatusPage.ChangeMark(skill, changes, page.Skills);
                if (mark != null) label += $", {mark}";
                string? cost = Cost(skill, maxHp);
                if (cost != null) label += $", {cost}";
                string? help = MessagePanel.ReadMessage(8, skill);
                Speech.SayAsync(help is null ? $"{label}." : $"{label}. {help}");

                // I J K L (Haru, 2026-10-21): the skill and its cost, then its description — no headings, to read faster
                var head = new List<string> { name };
                if (mark != null) head.Add(mark);
                if (cost != null) head.Add(cost);
                var rows = new List<Battle.PanelCursor.Row> { new($"{string.Join(", ", head)}.", head) };
                if (help != null) rows.Add(new(help, new List<string> { help }));
                MenuPanel.Set(PanelOwner, $"skill|{cursor}|{skill}", rows);
                Active = true;
            }
            catch (Exception ex)
            {
                LogError($"[SkillCursor] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static readonly object HpLock = new();
    private static (nint Status, int Member) _hpPage;
    private static long _hpFirstAt, _hpAskedAt, _hpSeenAt;
    private static int _hpAsks;
    private const long MaxHpWaitMs = 400;   // then "% HP": the game's scripts may not take the call
    private const long PageGapMs = 1000, ReaskMs = 1000;
    private const int MaxAsks = 3;

    /// <summary>The max HP of the status page's owner (Ryuji's on his level-up page, Joker's for his Personas), as the game
    /// computes it (<see cref="PartyMaxHp"/>); null until it answers. <paramref name="waiting"/>: the answer may still come (Haru,
    /// 2026-11-04: Ryuji's new Rampage was read "13% HP", the page draws the number). Asked again when not called for over a second —
    /// the page's work keeps its address, and a page opened again after a level-up or a Persona swap said the old number (review,
    /// 2026-11-04) — and, while no answer has come (a job dropped while the scripts were not ready), once a second, three asks a page.</summary>
    internal static int? OwnerMaxHp(nint status, out bool waiting)
    {
        int member = PersonaStatusPage.Member(status);
        long now = Environment.TickCount64, firstAt;
        int? hp;
        lock (HpLock)
        {
            if (_hpPage != (status, member) || now - _hpSeenAt > PageGapMs)
            {
                (_hpPage, _hpFirstAt, _hpAskedAt, _hpAsks) = ((status, member), now, now, 1);
                PartyMaxHp.Ask(member);
            }
            _hpSeenAt = now;
            firstAt = _hpFirstAt;
            hp = PartyMaxHp.Since(member, firstAt);
            if (hp == null && _hpAsks < MaxAsks && now - _hpAskedAt >= ReaskMs)
            {
                (_hpAskedAt, _hpAsks) = (now, _hpAsks + 1);
                PartyMaxHp.Ask(member);
            }
        }
        waiting = hp == null && now - firstAt < MaxHpWaitMs;
        return hp;
    }

    private static bool CostsHp(int skill)
    {
        byte kind = 0;
        return skill < 800 && TryReadRaw(BaseAddress + CostTable + skill * 0x30 - 2, &kind, 1) && kind == 1;
    }

    /// <summary>"4 SP" / "6% HP", or null for a passive skill. With the user's <paramref name="maxHp"/> an HP cost is the number the
    /// game draws ("14 HP": the fusion's skill select, Haru 2026-10-28: "it read as % not the cost that apear on screen like 14"),
    /// rounded up as the battle's skill list (Snap 9 % of 171 = "16 HP", checked on screen 2026-10-20).</summary>
    internal static string? Cost(int skill, int? maxHp = null)
    {
        // The active-skill table holds ids 0..799; passives (Resist Sleep 924, "+15% EXP" 879)
        // lie past its end and cost nothing.
        byte* e = stackalloc byte[4];
        if (skill >= 800 || !TryReadRaw(BaseAddress + CostTable + skill * 0x30 - 2, e, 4)) return null;
        ushort cost = *(ushort*)(e + 2);
        return e[0] switch
        {
            2 when cost > 0 => $"{cost} {ScreenWords.Sp}",
            1 when cost > 0 && maxHp is > 0 => $"{(int)Math.Ceiling(maxHp.Value * cost / 100.0)} {ScreenWords.Hp}",
            1 when cost > 0 => $"{cost}% {ScreenWords.Hp}",
            _ => null,
        };
    }
}
