using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Persona FUSION in the Velvet Room (RE_FINDINGS §51b–e), checked live 2026-09-27 on Haru's slot 3
/// with real fusions (Mokoi + Succubus → Berith):
///
/// NORMAL FUSION — task <c>fclCmbLowSpread</c> (update FUN_140EAD980): work + 0x20 int state
///   4 = choosing the 1st Persona, 6 = the 2nd, 7 = the result PREVIEW. Rows = the protagonist's stock
///   in slot order (<see cref="PersonaData"/>; the stock is compacted). The list = MouseWork slot 0x18.
///   In state 6 each row's RESULT: work + 0x150 + row*0x94 — u32 flags (0x40 impossible = the 1st
///   Persona itself, 0x02 NEW), then the result Persona in the 0x30 stock layout.
///   The game still refuses a result above the protagonist's level and one already in the stock;
///   the list does not show that, so the row says it.
/// THE PREVIEW — the status page (task <c>shdPersonaStatusDraw</c>, flags bit 0x2 = shown) with
///   tabs 1st / 2nd / Result (LB / RB, root + 0x5EA): Persona at status + 0x40 (id + 2, level byte
///   + 7, stats + 0xA), affinities + 0x68, next-level EXP u32 + 0xAC, skills + 0x132 + i*0xC (count
///   u16 + 0x190); the Confidant bonus EXP = <c>fclCombine</c> work + 0x2BC.
/// SKILL INHERITANCE — task <c>SHD_PERSONA_SKILL_ADD</c>: work + 0x18 → rows of 0xC (skill id + 2),
///   + 0x30 int rows, + 0x34 int skills to choose, + 0x4A u16[] chosen, + 0x5C int chosen count,
///   + 0x6A u16 the cursor's row among the six drawn, + 0x6C u16 the first row drawn (the cursor = their sum).
/// FUSE BY RESULT — task <c>fclCmbSearch</c>: rows of 0x278 from work + 0x1C (result, then the two
///   materials in the stock layout), in display order (LB / RB re-sort them in place); list = slot 0x18.
/// COMPENDIUM — task <c>fclCmbCpd</c> (update FUN_140E5B450), work + 0x2C short state: 4 = View / Summon,
///   0x0B = Register. View: rows of 0x38 from work + 0x38 (a stock-layout entry, u32 price + 0x30,
///   u16 + 0x34 = 1 when NOT registered: the game draws dashes, so the name is not spoken); list =
///   MouseWork slot 0x38 (0x48 the sort tabs). Register: work + 0x6708 int rows, + 0x6710 short cursor
///   + 0x6712 short scroll, + 0x66A0 + row*8 → the STOCK entry (state 0x0F registers exactly that one).
///   On the status page an unregistered entry sets flags bit 0x10000000 (name, next EXP and next skill
///   drawn as "?????"); LT's Background page sets 0x08000000 and shows message id of datmyth.bmd.
/// </summary>
internal unsafe class FusionScreens
{
    private readonly Thread _thread;

    internal FusionScreens()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.FusionScreens" };
        _thread.Start();
    }

    private void Poll()
    {
        string spoken = "";
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint root = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbRoot"));
                if (root == 0)
                {
                    // the room closed under a screen with rows (review, 2026-10-21): withdraw them, or I J K L read the Velvet
                    // rows in the field
                    spoken = "";
                    StatusContext = null;
                    Current = null;
                    IncenseUp = false;   // or the status page's I J K L stay off everywhere (the review, 2026-11-09)
                    Panel(null);
                    (_inheritWork, _preview) = (0, default);
                    continue;
                }

                // Each reader returns (a key that changes with what is shown, the line) or null. Nothing
                // shown forgets the last key, so coming back to the same row speaks it again (re-entering
                // the compendium on the row it was left on was silent).
                _panelShown = false;
                // the incense list before the page: its status page beside it is the one Detain's N opened, and Preview kept saying it
                _cpdPolled = false;
                var said = Inheritance(root) ?? Incense(root) ?? Preview(root) ?? Picker(root) ?? Detain(root) ?? Gallows(root) ?? ElectricChair(root)
                    ?? Advanced(root) ?? Search(root) ?? Network(root) ?? Register(root) ?? Compendium(root);
                // another screen answered before the compendium: its view is not known now, so a later return says no switch it did not see
                if (!_cpdPolled) (_cpdView, _cpdNews, _cpdItems) = ((-1, -1), null, -1);
                if (!_panelShown) StatusContext = null;
                Current = said is { } now ? ScreenOf(now) : null;
                IncenseUp = said?.Key.StartsWith("incense|", StringComparison.Ordinal) == true;   // lang: mod text
                Panel(said);
                if (said is not { } s) { spoken = ""; continue; }
                if (s.Key == spoken) continue;
                bool sameScreen = spoken.Length > 0 && s.Key.Split('|')[0] == spoken.Split('|')[0];
                spoken = s.Key;
                Speech.SayAsync(sameScreen ? s.Line : KeyHelp.WithKeys(s.Intro + s.Line, "fusion." + ScreenOf(s), s.Rows != null || s.Key.StartsWith("preview|", StringComparison.Ordinal)));   // a new screen: its keys last; lang: mod text
            }
            catch (Exception ex)
            {
                IncenseUp = false;
                LogError($"[Fusion] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The Velvet screen read now - its key's first part, which carries the state where the screen has several ("pick4", "elect7", "elect11",
    /// "cpd", "detain", "gallows0", "inherit" ...; a status page by its context, Preview's) - for the screen's keys (KeyHelp: "fusion." + it); null when none.</summary>
    internal static volatile string? Current;
    private static string ScreenOf(Said s) => s.Key.Split('|')[0] is var first && first == "preview" ? _previewScreen : first;   // lang: mod text
    /// <summary>Which status page Preview reads (its keys differ): the compendium's ("cpdpage"), a picker's stats, a fusion's result tabs ...</summary>
    private static volatile string _previewScreen = "preview";

    /// <summary>What a screen shows: its key (changes with what is shown), the intro said on entering, the line; and its I J K L
    /// rows (built only when the key changes) for the panel named <paramref name="Panel"/> — a new panel name starts at row 1.</summary>
    private readonly record struct Said(string Key, string Intro, string Line, Func<List<Battle.PanelCursor.Row>>? Rows = null,
        string Panel = "");

    // ---- the I J K L panel of the Velvet screens (Haru, 2026-10-21: "split it with the IJKL") ----

    private static readonly object PanelOwner = new();
    private static string? _panelFor;                      // the Said key the rows were offered for

    private static void Panel(Said? said)
    {
        if (said is { Rows: { } rows } s)
        {
            // the incense list's rows are taken back if the status page beside it offered its own before it stood down
            if (s.Key == _panelFor && (s.Panel != "incense" || MenuPanel.Owns(PanelOwner))) return;   // lang: mod text
            MenuPanel.Set(PanelOwner, s.Panel, rows());
            _panelFor = s.Key;
        }
        else if (_panelFor != null) { MenuPanel.Clear(PanelOwner); _panelFor = null; }
    }

    /// <summary>The Electric Chair's result for a Persona — FUN_140EA3160's lookup (see <see cref="ElectricChair"/>), the Fusion
    /// Alarm's column while flag 0x5000004B is on; 0 when unreadable.</summary>
    private static ushort ElectricResult(int personaId, bool alarm, int column = -1)
    {
        nint table = 0;
        ushort item = 0;
        int at = column >= 0 ? column : alarm ? 4 : 0;
        return personaId is > 0 and < 0x400 && TryReadRaw(ElectricTable, &table, 8) && table >= 0x10000
            && TryReadRaw(table + (nint)personaId * 0xC + at, &item, 2) ? item : (ushort)0;
    }

    // ---- normal fusion: the two pickers ----

    private static Said? Picker(nint root)
    {
        nint node = TaskRegistry.FindNode("fclCmbLowSpread");
        nint work = TaskRegistry.WorkOf(node);
        int state = 0;
        if (work == 0 || !TryReadRaw(work + 0x20, &state, 4) || (state != 4 && state != 6)) return null;
        if (VelvetData.MouseList(node, 0x18) is not { } list) return null;
        if (PersonaData.Get(list.Cursor) is not { } persona) return null;

        string line = VelvetData.Persona(persona);
        string? makes = null;
        if (state == 6)
        {
            uint flags = 0;
            nint entry = work + 0x150 + (nint)list.Cursor * 0x94;
            if (!TryReadRaw(entry, &flags, 4)) return null;
            if ((flags & 0x40) != 0) line += ModWords.Get("fus.the_first_persona", ", the first Persona");
            else if (PersonaData.At(entry + 4) is { } result) line += ModWords.Get("fus.makes", ": makes ") + (makes = ResultNote(result, (flags & 2) != 0));
        }
        int cursor = list.Cursor, count = list.Count;
        line += $". {ModWords.Of(cursor + 1, count)}.";
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        List<Battle.PanelCursor.Row> Rows()
        {
            var rows = new List<Battle.PanelCursor.Row> { VelvetData.Row(persona.Name, persona.Arcana, $"{ScreenWords.Level} {persona.Level}", $"{ModWords.Of(cursor + 1, count)}") };
            if (makes != null) rows.Add(VelvetData.Row(makes.Split(", ").Select((s, i) => (string?)(i == 0 ? ModWords.Fill("fus.makes_2", "Makes {s1}", ("s1", s)) : s)).ToArray()));
            rows.Add(VelvetData.PlayerRow());
            return rows;
        }
        return new Said($"pick{state}|{list.Cursor}", intro, line, Rows, $"pick{state}");
    }

    // ---- Lockdown: Detain's Persona list ----

    /// <summary>
    /// LOCKDOWN's Detain list ("Who's going into lockdown?") — task <c>fclCmbCell</c> (update FUN_140E334C0,
    /// C:\p5r_re\scripts\fcl_cmb_cell.out): work + 0x2C int state, 6 the Lockdown menu, 8 this list, 0x12 the incense list
    /// (<see cref="Incense"/>); the list = MouseWork slot 0x20, its rows the protagonist's
    /// stock in slot order like the fusion pickers (Izanagi-no-Okami Pic., Orpheus, Koppa Tengu, Hua Po, 2026-10-21).
    /// </summary>
    private static Said? Detain(nint root)
    {
        nint node = TaskRegistry.FindNode("fclCmbCell");
        nint work = TaskRegistry.WorkOf(node);
        int state = 0;
        if (work == 0 || !TryReadRaw(work + 0x2C, &state, 4) || state != 8) return null;
        if (VelvetData.MouseList(node, 0x20) is not { } list) return null;
        if (PersonaData.Get(list.Cursor) is not { } persona) return null;
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        int cursor = list.Cursor, count = list.Count;
        List<Battle.PanelCursor.Row> Rows() => new()
        {
            VelvetData.Row(persona.Name, persona.Arcana, $"{ScreenWords.Level} {persona.Level}", $"{ModWords.Of(cursor + 1, count)}"),
            VelvetData.PlayerRow(),
        };
        return new Said($"detain|{list.Cursor}", intro, $"{VelvetData.Persona(persona)}. {ModWords.Of(list.Cursor + 1, list.Count)}.", Rows, "detain");
    }

    // ---- Lockdown: the incense list ----

    // The same list opens from two steps of fclCmbCell's update (fcl_cmb_cell.out): 0x12 after Detain's Persona, 0x20 from Use Item
    // (0x1B asks "switch?" while one burns, Yes → 0x1D … 0x1F → 0x20), the list object and its input FUN_140E3BAC0 the same; only
    // 0x12 was read, and the switch's list was silent (a player, 2026-11-15).
    private const int CellIncense = 0x12, CellUseItem = 0x20;
    private static string[] StatNames => ScreenWords.StatNames;

    /// <summary>Set while the incense list is read: the status page beside it keeps its I J K L to itself (StatusPagePanel stands down;
    /// Haru, 2026-11-09: "IJKL in the menu read the persona stats not the menu").</summary>
    internal static volatile bool IncenseUp;

    /// <summary>
    /// LOCKDOWN's INCENSE list ("Caroline: Which incense do you want lit?"; Haru, 2026-11-09: it was silent) — <c>fclCmbCell</c> work
    /// + 0x2C = 0x12; the list object *(work + 0x2F8) (its input FUN_140E3BAC0, C:\p5r_re\scripts\lockdown_incense.out): + 4 short the
    /// step (0 choosing, 1 chosen, 2 back), + 8 int the cursor among the eight drawn, + 0x10 int the first row drawn, + 0xD8000 short
    /// the row count; row r at + (r + 1) × 0x18: u16 + 0 the incense's item id, + 4 its 0x14-byte record of the game's INCENSE TABLE
    /// (*0x1428DF318, count *0x1428DF320; FUN_140E3C290 copies it, lockdown_incense_fill.out) whose + 8 … + 0xC = what it adds to
    /// Strength, Magic, Endurance, Agility, Luck — the "Ma 11+1" the status page draws (Incense MA 0 1 0 0 0, the "2" ones 2, the
    /// mixed ones two stats; read live). The Persona going in stands on the status page beside it.
    /// </summary>
    private static Said? Incense(nint root)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbCell")), list = 0;
        int state = 0, cursor = 0, scroll = 0;
        short step = -1, count = 0;
        byte* r = stackalloc byte[0x18];
        if (work == 0 || !TryReadRaw(work + 0x2C, &state, 4) || state is not (CellIncense or CellUseItem)) return null;
        if (!TryReadRaw(work + 0x2F8, &list, 8) || list < 0x10000 || !TryReadRaw(list + 4, &step, 2) || step != 0
            || !TryReadRaw(list + 8, &cursor, 4) || !TryReadRaw(list + 0x10, &scroll, 4) || !TryReadRaw(list + 0xD8000, &count, 2)) return null;
        int row = cursor + scroll;
        if (count is < 1 or > 256 || (uint)row >= (uint)count || !TryReadRaw(list + (nint)(row + 1) * 0x18, r, 0x18)) return null;
        int item = *(ushort*)r;
        if (*(int*)(r + 4) != item || ItemText.ItemName(item) is not { } name) return null;   // the record is the incense's own
        int have = Math.Max(0, ItemData.Owned(item));
        string? description = ItemText.ItemDescription(item);
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        // the Persona going into lockdown, as the status page beside the list draws it, and what this incense adds to it
        string? persona = null, stats = null, gain = null;
        if (PersonaStatusPage.ShownFlags(PersonaStatusPage.Work) is not null && PersonaStatusPage.Fields(PersonaStatusPage.Work) is { } f
            && ItemText.Name(ItemText.SectionPersona, f.Id) is { } personaName)
        {
            persona = PersonaData.Arcana(f.Id) is { } arcana ? $"{personaName}, {arcana}, {ScreenWords.Level} {f.Level}" : $"{personaName}, {ScreenWords.Level} {f.Level}";
            stats = string.Join(", ", f.Stats.Select((v, i) => $"{StatNames[i]} {v}"));
            var ups = new List<string>();
            for (int i = 0; i < 5; i++)
                if (r[0xC + i] is > 0 and < 20) ups.Add(ModWords.Fill("ps.stat_rise", "{s1} {s2}, up {s3}", ("s1", StatNames[i]), ("s2", f.Stats[i]), ("s3", r[0xC + i])));
            if (ups.Count > 0) gain = $"{personaName}: {string.Join(", ", ups)}";
        }
        string line = ModWords.Fill("fus.name_have", "{s1}, have {s2}.", ("s1", name), ("s2", have)) + (gain != null ? $" {gain}." : "") + (description != null ? " " + Ended(description) : "")
                    + $" {ModWords.Of(row + 1, count)}.";
        int n = row, total = count;
        List<Battle.PanelCursor.Row> Rows()
        {
            var rows = new List<Battle.PanelCursor.Row> { VelvetData.Row(name, ModWords.Fill("item.have", "have {s1}", ("s1", have)), $"{ModWords.Of(n + 1, total)}") };
            if (gain != null) rows.Add(VelvetData.Row(gain));
            if (description != null) rows.Add(VelvetData.Row(description));
            if (persona != null) rows.Add(VelvetData.Row(persona, stats));
            rows.Add(VelvetData.PlayerRow());
            return rows;
        }
        return new Said($"incense|{row}|{item}|{have}|{gain}", intro, line, Rows, "incense");
    }

    // ---- the Gallows (Strengthen Persona) ----

    private static int _gallowsChosen = -1;

    /// <summary>
    /// THE GALLOWS — task <c>fclCmbGall</c>: work + 0x28 int state, 5 "Select a Persona to strengthen.", 7 "Select a Persona to
    /// sacrifice." (the first one drawn SELECTED, the cursor left on it), 8 the preview (the status page, tabs Sacrifice 0 /
    /// Result 1 at root + 0x5EA, the Confidant bonus at fclCombine + 0x2BC — <see cref="Preview"/>). Both lists = MouseWork
    /// slot 0x18, the stock in slot order; a Persona in Lockdown is drawn "N/A" (2026-10-21).
    /// </summary>
    private static Said? Gallows(nint root)
    {
        nint node = TaskRegistry.FindNode("fclCmbGall");
        nint work = TaskRegistry.WorkOf(node);
        int state = 0;
        if (work == 0 || !TryReadRaw(work + 0x28, &state, 4) || (state != 5 && state != 7)) return null;
        if (VelvetData.MouseList(node, 0x18) is not { } list) return null;
        if (state == 5) _gallowsChosen = list.Cursor;                      // what the sacrifice step marks SELECTED
        if (PersonaData.Get(list.Cursor) is not { } persona) return null;
        string line = VelvetData.Persona(persona);
        if (PersonaData.InLockdown(list.Cursor)) line += ModWords.Get("fus.not_available", ", not available");
        if (state == 7 && list.Cursor == _gallowsChosen) line += ModWords.Get("fus.selected", ", selected");
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        int cursor = list.Cursor, count = list.Count;
        bool locked = PersonaData.InLockdown(cursor), chosen = state == 7 && cursor == _gallowsChosen;
        List<Battle.PanelCursor.Row> Rows() => new()
        {
            VelvetData.Row(persona.Name, persona.Arcana, $"{ScreenWords.Level} {persona.Level}", locked ? ModWords.Get("fus.not_available_item", "not available") : null,
                chosen ? ModWords.Get("fus.selected_item", "selected") : null,
                $"{ModWords.Of(cursor + 1, count)}"),
            VelvetData.PlayerRow(),
        };
        return new Said($"gallows{state}|{list.Cursor}", intro, $"{line}. {ModWords.Of(list.Cursor + 1, list.Count)}.", Rows, $"gallows{state}");
    }

    // ---- the Electric Chair (Itemize Persona) ----

    private static readonly nint ElectricTable = unchecked((nint)0x1428FFCA0L);
    private const uint FusionAlarm = 0x5000004B;

    /// <summary>
    /// THE ELECTRIC CHAIR — task <c>FCL_CMB_ELECT_TASK</c> (update FUN_140E90710): work + 0x28 int state, 7 = "Choose who to
    /// convert." (Persona → Result); rows of 0x18 at work + 0x40, each + 0 → the stock entry; the list object at work + 0x168,
    /// + 0x20 cursor, + 0x24 scroll. A row's RESULT is the game's own lookup FUN_140EA3160: u16 at *(0x1428FFCA0) + Persona id ×
    /// 0xC, + 4 during a FUSION ALARM (flag 0x5000004B) — checked against the screen (Izanagi-no-Okami Pic. → Mediarahan,
    /// Orpheus → Graceful Harp, Koppa Tengu → Breeze Ring, Hua Po → Ember Ring; 2026-10-21).
    /// 11 = VERIFY ("Verify the results."), 12 its Normal version during an alarm; 22 / 23 = COMPARE (N on a weapon or armor someone
    /// can wield: "Compare as you like."), 24 its closing (back to 11). A weapon or armor nobody who has joined can wield is HIDDEN
    /// as the game hides it — the list "UNKNOWN", the card "?????", "Cannot be created. No known wielder." (<see cref="ItemWielder"/>;
    /// Haru, 2026-11-05: Nekomata's said "becomes Pawzooka", and Compare said nothing).
    /// </summary>
    private static Said? ElectricChair(nint root)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("FCL_CMB_ELECT_TASK"));
        int state = 0, cursor = 0, scroll = 0;
        nint list = 0, table = 0, entry = 0;
        if (work == 0 || !TryReadRaw(work + 0x28, &state, 4)
            || state is not (7 or StateVerify or StateVerifyNormal or StateCompareOpen or StateCompare)) return null;
        if (!TryReadRaw(work + 0x168, &list, 8) || list < 0x10000 || !TryReadRaw(list + 0x20, &cursor, 4)
            || !TryReadRaw(list + 0x24, &scroll, 4)) return null;
        int row = cursor + scroll, count = 0;
        for (nint p = 0; count < 32 && TryReadRaw(work + 0x40 + (nint)count * 0x18, &p, 8) && p >= 0x10000; count++) { }
        if ((uint)row >= (uint)count || !TryReadRaw(work + 0x40 + (nint)row * 0x18, &entry, 8)) return null;
        if (PersonaData.At(entry) is not { } persona) return null;
        string line = VelvetData.Persona(persona);
        ushort item = 0, material = 0;
        // during an alarm, Tab on the verify screen turns the card to the NORMAL version (state 12; Tab again → 11)
        bool alarm = GameFlags.IsSet(FusionAlarm) == true && state != StateVerifyNormal;
        if (state == StateVerifyNormal) line = ModWords.Get("fus.normal_version", "Normal version. ") + line;
        nint record = TryReadRaw(ElectricTable, &table, 8) && table >= 0x10000 && persona.Id is > 0 and < 0x400
            ? table + (nint)persona.Id * 0xC : 0;
        // an empty cell is item 0: no name rather than item 0's
        string? result = record != 0 && TryReadRaw(record + (alarm ? 4 : 0), &item, 2) && item != 0 ? ItemText.ItemName(item) : null;
        // a weapon or armor nobody who has joined can wield: hidden as drawn; unreadable: no name (silence beats a spoiler)
        bool? known = result != null ? ItemWielder.Known(item) : null;
        bool hidden = known == false;
        if (known != true) result = null;
        if (record != 0) TryReadRaw(record + 8, &material, 2);
        string? materialName = material != 0 ? ItemText.ItemName(material) : null;
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        if (state is StateCompareOpen or StateCompare) return result != null ? Compare(work, intro, row, item, result) : null;
        if (result != null) line += ModWords.Fill("fus.becomes", ", becomes {s1}", ("s1", result));
        else if (hidden) line += ModWords.Get("fus.result_unknown", ", result unknown");
        if (PersonaData.InLockdownAt(entry)) line += ModWords.Get("fus.not_available", ", not available");
        // VERIFY ("Verify the results."; Q / E step through the same list): the result as its card draws it — its numbers, effect,
        // description, how many are owned and who can wield it (the stamp) — then the MATERIAL it costs (the table row's + 8: Black
        // Rock 0x20C4 for Orpheus, "Have x11").
        if (state is StateVerify or StateVerifyNormal)
        {
            var tail = new List<string>();
            if (result != null) tail.AddRange(ItemParts(item, owned: true, stamp: true));
            else if (hidden) tail.AddRange(new[] { ModWords.Get("fus.cannot_be_created", "Cannot be created"), ModWords.Get("fus.no_known_wielder", "No known wielder") });
            if (materialName != null) tail.Add(ModWords.Fill("fus.material_have", "Material: {s1}, have {s2}", ("s1", materialName), ("s2", Math.Max(0, ItemData.Owned(material)))));
            if (tail.Count > 0) line += ". " + string.Join(" ", tail.Select(Ended));
        }
        // I J K L (Haru, 2026-10-21: "make IJKL in Itemize Persona"): the Persona, the result, the material, the player.
        bool locked = PersonaData.InLockdownAt(entry);
        int n = row, resultItem = item, materialItem = material;
        string? shown = result;
        List<Battle.PanelCursor.Row> Rows()
        {
            var rows = new List<Battle.PanelCursor.Row>
            {
                VelvetData.Row(persona.Name, persona.Arcana, $"{ScreenWords.Level} {persona.Level}", locked ? ModWords.Get("fus.not_available_row", "not available") : null, $"{ModWords.Of(n + 1, count)}"),
            };
            if (shown != null) rows.Add(RowOf(ModWords.Fill("fus.becomes_2", "Becomes {s1}", ("s1", shown)), ItemParts(resultItem, owned: true, stamp: true)));
            else if (hidden) rows.Add(VelvetData.Row(ModWords.Get("fus.result_unknown_2", "Result unknown"), ModWords.Get("fus.cannot_be_created", "Cannot be created"), ModWords.Get("fus.no_known_wielder", "No known wielder")));
            if (materialName != null) rows.Add(RowOf(ModWords.Fill("fus.material", "Material: {s1}", ("s1", materialName)), ItemParts(materialItem, owned: true, stamp: false)));
            rows.Add(VelvetData.PlayerRow());
            return rows;
        }
        return new Said($"elect{state}|{row}|{alarm}", intro, $"{line.TrimEnd('.')}. {ModWords.Of(row + 1, count)}.", Rows, "elect");
    }

    private const int StateVerify = 11, StateVerifyNormal = 12, StateCompareOpen = 22, StateCompare = 23;

    /// <summary>
    /// COMPARE ("Compare as you like."; FUN_140E90710 case 0xB on N, then 0x16 → 0x17): the member *(int*)*(work + 0x180) — the
    /// result's first wielder on opening, Q / E through the others who can equip it (1 Haru, then 2 Ryuji, live 2026-11-05) — his
    /// item in the result's slot over the result, each with its numbers, effect and description; the result's numbers up or down
    /// against his, as the game's arrows.
    /// </summary>
    private static Said? Compare(nint work, string intro, int row, int item, string result)
    {
        nint at = 0;
        int member = 0;
        if (!TryReadRaw(work + 0x180, &at, 8) || at < 0x10000 || !TryReadRaw(at, &member, 4) || member is < 1 or > 10
            || Party.Name(member) is not { } who) return null;
        int slot = ((item >> 12) & 0xF) switch
        {
            ItemData.TypeMelee => 0, ItemData.TypeRanged => 1, ItemData.TypeArmor => 2, ItemData.TypeAccessory => 3, ItemData.TypeOutfit => 4,
            _ => -1,
        };
        if (slot < 0) return null;
        int worn = Party.Equipped(member, slot);
        string? wornName = worn > 0 ? ItemText.ItemName(worn) : null;
        // "nothing" only for an empty slot: an unreadable one says nothing (review, 2026-11-05)
        if (worn < 0 || worn > 0 && wornName == null) return null;
        var wornParts = wornName != null ? ItemParts(worn, owned: false, stamp: false) : new List<string>();
        var resultParts = ItemParts(item, owned: false, stamp: false, against: wornName != null ? ItemData.Stats(worn) : null);
        string wornText = wornName != null ? string.Join(" ", new[] { wornName }.Concat(wornParts).Select(Ended)) : ModWords.Get("camp.eq.nothing", "nothing") + ".";
        string line = ModWords.Fill("fus.compare_line", "{s1}. Equipped: {s2} Result: {s3}", ("s1", who), ("s2", wornText), ("s3", string.Join(" ", new[] { result }.Concat(resultParts).Select(Ended))));
        List<Battle.PanelCursor.Row> Rows() => new()
        {
            VelvetData.Row(who),
            wornName != null ? RowOf(ModWords.Fill("fus.equipped", "Equipped: {s1}", ("s1", wornName)), wornParts) : VelvetData.Row(ModWords.Get("fus.equipped_nothing", "Equipped: nothing")),
            RowOf(ModWords.Fill("fus.result", "Result: {s1}", ("s1", result)), resultParts),
        };
        return new Said($"electcmp|{row}|{member}", intro, line, Rows, "electcmp");
    }

    /// <summary>An item as the Velvet cards draw it: its numbers ("Defense 120, Evasion 20"; with <paramref name="against"/>, each
    /// "up" or "down" against those, as the arrows), its effect ("Agility +3"), its description, how many are owned
    /// (<paramref name="owned"/>) and who can wield it (<paramref name="stamp"/>: "Wielder: Men-only") — each without a closing full
    /// stop.</summary>
    private static List<string> ItemParts(int item, bool owned, bool stamp, List<(string Label, int Value)>? against = null)
    {
        var parts = new List<string>();
        var stats = ItemData.Stats(item);
        if (stats.Count > 0)
            parts.Add(string.Join(", ", stats.Select((s, i) => $"{s.Label} {s.Value}"
                + (against != null && i < against.Count && against[i].Value != s.Value ? (s.Value > against[i].Value ? ModWords.Get("camp.eq.up", " up") : ModWords.Get("camp.eq.down", " down")) : ""))));
        if (ItemData.Effect(item) is { } effect) parts.Add(effect);
        if (ItemText.ItemDescription(item)?.Trim().TrimEnd('.') is { Length: > 0 } text) parts.Add(text);
        if (owned) parts.Add(ModWords.Fill("fus.have", "Have {s1}", ("s1", Math.Max(0, ItemData.Owned(item)))));
        if (stamp && ItemWielder.Stamp(item) is { Length: > 0 } wielder) parts.Add(ModWords.Fill("fus.wielder", "Wielder: {s1}", ("s1", wielder)));
        return parts;
    }

    /// <summary>A row: its head, then the parts.</summary>
    private static Battle.PanelCursor.Row RowOf(string head, List<string> parts) => VelvetData.Row(new string?[] { head }.Concat(parts).ToArray());

    /// <summary>The text with one full stop at its end.</summary>
    private static string Ended(string text) => text.EndsWith('.') || text.EndsWith('!') || text.EndsWith('?') ? text : text + ".";

    /// <summary>The Gallows' state when its preview (8) or one of its lists (5, 7) is up, else -1.</summary>
    private static int GallowsState()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbGall"));
        int state = -1;
        return work != 0 && TryReadRaw(work + 0x28, &state, 4) ? state : -1;
    }

    /// <summary>"Eligor, Emperor, level 16, new, level too high" — with the reasons the game would refuse it.</summary>
    private static string ResultNote(PersonaData.Entry result, bool isNew)
    {
        string note = VelvetData.Persona(result);
        if (isNew) note += ModWords.Get("fus.new", ", new");
        if (Party.Stats(1) is { } me && result.Level > me.Level) note += ModWords.Get("fus.level_too_high", ", level too high");
        if (InStock(result.Id)) note += ModWords.Get("fus.already_owned", ", already owned");
        return note;
    }

    private static bool InStock(int personaId)
    {
        for (int i = 0; i < 12; i++)
            if (PersonaData.Get(i) is { } p && p.Id == personaId) return true;
        return false;
    }

    // ---- the result preview (1st / 2nd / Result) ----

    private static Said? Preview(nint root)
    {
        // The page itself (and its LT Background page) is read by the shared PersonaStatusPage; X Skills
        // browsing returns null there (PersonaSkillCursor speaks).
        nint status = PersonaStatusPage.Work;
        if (PersonaStatusPage.ShownFlags(status) is not { } sflags) return null;

        // With normal fusion open only its PREVIEW (state 7) is this page; in the pickers the page is
        // fading out (it read the result once more, untagged, on the way back).
        // State 9 is a picker's PERSONA STATS page (N), Q / E stepping through the stock: it was read by no one, silent on opening
        // and at every step (Haru, 2026-11-04: "the IJKL work but they don't auto read"); it has no tabs.
        nint lowWork = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbLowSpread"));
        int lowState = 0;
        if (lowWork != 0 && (!TryReadRaw(lowWork + 0x20, &lowState, 4) || lowState is not (PreviewState or PickerStatsState))) return null;
        // The Gallows' preview has two tabs, Sacrifice and Result (with the Confidant bonus); in its lists the page is not this.
        int gallows = GallowsState();
        if (gallows is 5 or 7) return null;
        // Network Fusion's preview (state 15) has Normal Fusion's tabs: 1st = the offered Persona, 2nd = the other player's. So has
        // FUSE BY RESULT's (its list under it, fclCmbSearch): the Result tab draws the Confidant bonus, "Level up!!" and the open
        // slots, read nowhere (Haru, 2026-11-04: "the bonus exp you'll get doesn't read unlike the normal fusing"; live: Ame-no-Uzume,
        // root + 0x5EA = 2 on Result, fclCombine + 0x2BC = 4,067 as drawn, 4 to inherit).
        // Not on a page with bit 0x10000: the pickers' tabless Persona Stats page (Q / E through the stock) has it (0x12BDA), Fuse by
        // Result's tabbed preview has not (0x2B9A) — a page like the former under the Search list would take a stale tab (review,
        // 2026-11-05).
        bool search = lowWork == 0 && (sflags & StockPageBit) == 0 && TaskRegistry.FindNode("fclCmbSearch") != 0;
        // ADVANCED FUSION's preview (fclCmbHighSpread state 5): a tab per material, then Result — Tam Lin's "1st · 2nd · 3rd · Result", root + 0x5EA = 3
        // on Result, fclCombine + 0x2BC = 11,115 as drawn (Haru, 2026-11-11: "in the advance fusion the exp bonis doesn't read like the other types")
        ushort onPage = 0;
        TryReadRaw(status + 0x42, &onPage, 2);
        int advancedMaterials = lowWork == 0 ? AdvancedPreviewMaterials(onPage, VelvetData.Tab(root)) : -1;
        short tab = lowWork != 0 && lowState == PreviewState || search || gallows == 8 || PublicState() == PubPreview || advancedMaterials > 0
            ? VelvetData.Tab(root) : (short)-1;
        // the tabs' words as drawn (COMBINE\CMBFILE.PAK spd_p5_velvet_list_01: 115 Sacrifice, 116 the ordinal's suffix, 117 Result; RE §153)
        bool resultTab = gallows == 8 ? tab == 1 : advancedMaterials > 0 ? tab == advancedMaterials : tab == 2;
        string head = resultTab ? ScreenWords.Get("velvet.result", "Result")
            : gallows == 8 ? tab == 0 ? ScreenWords.Get("velvet.sacrifice", "Sacrifice") : ""
            : advancedMaterials > 0 ? tab >= 0 && tab < advancedMaterials && tab < Ordinals.Length ? Ordinal(tab) : ""
            : tab is 0 or 1 ? Ordinal(tab) : "";
        _previewScreen = OnCompendiumPage() ? "cpdpage" : lowWork != 0 ? (lowState == PickerStatsState ? "pickstats" : "fusepreview")
            : gallows == 8 ? "gallowspreview" : search ? "searchpreview" : advancedMaterials > 0 ? "advpreview" : PublicState() == PubPreview ? "pubpreview" : "preview";

        // The Gallows draws "BONUS EXP n" (with "CONFIDANT RANK n" only when a Confidant adds to it: Orpheus 1,137, Hua Po 28,325
        // with none) — not the fusion's Confidant bonus wording (2026-10-21).
        Func<uint, string?>? bonus = !resultTab ? null : gallows == 8 ? GallowsBonus : ConfidantBonus;

        // The page and its rows (a message read per skill) were built on every 40 ms poll and used only when their key changed:
        // now kept while the page, its flags and the tab stay, and built again twice a second (full review, 2026-10-26).
        // (and the Persona: Q / E step to another on the same page)
        long now = Environment.TickCount64;
        ushort shown = 0;
        TryReadRaw(status + 0x42, &shown, 2);
        if (_preview.Said is { } cached && _preview.Status == status && _preview.Flags == sflags && _preview.Head == head
            && _preview.Tab == tab && _preview.Gallows == (gallows == 8) && _preview.Persona == shown && now - _preview.At < PreviewEveryMs)
        {
            if (_preview.Context != null) { StatusContext = _preview.Context; _panelShown = true; }
            return WithLook(cached, status, sflags);
        }
        var said = PreviewPage(status, sflags, head, tab, gallows, resultTab, bonus);
        _preview = (status, sflags, head, tab, gallows == 8, shown, now, said, _panelShown ? StatusContext : null);
        return WithLook(said, status, sflags);
    }

    /// <summary>What the Persona on the page looks like, last (then the page's keys, KeyHelp): Haru, 2026-11-05. Not on its Background
    /// view (the lore is that page), not for an unregistered entry (<see cref="PersonaDescriptions.OnPage"/>). The silhouette rule is the
    /// fusion PREVIEW's: the Compendium draws a registered Persona in full whatever Joker's level (Izanagi-no-Okami, level 80, at Joker's
    /// 28: screenshot 2882) - with the rule there, every Persona above his level lost its look (Haru, 2026-11-13: "the DLC personas ...
    /// don't have descriptions").</summary>
    private static Said? WithLook(Said? said, nint status, uint sflags) =>
        said is { } s && !s.Key.StartsWith("background|") && LookShown(status) && PersonaDescriptions.OnPage(status, sflags) is { } look   // lang: mod text
            ? s with { Line = PersonaLooks.After(s.Line, look) } : said;

    /// <summary>Whether the game DRAWS this Persona's picture on the status page up now: always on the Compendium's page, else not as
    /// the preview's silhouette. ONE rule for the page's line and its I J K L Description row (StatusPagePanel) - the row kept the
    /// silhouette rule alone, and a DLC Persona above Joker's level lost its row on the Compendium page (Haru, 2026-11-27: "we checked
    /// it before and I don't know why it didn't get fixed").</summary>
    internal static bool LookShown(nint status) => OnCompendiumPage() || !Silhouette(status);

    private static bool OnCompendiumPage() => CpdState(TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbCpd"))) == CpdPage;

    /// <summary>The preview draws a Persona above Joker's level as a black SILHOUETTE — its name and numbers shown, its look not (Haru's
    /// Naga, level 24 at Joker's 15, 2026-11-05): no description then. The same test as the lists' "level too high". A read that
    /// fails counts as a silhouette: silence beats a look the game hides (review, the night of 2026-11-06).</summary>
    internal static bool Silhouette(nint status) =>
        PersonaStatusPage.Fields(status) is not { } f || Party.Stats(1) is not { } me || f.Level > me.Level;

    private const int PreviewState = 7, PickerStatsState = 9;     // fclCmbLowSpread work + 0x20
    private const uint StockPageBit = 0x10000;                    // the status page's flags on the pickers' Persona Stats page

    // The Compendium's Persona page (its task's state 6). Its keys - drawn on it and said nowhere until buying a Persona back was found by chance (the night
    // of 2026-11-03, screenshot 2645) - are KeyHelp's "fusion.cpdpage", said as it opens.
    private const short CpdPage = 6;

    private static (nint Status, uint Flags, string Head, short Tab, bool Gallows, ushort Persona, long At, Said? Said, PageContext? Context) _preview;
    private const long PreviewEveryMs = 500;

    private static Said? PreviewPage(nint status, uint sflags, string head, short tab, int gallows, bool resultTab,
                                     Func<uint, string?>? bonus)
    {
        if (PersonaStatusPage.Read(status, sflags, head, bonus) is not { } page) return null;
        if (page.Key.StartsWith("background|")) return new Said(page.Key, "", page.Line);   // lang: mod text
        // The page itself is read like the battle's Persona panel (Haru, 2026-10-18): its first row now, the rest on I J K L
        // (StatusPagePanel, with this tab's head and the Result's Confidant bonus).
        string key = $"preview|{tab}|{page.Key}";
        Func<uint, string?>? extra = bonus;
        // The fusion Result page draws an OPEN slot per skill to inherit (Haru, 2026-10-21: say it after the level) — not the Gallows'.
        string? inherit = resultTab && gallows != 8 ? InheritCount() : null;
        if (Battle.BattlePanels.PersonaRows(status, sflags, head, extra, inherit) is not { Count: > 0 } rows)
            return new Said(key, "", page.Line);
        StatusContext = new(head, extra, inherit);
        _panelShown = true;
        return new Said(key, "", rows[0].Text);
    }

    // ---- the status page's context for its IJKL rows (StatusPagePanel reads it) ----

    /// <summary>The preview's tab head ("1st", "2nd", "Result") and the Result's Confidant bonus.</summary>
    internal sealed record PageContext(string Head, Func<uint, string?>? Extra, string? AfterLevel = null);

    /// <summary>
    /// "3 skills to inherit" — the fusion's own count: <c>fclCombine</c> work + 0x28 → its fusion data, + 0x536 short = what the
    /// skill-inheritance screen is opened with ("Choose N": FUN_140ED8130 state 0x13 passes data + 0x720, whose + 0x14 = + 0x534 / 6
    /// candidates / to choose, to FUN_1415EF3E0 → SHD_PERSONA_SKILL_ADD + 0x34). Jack Frost's Result: 3, three OPEN slots drawn
    /// (2026-10-21, Network Fusion).
    /// </summary>
    private static string? InheritCount()
    {
        nint combine = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCombine")), data = 0;
        short n = 0;
        if (combine == 0 || !TryReadRaw(combine + 0x28, &data, 8) || data < 0x10000 || !TryReadRaw(data + 0x536, &n, 2)) return null;
        return n is >= 1 and <= 8 ? n == 1 ? ModWords.Get("fus.1_skill_to_inherit", "1 skill to inherit") : ModWords.Fill("fus.skills_to_inherit", "{s1} skills to inherit", ("s1", n)) : null;
    }

    /// <summary>Set while the fusion PREVIEW shows the status page, else null: <see cref="StatusPagePanel"/> builds its rows with it.</summary>
    internal static volatile PageContext? StatusContext;
    private static bool _panelShown;                       // set by Preview in this poll

    /// <summary>The Result tab's Confidant bonus: <c>fclCombine</c> work + 0x2BC.</summary>
    private static string? ConfidantBonus(uint next)
    {
        nint combine = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCombine"));
        uint bonus = 0;
        if (combine == 0 || !TryReadRaw(combine + 0x2BC, &bonus, 4) || bonus is 0 or >= 10_000_000) return null;
        return ModWords.Fill("fus.coop_bonus", "Confidant bonus {s1} {s2}", ("s1", ModWords.Number(bonus)), ("s2", ScreenWords.Exp)) + (bonus >= next && next > 0 ? ModWords.Get("fus.level_up", ", level up") : "");
    }

    /// <summary>The Gallows' Result: "bonus EXP 28,325, level up" (the same field, fclCombine + 0x2BC).</summary>
    private static string? GallowsBonus(uint next)
    {
        nint combine = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCombine"));
        uint bonus = 0;
        if (combine == 0 || !TryReadRaw(combine + 0x2BC, &bonus, 4) || bonus is 0 or >= 10_000_000) return null;
        return ModWords.Fill("fus.bonus_exp", "bonus EXP {s1}", ("s1", ModWords.Number(bonus))) + (bonus >= next && next > 0 ? ModWords.Get("fus.level_up", ", level up") : "");
    }

    // ---- skill inheritance ----

    private static nint _inheritWork;
    private static List<ushort> _inheritChosen = new();
    private static nint _maxHpAskedFor;
    private static long _maxHpAskedAt;
    private const long MaxHpWaitMs = 400;   // then "% HP", as before: the game's scripts may not take the call

    private static Said? Inheritance(nint root)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("SHD_PERSONA_SKILL_ADD"));
        // gone: forget it — the next fusion's screen can land on the same address and opened with "X taken back" (full review,
        // 2026-10-26)
        // the max HP asked for this opening goes too: a reused address asked nothing new and kept a max HP from before a
        // level-up (review, 2026-10-29)
        if (work == 0) { _maxHpAskedFor = 0; if (_inheritWork != 0) (_inheritWork, _inheritChosen) = (0, new()); return null; }
        byte state = 0;
        if (!TryReadRaw(work + 2, &state, 1)) return null;
        if (state == TraitListState) return TraitSelect(work);
        // still opening (0 – 4: "Skill select … Agi" was said over the trait list, Haru's log 03:21:53), or between the trait and the skill list (6, 7): FUN_1415B08D0
        if (state < SkillListState) return null;
        nint rows = 0;
        int count = 0, toChoose = 0, chosenCount = 0;
        ushort row = 0, top = 0;
        // + 0x6A is the cursor's row in the SIX drawn, + 0x6C the first row drawn: past six skills the list scrolls (11 skills,
        // the cursor on Endure = 5 + 4; reading + 0x6A alone said Bufu / Mamudo / Marin Karin over and over — Haru, 2026-10-21).
        if (!TryReadRaw(work + 0x18, &rows, 8) || rows < 0x10000 || !TryReadRaw(work + 0x30, &count, 4)
            || !TryReadRaw(work + 0x34, &toChoose, 4) || !TryReadRaw(work + 0x5C, &chosenCount, 4)
            || !TryReadRaw(work + 0x6A, &row, 2) || !TryReadRaw(work + 0x6C, &top, 2)) return null;
        int cursor = top + row;
        if (count is <= 0 or > 64 || cursor >= count || chosenCount is < 0 or > 8) return null;
        // the HP costs as the screen draws them, from Joker's max HP asked once as the screen opens (a moment's wait for the answer)
        long now = Environment.TickCount64;
        if (work != _inheritWork && work != _maxHpAskedFor) { (_maxHpAskedFor, _maxHpAskedAt) = (work, now); PartyMaxHp.Ask(1); }
        int? maxHp = PartyMaxHp.Since(1, _maxHpAskedAt);
        if (maxHp == null && work == _maxHpAskedFor && now - _maxHpAskedAt < MaxHpWaitMs) return null;

        var chosen = new List<ushort>();
        for (int i = 0; i < chosenCount; i++)
        {
            ushort c = 0;
            if (TryReadRaw(work + 0x4A + i * 2, &c, 2)) chosen.Add(c);
        }
        ushort skill = 0;
        if (!TryReadRaw(rows + (nint)cursor * 0xC + 2, &skill, 2) || ItemText.Name(ItemText.SectionSkill, skill) is not { } name) return null;

        string intro = ModWords.Fill("fus.skill_select_which_skills", "Skill select. Which skills do you want to inherit? Choose {s1}. ", ("s1", toChoose));
        if (work == _inheritWork && !chosen.SequenceEqual(_inheritChosen))
        {
            // A chose a skill or B took one back: say only which, and how many are chosen now.
            var added = chosen.Except(_inheritChosen).ToList();
            var removed = _inheritChosen.Except(chosen).ToList();
            _inheritChosen = chosen;
            ushort which = added.Count > 0 ? added[0] : removed.Count > 0 ? removed[0] : skill;
            string skillName = ItemText.Name(ItemText.SectionSkill, which) ?? name;
            string change = added.Count > 0 ? ModWords.Fill("fus.chosen", "{s1} chosen", ("s1", skillName)) : ModWords.Fill("fus.taken_back", "{s1} taken back", ("s1", skillName));
            return new Said($"inherit|{cursor}|{chosenCount}", intro, $"{change}, {ModWords.Of(chosenCount, toChoose)}.");
        }
        _inheritWork = work;
        _inheritChosen = chosen;

        string line = name;
        if (PersonaSkillCursor.Cost(skill, maxHp) is { } cost) line += $", {cost}";
        if (chosen.Contains(skill)) line += ModWords.Get("fus.chosen_2", ", chosen");
        line += $". {ModWords.Of(cursor + 1, count)}.";
        if (MessagePanel.ReadMessage(8, skill) is { } help) line += " " + help;
        return new Said($"inherit|{cursor}|{chosenCount}", intro, line);
    }

    // ---- the trait (Royal) ----

    /// <summary>
    /// SELECT TRAIT — "Which trait will you select?", before the skill list, in the same task (Haru, 2026-11-04: "it doesn't read at all"; the reader read the skill list
    /// under it). SHD_PERSONA_SKILL_ADD's update (FUN_1415B08D0, skill_add_update_1104.out) switches on the byte at work + 2: 5 = this list (count int + 0x40, cursor
    /// short + 0x6E, its first row drawn + 0x70, six drawn), a confirm sets + 0x48 and goes on to 6 → 8, the skill list; Back leaves. + 0x38 → int[] the traits in the
    /// screen's order. Live on Makami (Shiisaa + Ame-no-Uzume): 79 Thermal Conduct, 94 Skillful Technique, 166 Atomic Bloodline (NAME.TBL section 5), two Down
    /// presses moved + 0x6E 0 → 1 → 2 with the screen drawn (screenshots 2652, 2653); the description drawn is the trait's help, as on every Persona page.
    /// </summary>
    private const byte TraitListState = 5, SkillListState = 8;

    private static Said? TraitSelect(nint work)
    {
        nint ids = 0;
        int count = 0, trait = 0;
        short cursor = 0, top = 0;
        if (!TryReadRaw(work + 0x38, &ids, 8) || ids < 0x10000 || !TryReadRaw(work + 0x40, &count, 4) || count is < 1 or > 8
            || !TryReadRaw(work + 0x6E, &cursor, 2) || !TryReadRaw(work + 0x70, &top, 2)) return null;
        int row = cursor + top;
        if ((uint)row >= (uint)count || !TryReadRaw(ids + (nint)row * 4, &trait, 4)) return null;
        // a BONUS trait (Regent's Ultimate Vessel: a Treasure Demon's fusion offers more) carries 0x40000 on its id, the screen drawing "BONUS"
        // before its name; read as an id it was no trait, and three of five rows said nothing (Haru, 2026-11-04: "they have extra word")
        bool bonus = (trait & BonusTrait) != 0;
        if (PersonaData.TraitOfId(trait & ~BonusTrait) is not { } t) return null;
        string line = $"{t.Name}{(bonus ? ", " + ModWords.Get("fusion.bonus", "bonus") : "")}. {ModWords.Of(row + 1, count)}.{(t.Help is { } help ? " " + help : "")}";
        return new Said($"trait|{work:X}|{row}|{trait}", ModWords.Get("fus.select_trait_which_trait", "Select Trait. Which trait will you select? "), line);
    }
    private const int BonusTrait = 0x40000;   // read live: 0x40049 Skillful Combo, 0x40036 Mighty Gaze, 0x4005E Skillful Technique; 0x4E Foul Odor plain

    // ---- Advanced Fusion (Group Guillotine) ----

    private static readonly string[] Ordinals = { "1st", "2nd", "3rd", "4th", "5th", "6th" };
    /// <summary>A material tab's ordinal as the game's language writes it: English's own words, else the number with the drawn suffix
    /// (velvet_list_01 116: 1er, 1°, 1., 1.º, 1体目, 1번, 1个); French's later ones "2e" (Ruling: the sheet draws only "er").</summary>
    private static string Ordinal(int tab) => GameLanguage.Code switch   // lang: id
    {
        "EN" => Ordinals[tab],
        "FR" => tab == 0 ? "1er" : $"{tab + 1}e",
        _ => $"{tab + 1}{ScreenWords.Get("velvet.ordinal", "")}",
    };
    private const int AdvancedPreviewState = 5;

    /// <summary>On Advanced Fusion's PREVIEW (fclCmbHighSpread state 5, the chosen result's page): how many materials its recipe has —
    /// the preview's tabs are one per material, then Result. The list is gone there (its MouseWork slot 0x18 empty, live 2026-11-11): the row
    /// is the one the list last had (<see cref="_advancedRow"/>), and it counts only when the Persona on the page is THIS tab's — tab k the
    /// recipe's material k, the tab after them the result (a material alone can be another recipe's too: the second review, 2026-11-11).
    /// -1 elsewhere or when it cannot be read.</summary>
    private static int AdvancedPreviewMaterials(ushort onPage, short tab)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbHighSpread")), recipe = 0;
        int state = 0, row = _advancedRow;
        ushort result = 0;
        if (work == 0 || (uint)row >= 0x30 || tab < 0 || !TryReadRaw(work + 0x20, &state, 4) || state != AdvancedPreviewState) return -1;
        if (!TryReadRaw(work + 0xC10 + (nint)row * 0x2C0 + 0x20, &recipe, 8) || recipe < 0x10000 || !TryReadRaw(recipe, &result, 2)) return -1;
        ushort tabs = 0;
        int n = 0;
        for (; n < 6; n++)
        {
            ushort m = 0;
            if (!TryReadRaw(recipe + 0xC + n * 2, &m, 2) || m == 0) break;
            if (n == tab) tabs = m;
        }
        if (tab == n) tabs = result;
        return n >= 2 && tab <= n && onPage == tabs ? n : -1;
    }
    private static volatile int _advancedRow = -1;   // the Result list's highlighted row, as Advanced last read it

    /// <summary>
    /// ADVANCED FUSION — task <c>fclCmbHighSpread</c> (update FUN_140EA9070, C:\p5r_re\scripts\high_spread.out): work + 0x20 int
    /// state, 4 = the Result list ("Which Persona are you making?"), MouseWork slot 0x18. RESULTS = 0x30 stock-layout entries at
    /// work + 0x28 + row × 0x30; each row's block at work + 0xC10 + row × 0x2C0: + 0x20 → its RECIPE (the game's special-fusion
    /// record: + 0 the result id, + 0xC u16 material ids, 0 ends — Flauros ← Berith, Eligor, Orobas), + 0x88 int how many materials
    /// are SUMMONED from the compendium, + 0x8C their price (Berith ¥3,225), + 0x94 their entries. A material is drawn as owned
    /// (in the stock), with a ¥ (registered: summoned), or greyed (neither); a result NEW = not registered (2026-10-21, slot 15).
    /// </summary>
    private static Said? Advanced(nint root)
    {
        nint node = TaskRegistry.FindNode("fclCmbHighSpread");
        nint work = TaskRegistry.WorkOf(node);
        int state = 0;
        bool read = work != 0 && TryReadRaw(work + 0x20, &state, 4);
        if (!read || state is not (4 or AdvancedPreviewState)) _advancedRow = -1;   // the screen went: its row with it (the second review)
        if (!read || state != 4) return null;
        if (VelvetData.MouseList(node, 0x18) is not { } list) return null;
        int row = list.Cursor, count = list.Count;
        if ((uint)row >= 0x30) return null;                     // the results array's own size
        _advancedRow = row;
        if (PersonaData.At(work + 0x28 + (nint)row * 0x30) is not { } result) return null;
        nint block = work + 0xC10 + (nint)row * 0x2C0, recipe = 0;
        int summoned = 0;
        uint cost = 0;
        TryReadRaw(block + 0x88, &summoned, 4);
        TryReadRaw(block + 0x8C, &cost, 4);
        var needs = new List<string>();
        var stock = PersonaData.StockLevels();
        ushort first = 0;
        if (TryReadRaw(block + 0x20, &recipe, 8) && recipe >= 0x10000 && TryReadRaw(recipe, &first, 2) && first == result.Id)
            for (int i = 0; i < 6; i++)
            {
                ushort m = 0;
                if (!TryReadRaw(recipe + 0xC + i * 2, &m, 2) || m == 0) break;
                needs.Add(Material(m, stock, summoned == 1 ? cost : 0));
            }
        var head = new List<string?> { result.Name, result.Arcana, $"{ScreenWords.Level} {result.Level}" };
        if (!PersonaData.Registered(result.Id)) head.Add(ModWords.Get("camp.eq.new", "new"));
        if (stock.ContainsKey(result.Id)) head.Add(ModWords.Get("fus.owned", "owned"));
        if (Party.Stats(1) is { } me && result.Level > me.Level) head.Add(ModWords.Get("fus.level_too_high_2", "level too high"));
        string line = string.Join(", ", head.Where(h => h != null)) + $". {ModWords.Of(row + 1, count)}.";
        if (needs.Count > 0) line += ModWords.Fill("craft.needs_line", " Needs {s1}.", ("s1", string.Join("; ", needs)));
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        head.Add($"{ModWords.Of(row + 1, count)}");
        List<Battle.PanelCursor.Row> Rows() => new()
        {
            VelvetData.Row(head.ToArray()),
            NeedsRow(needs),
            VelvetData.PlayerRow(),
        };
        return new Said($"advanced|{row}|{result.Id}", intro, line, Rows, "advanced");
    }

    /// <summary>"Needs Berith, …; Eligor, …." — I / K read it whole, J / L one material at a time.</summary>
    private static Battle.PanelCursor.Row NeedsRow(List<string> needs)
        => needs.Count == 0 ? VelvetData.Row(ModWords.Get("fus.no_materials_shown", "No materials shown")) : new(ModWords.Fill("fus.needs_row", "Needs {s1}.", ("s1", string.Join("; ", needs))), needs);

    /// <summary>A fusion material as the list draws it: "Berith, Hierophant, level 9, from the compendium for 3,225 yen" ·
    /// "Eligor, Emperor, level 16, you don't have it" · "…, you have it" (Haru: "x you have y").</summary>
    private static string Material(int id, Dictionary<int, int> stock, uint summonCost)
    {
        string name = ItemText.Name(ItemText.SectionPersona, id) ?? ModWords.Fill("fus.persona", "Persona {s1}", ("s1", id));
        var parts = new List<string> { name };
        if (PersonaData.Arcana(id) is { } arcana) parts.Add(arcana);
        if (stock.TryGetValue(id, out int own))
        {
            parts.Add($"{ScreenWords.Level} {own}");
            parts.Add(ModWords.Get("fus.you_have_it", "you have it"));
        }
        else
        {
            if (PersonaData.BaseLevel(id) is { } level) parts.Add($"{ScreenWords.Level} {level}");
            parts.Add(PersonaData.Registered(id)
                ? summonCost > 0 ? ModWords.Fill("fus.from_cpd_for", "from the compendium for {s1} {s2}", ("s1", summonCost), ("s2", ScreenWords.Yen)) : ModWords.Get("fus.from_cpd", "from the compendium")
                : ModWords.Get("fus.you_don_t_have", "you don't have it"));
        }
        return string.Join(", ", parts);
    }

    // ---- fuse by result ----

    private static Said? Search(nint root)
    {
        nint node = TaskRegistry.FindNode("fclCmbSearch");
        nint work = TaskRegistry.WorkOf(node);
        if (work == 0 || VelvetData.MouseList(node, 0x18) is not { } list) return null;
        nint row = work + 0x1C + (nint)list.Cursor * 0x278;
        if (PersonaData.At(row) is not { } result) return null;
        // Haru, 2026-10-21: "the same IJKL thing in Fuse by Result" as Advanced Fusion — the result (new, too high, n of N), then
        // what it needs and whether it is owned (the two materials are stock-layout entries at + 0x30 / + 0x60).
        var stock = PersonaData.StockLevels();
        var head = new List<string?> { result.Name, result.Arcana, $"{ScreenWords.Level} {result.Level}" };
        if (!PersonaData.Registered(result.Id)) head.Add(ModWords.Get("camp.eq.new", "new"));
        if (Party.Stats(1) is { } me && result.Level > me.Level) head.Add(ModWords.Get("fus.level_too_high_2", "level too high"));
        var needs = new List<string>();
        foreach (int off in new[] { 0x30, 0x60 })
            if (PersonaData.At(row + off) is { } m) needs.Add(Material(m.Id, stock, 0));
        int cursor = list.Cursor, count = list.Count;
        string line = string.Join(", ", head.Where(h => h != null)) + $". {ModWords.Of(cursor + 1, count)}.";
        if (needs.Count > 0) line += ModWords.Fill("craft.needs_line", " Needs {s1}.", ("s1", string.Join("; ", needs)));
        string intro = VelvetData.Bubble(root) is { } b ? b + " " : "";
        head.Add($"{ModWords.Of(cursor + 1, count)}");
        List<Battle.PanelCursor.Row> Rows() => new()
        {
            VelvetData.Row(head.ToArray()),
            NeedsRow(needs),
            VelvetData.PlayerRow(),
        };
        return new Said($"search|{list.Cursor}|{result.Id}", intro, line, Rows, "search");
    }

    // ---- Network Fusion (Public Execution) ----

    private const int PubOffer = 8, PubCreate = 12, PubPreview = 15;
    private static int _pubOffered = -1;                   // the offered stock slot last polled in the Create list

    /// <summary>The Network Fusion's state (<c>fclCmbPublic</c> work + 0x28), -1 when it is not open.</summary>
    private static int PublicState()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbPublic"));
        int state = -1;
        return work != 0 && TryReadRaw(work + 0x28, &state, 4) ? state : -1;
    }

    /// <summary>
    /// NETWORK FUSION ("Public Execution") — task <c>fclCmbPublic</c> (created by FUN_140EB4150, update FUN_140EB4490,
    /// C:\p5r_re\scripts\cmb_public_update.out; work 0x1AF0 bytes): work + 0x28 int state. 8 = "Select Persona to Offer" (Igor:
    /// "Choose who to send."): the stock in slot order, MouseWork slot 0x20. 12 = "Select Persona to Create" ("Choose a Persona
    /// to create."): the OFFERED Persona = stock slot work + 0x1994 (Q / E change it, and the whole list with it); six rows on
    /// slot 0x20, each another player's Persona (0x30 stock-layout entries at work + 0x19A8) and the RESULT with it (work + 0x158
    /// + row × 0x94: u32 flags — 0x2 on exactly the results above the protagonist's level, 10 rows — then the stock layout); a
    /// result drawn NEW = not registered (Slime NEW with flags 0). 15 = the preview (<see cref="Preview"/>: 1st / 2nd / Result).
    /// The rest (skill inheritance, "Are you certain…", the fusion) is the shared flow; once a day: "This execution's special…"
    /// (2026-10-21, slot 15, online).
    /// </summary>
    private static Said? Network(nint root)
    {
        nint node = TaskRegistry.FindNode("fclCmbPublic");
        nint work = TaskRegistry.WorkOf(node);
        int state = 0;
        if (work == 0 || !TryReadRaw(work + 0x28, &state, 4) || state != PubCreate) _pubOffered = -1;
        if (work == 0 || (state != PubOffer && state != PubCreate)) return null;
        if (VelvetData.MouseList(node, 0x20) is not { } list) return null;
        int cursor = list.Cursor, count = list.Count;
        string bubble = VelvetData.Bubble(root) is { } b ? b + " " : "";
        if (state == PubOffer)
        {
            if (PersonaData.Get(cursor) is not { } persona) return null;
            List<Battle.PanelCursor.Row> OfferRows() => new()
            {
                VelvetData.Row(persona.Name, persona.Arcana, $"{ScreenWords.Level} {persona.Level}", $"{ModWords.Of(cursor + 1, count)}"),
                VelvetData.PlayerRow(),
            };
            return new Said($"puboffer|{cursor}", bubble, $"{VelvetData.Persona(persona)}. {ModWords.Of(cursor + 1, count)}.", OfferRows, "puboffer");
        }

        int offered = -1;
        if ((uint)cursor >= 6) return null;                     // the six results the game offers
        if (!TryReadRaw(work + 0x1994, &offered, 4) || PersonaData.Get(offered) is not { } mine) return null;
        if (PersonaData.At(work + 0x158 + (nint)cursor * 0x94 + 4) is not { } result) return null;
        if (PersonaData.At(work + 0x19A8 + (nint)cursor * 0x30) is not { } theirs) return null;
        var head = new List<string?> { result.Name, result.Arcana, $"{ScreenWords.Level} {result.Level}" };
        if (!PersonaData.Registered(result.Id)) head.Add(ModWords.Get("camp.eq.new", "new"));
        if (PersonaData.StockLevels().ContainsKey(result.Id)) head.Add(ModWords.Get("fus.owned", "owned"));
        if (Party.Stats(1) is { } me && result.Level > me.Level) head.Add(ModWords.Get("fus.level_too_high_2", "level too high"));
        string with = ModWords.Fill("fus.with", "with {s1}", ("s1", VelvetData.Persona(theirs))), offering = ModWords.Fill("fus.offering", "Offering {s1}", ("s1", VelvetData.Persona(mine)));
        string line = string.Join(", ", head.Where(h => h != null)) + $"; {with}. {ModWords.Of(cursor + 1, count)}.";
        // Entering says Igor's line and the offered Persona; Q / E (a new offered Persona, a new list) says only the offered one.
        string intro = (_pubOffered >= 0 && _pubOffered != offered ? "" : bubble) + offering + ". ";
        _pubOffered = offered;
        head.Add($"{ModWords.Of(cursor + 1, count)}");
        List<Battle.PanelCursor.Row> Rows() => new()
        {
            VelvetData.Row(head.ToArray()),
            VelvetData.Row(ModWords.Fill("fus.with_2", "With {s1}", ("s1", theirs.Name)), theirs.Arcana, $"{ScreenWords.Level} {theirs.Level}"),
            VelvetData.Row(offering.Split(", ").Cast<string?>().ToArray()),
            VelvetData.PlayerRow(),
        };
        // the offered slot leads the key: a new offered Persona is a new screen (its intro is said)
        return new Said($"pubcreate{offered}|{cursor}|{result.Id}|{theirs.Id}", intro, line, Rows, $"pubcreate{offered}");
    }

    // ---- the compendium ----

    private const short CpdView = 4, CpdRegister = 0x0B;
    // the list's sort (Q, E) and what it lists (Tab): artwork on the screen, these fields found by one press each (2026-11-03, screenshot 2558; RE_FINDINGS §51e)
    private const int CpdSortAt = 0x65C0, CpdRegisteredOnly = 0x65C6;
    private static readonly string[] CpdSorts = { "By Arcana", "By Level", "By ABC" };
    private static (short Sort, short Only) _cpdView = (-1, -1);
    private static int _cpdItems = -1;   // the list's itemization view (work + 0x65C2) when last seen; -1 off the list
    private static bool _cpdPolled;      // Compendium ran in this poll (the readers before it may answer first: review 2026-12-13)
    private static string? _cpdNews;           // said before the row until the row has settled: the list moves under the cursor a frame after the press
    private static string _cpdNewsKey = "";

    private static short CpdState(nint work)
    {
        short state = -1;
        return work != 0 && TryReadRaw(work + 0x2C, &state, 2) ? state : (short)-1;
    }

    /// <summary>REGISTER PERSONAS — the same task, state 0x0B: the stock Personas that can be registered.</summary>
    private static Said? Register(nint root)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("fclCmbCpd"));
        if (CpdState(work) != CpdRegister) return null;
        int count = 0;
        short cursor = 0, scroll = 0;
        if (!TryReadRaw(work + 0x6708, &count, 4) || count is <= 0 or > 13) return null;
        if (!TryReadRaw(work + 0x6710, &cursor, 2) || !TryReadRaw(work + 0x6712, &scroll, 2)) return null;
        int row = cursor + scroll;
        nint entry = 0;
        if ((uint)row >= (uint)count || !TryReadRaw(work + 0x66A0 + (nint)row * 8, &entry, 8) || entry < 0x10000) return null;
        if (PersonaData.At(entry) is not { } persona) return null;
        string intro = ModWords.Get("fus.register_personas", "Register Personas. ") + (VelvetData.Bubble(root) is { } b ? b + " " : "");
        return new Said($"register|{row}|{persona.Id}", intro, $"{VelvetData.Persona(persona)}. {ModWords.Of(row + 1, count)}.");
    }

    private static Said? Compendium(nint root)
    {
        _cpdPolled = true;
        nint node = TaskRegistry.FindNode("fclCmbCpd");
        nint work = TaskRegistry.WorkOf(node);
        if (CpdState(work) != CpdView || VelvetData.MouseList(node, 0x38) is not { } list) { (_cpdView, _cpdNews, _cpdItems) = ((-1, -1), null, -1); return null; }
        short sort = 0, only = 0;
        TryReadRaw(work + CpdSortAt, &sort, 2);
        TryReadRaw(work + CpdRegisteredOnly, &only, 2);
        // the sort and the list in the game's language, off its own art (spd_p5_velvet_13: 4 5 15, 7 8; ScreenWords "compendium.*", §153)
        string sortWord = (uint)sort < (uint)CpdSorts.Length ? ScreenWords.Get($"compendium.sort.{sort}", CpdSorts[sort]) : "",
               listWord = only != 0 ? ScreenWords.Get("compendium.registered", "Registered Only") : ScreenWords.Get("compendium.all", "All Personas");
        if ((sort, only) != _cpdView)
        {
            if (_cpdView.Sort >= 0) _cpdNews = sort != _cpdView.Sort ? sortWord : listWord;
            _cpdView = (sort, only);
        }
        nint row = work + 0x38 + (nint)list.Cursor * 0x38;
        byte* e = stackalloc byte[0x38];
        if (!TryReadRaw(row, e, 0x38)) return null;
        int id = *(ushort*)(e + 2), level = *(ushort*)(e + 4);
        uint price = *(uint*)(e + 0x30);
        bool unregistered = *(ushort*)(e + 0x34) != 0;
        string arcana = PersonaData.Arcana(id) ?? "";
        string? name = unregistered ? null : ItemText.Name(ItemText.SectionPersona, id) ?? ModWords.Fill("fus.persona", "Persona {s1}", ("s1", id));
        // SHIFT turns the list to the ITEMIZATION RESULTS (work + 0x65C2 = 1; 2026-10-21): a registered Persona's row draws the
        // Electric Chair's item for it (the alarm's during an alarm: Hades Harp R for Orpheus), an unregistered one "UNKNOWN".
        byte itemView = 0;
        TryReadRaw(work + 0x65C2, &itemView, 1);
        // the switch itself is said, as a new sort is: the rows' words change from Personas to items (Haru's Japanese listen, 2026-12-13:
        // "Mediarahan, 0 yen" on Izanagi-no-Okami Picaro's row, with no word of the view)
        if (_cpdItems >= 0 && itemView != _cpdItems)
            _cpdNews = itemView == 1 ? ModWords.Get("fus.view_items", "Itemization results") : ModWords.Get("fus.view_personas", "Personas");
        _cpdItems = itemView;
        bool alarm = GameFlags.IsSet(FusionAlarm) == true;
        // a weapon or armor nobody who has joined can wield is "UNKNOWN" there too (its row drawer FUN_140E619B0, ItemWielder)
        string? item = itemView == 1 && !unregistered && ElectricResult(id, alarm) is var made and not 0 && ItemWielder.Known(made) == true
            ? ItemText.ItemName(made) : null;
        string yen = $"{ModWords.Number(price)} {ScreenWords.Yen}";
        string unknown = ModWords.Get("bat.unknown_name", "Unknown");
        string line = itemView == 1 ? (unregistered ? unknown : $"{item ?? unknown}, {yen}")
            : unregistered ? ModWords.Fill("fus.not_registered", "{s1}, {s2} {s3}, not registered", ("s1", arcana), ("s2", ScreenWords.Level), ("s3", level)) : $"{name}, {arcana}, {ScreenWords.Level} {level}, {yen}";
        line += $". {ModWords.Of(list.Cursor + 1, list.Count)}.";
        // what the player can spend, after a row with a price (Haru, 2026-10-21: "add at last you have x money")
        string? money = VelvetData.MoneyText();
        if (!unregistered && money != null) line += ModWords.Fill("fus.you_have", " You have {s1}.", ("s1", money));
        // its keys (Q / E the sort, Tab all or registered, N Lock) last, KeyHelp's "fusion.cpd"
        string intro = ModWords.Fill("fus.compendium", "Compendium. {s1}, {s2}. ", ("s1", sortWord), ("s2", listWord)) + (VelvetData.Bubble(root) is { } b ? b + " " : "");
        // I J K L (Haru, 2026-10-21): the Persona — name, level, price; the player's tag; the completion.
        int cursor = list.Cursor, count = list.Count;
        List<Battle.PanelCursor.Row> Rows()
        {
            var rows = new List<Battle.PanelCursor.Row>
            {
                unregistered ? VelvetData.Row(arcana, $"{ScreenWords.Level} {level}", ModWords.Get("fus.not_registered_row", "not registered"), $"{ModWords.Of(cursor + 1, count)}")
                    : VelvetData.Row(name, arcana, $"{ScreenWords.Level} {level}", yen, item != null ? ModWords.Fill("fus.becomes_item", "becomes {s1}", ("s1", item)) : null, $"{ModWords.Of(cursor + 1, count)}"),
                VelvetData.PlayerRow(),
            };
            if (VelvetData.CompendiumRate() is { } rate) rows.Add(VelvetData.Row(ModWords.Fill("fus.completed", "Completed {s1}%", ("s1", rate))));
            return rows;
        }
        // the money in the key: after a summon the row is said again with what is left, and the I J K L rows are rebuilt (review)
        // the sort and the list in it too: a press that leaves the same Persona under the cursor, or a poll that sees the field before the list moves, still says
        // the new sort — the news rides on every changed line until one poll finds it settled (review, 2026-11-03)
        string key = $"cpd|{sort}|{only}|{itemView}|{list.Cursor}|{id}|{money}";
        if (_cpdNews != null)
        {
            if (key == _cpdNewsKey) _cpdNews = null;
            else line = $"{_cpdNews}. {line}";
        }
        _cpdNewsKey = key;
        return new Said(key, intro, line, Rows, "cpd");
    }
}
