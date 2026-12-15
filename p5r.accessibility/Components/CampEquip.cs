using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → EQUIP (command 2): "Whose equipment do you want to change?" → slot → "What will you
/// equip?". Handler FUN_140C66360; block = CAMP_MAIN work + 0x49810 (RE_FINDINGS §43f). The camp's
/// list state (work + 0x04):
///
///   5   member   cursor block+0x26 → party id at block+0x36[cursor], count block+0x4A
///   7   slot     cursor block+0x28: 0 melee · 1 ranged · 2 protector · 3 accessory · 4 outfit
///   10  list     row = block+0x2A + block+0x2C; rows at block+0x4C, 0x18 each: u16 item id · u16 qty;
///                count block+0x304C. LB / RB change the member (block+0x26) while it is open.
///   12  COMPARE  (N, "Compare"): the equipped item over the one under the cursor, each with its numbers, skill and description.
///   DETAILS (Shift, on an accessory with a skill): block + 0x31C0 u16 &amp; 0x4 — the box under the list shows the SKILL's description
///                ("Light Wind dmg to one foe.") instead of the item's; it stays on from row to row (measured 2026-11-05 by three
///                snapshots around two presses; Haru: "pressing shift on an accessory does bring something but the mod doesn't read
///                it, as well as pressing M [N] in any equip menu").
///
/// Stats, effects and NEW marks: <see cref="ItemData"/>; the equipped item: <see cref="Party.Equipped"/>.
/// Up / down are said against the equipped item, as the game's arrows show them.
/// </summary>
internal unsafe class CampEquip
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandEquip = 2;
    private const int MemberInput = 5, SlotInput = 7, ListInput = 10, CompareInput = 12;
    private const int Block = 0x49810, DetailsFlag = 0x31C0, DetailsBit = 4;

    private const string Look =
        "Joker's black silhouette swings in on the left, one eye showing, his arm stretched across the screen with a huge " +
        "pistol at the end of it; the party's names sit in the middle, the chosen member's five slots - melee weapon, gun, " +
        "protector, accessory and outfit - are labels down the right, and COMMAND in ransom-note letters at the bottom left.";

    private readonly Thread _thread;

    internal CampEquip()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampEquip" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        byte* e = stackalloc byte[0x50];
        (int step, int member, int a, int b) spoken = (-1, -1, -1, -1);
        bool entering = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x10)
                    || *(int*)w != StateCommand || *(short*)(w + 0x0A) != CommandEquip)
                {
                    spoken = (-1, -1, -1, -1);
                    entering = true;
                    Panel(null, () => new());
                    continue;
                }

                nint block = work + Block;
                int step = *(int*)(w + 0x04);
                if (step is not (MemberInput or SlotInput or ListInput or CompareInput) || !TryReadRaw(block, e, 0x50))
                {
                    if (step is not (MemberInput or SlotInput or ListInput or CompareInput)) { spoken = (-1, -1, -1, -1); Panel(null, () => new()); }
                    continue;
                }
                ushort flags = 0;
                bool details = TryReadRaw(block + DetailsFlag, &flags, 2) && (flags & DetailsBit) != 0;

                int memberCursor = *(short*)(e + 0x26), members = *(short*)(e + 0x4A);
                if (members <= 0 || members > 12 || (uint)memberCursor >= (uint)members) continue;
                int member = *(short*)(e + 0x36 + memberCursor * 2);
                int slot = *(short*)(e + 0x28);
                // the I J K L rows: the member (who, EXP, Persona, every piece of equipment with its numbers), or the item under
                // the list's cursor
                if (step is ListInput or CompareInput)
                {
                    short rows = 0;
                    int at = *(short*)(e + 0x2A) + *(short*)(e + 0x2C);
                    if (TryReadRaw(block + 0x304C, &rows, 2) && rows is > 0 and <= 999 && (uint)at < (uint)rows)
                    {
                        if (step == ListInput) Panel($"equip|{member}|{slot}|{at}|{details}", () => ItemRows(block, member, slot, at, details));
                        else Panel($"compare|{member}|{slot}|{at}|{details}", () => CompareRows(block, member, slot, at, details));
                    }
                    else Panel(null, () => new());   // an empty list: no rows of the member or the last item left up (review, 2026-11-05)
                }
                else Panel($"member|{member}", () => CampText.MemberRows(member));

                string? line = null;
                if (step == MemberInput)
                {
                    if (spoken == (step, member, 0, 0)) continue;
                    line = MemberLine(member, memberCursor, members);
                    if (line != null && spoken.step != MemberInput) line = $"{ScreenWords.Get("camp.q.equipwho", "Whose equipment do you want to change?")} {line}";
                    if (line != null) spoken = (step, member, 0, 0);
                }
                else if (step == SlotInput)
                {
                    if (spoken == (step, member, slot, 0) || (uint)slot >= 5) continue;
                    line = SlotLine(member, slot);
                    if (spoken.member != member && Party.Name(member) is { } who) line = $"{who}. {line}";
                    if (line != null) spoken = (step, member, slot, 0);
                }
                else
                {
                    short count = 0;
                    if (!TryReadRaw(block + 0x304C, &count, 2)) continue;
                    int index = *(short*)(e + 0x2A) + *(short*)(e + 0x2C);
                    int key = index * 2 + (details ? 1 : 0);
                    if (spoken == (step, member, slot, key) || count <= 0 || count > 999 || (uint)index >= (uint)count) continue;
                    if (step == CompareInput)
                        line = CompareLine(block, member, slot, index, details);
                    else
                    {
                        // Shift on the same row: only the box that changed — the skill's description, or the item's again
                        bool sameRow = spoken.step == ListInput && spoken.member == member && spoken.a == slot && spoken.b / 2 == index;
                        line = sameRow ? BoxLine(block, index, details) : RowLine(block, member, slot, index, count, details);
                        if (line != null && !sameRow)
                        {
                            if (spoken.member != member && Party.Name(member) is { } who) line = $"{who}. {line}";
                            if (spoken.step is not (ListInput or CompareInput)) line = ModWords.Fill("camp.eq.what", "What will you equip? {s1}", ("s1", line));
                        }
                    }
                    if (line is null) continue;
                    spoken = (step, member, slot, key);
                }
                if (line is null) continue;

                if (entering)
                {
                    entering = false;
                    line = KeyHelp.WithKeys(Looks.After($"{ScreenWords.Get("camp.name.2", "Equip")}. {line}", "camp.equip", Look), "camp.equip", rows: true);
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Equip] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private string _panelKey = "";
    private long _panelAt;

    /// <summary>Offer the rows for <paramref name="key"/> (<see cref="MenuPanel"/>), or withdraw them (null): at once for another
    /// member or item, else twice a second.</summary>
    private void Panel(string? key, Func<List<Battle.PanelCursor.Row>> build)
    {
        if (key is null)
        {
            if (_panelKey.Length > 0) { MenuPanel.Clear(this); _panelKey = ""; }
            return;
        }
        long now = Environment.TickCount64;
        if (key == _panelKey && now - _panelAt < 500) return;
        var rows = build();
        if (rows.Count == 0) return;
        MenuPanel.Set(this, key, rows);
        _panelKey = key;
        _panelAt = now;
    }

    /// <summary>An item of the list as rows: 1 its name, count and mark · 2 its numbers against what is equipped · 3 its effect ·
    /// 4 its description.</summary>
    private static List<Battle.PanelCursor.Row> ItemRows(nint block, int member, int slot, int index, bool details)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        ushort* row = stackalloc ushort[2];
        if (!TryReadRaw(block + 0x4C + index * 0x18, row, 4) || ItemText.ItemName(row[0]) is not { } name) return rows;
        int id = row[0], equipped = Party.Equipped(member, slot);
        string mark = id == equipped ? ModWords.Get("camp.eq.equipped", "equipped") : ItemData.IsNew(id) ? ModWords.Get("camp.eq.new", "new") : "";
        var head = new List<string> { name, ModWords.Fill("camp.eq.owned", "{s1} owned", ("s1", row[1])) };
        if (mark.Length > 0) head.Add(mark);
        rows.Add(new($"{string.Join(", ", head)}.", head));
        var now = equipped > 0 && equipped != id ? ItemData.Stats(equipped) : null;
        var stats = ItemData.Stats(id).Select((st, i) =>
            $"{st.Label} {st.Value}{(now != null && i < now.Count && now[i].Value != st.Value ? (st.Value > now[i].Value ? ModWords.Get("camp.eq.up_comma", ", up") : ModWords.Get("camp.eq.down_comma", ", down")) : "")}").ToList();
        if (stats.Count > 0) rows.Add(new($"{string.Join(". ", stats)}.", stats));
        if (ItemData.Effect(id) is { } effect) rows.Add(new(ModWords.Fill("camp.eq.effect", "Effect: {s1}.", ("s1", effect)), new[] { effect }));
        if (Description(id, details) is { } help) rows.Add(new(help, new[] { help }));
        if (slot == OutfitSlot && Describe.OutfitLooks.Of(member, id) is { } look) rows.Add(new(ModWords.Fill("camp.eq.description", "Description: {s1}", ("s1", look)), new[] { look }));
        return rows;
    }

    /// <summary>The box under the list as the game draws it: with Details on, an accessory's SKILL description, else the item's.</summary>
    private static string? Description(int id, bool details)
        => details && ItemData.AccessorySkill(id) is var skill and > 0 && MessagePanel.ReadMessage(8, skill) is { Length: > 0 } text
            ? text : ItemText.ItemDescription(id);

    /// <summary>Shift on a row: the box that changed — "Garu: Light Wind dmg to one foe." with Details, the item's description without.</summary>
    private static string? BoxLine(nint block, int index, bool details)
    {
        ushort id = 0;
        if (!TryReadRaw(block + 0x4C + index * 0x18, &id, 2) || id == 0) return null;
        if (details && ItemData.AccessorySkill(id) is var skill and > 0 && ItemText.Name(ItemText.SectionSkill, skill) is { } name
            && MessagePanel.ReadMessage(8, skill) is { Length: > 0 } text)
            return $"{name}: {text}";
        return ItemText.ItemDescription(id);
    }

    /// <summary>One item as Compare draws it: its name, numbers, effect or skill and description ("Breeze Ring. Skill: Garu. Light Wind dmg …").</summary>
    private static string? ItemSummary(int id, bool details)
    {
        if (id <= 0 || ItemText.ItemName(id) is not { } name) return null;
        var parts = new List<string> { name };
        if (ItemData.Stats(id) is { Count: > 0 } stats) parts.Add(string.Join(", ", stats.Select(s => $"{s.Label} {s.Value}")));
        if (ItemData.Effect(id) is { } effect) parts.Add(effect);
        if (Description(id, details) is { } help) parts.Add(help);
        return string.Join(". ", parts);
    }

    /// <summary>COMPARE (N): the equipped item, then the one under the cursor — "Compare. Equipped: Breeze Ring. Skill: Garu. … Team Glasses.
    /// Skill: +15% EXP. …".</summary>
    private static string? CompareLine(nint block, int member, int slot, int index, bool details)
    {
        ushort id = 0;
        if (!TryReadRaw(block + 0x4C + index * 0x18, &id, 2) || ItemSummary(id, details) is not { } chosen) return null;
        string equipped = ItemSummary(Party.Equipped(member, slot), details) is { } now ? now : ModWords.Get("camp.eq.nothing", "nothing");
        return ModWords.Fill("camp.eq.compare", "Compare. Equipped: {s1} {s2}", ("s1", Ended(equipped)), ("s2", Ended(chosen)));
    }

    /// <summary>The text with one full stop at its end: a description already has one ("… one foe.").</summary>
    private static string Ended(string text) => text.EndsWith('.') ? text : text + ".";

    private static List<Battle.PanelCursor.Row> CompareRows(nint block, int member, int slot, int index, bool details)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        ushort id = 0;
        if (!TryReadRaw(block + 0x4C + index * 0x18, &id, 2)) return rows;
        if (ItemSummary(Party.Equipped(member, slot), details) is { } now) rows.Add(new(ModWords.Fill("camp.eq.equipped_row", "Equipped: {s1}", ("s1", Ended(now))), now.Split(". ")));
        if (ItemSummary(id, details) is { } chosen) rows.Add(new(Ended(chosen), chosen.Split(". ")));
        return rows;
    }

    private static string? MemberLine(int member, int cursor, int count)
    {
        string? who = Party.Describe(member);
        if (who is null) return null;
        var gear = new List<string>();
        for (int s = 0; s < 5; s++)
            if (Party.Equipped(member, s) is var id and > 0 && ItemText.ItemName(id) is { } name)
                gear.Add($"{Party.SlotNames[s]}: {name}");
        return $"{who}, {ModWords.Of(cursor + 1, count)}. {string.Join(". ", gear)}.";
    }

    private static string SlotLine(int member, int slot)
    {
        int id = Party.Equipped(member, slot);
        string item = id > 0 && ItemText.ItemName(id) is { } n ? n : ModWords.Get("camp.eq.nothing", "nothing");
        return $"{Party.SlotNames[slot]}: {item}, {ModWords.Of(slot + 1, 5)}";
    }

    private static string? RowLine(nint block, int member, int slot, int index, int count, bool details)
    {
        ushort* row = stackalloc ushort[2];
        if (!TryReadRaw(block + 0x4C + index * 0x18, row, 4)) return null;
        int id = row[0], quantity = row[1];
        string? name = ItemText.ItemName(id);
        if (name is null) return null;

        int equipped = Party.Equipped(member, slot);
        var parts = new List<string>();
        string mark = id == equipped ? ModWords.Get("camp.eq.equipped_mark", "Equipped, ") : ItemData.IsNew(id) ? ModWords.Get("camp.eq.new_mark", "New, ") : "";
        parts.Add($"{mark}{name} ×{quantity}, {ModWords.Of(index + 1, count)}");

        var stats = ItemData.Stats(id);
        if (stats.Count > 0)
        {
            var now = equipped > 0 && equipped != id ? ItemData.Stats(equipped) : null;
            parts.Add(string.Join(", ", stats.Select((s, i) =>
            {
                string cmp = now != null && i < now.Count && now[i].Value != s.Value
                    ? (s.Value > now[i].Value ? ModWords.Get("camp.eq.up", " up") : ModWords.Get("camp.eq.down", " down")) : "";
                return $"{s.Label} {s.Value}{cmp}";
            })));
        }
        if (ItemData.Effect(id) is { } effect) parts.Add(effect);
        if (Description(id, details) is { } help) parts.Add(help);
        string line = string.Join(". ", parts);
        // an OUTFIT: what the member looks like in it, after the item (Haru, 2026-10-23: "read item then descriptions"; the outfits,
        // 2026-11-27) - by the "Menu and animation descriptions" setting; its Description row always
        if (slot == OutfitSlot && Describe.OutfitLooks.Of(member, id) is { } look)
            line = Looks.After(line.EndsWith('.') ? line : line + ".", $"outfit.{member}.{id}", look);
        return line;
    }

    private const int OutfitSlot = 4;   // Party.SlotNames' order
}
