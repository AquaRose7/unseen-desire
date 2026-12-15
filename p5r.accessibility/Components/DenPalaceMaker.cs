using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The THIEVES DEN's PALACE MAKER — buying items with P Medals and placing them in the Den, and the Den's décor (plan
/// database\plans\2026-10-22-palace-maker.md, RE_FINDINGS §100). Every screen was silent and every label is art. Task
/// <c>MYP_PALACE_MAKER</c> (update FUN_1414D7070), measured live on 2026-10-22 with one bought item (Zorro, Haru's go):
///   + 0x04 short the STEP: 0 "Den Design" (Place/Remove Items, Buy Items), 1 Buy's categories, 2 a Buy list, 3 "Purchase this
///   item?", 4 "Place this item?" (straight after a purchase), 5 Place/Remove's categories, 6 a Place list (H removes the
///   item at once, no question), 7 choosing a SPOT (an item) or the décor's preview, 8 "Place this item?" at the spot,
///   9 "LAYOUT Theme: <applied> → <shown>. Apply this décor?", 11 "Arrange items at random?" (Tab), 13 the overview
///   + 0x278 + step × 0xC each step's cursor RECORD (FUN_1414E6C70): short + 2 the row in view, + 4 the first row drawn (the
///   row = both: the lists scroll past 5), + 6 / + 8 the previous pair, + 0xA the capacity
///   + 0x286 Buy's category, + 0x2B6 Place's category (5 = Décor) · + 0x368 + category × 0x28 the rows: u16 item (or décor)
///   ids in the drawn order (the game sorts them) · + 0x458 + category × 2 u16 the counts · + 0x5B7 byte the décor shown,
///   + 0x5B8 the décor applied · + 0x90 → MYPITEMMSG.BMD (message = item id), + 0xA8 → MYPORNAMENTMSG.BMD (message = décor id)
///   · + 0xC8 → the Den's map object: its + 0x77E0 → the SPOT table (int + 4 stride 0x90, int + 8 count 12, + 0x10 → rows;
///   a row's position x, y, z at + 0x20, as the game moves the model there)
/// PC-wide, by item id (one bit each): OWNED 0x1428DC9C0, UNLOCKED 0x1428DC9CC (0x1428DC9D8 held the same), SEEN 0x1428DC9F0
/// (set as the cursor first lands on it: NEW = unlocked and not seen); what stands at spot s: u16 0x1428DC8C0 + s × 0x10.
/// Names: MYPTABLE's mypItemNameTable / mypOrnamentNameTable; prices and categories: mypItemDataTable (+ 0x05 category,
/// + 0x0A big-endian u16 price). The spots have no names in the game: a spot is said by its number and the nearest place
/// the scanner names in the Den (the game's own check names, <see cref="FieldTargets"/>).
/// J / L rotate the model on every list: no I J K L panel — the lines carry it all.
/// </summary>
internal sealed unsafe class DenPalaceMaker
{
    private const string TaskName = "MYP_PALACE_MAKER";
    private const int Read = 0x600;
    private const int OffStep = 0x04, OffRecords = 0x278, RecordStride = 0xC, OffBuyCategory = 0x286, OffPlaceCategory = 0x2B6,
                      OffLists = 0x368, ListStride = 0x28, OffCounts = 0x458, OffShownDecor = 0x5B7, OffAppliedDecor = 0x5B8,
                      OffItemText = 0x90, OffDecorText = 0xA8, OffDenMap = 0xC8, DenMapSpots = 0x77E0, MaxRows = 20;
    private const int StepMenu = 0, StepBuyCategories = 1, StepBuyList = 2, StepBuyQuestion = 3, StepPlaceAfterBuy = 4,
                      StepPlaceCategories = 5, StepPlaceList = 6, StepSpot = 7, StepPlaceHere = 8, StepApplyDecor = 9,
                      StepRandomize = 11, StepOverview = 13;
    private const int Owned = 0x28DC9C0, Unlocked = 0x28DC9CC, Seen = 0x28DC9F0, Placement = 0x28DC8C0, PlacementStride = 0x10,
                      BitWords = 3, Spots = 12, DecorCategory = 5;
    private static readonly string[] MenuRows = { "Place/Remove Items", "Buy Items" };
    private static readonly string[] CategoryNames = { "Velvet Room Fusion Items", "Metaverse", "Enemy", "Confidants", "Daily Life", "Décor" };
    // the maker's words as drawn (PALACEMAKER\P5_PALACE_MAKER.SPD 1 2 the menu, 24 - 29 the tabs, 47 bought; RE §153)
    private static string Menu(int row) => ScreenWords.Get($"pmaker.menu.{row}", MenuRows[row]);
    private static string Category(int row) => ScreenWords.Get($"pmaker.tab.{row}", CategoryNames[row]);

    private readonly byte[] _buf = new byte[Read];
    private readonly uint[] _seenBefore = new uint[BitWords];
    private nint _work;
    private int _step = -1, _item, _answerSeen = -1, _answerSpoken = -1, _spotsField = -1;
    private string _saidKey = "";
    private readonly float[] _pos = new float[3];
    private List<FieldTarget> _places = new();

    internal DenPalaceMaker()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DenPalaceMaker" }.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                bool ok;
                fixed (byte* p = _buf) ok = work != 0 && TryReadRaw(work, p, Read);
                if (!ok) { _work = 0; _step = -1; _saidKey = ""; continue; }
                if (work != _work)
                {
                    _work = work; _step = -1; _saidKey = ""; _buyCategory = _placeCategory = -1; _item = 0;
                    _removedFrom = (-1, -1, -1); _wasPlaced = false;
                    ReadSeen();
                }
                Step(work);
                ReadSeen();   // "new" is told from the bits BEFORE the cursor landed (landing sets them)
            }
            catch (Exception ex)
            {
                LogError($"[PalaceMaker] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private short S(int o) => BitConverter.ToInt16(_buf, o);
    private int Row(int step) => S(OffRecords + step * RecordStride + 2) + S(OffRecords + step * RecordStride + 4);
    private int Count(int category) => S(OffCounts + category * 2);
    private int Id(int category, int row) => (uint)row < MaxRows ? BitConverter.ToUInt16(_buf, OffLists + category * ListStride + row * 2) : -1;
    private static string Keys(int action, string fallback) => KeyBindings.Keys(action) ?? fallback;

    private void Step(nint work)
    {
        int step = S(OffStep);
        if ((uint)step > StepOverview) { _step = step; return; }   // not a step this screen has (a first frame: review 2026-10-22)
        bool entered = step != _step;
        if (entered) _answerSeen = _answerSpoken = -1;
        // a line is said when its KEY changes (the step, the row, the item and its state): "new" goes as the cursor lands, and
        // a line compared whole was said twice (the second time without it)
        string key = $"{step}|{Row(step)}|{S(OffBuyCategory)}|{S(OffPlaceCategory)}";
        string? line = step switch
        {
            StepMenu => MenuLine(),
            StepBuyCategories => BuyCategoryLine(),
            StepBuyList => BuyLine(ref key),
            StepPlaceCategories => PlaceCategoryLine(),
            StepPlaceList => PlaceLine(ref key),
            StepSpot => SpotLine(work, ref key),
            StepOverview => ModWords.Fill("den.overview", "Overview. Switch camera: {s1}, {s2}. Back: {s3}.", ("s1", Keys(KeyBindings.MoveLeft, "A")), ("s2", Keys(KeyBindings.MoveRight, "D")), ("s3", Keys(1, "C"))),
            _ => null,
        };

        // the questions: the question once, then Yes / No as the cursor moves (two polls must agree)
        if (step is StepBuyQuestion or StepPlaceAfterBuy or StepPlaceHere or StepApplyDecor or StepRandomize)
        {
            if (DenShared.Answer(S(OffRecords + step * RecordStride + 2), ref _answerSeen, ref _answerSpoken, () => Question(step)) is { } answer)
                Speech.SayAsync(answer);
            _step = step;
            return;
        }
        if (line == null)
        {
            if (entered) LogDebug($"[PalaceMaker] step {step}: not read");
            _step = step;
            return;
        }
        if (entered)
            line = step switch
            {
                StepMenu => ModWords.Fill("den.den_design", "Den Design. {s1}{s2}", ("s1", line), ("s2", DenShared.YouHave())),
                StepBuyCategories => $"{Menu(1)}. {line}{DenShared.YouHave()}",
                StepPlaceCategories => ModWords.Fill("den.place_categories", "{s1}. {s2} Randomize: {s3}.", ("s1", Menu(0)), ("s2", line), ("s3", Keys(2, "Tab"))),
                _ => line,
            };
        if (key != _saidKey || entered) Speech.SayAsync(line);
        _saidKey = key;
        _step = step;
    }

    /// <summary>The questions as the game words them (their frames are art).</summary>
    private string Question(int step) => step switch
    {
        StepBuyQuestion => ModWords.Fill("den.buy_for_p_medals", "Buy {s1} for {s2} P Medals?", ("s1", ItemName(_item)), ("s2", Price(_item))),
        StepApplyDecor => ModWords.Fill("den.apply_decor", "Layout theme: {s1} to {s2}. Apply this décor?", ("s1", Name("mypOrnamentNameTable.mtd", _buf[OffAppliedDecor])), ("s2", Name("mypOrnamentNameTable.mtd", _buf[OffShownDecor]))),
        StepRandomize => ModWords.Get("den.layout_arrange_items_at", "Layout: arrange items at random?"),
        _ => ModWords.Fill("den.layout_place_this_item", "Layout: {s1}. Place this item?", ("s1", ItemName(_item))),
    };

    private string BuyCategoryLine()
    {
        int row = Math.Clamp(Row(StepBuyCategories), 0, DecorCategory - 1);
        return $"{Category(row)}, {ModWords.Of(row + 1, DecorCategory)}{(NewIn(row) ? ", " + ModWords.Get("camp.eq.new", "new") : "")}.";
    }

    private string MenuLine()
    {
        int row = Math.Clamp(Row(StepMenu), 0, MenuRows.Length - 1);
        return $"{Menu(row)}, {ModWords.Of(row + 1, MenuRows.Length)}.";
    }

    /// <summary>"Zorro, 5 P Medals, 2 of 13, new. A statue in the image of Morgana's rebellious heart. You have 130 P Medals."</summary>
    private string? BuyLine(ref string key)
    {
        int category = S(OffBuyCategory), row = Row(StepBuyList);
        if ((uint)category >= DecorCategory) return null;
        int count = Count(category), id = Id(category, row);
        if (count is < 1 or > MaxRows || (uint)row >= (uint)count || id <= 0) return null;
        string head = _step == StepBuyList && S(OffBuyCategory) == _buyCategory ? "" : $"{Category(category)}. ";
        _buyCategory = category;
        if (!DenShared.Bit(Unlocked, id)) return $"{head}???, {ModWords.Of(row + 1, count)}.";
        _item = id;
        bool owned = DenShared.Bit(Owned, id);
        key += $"|{id}|{owned}";
        string state = owned ? ScreenWords.Get("pmaker.bought", "bought") : ModWords.Fill("den.price_medals", "{s1} P Medals", ("s1", Price(id)));
        string text = Description(OffItemText, id) is { } d ? " " + d : "";
        return $"{head}{ItemName(id)}, {state}, {ModWords.Of(row + 1, count)}{(IsNew(id) ? ", " + ModWords.Get("camp.eq.new", "new") : "")}.{text}{(owned ? "" : DenShared.YouHave())}";
    }
    private int _buyCategory = -1;

    private string PlaceCategoryLine()
    {
        int row = Math.Clamp(Row(StepPlaceCategories), 0, CategoryNames.Length - 1);
        return $"{Category(row)}, {ModWords.Of(row + 1, CategoryNames.Length)}{(Count(row) == 0 ? ", " + ModWords.Get("den.pm.none", "none") : "")}.";
    }

    /// <summary>"Zorro, placed, 1 of 1. A statue …" · "Thieves Den Décor, applied, 3 of 3. Basic décor …" · "Enemy. None."</summary>
    private string? PlaceLine(ref string key)
    {
        int category = S(OffPlaceCategory), row = Row(StepPlaceList);
        if ((uint)category > DecorCategory) return null;
        int count = Count(category);
        string head = _step == StepPlaceList && category == _placeCategory ? "" : $"{Category(category)}. ";
        bool entering = head.Length > 0;
        _placeCategory = category;
        if (count is < 0 or > MaxRows) return null;
        if (count == 0) return ModWords.Fill("den.none", "{s1}None.", ("s1", head));
        int id = Id(category, row);
        if ((uint)row >= (uint)count || id < 0) return null;
        int placedAt = PlacedAt(id);
        key += $"|{id}|{_buf[OffAppliedDecor]}|{placedAt}";
        // H takes a placed item away at once (no question): the same row losing its spot says so
        if (category != DecorCategory && _removedFrom == (category, row, id) && _wasPlaced && placedAt == NotPlaced) { _wasPlaced = false; return ModWords.Get("den.removed", "Removed."); }
        _removedFrom = (category, row, id);
        _wasPlaced = placedAt >= 0;
        string line;
        if (category == DecorCategory)
        {
            string name = Name("mypOrnamentNameTable.mtd", id, ModWords.Get("den.a_decor", "a décor"));
            string applied = _buf[OffAppliedDecor] == id ? ", " + ModWords.Get("den.pm.applied", "applied") : "";
            string text = Description(OffDecorText, id) is { } d ? " " + d : "";
            line = $"{head}{name}{applied}, {ModWords.Of(row + 1, count)}.{text}";
        }
        else
        {
            _item = id;
            string placed = placedAt >= 0 ? ModWords.Get("den.placed", ", placed") : "";
            string text = Description(OffItemText, id) is { } d ? " " + d : "";
            line = $"{head}{ItemName(id)}{placed}, {ModWords.Of(row + 1, count)}.{text}";
        }
        return entering ? ModWords.Fill("den.remove_key", "{s1} Remove: {s2}.", ("s1", line), ("s2", Keys(59, "H"))) : line;
    }
    private int _placeCategory = -1;
    private (int, int, int) _removedFrom = (-1, -1, -1);
    private bool _wasPlaced;

    /// <summary>The spot for the item (or the décor's preview): "Spot 6, near Play Tycoon. Zorro is here."</summary>
    private string? SpotLine(nint work, ref string key)
    {
        if (S(OffPlaceCategory) == DecorCategory)
            return ModWords.Fill("den.preview", "Preview: {s1}. Confirm: {s2}. Back: {s3}.", ("s1", Name("mypOrnamentNameTable.mtd", _buf[OffShownDecor])), ("s2", Keys(0, "Space")), ("s3", Keys(1, "C")));
        int spot = Row(StepSpot);
        if ((uint)spot >= Spots) return null;
        string near = Nearest(work, spot) is { } place ? ModWords.Fill("den.near", ", near {s1}", ("s1", place)) : "";
        int standing = StandingAt(spot);
        key += $"|{standing}|{_buf[OffShownDecor]}";
        string here = standing > 0 && standing != _item ? ModWords.Fill("den.is_here", " {s1} is here.", ("s1", ItemName(standing))) : standing == _item && standing > 0 ? ModWords.Get("den.stands_here", " It stands here now.") : "";
        string line = ModWords.Fill("den.spot", "Spot {s1}{s2}.{s3}", ("s1", spot + 1), ("s2", near), ("s3", here));
        if (_step != StepSpot)
            line = ModWords.Fill("den.where_place", "Where to place {s1}? Move: {s2}, {s3}, {s4}, {s5}. Overview: {s6}. {s7}", ("s1", ItemName(_item)),
                    ("s2", Keys(KeyBindings.MoveForward, "W")), ("s3", Keys(KeyBindings.MoveLeft, "A")), ("s4", Keys(KeyBindings.MoveBack, "S")),
                    ("s5", Keys(KeyBindings.MoveRight, "D")), ("s6", Keys(2, "Tab")), ("s7", line));
        return line;
    }

    // ---- the game's data ----

    private static string ItemName(int id) => Name("mypItemNameTable.mtd", id);

    private static string Name(string table, int id, string? fallback = null)
    {
        var names = MypTables.Names(table);
        return (uint)id < (uint)names.Length && names[id].Length > 0 ? names[id] : fallback ?? ModWords.Get("den.an_item", "an item");
    }

    private static int Price(int id)
    {
        var rows = MypTables.Rows("mypItemDataTable.mtd");
        return (uint)id < (uint)rows.Length && rows[id].Length >= 0x0C ? rows[id][0x0A] << 8 | rows[id][0x0B] : 0;
    }

    private bool IsNew(int id) => id > 0 && id < BitWords * 32 && DenShared.Bit(Unlocked, id) && (_seenBefore[id >> 5] >> (id & 31) & 1) == 0;

    /// <summary>A Buy category draws NEW while one of its unlocked items is still unseen.</summary>
    private bool NewIn(int category)
    {
        var rows = MypTables.Rows("mypItemDataTable.mtd");
        for (int id = 1; id < rows.Length; id++)
            if (rows[id].Length > 5 && rows[id][5] == category && IsNew(id)) return true;
        return false;
    }

    private void ReadSeen()
    {
        fixed (uint* p = _seenBefore) if (!TryReadRaw(BaseAddress + Seen, p, BitWords * 4)) Array.Clear(_seenBefore);
    }

    /// <summary>The item standing at the spot (0 none), or -1 when it cannot be read.</summary>
    private static int StandingAt(int spot)
    {
        ushort id = 0;
        return TryReadRaw(BaseAddress + Placement + spot * PlacementStride, &id, 2) ? id : -1;
    }

    private const int NotPlaced = -1, Unknown = -2;

    /// <summary>The spot the item stands at, <see cref="NotPlaced"/>, or <see cref="Unknown"/> when a spot could not be read
    /// (a failed read must not be said as "Removed.": review 2026-10-22).</summary>
    private static int PlacedAt(int item)
    {
        bool failed = false;
        for (int s = 0; s < Spots; s++)
        {
            int standing = StandingAt(s);
            if (standing == item) return s;
            if (standing < 0) failed = true;
        }
        return failed ? Unknown : NotPlaced;
    }

    private string? Description(int offset, int index)
    {
        nint bmd = 0;
        if (!TryReadRaw(_work + offset, &bmd, 8) || bmd < 0x10000) return null;
        string? text = MessagePanel.ReadMessageAt(bmd, index);
        return string.IsNullOrWhiteSpace(text) ? null : string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The nearest place of the Den the scanner names (the game's check names), from the spot's position.</summary>
    private string? Nearest(nint work, int spot)
    {
        nint map = 0, table = 0, rows = 0;
        int stride = 0, count = 0;
        if (!TryReadRaw(work + OffDenMap, &map, 8) || map < 0x10000 || !TryReadRaw(map + DenMapSpots, &table, 8) || table < 0x10000) return null;
        if (!TryReadRaw(table + 4, &stride, 4) || !TryReadRaw(table + 8, &count, 4) || !TryReadRaw(table + 0x10, &rows, 8)) return null;
        if (stride is < 0x30 or > 0x400 || (uint)spot >= (uint)Math.Min(count, Spots) || rows < 0x10000) return null;
        bool read;
        fixed (float* p = _pos) read = TryReadRaw(rows + (nint)stride * spot + 0x20, p, 12);
        if (!read || (_pos[0] == 0 && _pos[2] == 0)) return null;
        float x = _pos[0], z = _pos[2];
        if (!Field.TryGetCurrent(out int major, out int minor, out int div)) return null;
        int key = major << 16 | minor << 4 | div;
        if (key != _spotsField)
        {
            _spotsField = key;   // first: a load that throws is not retried every poll
            _places = FieldTargets.Load(major, minor, div).Where(t => t.Name.Length > 0).ToList();
        }
        FieldTarget? best = null;
        float bestD = float.MaxValue;
        foreach (var t in _places)
        {
            float d = (t.X - x) * (t.X - x) + (t.Z - z) * (t.Z - z);
            if (d < bestD) { bestD = d; best = t; }
        }
        return best?.Name;
    }
}
