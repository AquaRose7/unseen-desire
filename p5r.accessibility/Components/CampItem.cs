using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → ITEM (command 1): "Which item do you want to use?" — six categories (LB / RB) of items
/// with quantities and a description. Handler FUN_140C74970 (command table 0x142401CD0 + 1 * 0x30);
/// its block is CAMP_MAIN work + 0x1050 (RE_FINDINGS §43d). The camp's list state (work + 0x04):
/// **4 = browsing the list**, 8 = choosing who receives the item.
///
///   block + 0x30  short  cursor (window, 8 rows) · + 0x32 short scroll → row = cursor + scroll
///   block + 0x34  short  CATEGORY 0 Order Obtained · 1 Items · 2 Tools/Materials · 3 Skill Cards ·
///                                 4 Treasure · 5 Key Items &amp; Essentials (captions are artwork)
///   block + 0x280 rows, 8 bytes: u32 flags (bit 0 = NEW; the game clears it when the cursor LEAVES
///                 the row, FUN_140C74860) · u16 item id · u16 quantity
///   block + 0x48278 short  row count
///
/// Names and descriptions are the game's own (<see cref="ItemText"/>). ⚠ Rows the game draws GREY
/// (not usable here — Vanish Ball, Lockpick) are decided at draw time and stored nowhere found yet,
/// so "unusable" is not spoken; confirming one plays the game's error sound.
/// </summary>
internal unsafe class CampItem
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandItem = 1, ListInput = 4, TargetInput = 8, AllTargets = 10;
    // A SKILL CARD (Haru, 2026-11-06: "when I use it the persona menu doesn't read, and when I select a persona … and when learning"):
    // 12 = "Who will you use the item on?" over Joker's Personas (FUN_140C74970 case 0xC: cursor block + 0x38, count block + 0x482A8,
    // the stock slot of each row block + 0x48290 + row * 2; checked live: 5 rows, one move); 20 = the Persona's status page with the
    // card (shdPersonaStatusDraw: flags bit 0x200000 while the card waits, its skill at status + 0x3950), through the game's own
    // "select a skill to forget" (its messages and PersonaSkillCursor are read already) to the skill learned (RE_FINDINGS §44e).
    private const int PersonaTargetInput = 12, CardPage = 20;
    private const uint CardWaiting = 0x200000, PageShown = 0x2, Browsing = 0x02000000;
    private const int Block = 0x1050;

    /// <summary>The target step's question in the game's language (its art, RE §153).</summary>
    private static string WhoOn => ScreenWords.Get("item.who", "Who will you use the item on?");

    private static readonly string[] Categories =
        { "Order Obtained", "Items", "Tools/Materials", "Skill Cards", "Treasure", "Key Items & Essentials" };

    private const string Look =
        "Joker swings in, his black-and-white face grinning down in the middle; the party runs down the top left with faces, " +
        "HP and SP, and the items down the right with their icons and how many, a NEW sticker on the new ones, the chosen " +
        "one's description under the list and the pockets' tabs at the bottom right; COMMAND in ransom-note letters at the " +
        "bottom.";

    private readonly Thread _thread;

    internal CampItem()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampItem" };
        _thread.Start();
    }

    private string _panelKey = "";

    /// <summary>The I J K L rows, as the battle's item list (Haru, 2026-11-04: "in the camp menu the item menu IJKL doesn't work there …
    /// like the item menu in battle"): 1 the item, how many, its place · 2 its description. They stay while the item's user is
    /// chosen; withdrawn (null) when the list goes.</summary>
    private void Panel(string? key, Func<List<Battle.PanelCursor.Row>>? build = null)
    {
        if (key is null)
        {
            if (_panelKey.Length > 0) { MenuPanel.Clear(this); _panelKey = ""; }
            return;
        }
        if (key == _panelKey || build is null) return;
        MenuPanel.Set(this, key, build());
        _panelKey = key;
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        byte* b = stackalloc byte[0x40];
        byte* row = stackalloc byte[8];
        (int category, int index, int count) spoken = (-1, -1, -1);
        int spokenTarget = -1;
        bool entering = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x10)
                    || *(int*)w != StateCommand || *(short*)(w + 0x0A) != CommandItem)
                {
                    spoken = (-1, -1, -1);
                    entering = true;
                    Panel(null);
                    continue;
                }
                int listState = *(int*)(w + 0x04);
                if (listState != CardPage) { _card = null; _cardSaid = ""; }
                if (listState == PersonaTargetInput) { PollPersonaTarget(work + Block, ref spokenTarget); spoken = (-1, -1, -1); continue; }
                if (listState == CardPage) { PollCard(); spokenTarget = -1; spoken = (-1, -1, -1); continue; }
                if (listState == TargetInput) { PollTarget(work + Block, ref spokenTarget); spoken = (-1, -1, -1); continue; }
                if (listState == AllTargets)
                {
                    if (spokenTarget != AllTargets) Speech.SayAsync($"{WhoOn} {ModWords.Get("bat.all_allies", "All allies.")}");
                    spokenTarget = AllTargets;
                    spoken = (-1, -1, -1);
                    continue;
                }
                spokenTarget = -1;
                if (listState != ListInput) { spoken = (-1, -1, -1); Panel(null); continue; }

                nint block = work + Block;
                short count = 0;
                if (!TryReadRaw(block, b, 0x40) || !TryReadRaw(block + 0x48278, &count, 2)) continue;
                int category = *(short*)(b + 0x34);
                int index = *(short*)(b + 0x30) + *(short*)(b + 0x32);
                if ((category, index, (int)count) == spoken) continue;

                // the tab in the game's language, off its own art (ScreenWords "item.tab.N", RE §153)
                string cat = (uint)category < (uint)Categories.Length ? ScreenWords.Get($"item.tab.{category}", Categories[category]) : ModWords.Fill("camp.category", "Category {s1}", ("s1", category + 1));
                string line;
                if (count <= 0)
                {
                    line = ModWords.Fill("camp.no_items", "{s1}. No items.", ("s1", cat));
                    Panel(null);
                }
                else
                {
                    if ((uint)index >= (uint)count || count > 1000) continue;
                    if (!TryReadRaw(block + 0x280 + index * 8, row, 8)) continue;
                    int id = *(ushort*)(row + 4), quantity = *(ushort*)(row + 6);
                    string? name = ItemText.ItemName(id);
                    if (name is null) { LogDebug($"[Item] no name for item {id:X4}"); Panel(null); continue; }

                    line = $"{((*(uint*)row & 1) != 0 ? ScreenWords.Get("camp.new", "New") + ", " : "")}{name} ×{quantity}, {ModWords.Of(index + 1, count)}";
                    string? help = ItemText.ItemDescription(id);
                    if (help != null) line += $". {help}";
                    if (category != spoken.category) line = $"{cat}. {line}";
                    int place = index + 1, total = count;
                    Panel($"item|{category}|{index}|{id}|{quantity}", () =>
                    {
                        var head = new List<string> { name, ModWords.Fill("bat.pan.owned", "{s1} owned", ("s1", quantity)), $"{ModWords.Of(place, total)}" };
                        var rows = new List<Battle.PanelCursor.Row> { new($"{name} ×{quantity}, {ModWords.Of(place, total)}.", head) };
                        if (help is { Length: > 0 }) rows.Add(new(help, new[] { help }));
                        return rows;
                    });
                }

                if (entering)
                {
                    entering = false;
                    line = KeyHelp.WithKeys(Looks.After($"{ScreenWords.Get("camp.name.1", "Item")}. {ScreenWords.Get("camp.q.item", "Which item do you want to use?")} {line}", "camp.item", Look), "camp.item", rows: true);
                }
                spoken = (category, index, count);
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Item] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The Persona a skill card was given to (the picker's row, its stock slot): the page is read once it shows him.</summary>
    private int _pickedPersona;

    /// <summary>"Who will you use the item on?" for a skill card — list state 12: Joker's Personas, each with its look last, as
    /// the camp's Persona list says them.</summary>
    private void PollPersonaTarget(nint block, ref int spokenTarget)
    {
        short cursor = 0, count = 0, slot = 0;
        if (!TryReadRaw(block + 0x38, &cursor, 2) || !TryReadRaw(block + 0x482A8, &count, 2)) return;
        if (count <= 0 || count > 32 || (uint)cursor >= (uint)count) return;
        if (!TryReadRaw(block + 0x48290 + cursor * 2, &slot, 2) || PersonaData.Get(slot) is not { } p) return;
        _pickedPersona = p.Id;
        if (cursor == spokenTarget) return;
        string arcana = p.Arcana is null ? "" : $", {p.Arcana}";
        string line = $"{p.Name}{arcana}, {ScreenWords.Level} {p.Level}, {ModWords.Of(cursor + 1, count)}";
        if (spokenTarget < 0) line = $"{WhoOn} {line}";
        spokenTarget = cursor;
        Speech.SayAsync(PersonaLooks.After(line, PersonaDescriptions.Persona(p.Id)));
    }

    /// <summary>The card being taught: the Persona, the skill and the Persona's skills when the page opened.</summary>
    private (int Persona, string Name, int Skill, List<int> Skills)? _card;
    private string _cardSaid = "";

    /// <summary>List state 20: the picked Persona's status page with the card — "Skill card: Media." and the page, the look last;
    /// then, once the card's skill is among the page's skills (the card flag gone), "Matador learned Media, in place of Psi."</summary>
    private void PollCard()
    {
        nint status = PersonaStatusPage.Work;
        uint flags = 0;
        if (status == 0 || !TryReadRaw(status, &flags, 4) || (flags & PageShown) == 0) return;
        if (PersonaStatusPage.Fields(status) is not { } page || page.Id != _pickedPersona) return;   // the page still drawing another
        string? persona = ItemText.Name(ItemText.SectionPersona, page.Id);
        if (persona is null) return;
        if ((flags & CardWaiting) != 0)
        {
            ushort skill = 0;
            if ((flags & Browsing) != 0 || !TryReadRaw(status + 0x3950, &skill, 2) || skill == 0
                || ItemText.Name(ItemText.SectionSkill, skill) is not { } skillName) return;
            string key = $"{page.Id}|{skill}";
            if (key == _cardSaid) return;
            if (PersonaStatusPage.Read(status, flags, accessory: true) is not { } read) return;
            _cardSaid = key;
            // "learned" needs the skill to APPEAR: a Persona that has it already (or a Close) says nothing (review, 2026-11-06)
            _card = page.Skills.Contains(skill) ? null : (page.Id, persona, skill, page.Skills);
            Speech.SayAsync(PersonaLooks.After(ModWords.Fill("camp.skill_card", "Skill card: {s1}. {s2}", ("s1", skillName), ("s2", read.Line)), PersonaDescriptions.OnPage(status, flags)));
            return;
        }
        if (_card is not { } card || card.Persona != page.Id || !page.Skills.Contains(card.Skill)) return;
        _card = null;
        string learned = ModWords.Fill("camp.learned", "{s1} learned {s2}", ("s1", card.Name), ("s2", ItemText.Name(ItemText.SectionSkill, card.Skill)));
        int forgotten = card.Skills.FirstOrDefault(s => !page.Skills.Contains(s));
        if (forgotten > 0 && ItemText.Name(ItemText.SectionSkill, forgotten) is { } gone) learned += ModWords.Fill("camp.in_place_of", ", in place of {s1}", ("s1", gone));
        Speech.SayAsync(learned + ".");
    }

    /// <summary>"Who will you use the item on?" — list state 8. Cursor block+0x36, the party ids
    /// at block+0x4827A (shorts), their count at block+0x4828E (FUN_140C74970 case 8).</summary>
    private static void PollTarget(nint block, ref int spokenTarget)
    {
        short cursor = 0, count = 0, id = 0;
        if (!TryReadRaw(block + 0x36, &cursor, 2) || !TryReadRaw(block + 0x4828E, &count, 2)) return;
        if (cursor == spokenTarget || count <= 0 || count > 12 || (uint)cursor >= (uint)count) return;
        if (!TryReadRaw(block + 0x4827A + cursor * 2, &id, 2)) return;
        string? who = Party.Describe(id);
        if (who is null) return;

        string line = $"{who}, {ModWords.Of(cursor + 1, count)}";
        if (spokenTarget < 0) line = $"{WhoOn} {line}";
        spokenTarget = cursor;
        Speech.SayAsync(line);
    }
}
