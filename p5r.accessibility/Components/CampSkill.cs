using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → SKILL (command 0): "Whose skill do you want to use?" → "Which skill do you want to
/// use?" → "Who will you use the skill on?". Handler FUN_140CC0A20; block = CAMP_MAIN work +
/// 0x6C0 (RE_FINDINGS §43e). The camp's list state (work + 0x04) says which step is up:
///
///   4  member     cursor block+0x26 → party id at block+0x248[cursor], count block+0x25C
///   6  skill      cursor block+0x28 + scroll block+0x2A (8 rows); rows at block+0x260, 0xC each:
///                 u16 0xFFFF · u16 SKILL id · u32 · u32 SP cost; count block+0x6E0
///   8  target     cursor block+0x2C → party id at block+0x248[cursor]
///   10 target     all allies (Media) — nothing to choose
///
/// Skill names: NAME.TBL section 1; descriptions: message-window slot 8 message = skill id
/// ("skill_12C" = Dia). Both the game's own; checked live (Morgana: Media 7 SP, Dia 3 SP).
/// </summary>
internal unsafe class CampSkill
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandSkill = 0;
    private const int MemberInput = 4, SkillInput = 6, TargetInput = 8, AllTargets = 10;
    private const int Block = 0x6C0, SkillHelpSlot = 8;

    /// <summary>The screen's look (screenshot 2026-10-19, `database\screenshots\1554_camp_skill.png`).</summary>
    private const string Look =
        "Joker swings in as a huge black-and-white figure, unmasked and grinning down, across black, grey and red diagonals; " +
        "the party slides in at the top left, the leader first, each with face, level, HP and SP; the chosen member's skills " +
        "and their cost sit at the top right, and ransom-note letters spell COMMAND at the bottom.";

    private readonly Thread _thread;

    internal CampSkill()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampSkill" };
        _thread.Start();
    }

    private string _panelKey = "";

    /// <summary>THE I J K L ROWS (Haru, 2026-12-06: "in the camp menu > skills, the party member doesn't have cursor, and check the skill when you
    /// select a party member after it"), one set per step, as the Item screen's: the MEMBER (name and place · level, HP, SP · their skills), the
    /// SKILL (name, cost, place · its description · the user's SP), the TARGET (name and place · level, HP, SP · the skill). Built when the
    /// cursor moves (the key), withdrawn (null) when the step or the screen goes.</summary>
    private void Panel(string? key, Func<List<Battle.PanelCursor.Row>>? build = null)
    {
        if (key is null)
        {
            if (_panelKey.Length > 0) { MenuPanel.Clear(this); _panelKey = ""; }
            return;
        }
        if (key == _panelKey || build is null) return;
        _panelKey = key;   // first: a build that throws is not retried every poll (review 30)
        MenuPanel.Set(this, key, build());
    }

    /// <summary>"Morgana, level 12, HP 50 of 60, SP 30 of 40" as two rows: the name with its place, then the rest, each part a J / L step.</summary>
    private static void MemberRows(List<Battle.PanelCursor.Row> rows, string who, string place)
    {
        var parts = who.Split(", ");
        rows.Add(new($"{parts[0]}, {place}.", new[] { parts[0], place }));
        if (parts.Length > 1) rows.Add(new(string.Join(", ", parts.Skip(1)) + ".", parts.Skip(1).ToArray()));
    }

    /// <summary>The rows of the step up now, or null (no rows): built only when the cursor's key changes.</summary>
    private void UpdatePanel(nint block, int step)
    {
        short c = 0, s = 0, count = 0, id = 0;
        switch (step)
        {
            case MemberInput:
                if (!TryReadRaw(block + 0x26, &c, 2) || !TryReadRaw(block + 0x25C, &count, 2) || count <= 0 || count > 12 || (uint)c >= (uint)count
                    || !TryReadRaw(block + 0x248 + c * 2, &id, 2)) { Panel(null); return; }
                short mc = c, mcount = count, mid = id;
                Panel($"camp.skill.member.{mc}.{mid}.{Party.Stats(mid)}", () =>
                {
                    var rows = new List<Battle.PanelCursor.Row>();
                    if (Party.Describe(mid) is { } who) MemberRows(rows, who, $"{ModWords.Of(mc + 1, mcount)}");
                    var skills = Skills(block);
                    rows.Add(skills.Count > 0 ? new(string.Join(", ", skills) + ".", skills.ToArray()) : new(ModWords.Get("camp.sk.none", "No skills to use here."), new[] { ModWords.Get("camp.sk.none", "No skills to use here.").TrimEnd('.') }));
                    return rows;
                });
                return;
            case SkillInput:
                if (!TryReadRaw(block + 0x28, &c, 2) || !TryReadRaw(block + 0x2A, &s, 2) || !TryReadRaw(block + 0x6E0, &count, 2)
                    || count <= 0 || count > 64 || (uint)(c + s) >= (uint)count) { Panel(null); return; }
                int index = c + s, scount = count;
                Panel($"camp.skill.skill.{index}.{User(block)}", () =>
                {
                    var rows = new List<Battle.PanelCursor.Row>();
                    if (Row(block, index) is not { } row) return rows;
                    string place = $"{ModWords.Of(index + 1, scount)}", cost = $"{row.Cost} {ScreenWords.Sp}";
                    rows.Add(new($"{row.Name}, {cost}, {place}.", new[] { row.Name, cost, place }));
                    if (MessagePanel.ReadMessage(SkillHelpSlot, row.Id) is { Length: > 0 } help) rows.Add(new(help, PersonaLooks.Sentences(help).ToArray()));
                    if (User(block) is { } user) rows.Add(new($"{user}.", new[] { user }));
                    return rows;
                });
                return;
            case TargetInput:
                if (!TryReadRaw(block + 0x2C, &c, 2) || !TryReadRaw(block + 0x25C, &count, 2) || count <= 0 || count > 12 || (uint)c >= (uint)count
                    || !TryReadRaw(block + 0x248 + c * 2, &id, 2)) { Panel(null); return; }
                short tc = c, tcount = count, tid = id;
                Panel($"camp.skill.target.{tc}.{tid}.{Party.Stats(tid)}", () =>
                {
                    var rows = new List<Battle.PanelCursor.Row>();
                    if (Party.Describe(tid) is { } who) MemberRows(rows, who, $"{ModWords.Of(tc + 1, tcount)}");
                    if (ChosenSkill(block) is { } skill) rows.Add(new(ModWords.Fill("camp.sk.using", "Using {s1}.", ("s1", skill)), new[] { ModWords.Fill("camp.sk.using", "Using {s1}.", ("s1", skill)).TrimEnd('.') }));
                    return rows;
                });
                return;
            case AllTargets:
                return;   // nothing to choose: the skill's rows stay
            default:
                Panel(null);
                return;
        }
    }

    /// <summary>The chosen member's skills with their costs: "Media 7 SP".</summary>
    private static List<string> Skills(nint block)
    {
        var list = new List<string>();
        short count = 0;
        if (!TryReadRaw(block + 0x6E0, &count, 2) || count <= 0) return list;
        for (int i = 0; i < count && i < 16; i++)
            if (Row(block, i) is { } r) list.Add($"{r.Name} {r.Cost} {ScreenWords.Sp}");
        return list;
    }

    /// <summary>Who uses the skill, with their SP: "Morgana, SP 30 of 40" (the member chosen at the first step).</summary>
    private static string? User(nint block)
    {
        short c = 0, count = 0, id = 0;
        if (!TryReadRaw(block + 0x26, &c, 2) || !TryReadRaw(block + 0x25C, &count, 2) || count <= 0 || count > 12 || (uint)c >= (uint)count
            || !TryReadRaw(block + 0x248 + c * 2, &id, 2) || Party.Name(id) is not { } name || Party.Stats(id) is not { } st) return null;
        return $"{name}, {ScreenWords.Sp} {st.Sp}{PartyMaxHp.OfSp(id, st.Sp)}";
    }

    /// <summary>The skill chosen at the second step, by name.</summary>
    private static string? ChosenSkill(nint block)
    {
        short c = 0, s = 0, count = 0;
        if (!TryReadRaw(block + 0x28, &c, 2) || !TryReadRaw(block + 0x2A, &s, 2) || !TryReadRaw(block + 0x6E0, &count, 2)
            || count <= 0 || count > 64 || (uint)(c + s) >= (uint)count) return null;
        return Row(block, c + s)?.Name;
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        (int step, int index) spoken = (-1, -1);
        bool entering = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x10)
                    || *(int*)w != StateCommand || *(short*)(w + 0x0A) != CommandSkill)
                {
                    spoken = (-1, -1);
                    entering = true;
                    Panel(null);   // the Skill screen gone: its rows go
                    continue;
                }

                int step = *(int*)(w + 0x04);
                nint block = work + Block;
                UpdatePanel(block, step);
                string? line = step switch
                {
                    MemberInput => Member(block, spoken, out int i) is { } s ? Mark(ref spoken, step, i, s) : null,
                    SkillInput => Skill(block, spoken, out int i) is { } s ? Mark(ref spoken, step, i, s) : null,
                    TargetInput => Target(block, spoken, out int i) is { } s ? Mark(ref spoken, step, i, s) : null,
                    AllTargets => spoken.step != AllTargets ? Mark(ref spoken, step, 0, ModWords.Fill("camp.sk.who", "Who will you use the skill on? {s1}", ("s1", ModWords.Get("bat.all_allies", "All allies.")))) : null,
                    _ => null,
                };
                if (step is not (MemberInput or SkillInput or TargetInput or AllTargets)) spoken = (-1, -1);
                if (line is null) continue;

                if (entering)
                {
                    entering = false;
                    // the screen's look, as every camp screen has (Haru, 2026-10-19: the camp's first item had none;
                    // authored from a screenshot)
                    line = KeyHelp.WithKeys(Looks.After($"{ScreenWords.Get("camp.name.0", "Skill")}. {line}", "camp.skill", Look), "camp.skill");
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Skill] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string Mark(ref (int step, int index) spoken, int step, int index, string line)
    {
        spoken = (step, index);
        return line;
    }

    private static string? Member(nint block, (int step, int index) spoken, out int cursor)
    {
        short c = 0, count = 0, id = 0;
        cursor = -1;
        if (!TryReadRaw(block + 0x26, &c, 2) || !TryReadRaw(block + 0x25C, &count, 2)) return null;
        cursor = c;
        if (spoken == (MemberInput, c) || count <= 0 || count > 12 || (uint)c >= (uint)count) return null;
        if (!TryReadRaw(block + 0x248 + c * 2, &id, 2)) return null;
        string? who = Party.Describe(id);
        if (who is null) return null;

        // The skills this member can use here are drawn beside the list as a preview.
        string skills = SkillSummary(block);
        string line = $"{who}, {ModWords.Of(c + 1, count)}. {skills}";
        return spoken.step != MemberInput ? $"{ScreenWords.Get("camp.q.skillwho", "Whose skill do you want to use?")} {line}" : line;
    }

    private static string SkillSummary(nint block)
    {
        short count = 0;
        if (!TryReadRaw(block + 0x6E0, &count, 2) || count <= 0) return ModWords.Get("camp.sk.none", "No skills to use here.");
        var parts = new List<string>();
        for (int i = 0; i < count && i < 16; i++)
            if (Row(block, i) is { } r) parts.Add($"{r.Name} {r.Cost} {ScreenWords.Sp}");
        return parts.Count > 0 ? string.Join(", ", parts) + "." : "";
    }

    private static (string Name, int Cost, int Id)? Row(nint block, int index)
    {
        byte* r = stackalloc byte[0x0C];
        if (!TryReadRaw(block + 0x260 + index * 0x0C, r, 0x0C)) return null;
        int id = *(ushort*)(r + 2);
        string? name = ItemText.Name(ItemText.SectionSkill, id);
        return name is null ? null : (name, *(int*)(r + 8), id);
    }

    private static string? Skill(nint block, (int step, int index) spoken, out int index)
    {
        short c = 0, s = 0, count = 0;
        index = -1;
        if (!TryReadRaw(block + 0x28, &c, 2) || !TryReadRaw(block + 0x2A, &s, 2) || !TryReadRaw(block + 0x6E0, &count, 2)) return null;
        index = c + s;
        if (spoken == (SkillInput, index) || count <= 0 || count > 64 || (uint)index >= (uint)count) return null;
        if (Row(block, index) is not { } row) return null;

        string line = $"{row.Name}, {row.Cost} {ScreenWords.Sp}, {ModWords.Of(index + 1, count)}";
        string? help = MessagePanel.ReadMessage(SkillHelpSlot, row.Id);
        if (help != null) line += $". {help}";
        return spoken.step != SkillInput ? $"{ScreenWords.Get("camp.q.skill", "Which skill do you want to use?")} {line}" : line;
    }

    private static string? Target(nint block, (int step, int index) spoken, out int cursor)
    {
        short c = 0, count = 0, id = 0;
        cursor = -1;
        if (!TryReadRaw(block + 0x2C, &c, 2) || !TryReadRaw(block + 0x25C, &count, 2)) return null;
        cursor = c;
        if (spoken == (TargetInput, c) || count <= 0 || count > 12 || (uint)c >= (uint)count) return null;
        if (!TryReadRaw(block + 0x248 + c * 2, &id, 2)) return null;
        string? who = Party.Describe(id);
        if (who is null) return null;
        string line = $"{who}, {ModWords.Of(c + 1, count)}";
        return spoken.step != TargetInput ? ModWords.Fill("camp.sk.who", "Who will you use the skill on? {s1}", ("s1", line)) : line;
    }
}
