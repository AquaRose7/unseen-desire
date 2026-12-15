using System.Numerics;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// JOSE'S SHOP in Mementos (Royal; Haru, 2026-10-23: "josai shop … it's not accessibil"; RE_FINDINGS §101e;
/// `C:\p5r_re\scripts\mmt_shop1.out` … `mmt_shop5.out`). Talking to Jose runs the task FCL_MS_PROC (update FUN_140F0FED0,
/// work 0x18B0 bytes):
///   int + 0x04 the STEP — 7 the top (Items / Cognition, short + 0x12), 0xC the item list, 0xF the quantity, 0x12 the trade's
///     two buttons, 0x17 the Cognition list, 0x1A the reset's buttons, 0x1D the change's buttons (short + 0x1E: 0 the first)
///   ITEMS: int + 0x678 the rows; the row short + 0x14 + short + 0x16 (window row + scroll); + 0x3C + row × 0x10 {u16 index,
///     u16 item, u16 price in flowers, u16 stock, u16 the most one trade takes}; the quantity short + 0x1A + short + 0x1C + 1;
///     NEW until the cursor leaves the row: byte *(0x142900218) + item == 0
///   COGNITION: short + 0x18 the row (0 EXP Up, 1 Money Rewards Up, 2 Item Rewards Up, 3 Ask for change); the levels being
///     added int + 0x680 / + 0x684 / + 0x688, the points they cost int + 0x68C
///   The FLOWERS int 0x142869768 (999 at most); the cognition LEVELS applied u16 0x142869758 [EXP, money, item];
///   the cognition TABLE *(0x142900940) (an FTD; rows at + *(u32)(+ 0x10) + 0x10 + level × 0xC: {u16 EXP %, u16 money %,
///     u16 item × 100, u16 the points each level costs: EXP, money, item}) — what the map's EXP / MONEY / ITEM badges show;
///   the STAMP POINTS free to spend = FUN_140FDFA60: what the stamps earned (FUN_140FDF350: per area the stamp bits
///     u32 0x142869708 + area × 8 counted, plus byte 0x14286970C + area × 8, divided by byte *(0x1429009C0) + *(u32)(+ 0x10)
///     + 0x11 + area × 0x10) less every level applied.
/// The signs ("Items · Trade items", "Cognition · Change Mementos"), the Cognition rows and Jose's bubble are artwork, copied
/// off the screen; Jose's spoken lines and the tutorials are the game's text, read by their own readers.
/// A flower picked up on the road raises the count (2026-10-23: 0 → 5 → 9) and the new count is said.
/// ⚠ The trade's two buttons were not seen yet (9 flowers bought nothing): "Yes" / "No" until a screenshot says otherwise.
/// </summary>
internal sealed unsafe class MementosShop
{
    private const string Task = "FCL_MS_PROC";
    private const int TaskFunction = 0xF0FED0;
    private const int StepTop = 7, StepItems = 0xC, StepQuantity = 0xF, StepTrade = 0x12, StepCognition = 0x17,
                      StepReset = 0x1A, StepChange = 0x1D;
    private const int Flowers = 0x2869768, Levels = 0x2869758, CognitionTable = 0x2900940, NewFlags = 0x2900218,
                      StampBits = 0x2869708, StampTable = 0x29009C0;
    private const int MaxLevel = 10, Areas = 10, MaxRows = 64;

    private static readonly string[] Top = { "Items, trade items", "Cognition, change Mementos" };
    private static readonly string[] CognitionRows = { "EXP Up", "Money Rewards Up", "Item Rewards Up", "Ask for change" };
    // The looks (Haru, 2026-10-23: "since it's uneek shop please we want to make description for it and its sub menus"), from
    // screenshots of the three screens
    private const string Look = "Joker and Jose sit in silhouette on the car in the foreground, under a night sky heaped with yellow "
        + "stars and crescent moons. The two choices are signs: ITEMS, trade items, at the top left, and COGNITION, change Mementos, "
        + "at the top right; the chosen one turns yellow. Jose talks from a speech bubble between them, and your flowers, with a "
        + "little white flower, and your stamp points sit at the bottom right.";
    private const string ItemsLook = "ITEMS in glowing green hand-lettering at the top left; the trades slant down across a starry "
        + "sky, each row an item's icon, its name and its price in flowers, with a NEW sticker until you have looked at it, the chosen "
        + "row a yellow banner. The item's card at the bottom left shows how many you have and what it does; Joker and Jose sit in "
        + "silhouette at the right under a crescent moon, your flowers below them. When Jose speaks, his portrait covers the bottom "
        + "left: a small boy with silver hair, big yellow eyes and goggles round his neck.";
    private const string CognitionLook = "COGNITION in glowing green letters arcs across the top. EXP Up, Money Rewards Up and Item "
        + "Rewards Up sweep down the middle like shooting-star trails, each with its cost in points in a yellow bubble, and Ask for "
        + "change sits dimmed below them while nothing is given. At the right, each one's effect, EXP 100%, MONEY 100%, ITEM x1, "
        + "over a row of ten stars that light up level by level. Jose asks from a speech bubble at the left beside his and Joker's "
        + "silhouettes on the car; your stamp points at the bottom right.";

    private readonly ShopPanel.Offer _panel = new();

    internal MementosShop()
    {
        MenuPanel.Init();
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.MementosShop" }.Start();
    }

    private void Poll()
    {
        nint spokenShop = 0, spokenStamp = 0;
        int spokenStep = -1, spokenKey = -1, flowersBefore = -1, flowersSeen = -1;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) { _panel.Withdraw(); continue; }
                // THE FLOWER COUNTER: driving through a flower adds a few and the game pops a flower with the new count up at the top
                // left (the task "draw Suisen", artwork, no text) — say that count; caused by movement, so queued
                if (Field.JokerCanMove())
                {
                    int now = FlowerCount();
                    if (flowersSeen >= 0 && now > flowersSeen) Speech.SayEventAsync($"{Count(now, "flower")}.");
                    flowersSeen = now;
                }
                else flowersSeen = -1;
                // THE STAMP SCREEN (a podium stamped): said once as it shows
                nint stamp = TaskRegistry.WorkOf(TaskRegistry.FindNode(StampTask, StampFunction));
                if (stamp == 0) spokenStamp = 0;
                else if (stamp != spokenStamp && StampLine(stamp) is { } stamped) { spokenStamp = stamp; Speech.SayAsync(stamped); }
                nint shop = TaskRegistry.WorkOf(TaskRegistry.FindNode(Task, TaskFunction));
                if (shop == 0) { _panel.Withdraw(); spokenShop = 0; spokenStep = -1; continue; }
                int step = 0;
                if (!TryReadRaw(shop + 0x04, &step, 4)) continue;
                Offer(shop, step);
                // the task stands from Jose's first words: the opening is the first line SPOKEN for it (the first build used it
                // up during the talk and the top never said the flowers, 2026-10-23)
                bool opening = shop != spokenShop;
                if (opening) spokenStep = spokenKey = -1;
                int flowers = FlowerCount();

                string? line = null;
                int key = -1;
                switch (step)
                {
                    case StepTop when Short(shop + 0x12) is var top and >= 0 and < 2:
                        key = top;
                        if (step != spokenStep || key != spokenKey)
                        {
                            line = $"{TopName(top)}, {ModWords.Of(top + 1, 2)}.";
                            if (opening)
                                line = KeyHelp.WithKeys(Looks.After(ModWords.Fill("jose.open", "Jose. {s1} You have {s2} and {s3}.", ("s1", line), ("s2", Count(flowers, "flower")), ("s3", Count(StampPoints(), "stamp point"))),
                                                   "mementos_shop", Look), "jose", rows: true);
                        }
                        break;
                    case StepItems when ItemRow(shop) is { } r:
                        key = r.Row;
                        if (step != spokenStep || key != spokenKey)
                        {
                            line = RowLine(r, flowers);
                            // back from a trade (the row says what is left)
                            if (spokenStep == StepTrade && flowersBefore >= 0 && flowers < flowersBefore)
                                line = ModWords.Fill("jose.traded", "Traded. {s1}", ("s1", line));
                            else if (spokenStep != StepItems && spokenStep != StepQuantity && spokenStep != StepTrade)
                                line = Looks.After(ModWords.Fill("jose.items", "Items. {s1}", ("s1", line)), "mementos_shop.items", ItemsLook);
                        }
                        break;
                    case StepQuantity when ItemRow(shop) is { } r:
                        key = Quantity(shop);
                        if (step != spokenStep || key != spokenKey)
                            line = ModWords.Fill("jose.quantity", "Quantity {s1}, {s2}.", ("s1", key), ("s2", Count(key * r.Price, "flower")));
                        break;
                    case StepTrade when ItemRow(shop) is { } r && Short(shop + 0x1E) is var b and >= 0 and < 2:
                        key = b;
                        if (step != spokenStep) { line = ModWords.Fill("jose.trade_sure", "{s1} times {s2}, {s3}. {s4}", ("s1", r.Name), ("s2", Quantity(shop)), ("s3", Count(Quantity(shop) * r.Price, "flower")), ("s4", YesNo(b))); flowersBefore = flowers; }
                        else if (key != spokenKey) line = YesNo(b);
                        break;
                    case StepCognition when Short(shop + 0x18) is var row and >= 0 and < 4:
                        int added = 0;
                        TryReadRaw(shop + 0x68C, &added, 4);
                        key = row * 1000 + Math.Clamp(added, 0, 999);
                        if (step != spokenStep || row != spokenKey / 1000)
                        {
                            line = CognitionLine(shop, row, Math.Max(0, StampPoints() - added));
                            if (spokenStep != StepCognition && spokenStep != StepReset && spokenStep != StepChange)
                                line = Looks.After(ModWords.Fill("jose.cognition", "Cognition. {s1}", ("s1", line)), "mementos_shop.cognition", CognitionLook);
                        }
                        else if (key != spokenKey && row < 3)
                            line = ModWords.Fill("jose.left", "{s1}. {s2} left.", ("s1", Effect(row, Level(shop, row))), ("s2", Count(Math.Max(0, StampPoints() - added), "stamp point")));
                        break;
                    case StepReset when Short(shop + 0x1E) is var b and >= 0 and < 2:
                        key = b;
                        if (step != spokenStep)
                        {
                            short cost = Short(shop + 0x1888);
                            line = ModWords.Fill("jose.reset", "Reset every change for {s1}? You have {s2}. {s3}", ("s1", Count(cost, "flower")), ("s2", flowers), ("s3", YesNo(b)));
                        }
                        else if (key != spokenKey) line = YesNo(b);
                        break;
                    case StepChange when Short(shop + 0x1E) is var b and >= 0 and < 2:
                        key = b;
                        if (step != spokenStep) line = ModWords.Fill("jose.change_sure", "Change Mementos like this? {s1}", ("s1", YesNo(b)));
                        else if (key != spokenKey) line = YesNo(b);
                        break;
                    default:
                        continue;   // fading, Jose talking, a tutorial: their own readers speak
                }
                spokenShop = shop;
                spokenStep = step;
                spokenKey = key;
                if (line != null) Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Jose] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>I J K L (<see cref="ShopPanel"/>), what you have to spend last: the top's choice with your flowers and stamp points;
    /// a trade's item (kept through its quantity and the trade) with your flowers; a Cognition row with your stamp points. The
    /// reset's and the change's buttons keep the rows under them.</summary>
    private void Offer(nint shop, int step)
    {
        switch (step)
        {
            case StepTop when Short(shop + 0x12) is var top and >= 0 and < 2:
            {
                int flowers = FlowerCount(), points = StampPoints();
                _panel.Show($"top|{top}|{flowers}|{points}", () => ShopPanel.Rows(ShopPanel.Items(TopName(top), ModWords.Of(top + 1, 2)),
                    ShopPanel.Items(Count(flowers, "flower"), Count(points, "stamp point"))));
                break;
            }
            case StepItems or StepQuantity or StepTrade when ItemRow(shop) is { } r:
            {
                int flowers = FlowerCount();
                _panel.Show($"item|{r.Row}|{r.Item}|{r.Have}|{flowers}", () => ShopPanel.Rows(
                    ShopPanel.Items(r.Name, Count(r.Price, "flower"), ModWords.Fill("item.have", "have {s1}", ("s1", Math.Max(0, r.Have))), r.New ? ModWords.Get("camp.eq.new", "new") : null, $"{ModWords.Of(r.Row + 1, r.Rows)}"),
                    ShopPanel.Text(ItemText.ItemDescription(r.Item)), ShopPanel.Items(Count(flowers, "flower"))));
                break;
            }
            case StepCognition when Short(shop + 0x18) is var row and >= 0 and < 4:
            {
                int added = 0;
                TryReadRaw(shop + 0x68C, &added, 4);
                int left = Math.Max(0, StampPoints() - added), level = row < 3 ? Level(shop, row) : 0;
                _panel.Show($"cognition|{row}|{level}|{left}", () =>
                {
                    var points = ShopPanel.Items(Count(left, "stamp point"));
                    if (row == 3) return ShopPanel.Rows(ShopPanel.Items(RowName(3), ModWords.Of(4, 4)), points);
                    string cost = level < MaxLevel && TableRow(level + 1) is { } next ? ModWords.Fill("jose.a_level", "{s1} a level", ("s1", Count(next[3 + row], "point"))) : ModWords.Get("jose.full", "full");
                            return ShopPanel.Rows(ShopPanel.Items(RowName(row), cost, ModWords.Of(row + 1, 4)), ShopPanel.Items(Effect(row, level)), points);
                });
                break;
            }
        }
    }

    private readonly record struct ItemEntry(int Row, int Rows, int Item, string Name, int Price, int Have, bool New);

    private static ItemEntry? ItemRow(nint shop)
    {
        int rows = 0;
        if (!TryReadRaw(shop + 0x678, &rows, 4) || rows is < 1 or > MaxRows) return null;
        int row = Short(shop + 0x14) + Short(shop + 0x16);
        if ((uint)row >= (uint)rows) return null;
        ushort* e = stackalloc ushort[4];
        if (!TryReadRaw(shop + 0x3C + (nint)row * 0x10, e, 8) || e[1] == 0) return null;
        nint flags = 0;
        byte seen = 1;
        if (TryReadRaw(BaseAddress + NewFlags, &flags, 8) && flags > 0x10000) TryReadRaw(flags + e[1], &seen, 1);
        return new ItemEntry(row, rows, e[1], ItemText.ItemName(e[1]) ?? ModWords.Fill("jose.item_n", "Item {s1}", ("s1", e[1].ToString("X4"))), e[2], ItemData.Owned(e[1]), seen == 0);
    }

    /// <summary>"Sleep Vial S, 40 flowers, you have 10 flowers, 2 of 5. New. Have 3. Small vial of liquid. …" — the flowers you
    /// have right after the price (Haru, 2026-10-23), then the item's card: Have and the description.</summary>
    private static string RowLine(ItemEntry r, int flowers)
    {
        string line = ModWords.Fill("jose.row_have", "{s1}, {s2}, you have {s3}, {s4}.", ("s1", r.Name), ("s2", Count(r.Price, "flower")), ("s3", Count(flowers, "flower")), ("s4", ModWords.Of(r.Row + 1, r.Rows)));
        if (r.New) line += ModWords.Get("jose.new", " New.");
        line += ModWords.Fill("shop.have_n", " Have {s1}.", ("s1", Math.Max(0, r.Have)));
        return ItemText.ItemDescription(r.Item) is { } about ? $"{line} {about}" : line;
    }

    private static int Quantity(nint shop) => Short(shop + 0x1A) + Short(shop + 0x1C) + 1;

    private static string YesNo(int button) => button == 0 ? ScreenWords.Get("camp.yes", "Yes") + "." : ScreenWords.Get("camp.no", "No") + ".";
    // the signs and the Cognition rows in the game's language, off its own art (MEMENTOS_SHOP.SPD; ScreenWords "jose.*", RE §153)
    private static string TopName(int top) => ScreenWords.Get($"jose.top.{top}", Top[top]);
    private static string RowName(int row) => ScreenWords.Get($"jose.row.{row}", CognitionRows[row]);

    /// <summary>"EXP Up, 5 points a level, you have 0 stamp points, EXP 100 percent, level 0 of 10, 1 of 4." — the points you
    /// have right after the cost (Haru, 2026-10-23); row 3: "Ask for change, 4 of 4."</summary>
    private static string CognitionLine(nint shop, int row, int points)
    {
        if (row == 3) return $"{RowName(3)}, {ModWords.Of(4, 4)}.";
        int level = Level(shop, row);
        string cost = level < MaxLevel && TableRow(level + 1) is { } next ? ModWords.Fill("jose.a_level", "{s1} a level", ("s1", Count(next[3 + row], "point"))) : ModWords.Get("jose.full", "full");
        return ModWords.Fill("jose.row_line", "{s1}, {s2}, you have {s3}, {s4}, {s5}.", ("s1", RowName(row)), ("s2", cost), ("s3", Count(points, "stamp point")), ("s4", Effect(row, level)), ("s5", ModWords.Of(row + 1, 4)));
    }

    /// <summary>The level a Cognition row shows: applied plus being added.</summary>
    private static int Level(nint shop, int row)
    {
        int added = 0;
        TryReadRaw(shop + 0x680 + row * 4, &added, 4);
        return Math.Clamp(Applied(row) + Math.Max(0, added), 0, MaxLevel);
    }

    private static int Applied(int row)
    {
        ushort level = 0;
        return TryReadRaw(BaseAddress + Levels + row * 2, &level, 2) ? Math.Min((int)level, MaxLevel) : 0;
    }

    /// <summary>"EXP 110 percent, level 1 of 10" — as the stars and the number beside the row.</summary>
    private static string Effect(int row, int level)
    {
        if (TableRow(level) is not { } r) return $"{ScreenWords.Level} {ModWords.Of(level, MaxLevel)}";
        string what = row switch
        {
            0 => ModWords.Fill("jose.exp_pct", "EXP {s1} percent", ("s1", (int)r[0])),
            1 => ModWords.Fill("jose.money_pct", "money {s1} percent", ("s1", (int)r[1])),
            _ => ModWords.Fill("jose.items_times", "items times {s1}", ("s1", (int)(r[2] / 100))),
        };
        return $"{what}, {ScreenWords.Level} {ModWords.Of(level, MaxLevel)}";
    }

    /// <summary>The map's badges: "EXP 100 percent, money 100 percent, items times 1." Null outside Mementos (no table).</summary>
    internal static string? Effects()
    {
        if (TableRow(Applied(0)) is not { } e || TableRow(Applied(1)) is not { } m || TableRow(Applied(2)) is not { } i) return null;
        return ModWords.Fill("jose.effects", "EXP {s1} percent, money {s2} percent, items times {s3}.", ("s1", (int)e[0]), ("s2", (int)m[1]), ("s3", (int)(i[2] / 100)));
    }

    /// <summary>The cognition table's row for a level: {EXP %, money %, item × 100, EXP cost, money cost, item cost}.</summary>
    private static ushort[]? TableRow(int level)
    {
        if (level is < 0 or > MaxLevel) return null;
        nint table = 0;
        uint data = 0;
        if (!TryReadRaw(BaseAddress + CognitionTable, &table, 8) || table < 0x10000 || !TryReadRaw(table + 0x10, &data, 4) || data > 0x1000) return null;
        var row = new ushort[6];
        fixed (ushort* p = row)
            if (!TryReadRaw(table + (nint)data + 0x10 + level * 0xC, p, 12)) return null;
        return row[0] is 0 or > 1000 ? null : row;
    }

    /// <summary>FUN_140FDFA60: the stamp points free to spend — earned less every level applied.</summary>
    // THE STAMP SCREEN — task FLD_PANEL_STAMP (update FUN_1412BF1E0; `mmt_stamp1-5.out`): short + 4 its state (5 = the stamp
    // lands, 9 = waiting for OK), short + 0x14 the PATH (a dungeon), short + 0x16 the stamps found on it; the total the path
    // holds = FUN_140FDF430 (DungeonTable.StampsIn), the points = FUN_140FDFA60 (StampPoints). Drawn: "POINT FOUND", "PATH OF
    // AIYATSBUS 1/8", "Stamps: 1 Pt", "OK" — artwork; the path's name is its first level's ("Aiyatsbus: Area 1") before the colon.
    private const string StampTask = "FLD_PANEL_STAMP";
    private const int StampFunction = 0x12BF1E0, StampShown = 5, StampWaiting = 9;
    private const string StampLook = "POINT FOUND in big glowing letters over a night sky of yellow stars and moons, Joker at the "
        + "podium turning its brass gears; the path's name and the stamps found on it under the title, your stamp points at the "
        + "bottom right, and OK.";

    /// <summary>"Point found. Path of Aiyatsbus, 1 of 8 stamps. You have 1 stamp point." — null until the stamp has landed.</summary>
    private static string? StampLine(nint work)
    {
        short state = Short(work + 4), path = Short(work + 0x14), found = Short(work + 0x16);
        if (state is < StampShown or > StampWaiting || path is <= 0 or > 16 || found < 0) return null;
        string area = DungeonTable.TryPlace(path, 1, out int place) && Navigation.FieldNames.PlaceName(place) is { } level
            ? level.Split(':')[0].Trim() : "";
        int total = DungeonTable.StampsIn(path);
        string line = area.Length > 0 ? ModWords.Fill("jose.found_path", "Point found. Path of {s1}, ", ("s1", area)) : ModWords.Get("jose.found", "Point found. ");
        line += total > 0 ? ModWords.Fill("jose.stamps_of", "{s1} stamps.", ("s1", ModWords.Of(found, total))) : $"{Count(found, "stamp")}.";
        line += ModWords.Fill("shop.you_have", " You have {s1}.", ("s1", Count(StampPoints(), "stamp point")));
        return Looks.After(line, "mementos_stamp", StampLook);
    }

    /// <summary>The stamps found on a path (a dungeon): its bits' count + its extra byte (StampBits + path × 8), as the overview
    /// card's "5/8" (Aiyatsbus: 0b111100 + 1, 2026-10-26); -1 when unreadable.</summary>
    internal static int StampsFound(int path)
    {
        uint bits = 0;
        byte extra = 0;
        return path is > 0 and < Areas && TryReadRaw(BaseAddress + StampBits + path * 8, &bits, 4)
            && TryReadRaw(BaseAddress + StampBits + 4 + path * 8, &extra, 1) ? BitOperations.PopCount(bits) + extra : -1;
    }

    internal static int StampPoints()
    {
        int earned = 0, spent = 0;
        nint table = 0;
        uint data = 0;
        if (TryReadRaw(BaseAddress + StampTable, &table, 8) && table > 0x10000 && TryReadRaw(table + 0x10, &data, 4) && data < 0x1000)
            for (int area = 0; area < Areas; area++)
            {
                byte per = 0, extra = 0;
                uint bits = 0;
                if (!TryReadRaw(table + (nint)data + 0x11 + area * 0x10, &per, 1) || per == 0) continue;
                if (!TryReadRaw(BaseAddress + StampBits + area * 8, &bits, 4) || !TryReadRaw(BaseAddress + StampBits + 4 + area * 8, &extra, 1)) continue;
                earned += (byte)(BitOperations.PopCount(bits) + extra) / per;
            }
        for (int row = 0; row < 3; row++)
            for (int level = 0; level <= Applied(row); level++)
                if (TableRow(level) is { } r) spent += r[3 + row];
        return Math.Max(0, earned - spent);
    }

    private static int FlowerCount()
    {
        int n = 0;
        return TryReadRaw(BaseAddress + Flowers, &n, 4) ? Math.Clamp(n, 0, 999) : 0;
    }

    private static short Short(nint at)
    {
        short v = -1;
        return TryReadRaw(at, &v, 2) ? v : (short)-1;
    }

    private static string Count(int n, string what) => (what switch
    {
        "flower" => ModWords.Plural("jose.flowers", n, "{n} flower", "{n} flowers"),   // lang: id (the call sites' kind)
        "stamp point" => ModWords.Plural("jose.stamp_points", n, "{n} stamp point", "{n} stamp points"),   // lang: id
        _ => ModWords.Plural("jose.points", n, "{n} point", "{n} points"),
    }).Replace("{n}", ModWords.Number(n));   // lang: id (a slot)
}
