using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The SECONDHAND CLOTHES shop in Kichijoji, "Furugi no Neuchi" (Royal; CALL_VINTAGE_SHOP from FHIT_005_001): it buys SOOTY armor
/// (2026-10-22, Haru's daily-life list; RE_FINDINGS §97; `C:\p5r_re\scripts\vp_vintage.out`, `vintage_shop*.out`). Two tasks:
///   FCL_VINTAGE_SHOP_DRAW (update FUN_140F5D860) — int + 0x998 its state (3 = open) · short + 0x99C the STEP (0 the list,
///     1 the quantity, 4 Cancel / Sell) · int + 0x944 the rows · + 0x9A4 + row × 0xC {u32 item (0 = "Sell All Clothes"), u32 price
///     (that row: the whole sale's total), u32 have} · byte + 0xE60 the quantity · byte + 0xE61 the button (0 Sell, 1 Cancel)
///   FCL_VINTAGE_SHOP_SELECT_DRAW (update FUN_140F5F9E0) — byte + 2 its state (4 = taking input) · short + 0x10 the row
/// The money is the player's (u32 0x1428551FC). "Sell All Clothes" and its card ("Sell all sooty armor. No returns accepted after
/// sale.") are artwork, copied off the screen; an armor row's card is the item's own description and "Have: N".
/// </summary>
internal sealed unsafe class VintageShop
{
    private const string ShopTask = "FCL_VINTAGE_SHOP_DRAW", ListTask = "FCL_VINTAGE_SHOP_SELECT_DRAW";
    private const int ShopFunction = 0xF5D860, ListFunction = 0xF5F9E0;
    private const int StepList = 0, StepQuantity = 1, StepConfirm = 4, ListInput = 4, MaxRows = 64;
    private const int MoneyAddress = 0x28551FC;

    private const string SellAll = "Sell All Clothes", SellAllCard = "Sell all sooty armor. No returns accepted after sale.";
    private const string Look = "SECONDHAND CLOTHES in big hand-cut letters at the top left, a price tag with a hunched figure and "
                              + "\"clothes\" hanging under it; the list on a black panel under a white strip saying \"Furugi no Neuchi\"; "
                              + "your money at the top right, the item's card at the bottom right.";

    private readonly ShopPanel.Offer _panel = new();

    internal VintageShop()
    {
        MenuPanel.Init();
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.VintageShop" }.Start();
    }

    private void Poll()
    {
        nint spokenShop = 0;
        int spokenRow = -1, spokenStep = -1, spokenQuantity = -1, spokenButton = -1;
        uint moneyBefore = 0;
        bool confirming = false;   // Cancel / Sell was up since the list or the quantity: the sale's own steps follow it
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) { _panel.Withdraw(); continue; }
                nint shop = TaskRegistry.WorkOf(TaskRegistry.FindNode(ShopTask, ShopFunction));
                nint list = TaskRegistry.WorkOf(TaskRegistry.FindNode(ListTask, ListFunction));
                if (shop == 0 || list == 0)
                {
                    _panel.Withdraw();
                    // Sell All leaves nothing to list: the shop closes at once, so its sale is said here
                    if (spokenShop != 0 && confirming && Money() is { } after && after > moneyBefore)
                        Speech.SayAsync(ModWords.Fill("shop.v.sold", "Sold. You have {s1}.", ("s1", Yen(after))));
                    spokenShop = 0;
                    spokenStep = -1;
                    confirming = false;
                    continue;
                }
                int state = 0, rows = 0;
                short step = 0, row = 0;
                byte listState = 0, quantity = 0, button = 0;
                if (!TryReadRaw(shop + 0x998, &state, 4) || !TryReadRaw(shop + 0x99C, &step, 2) || !TryReadRaw(shop + 0x944, &rows, 4)
                    || !TryReadRaw(list + 2, &listState, 1) || !TryReadRaw(list + 0x10, &row, 2)
                    || !TryReadRaw(shop + 0xE60, &quantity, 1) || !TryReadRaw(shop + 0xE61, &button, 1)) continue;
                if (state != 3 || listState != ListInput || rows is < 1 or > MaxRows || (uint)row >= (uint)rows) continue;
                var record = Record(shop, row);
                if (record is null) continue;
                var (item, price, have) = record.Value;
                if (Money() is not { } money) continue;   // a failed read is not 0 yen: it made a cancelled sale "Sold"
                // I J K L: the row under the cursor, kept through its quantity and confirm, the money last
                int at = row, count = rows;   // copies: a lambda cannot take locals whose address was read into
                _panel.Show($"{at}|{item}|{have}|{money}", () => PanelRows(item, price, have, at, count, money));

                bool opening = shop != spokenShop;
                if (opening)
                {
                    spokenShop = shop;
                    spokenRow = spokenStep = spokenQuantity = spokenButton = -1;
                    moneyBefore = money;
                    confirming = false;
                }

                string? line = null;
                if (step == StepList)
                {
                    bool sold = confirming && money > moneyBefore;
                    if (opening || sold || row != spokenRow || spokenStep != StepList)
                    {
                        line = RowLine(item, price, have, row, rows);
                        if (sold) line = $"{ModWords.Fill("shop.v.sold", "Sold. You have {s1}.", ("s1", Yen(money)))} {line}";
                        if (opening)
                            line = KeyHelp.WithKeys(Looks.After(ModWords.Fill("shop.v.open", "Secondhand clothes, Furugi no Neuchi. {s1} You have {s2}.", ("s1", line), ("s2", Yen(money))), "vintage_shop", Look), "vintage");   // the money LAST (Haru, 2026-10-28)
                    }
                }
                else if (step == StepQuantity && (spokenStep != StepQuantity || quantity != spokenQuantity))
                    line = ModWords.Fill("shop.v.quantity", "Quantity {s1}, total {s2}.", ("s1", quantity), ("s2", Yen((uint)(quantity * price))));
                else if (step == StepConfirm)
                {
                    if (spokenStep != StepConfirm)
                        line = (item == 0 ? ModWords.Fill("shop.v.sell_all", "Sell all clothes for {s1}? ", ("s1", Yen(price))) : ModWords.Fill("shop.v.sell_n", "Sell {s1} {s2} for {s3}? ", ("s1", quantity), ("s2", Name(item)), ("s3", Yen((uint)(quantity * price)))))
                             + Button(button);
                    else if (button != spokenButton) line = Button(button);
                }

                if (step == StepConfirm) confirming = true;
                else if (step is StepList or StepQuantity) { confirming = false; moneyBefore = money; }
                spokenStep = step;
                spokenRow = row;
                spokenQuantity = quantity;
                spokenButton = button;
                if (line != null) Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Vintage] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static (uint Item, uint Price, uint Have)? Record(nint shop, int row)
    {
        uint* r = stackalloc uint[3];
        return TryReadRaw(shop + 0x9A4 + (nint)row * 0xC, r, 12) ? (r[0], r[1], r[2]) : null;
    }

    /// <summary>"Sell All Clothes, 1 of 4. Sell all sooty armor. …" / "Sooty Boots, 1,400 yen, have 1, 3 of 4. Men's equipment. …"</summary>
    private static string RowLine(uint item, uint price, uint have, int row, int rows)
    {
        if (item == 0) return $"{ScreenWords.Get("vintage.sellall", SellAll)}, {ModWords.Of(row + 1, rows)}. {ScreenWords.Get("vintage.sellall.card", SellAllCard)}";
        string line = ModWords.Fill("vintage.row_have", "{s1}, {s2}, have {s3}, {s4}.", ("s1", Name(item)), ("s2", Yen(price)), ("s3", have), ("s4", ModWords.Of(row + 1, rows)));
        return ItemText.ItemDescription((int)item) is { } about ? $"{line} {about}" : line;
    }

    /// <summary>The row's I J K L rows: its name, price, how many you have and its place · its card · the money.</summary>
    private static List<Battle.PanelCursor.Row> PanelRows(uint item, uint price, uint have, int row, int rows, uint money)
    {
        string place = $"{ModWords.Of(row + 1, rows)}";
        return item == 0
            ? ShopPanel.Rows(ShopPanel.Items(ScreenWords.Get("vintage.sellall", SellAll), Yen(price), place), ShopPanel.Text(ScreenWords.Get("vintage.sellall.card", SellAllCard)), ShopPanel.Items(Yen(money)))
            : ShopPanel.Rows(ShopPanel.Items(Name(item), Yen(price), ModWords.Fill("shop.have_lower", "have {s1}", ("s1", have)), place), ShopPanel.Text(ItemText.ItemDescription((int)item)),
                             ShopPanel.Items(Yen(money)));
    }

    private static string Name(uint item) => ItemText.ItemName((int)item) ?? ModWords.Get("shop.v.armor", "Armor");

    private static string Button(byte button) => button == 0 ? ScreenWords.Get("shop.sell", "Sell") + "." : ScreenWords.Get("shop.cancel", "Cancel") + ".";

    private static uint? Money()
    {
        uint money = 0;
        return TryReadRaw(BaseAddress + MoneyAddress, &money, 4) && money <= 99_999_999 ? money : null;
    }

    private static string Yen(uint yen) => $"{ModWords.Number(yen)} {ScreenWords.Yen}";
}
