using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// A boss's SPECIAL ORDER (the game's tutorial: "In certain battles, you will be able to carry out special orders … choose the
/// party member you feel has the best chance of success"): "We need to steal Kamoshida's Treasure. Should I send someone to do
/// it...?" on the confirm and back keys, then the party panels to choose who goes (Haru: "in most of the bosses battles you need
/// to choose a member to do something to the boss"). The screen is <c>guiOrder@btl</c> (vtable 0x14198BC68, kind 4; built by
/// FUN_140ADD0A0, which loads battle/message/%04x/datCharaOrder.bmd — the members' lines), on the battle Gui's lists only while it
/// is up (Kamoshida's fight, 2026-10-20):
///   + 0x38 the MEMBERS (node + 0 next, + 0x28 Participate) · + 0x48 how many
///   + 0x50 the STEP: 6 a member's opening line ("Let's take that crown from him!") · 2 the QUESTION (Yes / No — no cursor; the
///          back key cancels the whole order) · 3 the MEMBER LIST · 4 the chosen member's answer
///   + 0x78 the member CURSOR (Morgana 0, Ryuji 1, Ann 2, as drawn; it opens on the member who spoke the opening line).
/// The lines are messages — the dialogue reader says them (in voice mode the voiced ones play). Said here: the question's keys
/// ("Space: yes. C: no."), and each member the cursor lands on: "Mona, level 11, HP 135 of 144, SP 81 of 84, 1 of 3." — the
/// panel draws the level, HP and SP; the name is the codename, as everywhere in battle.
/// </summary>
internal unsafe class SpecialOrder
{
    private const long GuiOrderVtable = 0x14198BC68, GuiCooperateVtable = 0x14198BA88;
    private const int StepQuestion = 2, StepMembers = 3;
    private const long KeysAfterMs = 400;                       // the question's line comes first (the dialogue reader's)
    private readonly Thread _thread;

    internal SpecialOrder()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.SpecialOrder" };
        _thread.Start();
    }

    private void Poll()
    {
        nint shown = 0;
        int lastStep = -1, lastCursor = -1;
        long questionAt = 0;
        bool keysSaid = false, logged = false;
        long coopAt = 0;             // the follow-up offer's Yes / No came up (0 = not up)
        bool coopSaid = false;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                // A backup member's FOLLOW-UP offer after a knock-down ("Yusuke: Allow me to follow up on that!" with Yes / No —
                // Hifumi's Confidant, 2026-10-24): guiCooperate@btl (vtable 0x14198BA88, update FUN_140ABE6A0), + 0x34 its state —
                // 1 loading the line, 2 the Yes / No (confirm = yes, back = no), 0 answered. The line is the dialogue reader's.
                nint coop = package != 0 ? BattleState.GuiElement(BattleState.Gui(package), GuiCooperateVtable) : 0;
                int coopState = 0;
                if (coop != 0 && TryReadRaw(coop + 0x34, &coopState, 4) && coopState == 2)
                {
                    long now = Environment.TickCount64;
                    if (coopAt == 0) coopAt = now;
                    if (!coopSaid && now - coopAt >= KeysAfterMs)
                    {
                        coopSaid = true;
                        Speech.SayEventAsync(YesNo());
                    }
                }
                else { coopAt = 0; coopSaid = false; }

                nint el = package != 0 ? BattleState.GuiElement(BattleState.Gui(package), GuiOrderVtable) : 0;
                if (el == 0) { shown = 0; lastStep = lastCursor = -1; continue; }
                int step = 0, cursor = 0, count = 0;
                if (!TryReadRaw(el + 0x50, &step, 4) || !TryReadRaw(el + 0x78, &cursor, 4) || !TryReadRaw(el + 0x48, &count, 4)) continue;
                if (el != shown) { shown = el; lastStep = lastCursor = -1; logged = false; }

                if (step == StepQuestion)
                {
                    long now = Environment.TickCount64;
                    if (lastStep != StepQuestion) { questionAt = now; keysSaid = false; }
                    if (!keysSaid && now - questionAt >= KeysAfterMs)
                    {
                        keysSaid = true;
                        Speech.SayEventAsync(YesNo());
                    }
                }
                else if (step == StepMembers && (lastStep != StepMembers || cursor != lastCursor))
                {
                    if (Member(el, cursor, count) is not { } line)
                    {
                        if (!logged) { logged = true; Log($"[SpecialOrder] member {cursor} of {count} unreadable"); }
                        continue;                                           // the same member again next poll
                    }
                    Speech.SayAsync(line);
                }
                lastStep = step;
                lastCursor = cursor;
            }
            catch (Exception ex)
            {
                LogError($"[SpecialOrder] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"Space: yes. C: no." — the player's keys for confirm and back.</summary>
    private static string YesNo()
    {
        string yes = KeyBindings.Keys(KeyBindings.Confirm) ?? "Confirm", no = KeyBindings.Keys(KeyBindings.Cancel) ?? "Back";
        return ModWords.Fill("bat.yes_no", "{s1}: yes. {s2}: no.", ("s1", yes), ("s2", no));
    }

    /// <summary>"Mona, level 11, HP 135 of 144, SP 81 of 84, 1 of 3." — the member at <paramref name="cursor"/>, or null.</summary>
    private static string? Member(nint el, int cursor, int count)
    {
        if (count is < 1 or > 8 || (uint)cursor >= (uint)count) return null;
        nint node = 0, part = 0;
        if (!TryReadRaw(el + 0x38, &node, 8)) return null;
        for (int i = 0; i < cursor && node >= 0x10000; i++)
            if (!TryReadRaw(node, &node, 8)) return null;
        if (node < 0x10000 || !TryReadRaw(node + 0x28, &part, 8) || BattleState.UnitOf(part) is not { IsEnemy: false } u) return null;
        var parts = BattleText.Head(u);
        if (Party.Stats(u.Id) is { } stats) parts.Insert(1, $"{ScreenWords.Level} {stats.Level}");
        return $"{string.Join(", ", parts)}, {ModWords.Of(cursor + 1, count)}.";
    }
}
