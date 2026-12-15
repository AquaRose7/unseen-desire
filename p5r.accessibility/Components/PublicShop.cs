using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The TOWN SHOPS — supermarkets, bookstores, flower shops, vending machines, Big Bang Burger…
/// (flowscript CALL_PUBLIC_SHOP → task <c>FCL_PUBLIC_SHOP_LIST</c>, created by FUN_140F317C0,
/// update FUN_140F31E70, input FUN_140F33270). RE_FINDINGS §45c. Its work:
///
///   + 0x08 int  main state (3 = running) · + 0xC8 byte its step (3 = taking input)
///   + 0x0C int  INPUT state: 0 list · 1 quantity · 4 confirm · 5 / 3 buying · 7 closing
///   + 0x13 byte window cursor + 0xA44 short scroll → row · + 0xC4 short rows · + 0x88 short[] the
///               ENTRY shown on each row
///   entry e = + 0x57C + e * 0x28: byte kind (0 / 0xFF / 0x9D = one item, else a set) · + 2 u16 item
///               (a set: its pack number) · + 4 byte how many per purchase · + 0x20 int price rate %
///   pack p = + 0xCC + p * 0x18: five {u16 item, byte count} (not what a delivered set holds: <see cref="SetHelp"/>) · + 0x14 u32 the pack's price
///   + 0x1C short quantity · + 0x1808 short[row] most you can buy · + 0x20 byte confirm (1 = Buy)
///   + 0x149C int −total while choosing · + 0x1488 int money (or the shop's own points)
///   + 0xC6 short SHOP → fclPublicShopName.ftd (static 0x1429000C8, 0x30) "Taisho Store";
///               fclPublicShopDataTable.ftd (static 0x1429000B0) 4 bytes each: + 0 the SIGN's art, + 3
///               what it takes (1, 2, 9 = other currencies; anything else yen — the lottery is 8)
///   stock: byte 0x1428658D6 + shop * 0x7A + entry (0 = sold out)
/// Price, as FUN_140F32700 computes it: the item's price (ItemData.Price) × rate / 100 (× 0.8 at
/// shop 2 on weekends, FUN_140F464C0) × how many per purchase, rounded UP to 10 yen.
/// Checked at Taisho Store (shop 8): Uji Matcha Flan 2,400, Truffles 2,800, Castella 1,500,
/// Drizzled Natto 1,300 — and a real purchase (Castella: 118,290 → 116,790 yen, "Sold Out").
/// The shop's header sign and the Cancel / Buy captions are artwork.
/// </summary>
internal unsafe class PublicShop
{
    private const string TaskName = "FCL_PUBLIC_SHOP_LIST";
    private const int List = 0, Quantity = 1, Confirm = 4, Closing = 7;
    // SOLD OUT (Haru, 2026-11-03: the bookstore went silent after its last book). When a purchase leaves every row sold out, the game's buy (FUN_140F32700)
    // sets 0x1428517C7 and clears 0x1428517C6; once the money has counted down the list goes to state 7, its CLOSING state, which with 0x1428517C6 off still
    // runs the list's cursor (FUN_140F33270 case 7; one Down moved + 0x13 from 0 to 1, the screen drawn) until a press leaves the shop (+ 0x17E0 = 1).
    // 0x1428517C6 on = a shop that closes after any purchase (its data byte 3 is 3, 4, 5, 7 or 8): no list then. RE_FINDINGS §45c.
    private static readonly nint SoldOutFlag = unchecked((nint)0x1428517C7L), ClosesAfterBuy = unchecked((nint)0x1428517C6L);
    private const int ClosedAt = 0x17E0;
    private static readonly nint ShopNames = unchecked((nint)0x1429000C8L);
    private static readonly nint ShopData = unchecked((nint)0x1429000B0L);
    private static readonly nint SetNames = unchecked((nint)0x1429000C0L);
    private static readonly nint PointsTable = unchecked((nint)0x1429000E8L);
    private const int Stock = 0x28658D6, DayPointer = 0x286C188;
    // A SET: its name in the table above, rows of 0x30 (0x40 read the wrong name or none: the Home Shopping Program's cursor was silent, Haru, 2026-11-02), and the description
    // the game draws in the message file behind window slot 16, setItem_000 .. 042, numbered as the sets (RE_FINDINGS §45c).
    private const int SetNameSize = 0x30, SetHelpSlot = 16, SetHelpCount = 43;

    // The SIGN drawn above the shop's name (artwork): byte 0 of its fclPublicShopDataTable entry
    // indexes the facility/fcl_ps_title/h_name_*.dds list in the order the exe names them.
    // Checked: Taisho Store 13 = "PREMIUM SUPERMARKET" (KOKYUSUPER), Next Ace 30 = "SPORTS STORE",
    // Dispersed Lottery 3 = "LOTTERY STAND".
    // The other captions are read off the file names.
    private static readonly string[] Signs =
    {
        "Recycle Shop", "Wholesale Supermarket", "Sweet Potato Stand", "Lottery Stand", "Juice Bar", "Station Shop",
        "Drugstore", "Street Vendor", "Discount Store", "Bookstore", "Rental Shop", "Bookstore", "CD Shop",
        "Premium Supermarket", "Souvenir Shop", "Accessory Shop", "Jewelry Store", "Cosmetics Shop", "Bakery",
        "School Store", "Flower Shop", "Furniture Store", "Game Shop", "Old Shop", "Otaku Shop", "Electronics Store",
        "Vending Machine", "Burger Shop", "Convenience Store", "Shady Shop", "Sports Store", "Church", "Theater",
        "Japanese Goods", "Acupuncture Clinic", "Power Stone Shop", "Incense Shop", "Stationery Store",
        "Fried Food Shop", "Secondhand Clothes", "Food Shop", "Chinese Restaurant",
    };

    private const string Look =
        "The shop's sign stands at the top left over the scene; the goods are listed on a black panel with their prices, the " +
        "chosen one lit yellow; what you have to spend is at the top right, and the item's description, with how many you " +
        "have, on a white card at the bottom right.";

    private readonly Thread _thread;
    private readonly ShopPanel.Offer _panel = new();

    internal PublicShop()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PublicShop" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x200];
        (int state, int a, int b) spoken = (-1, -1, -1);
        bool entering = true;
        int moneyBefore = 0, dealEntry = -1, dealQty = 0, shop = -1;

        while (true)
        {
            Thread.Sleep(20);   // 40 left up to ~50 ms between the game's cursor and the line (measured, cursor_latency.py)
            try
            {
                if (!GameHasFocus()) { _panel.Withdraw(); continue; }
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, w, 0x200) || *(int*)(w + 0x08) != 3 || w[0xC8] != 3)
                {
                    _panel.Withdraw();
                    spoken = (-1, -1, -1);
                    entering = true;
                    dealEntry = -1;
                    continue;
                }
                shop = *(short*)(w + 0xC6);
                int state = *(int*)(w + 0x0C);
                if (state == Closing && SoldOut(work)) state = List;   // every row sold out: the list stays up, its cursor alive, until a press leaves
                int rows = *(short*)(w + 0xC4);
                int row = w[0x13] + ReadShort(work + 0xA44);   // + 0xA44 lies past the 0x200 copied
                int money = 0;
                TryReadRaw(work + 0x1488, &money, 4);
                // Byte 3 of the shop's data picks what it takes (FUN_140F31E70 case 1): 1, 2 and 9 are
                // the game's other currencies (points, counters); everything else is money. The
                // lottery stand is 8 — "points" there was wrong.
                int currency = Currency(shop);
                bool yen = currency is not (1 or 2 or 9);
                _unit = currency == 2 ? ModWords.Get("shop.medals", "medals") : ModWords.Get("shop.points", "points");   // 2 = the casino's medals (FUN_140D658B0(0xA2))
                // I J K L: the row under the cursor, kept through its quantity and confirm, the money last
                if (state is List or Quantity or Confirm && rows is > 0 and <= 120 && (uint)row < (uint)rows && EntryAt(work, row) is var at and >= 0)
                {
                    int cash = money;   // a copy: a lambda cannot take a local whose address was read into
                    _panel.Show($"{shop}|{row}|{at}|{cash}", () => PanelRows(work, shop, at, row, rows, yen, cash));
                }

                string? line = null;
                // A purchase just went through: back on the list with less money.
                if (dealEntry >= 0 && state == List && money < moneyBefore)
                {
                    var bought = Entry(work, dealEntry);
                    string what = bought is { } e ? Name(work, e) ?? ModWords.Get("shop.it", "it") : ModWords.Get("shop.it", "it");
                                    if (dealQty > 1) what = ModWords.Fill("shop.qty_name", "{s1} {s2}", ("s1", dealQty), ("s2", what));
                    int have = bought is { Set: false } b2 ? ItemData.Owned(b2.Item) : -1;
                    line = $"{ModWords.Fill("shop.bought", "Bought {s1}.", ("s1", what))}{(have >= 0 ? ModWords.Fill("shop.have_n", " Have {s1}.", ("s1", have)) : "")} {Amount(money, yen)}.";
                    dealEntry = -1;
                    spoken = (List, row, EntryAt(work, row));   // the row is the one just bought
                }
                else if (state == List)
                {
                    // The money shown catches up a moment after the list is back (it counts down):
                    // keep the deal open and wait for it instead of taking "unchanged" as a cancel,
                    // and do not re-read the row just bought meanwhile.
                    if (rows <= 0 || rows > 120 || (uint)row >= (uint)rows) continue;
                    int entryNo = EntryAt(work, row);
                    if (dealEntry >= 0 && spoken.state == Confirm && spoken.b == row) { spoken = (List, row, entryNo); continue; }
                    if (entryNo < 0 || spoken == (List, row, entryNo)) continue;
                    line = RowLine(work, shop, entryNo, row, rows, yen);
                    if (line != null) spoken = (List, row, entryNo);
                }
                else if (state == Quantity)
                {
                    int qty = *(short*)(w + 0x1C);
                    if ((uint)row >= 120 || spoken == (Quantity, qty, row)) continue;
                    // + 0x149C (the −total) is refreshed a frame after the quantity: work it out.
                    int most = ReadShort(work + 0x1808 + row * 2);
                    int total = Entry(work, EntryAt(work, row)) is { } en && Price(work, shop, en, qty) is { } t ? t : -ReadInt(work + 0x149C);
                    line = ModWords.Fill("shop.qty_total", "{s1}, total {s2}", ("s1", qty), ("s2", Amount(total, yen)));
                                    if (spoken.state != Quantity) line = ModWords.Fill("shop.how_many", "How many? {s1}.", ("s1", line)) + ModWords.Fill("shop.up_to", " Up to {s1}.", ("s1", most));
                    spoken = (Quantity, qty, row);
                }
                else if (state == Confirm)
                {
                    int cursor = w[0x20];
                    if (spoken == (Confirm, cursor, row)) continue;
                    string choice = cursor == 1 ? ScreenWords.Get("shop.buy", "Buy") : ScreenWords.Get("shop.cancel", "Cancel");
                    if (spoken.state != Confirm)
                    {
                        int qty = *(short*)(w + 0x1C), entryNo = EntryAt(work, row);
                        string name = Entry(work, entryNo) is { } e ? Name(work, e) ?? ModWords.Get("shop.item", "item") : ModWords.Get("shop.item", "item");
                        int total = Entry(work, entryNo) is { } en && Price(work, shop, en, qty) is { } t ? t : -ReadInt(work + 0x149C);
                        line = $"{ModWords.Fill("shop.qty_total", "{s1}, total {s2}", ("s1", qty > 1 ? ModWords.Fill("shop.qty_name", "{s1} {s2}", ("s1", qty), ("s2", name)) : name), ("s2", Amount(total, yen)))}. {choice}";
                        moneyBefore = money;
                        dealEntry = entryNo;
                        dealQty = qty;
                    }
                    else line = choice;
                    spoken = (Confirm, cursor, row);
                }
                if (line is null) continue;

                if (entering)
                {
                    entering = false;
                    string? sign = Sign(shop), name = ShopName(shop);
                    string intro = name is null ? $"{sign ?? ModWords.Get("shop.shop", "Shop")}."
                                 : sign is null || string.Equals(sign, name, StringComparison.OrdinalIgnoreCase) ? $"{name}."
                                 : $"{sign}: {name}.";
                    // the money LAST (Haru, 2026-10-28: "say your money at last")
                    line = KeyHelp.WithKeys(Looks.After($"{intro} {line} {Amount(money, yen)}.", "public.shop", Look), "publicshop");
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[PublicShop] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The list in its sold-out state: the game's sold-out flag on, its close-after-a-purchase flag off, the shop not yet left.</summary>
    private static bool SoldOut(nint work)
    {
        byte soldOut = 0, closesAfterBuy = 1, closed = 1;
        return TryReadRaw(SoldOutFlag, &soldOut, 1) && soldOut != 0
            && TryReadRaw(ClosesAfterBuy, &closesAfterBuy, 1) && closesAfterBuy == 0
            && TryReadRaw(work + ClosedAt, &closed, 1) && closed == 0;
    }

    private readonly record struct ShopEntry(int No, bool Set, int Item, int Pack, int Rate);

    private static int EntryAt(nint work, int row) => (uint)row < 120 ? ReadShort(work + 0x88 + row * 2) : -1;

    private static ShopEntry? Entry(nint work, int no)
    {
        if (no is < 0 or > 0x7A) return null;
        byte* e = stackalloc byte[0x28];
        if (!TryReadRaw(work + 0x57C + no * 0x28, e, 0x28)) return null;
        bool set = e[0] is not (0 or 0xFF or 0x9D);
        return new ShopEntry(no, set, *(ushort*)(e + 2), e[4], *(int*)(e + 0x20));
    }

    /// <summary>"Castella, 1,500 yen, have 0, 3 of 4. Sponge cake topped with coarse sugar…"</summary>
    private static string? RowLine(nint work, int shop, int no, int row, int rows, bool yen)
    {
        if (Entry(work, no) is not { } e) return null;
        string? name = Name(work, e);
        if (name is null) { LogDebug($"[PublicShop] no name for entry {no} (item {e.Item:X4})"); return null; }
        byte stock = 1;
        TryReadRaw(BaseAddress + Stock + shop * 0x7A + no, &stock, 1);

        var parts = new List<string>();
        string price = stock == 0 ? SoldOutWord(shop, e) : Price(work, shop, e) is { } p ? Amount(p, yen) : "";
        string have = !e.Set && ItemData.Owned(e.Item) is var h and >= 0 ? ", " + ModWords.Fill("shop.have_lower", "have {s1}", ("s1", h)) : "";
        parts.Add($"{name}{(!e.Set && e.Pack > 1 ? $" ×{e.Pack}" : "")}{(price.Length > 0 ? $", {price}" : "")}{have}, {ModWords.Of(row + 1, rows)}");
        if (!e.Set)
        {
            if (ItemData.Effect(e.Item) is { } effect) parts.Add(effect);
            if (ItemText.ItemDescription(e.Item) is { } help) parts.Add(help);
        }
        else if (SetHelp(e.Item) is { } help) parts.Add(help);
        string line = string.Join(". ", parts);
        return line.Length > 0 && ".!?".Contains(line[^1]) ? line : line + ".";
    }

    /// <summary>The row's I J K L rows: its name, price, how many you have and its place · its effect and description (a set: what
    /// it contains) · the money.</summary>
    private static List<Battle.PanelCursor.Row> PanelRows(nint work, int shop, int no, int row, int rows, bool yen, int money)
    {
        if (Entry(work, no) is not { } e || Name(work, e) is not { } name) return new();
        byte stock = 1;
        TryReadRaw(BaseAddress + Stock + shop * 0x7A + no, &stock, 1);
        string? price = stock == 0 ? SoldOutWord(shop, e) : Price(work, shop, e) is { } p ? Amount(p, yen) : null;
        string? have = !e.Set && ItemData.Owned(e.Item) is var h and >= 0 ? ModWords.Fill("shop.have_lower", "have {s1}", ("s1", h)) : null;
        var head = ShopPanel.Items(!e.Set && e.Pack > 1 ? $"{name} ×{e.Pack}" : name, price, have, $"{ModWords.Of(row + 1, rows)}");
        var cash = ShopPanel.Items(Amount(money, yen));
        return e.Set
            ? ShopPanel.Rows(head, ShopPanel.Text(SetHelp(e.Item)), cash)
            : ShopPanel.Rows(head, ShopPanel.Text(ItemData.Effect(e.Item) is { } effect ? ModWords.Fill("shop.effect", "Effect: {s1}", ("s1", effect)) : null),
                             ShopPanel.Text(ItemText.ItemDescription(e.Item)), cash);
    }

    /// <summary>The word the game draws on a sold-out row (FUN_140F3B8F0): "Bought" for an item it marks so (a book, a doll, a
    /// rod: <see cref="ItemData.SoldOutAsBought"/>), else "Sold Out". A currency-5 shop (Scarlet) draws a third picture there,
    /// not read yet: "sold out" too.</summary>
    private static string SoldOutWord(int shop, ShopEntry e)
        => !e.Set && Currency(shop) != 5 && ItemData.SoldOutAsBought(e.Item) ? ModWords.Get("shop.bought_mark", "bought") : ModWords.Get("shop.sold_out", "sold out");

    private static string? Name(nint work, ShopEntry e)
        => e.Set ? FtdTable.EntryAddress(SetNames, (uint)e.Item, SetNameSize) is var a and not 0 ? ItemText.Decode(a, SetNameSize) : null
                 : ItemText.ItemName(e.Item);

    /// <summary>The set's description, as the game draws it. ⚠ Not the pack's items: a set the program delivers holds one placeholder there (item 0x3149, "Mini Dominion", only its count
    /// differing), which the game never shows, and the mod said "Contains: Mini Dominion".</summary>
    private static string? SetHelp(int pack)
        => MessagePanel.MessageCount(SetHelpSlot) == SetHelpCount ? MessagePanel.ReadMessage(SetHelpSlot, pack) : null;

    /// <summary>What <paramref name="qty"/> purchases cost, as FUN_140F32700 works it out, or null. A POINTS shop (currency 1,
    /// the fishing pond's prizes) takes the item's points from its own table; medals (2) and currency 9 are not worked out
    /// yet (their callers fall back to the game's own total, + 0x149C).</summary>
    private static int? Price(nint work, int shop, ShopEntry e, int qty = 1)
    {
        int currency = Currency(shop);
        if (currency is 2 or 9 || (currency == 1 && e.Set)) return null;
        int basePrice;
        if (currency == 1) basePrice = PointsPrice(e.Item);
        else if (e.Set)
        {
            uint pack = 0;
            if (!TryReadRaw(work + 0xCC + e.Item * 0x18 + 0x14, &pack, 4)) return null;
            basePrice = (int)pack;
        }
        else basePrice = ItemData.Price(e.Item);
        if (basePrice <= 0 || e.Rate <= 0) return null;
        int price = (int)((float)e.Rate * 0.01f * basePrice);
        if (shop == 2 && Weekend()) price = (int)(price * 0.8f);
        price *= Math.Max(qty, 1) * (e.Set ? 1 : Math.Max(e.Pack, 1));
        int rest = price % 10;
        return rest == 0 ? price : price + 10 - rest;
    }

    /// <summary>An item's price in a points shop: FUN_140F32700 looks it up in the FTD at *(0x1429000E8) — data = base + the
    /// u32 at + 0x10; + 8 int count; from + 0x10, 8 bytes each: short item, int points. Checked against the fishing pond's 13
    /// prizes (Medium Boilie 60 … Hi-Tech Rod 28,000, Weakener Spray 500; RE_FINDINGS §89). 0 when it is not there.</summary>
    private static int PointsPrice(int item)
    {
        nint ftd = 0;
        uint offset = 0;
        int count = 0;
        if (!TryReadRaw(PointsTable, &ftd, 8) || ftd < 0x10000 || !TryReadRaw(ftd + 0x10, &offset, 4)) return 0;
        nint data = ftd + (nint)offset;
        if (!TryReadRaw(data + 8, &count, 4) || count is < 1 or > 0x400) return 0;
        for (int i = 0; i < count; i++)
        {
            ushort id = 0;
            int points = 0;
            if (!TryReadRaw(data + 0x10 + i * 8, &id, 2)) return 0;
            if (id == item) return TryReadRaw(data + 0x14 + i * 8, &points, 4) ? points : 0;
        }
        return 0;
    }

    /// <summary>Saturday or Sunday, as FUN_140F464C0 counts them from the day number.</summary>
    private static bool Weekend()
    {
        nint dayPtr = 0;
        short day = 0;
        if (!TryReadRaw(BaseAddress + DayPointer, &dayPtr, 8) || dayPtr < 0x10000 || !TryReadRaw(dayPtr, &day, 2)) return false;
        int weekday = (day % 7 + 5) % 7;
        return weekday is 0 or 6;
    }

    private static string? Sign(int shop)
    {
        byte art = 0;
        nint entry = FtdTable.EntryAddress(ShopData, (uint)Math.Max(shop, 0), 4);
        // the sign in the game's language, off its own picture (ScreenWords "publicshop.sign.N", RE §153)
        return entry != 0 && TryReadRaw(entry, &art, 1) && art < Signs.Length ? ScreenWords.Get($"publicshop.sign.{art}", Signs[art]) : null;
    }

    private static int Currency(int shop)
    {
        byte c = 0;
        nint entry = FtdTable.EntryAddress(ShopData, (uint)Math.Max(shop, 0), 4);
        return entry != 0 && TryReadRaw(entry + 3, &c, 1) ? c : 0;
    }

    private static string? ShopName(int shop)
        => shop < 0 ? null : FtdTable.EntryAddress(ShopNames, (uint)shop, 0x30) is var a and not 0 ? ItemText.Decode(a, 0x30) : null;

    private static string Amount(int amount, bool yen)
        => $"{ModWords.Number(Math.Max(amount, 0))} {(yen ? ScreenWords.Yen : _unit)}";

    private static volatile string _unit = "points";

    private static int ReadInt(nint a) { int v = 0; TryReadRaw(a, &v, 4); return v; }
    private static int ReadShort(nint a) { short v = 0; TryReadRaw(a, &v, 2); return v; }
}
