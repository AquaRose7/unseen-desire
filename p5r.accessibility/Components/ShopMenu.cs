using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The SHOP ENGINE shared by Takemi's clinic (flowscript CALL_ITEM_SHOP_EX → task
/// <c>fcl_shop_item</c>) and the Airsoft shop Untouchable (CALL_WEAPON_SHOP_EX →
/// <c>fcl_shop_weapon</c>): both run task <c>fcl_shop_base</c> (created by FUN_140F5A920, update
/// FUN_140F48D20 — a state machine). RE_FINDINGS §45. Its work, state short + 0x04:
///
///   0x0D  commands      cursor + 0x1DC · count u16 + 0x1DA · command ids short + 0x1B8[n]
///                       (0..3 buy melee / ranged / protector / accessory, 11 sell)
///   0x0E  "who's it for" cursor + 0x1FC · count + 0x1F8 · party ids short + 0x1E2[n]
///   0x10  buy list      cursor + 0x4A + scroll + 0x4C · count int + 0x90 · rows *(+ 0x88), 0x24
///                       each: u32 price · u16 item · byte most you can buy · + 8 bit 0 NEW
///                       · + 0x1FA category (0..3 = equipment slot) · LB / RB move + 0x1FC
///   0x11  compare (X)   the list again, with the member's equipped item shown above it
///   0x12  quantity      + 0x204 (the clinic; equipment skips it)
///   0x13  confirm       + 0x1FE (1 = Buy, 0 = Cancel)
///   0x1A  "putting it on?"   + 0x200 (1 = Equip)
///   0x1C  appraisal     the item taken off + 0x208, its price int + 0x20C · + 0x202 (1 = Sell)
///   0x1E  sell list     rows as above but byte + 6 = how many you have; id xx000 = "Sell all";
///                       tab: cursor + 0x226, its id + 0x222 (5 treasure, 0 melee, 2 protectors,
///                       3 accessories, 4 items — the captions are artwork)
///   0x20  sell quantity + 0x22C · 0x21 sell confirm + 0x228 (1 = Sell) · 0x22 "sell all" confirm + 0x22A
///   0x15  Untouchable's CUSTOMIZE (command 5; Iwai's Starter / Camo / Expert Customization), after "who's it for": the member's
///         guns — the buy list's fields and rows (price, item), Q / E another member (+ 0x1FC); 0x16 "What job it'll be?": rows of
///         0x24 (u32 price; byte + 6 = how many you could buy - NOT the kind: the Remove row is the first one while a part is fitted), u16 + 0x16 the part, + 0x1A / 0x1C / 0x1E / 0x20 the gun's
///         Attack, Accuracy, Rounds and effect after it; 0x17 "This how you want it?" + 0x1FE (1 = Do it, 0 = Cancel). Read live
///         in Haru's game through the server, nothing changed (2026-11-09; RE §45)
///   0x24  the clinic's BUY ACCESSORIES list (command 13, Takemi's "Adds support items to the inventory at the clinic"): the buy
///         list's own fields and rows (Regen Patch 1–3, SP Adhesive 1–3), category 3; 0x23 its opening; 0x25 its confirm, one at a
///         time, + 0x1FE (1 = Buy, 0 = Cancel) — read live in Haru's game, 2026-11-09 (RE §45)
/// The clinic's HALF OFF badge: <c>fcl_shop_item</c> work + 0xDDD8 byte, set as the shop opens when Takemi's Discount (ability
/// 0x87, rank 7) is on (FUN_140EF1450, the clinic's create, shop_create.out); its work's head = the fcl_shop_base node.
/// Money: u32 0x1428551FC. Buying / selling returns straight to the list. ⚠ The task outlives
/// a visit (state 7 = idle until the next talk; 0x31 and up = closing): those count as closed.
/// Checked live: the clinic (buy 2 Nohar-M, cancel paths, 9 rows past the fold) and Untouchable
/// (Fundo-Kusari for Ann → equip → sell her Leather Whip for ¥360; sell a Medicine).
///
/// Every prompt, the shop headers, the command tags and the button captions are artwork —
/// authored from screenshots.
/// </summary>
internal unsafe class ShopMenu
{
    private const string BaseTask = "fcl_shop_base";
    private const int Commands = 0x0D, Member = 0x0E, List = 0x10, Compare = 0x11, Quantity = 0x12, Confirm = 0x13,
                      Equip = 0x1A, Appraisal = 0x1C, SellList = 0x1E, SellQuantity = 0x20, SellConfirm = 0x21,
                      SellAllConfirm = 0x22, AccessoryList = 0x24, AccessoryConfirm = 0x25,
                      CustomGuns = 0x15, CustomParts = 0x16, CustomConfirm = 0x17;
    private const int RangedSlot = 1, OnTheHouse = 279;   // Iwai's rank 10: "Allows you to customize your gun for free"
    private const int Money = 0x28551FC;

    private sealed record Shop(string Name, string Look, string Menu, string Who, string Browse, string HowMany,
                               string Sure, string PutOn, string TakeOld, string Selling, string SellHowMany, string SellSure);

    /// <summary>The shop's name as its art draws it in the game's language (ITEMSHOP.SPD 25, WEAPONSHOP.SPD 73 + 70 - 72: the Asian
    /// games draw MILITARY SHOP in English; read 2026-12-14); the Name stays the English id.</summary>
    private static string ShopName(Shop shop) => shop == Clinic ? ScreenWords.Get("shop.name.clinic", shop.Name)
        : shop == Airsoft ? ScreenWords.Get("shop.name.airsoft", shop.Name) : shop == Generic ? ModWords.Get("shop.name.generic", "Shop") : shop.Name;

    private static readonly Shop Clinic = new("Takemi Medical Clinic",
        Describe.DescWords.En("Blue bubbles burst over the exam room and tint it blue: the medicine list sits on a white card at the left under the clinic's "
        + "name and today's date, NEW stickers on the new ones and the chosen one's description below; Takemi lounges as a white "
        + "silhouette on the right, reading a sheet with her legs up."),
        "", "", "What are you buying...?", "How many...?", "Is this fine...?", "", "", "", "", "");

    private static readonly Shop Airsoft = new("Airsoft Shop Untouchable, Munehisa Iwai",
        Describe.DescWords.En("A green chain-link fence slams across the shop with Iwai behind it in black and white, a lollipop stick in his mouth; the "
        + "shop's name glows green at the top left, and your choices hang from the fence as green tags, the chosen one white and Sell "
        + "in yellow, with your money at the bottom right."),
        "Whaddya want?", "Who's it for?", "Which one ya want?", "How many?", "This good?",
        "They putting it on?", "Want me to take that?", "What're you selling?", "How many?", "That good?");

    private static readonly nint ClinicData = unchecked((nint)0x14240EC38L), AirsoftData = unchecked((nint)0x142416538L);

    // Each of Untouchable's screens is drawn differently (Haru: "the character selection and the
    // menu with items, sell etc … have their own draw"). Authored from screenshots; said once per
    // session each, when the screen is first entered.
    private static readonly Dictionary<int, string> AirsoftScreenLooks = new()
    {
        [Member] = Describe.DescWords.En("The party hangs from a chain as green dog tags down the middle, the chosen one "
                 + "white with their code name; their current gear is listed at the top left, Iwai on the right."),
        [List] = Describe.DescWords.En("A bright green board: the chosen member's code-name tag at the top left with LB and RB, "
               + "the goods with price and how many you own in the middle, stats and an EFFECT INFO card "
               + "along the bottom, Iwai behind the fence on the right."),
        [Compare] = Describe.DescWords.En("The equipped item sits on top in black, the one you are looking at on a white card "
                  + "below it, with orange arrows marking what goes up or down."),
        [SellList] = Describe.DescWords.En("Everything turns yellow: the tab at the top left with LB and RB, your items with "
                   + "their sell price and count in the middle, the EFFECT INFO card along the bottom."),
        // Customize (screenshots 2825, 2827, 2026-11-09)
        [CustomGuns] = Describe.DescWords.En("A yellow-green board: CUSTOM RANGED WEAPON in a black burst at the bottom left, the member's code-name tag "
                     + "at the top left with Q and E, the guns with their custom price in the middle, their numbers and an EFFECT INFO "
                     + "card along the bottom, Iwai on the right beside a red CUSTOM PRICE burst."),
        [CustomParts] = Describe.DescWords.En("CUSTOM in big letters at the top left over the gun and its numbers; the jobs hang as yellow-green cards down "
                      + "the middle, each with what it does, the chosen one showing the gun's numbers after it; Iwai's face fills the right."),
    };
    // The clinic's accessory list, said once like Untouchable's screens (Haru, 2026-11-09: "in the same look description that the
    // others have"; screenshot 2821)
    private const string ClinicAccessoriesLook = "The same white card lists the accessories with their prices under the clinic's name and "
        + "the date; a card below it shows the chosen one's skill, its info and how many you have, Takemi's white silhouette on the right.";
    private static readonly Shop Generic = new("Shop", "", "", "Who's it for?", "", "How many?", "", "", "", "", "How many?", "");
    private static nint loggedData;

    private static readonly Dictionary<int, string> CommandNames = new()
    {
        [0] = "Buy Melee Weapon", [1] = "Buy Ranged Weapon", [2] = "Buy Protector", [3] = "Buy Accessory", [11] = "Sell",
        [6] = "Buy Items", [13] = "Buy Accessories",   // the clinic's, drawn "BUY ITEMS" / "BUY ACCESSORIES" (screenshot 2820)
        [5] = "Customize",                             // Untouchable's (screenshot 2824)
    };
    /// <summary>A shop's words in the game's language, off its own art (FACILITY\ITEMSHOP.SPD / WEAPONSHOP.SPD; ScreenWords "shop.*",
    /// RE §153): Takemi's and Iwai's prompts, the commands, the tabs, the choices. English the copies in these tables.</summary>
    private static string W(string key, string english) => ScreenWords.Get("shop." + key, english);
    private static string P(Shop shop, string field, string english)
        => shop == Clinic ? W("clinic." + field, english) : shop == Airsoft ? W("iwai." + field, english) : english;
    private static string? Tab(int tab) => SellTabs.TryGetValue(tab, out var t) ? W($"tab.{tab}", t) : null;
    /// <summary>The sell list's first row: the game draws ONE such picture, "Sell All Treasure" (WEAPONSHOP.SPD 203, every language);
    /// another tab's (none seen) keeps the mod's words.</summary>
    private static string SellAll(int tab) => tab == 5 ? W("sellall", "Sell All Treasure") : Tab(tab) is { } t ? ModWords.Fill("shop.sell_all_tab", "Sell all {s1}", ("s1", t)) : ModWords.Get("shop.sell_all", "Sell all");

    private static readonly Dictionary<int, string> SellTabs = new()
    {
        [0] = "Melee Weapons", [1] = "Ranged Weapons", [2] = "Protectors", [3] = "Accessories", [4] = "Items", [5] = "Treasure",
    };

    private readonly Thread _thread;
    private readonly ShopPanel.Offer _panel = new();

    internal ShopMenu()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ShopMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x240];
        (int state, int a, int b, int c) spoken = (-1, -1, -1, -1);
        bool entering = true;
        int lastMember = -1, lastTab = -1, loggedState = -1;
        uint moneyBefore = 0;
        string? pending = null;             // what a purchase / sale did, said with the next line
        (string What, int Id, bool Sell) deal = default;

        while (true)
        {
            Thread.Sleep(20);   // 40 left up to ~50 ms between the game's cursor and the line (measured, cursor_latency.py)
            try
            {
                if (!GameHasFocus()) { _panel.Withdraw(); continue; }
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(BaseTask));
                // The task outlives a visit: between visits it idles in state 7 (reopened from there
                // on the next talk), and 0x31 and up are its closing steps. Both count as closed.
                if (work == 0 || !TryReadRaw(work, w, 0x240) || *(short*)(w + 0x04) is 7 or >= 0x31)
                {
                    _panel.Withdraw();
                    spoken = (-1, -1, -1, -1);
                    entering = true;
                    lastMember = lastTab = -1;
                    pending = null;
                    deal = default;
                    continue;
                }
                // Which shop: its data pointer (+ 0x968, a static per shop). The task name is no
                // guide — fcl_shop_weapon outlived the visit and would have named the clinic Untouchable.
                nint data = 0;
                TryReadRaw(work + 0x968, &data, 8);
                Shop shop = data == AirsoftData ? Airsoft : data == ClinicData ? Clinic : Generic;
                if (shop == Generic && data != loggedData) { LogDebug($"[Shop] unknown shop data {data:X}"); loggedData = data; }

                int state = *(short*)(w + 0x04);
                uint money = 0;
                TryReadRaw(BaseAddress + Money, &money, 4);

                // A deal just went through: the money moved while we were past a confirm. Back on a
                // list with the money unchanged, it was cancelled.
                if (deal.What != null && state is not (Confirm or AccessoryConfirm or SellConfirm or SellAllConfirm or Appraisal) && money != moneyBefore)
                {
                    int have = (deal.Id & 0xFFF) != 0 ? ItemData.Owned(deal.Id) : -1;
                    pending = $"{(deal.Sell ? ModWords.Fill("shop.sold", "Sold {s1}.", ("s1", deal.What)) : ModWords.Fill("shop.bought", "Bought {s1}.", ("s1", deal.What)))}{(have >= 0 ? ModWords.Fill("shop.have_n", " Have {s1}.", ("s1", have)) : "")} {Yen(money)}.";
                    deal = default;
                }
                else if (deal.What != null && state is List or AccessoryList or SellList or Commands && money == moneyBefore) deal = default;
                // a Customize order: free, so no money moves — the part fitted to the gun says it went through
                if (_customOrder.Gun != 0 && state != CustomConfirm)
                {
                    if (_customAt == 0) _customAt = Environment.TickCount64;
                    int now = ItemData.FittedPart(_customOrder.Gun);
                    if (now != _customOrder.Before && ItemText.ItemName(_customOrder.Gun) is { } gunName)
                    {
                        pending = now >= 0 && ItemData.PartName(now) is { } fitted ? ModWords.Fill("shop.done_with", "Done: {s1} with {s2}.", ("s1", gunName), ("s2", fitted))
                                                             : ModWords.Fill("shop.done_removed", "Done: {s1}, custom part removed.", ("s1", gunName));
                        _customOrder = default;
                    }
                    else if (Environment.TickCount64 - _customAt > 1500) _customOrder = default;   // cancelled
                    if (_customOrder.Gun == 0) _customAt = 0;
                }

                Offer(state, w, money);
                int before = spoken.state;
                string? line = State(shop, state, w, ref spoken, ref lastMember, ref lastTab, ref deal, money, ref moneyBefore);
                if (line != null && shop == Airsoft && before != state && AirsoftScreenLooks.TryGetValue(state, out var look)
                    && Looks.Take($"shop.airsoft.{state}"))
                    line = $"{line} {Describe.DescWords.Say(look)}";
                else if (line != null && shop == Clinic && state == AccessoryList && before != state)
                    line = Looks.After(line, "shop.clinic.accessories", ClinicAccessoriesLook);
                if (pending != null)
                {
                    // Back on the list after a deal the row is the one just bought or sold: say what
                    // happened, not the whole row again (its key is already updated).
                    if (state is List or AccessoryList or SellList or CustomParts or CustomGuns) line = null;
                    line = line is null ? pending : $"{pending} {line}";
                    pending = null;
                }
                if (line is null)
                {
                    if (state != loggedState && state is not (List or Compare or Commands or Member or Quantity or Confirm or Equip
                        or Appraisal or SellList or SellQuantity or SellConfirm or SellAllConfirm or AccessoryList or AccessoryConfirm
                        or CustomGuns or CustomParts or CustomConfirm))
                        LogDebug($"[Shop] state {state:X}");
                    loggedState = state;
                    continue;
                }

                if (entering)
                {
                    entering = false;
                    // the money LAST (Haru, 2026-10-28: "say your money at last")
                    // the clinic's HALF OFF badge, drawn on every screen while Takemi's Discount is on
                    string badge = shop == Clinic && ClinicHalfOff() ? ModWords.Get("shop.half_off", " Half off.") : "";
                    line = $"{ShopName(shop)}.{badge} {Sentence(line)} {Yen(money)}.";
                    if (shop.Look.Length > 0) line = Looks.After(line, "shop." + shop.Name, shop.Look);
                    line = KeyHelp.WithKeys(line, "shop", rows: true);   // its keys last
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Shop] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The line for the current state, or null when nothing changed.</summary>
    private static string? State(Shop shop, int state, byte* w, ref (int, int, int, int) spoken,
                                 ref int lastMember, ref int lastTab, ref (string What, int Id, bool Sell) deal,
                                 uint money, ref uint moneyBefore)
    {
        int count = *(int*)(w + 0x90);
        int index = *(short*)(w + 0x4A) + *(short*)(w + 0x4C);
        nint rows = *(nint*)(w + 0x88);
        int member = MemberId(w);
        int category = *(short*)(w + 0x1FA);
        int previous = spoken.Item1;
        bool fresh = previous != state;
        string? line = null;

        switch (state)
        {
            case Commands:
            {
                int cursor = *(int*)(w + 0x1DC), n = *(ushort*)(w + 0x1DA);
                if ((uint)cursor >= (uint)n || n > 16 || spoken == (state, cursor, 0, 0)) return null;
                int id = *(short*)(w + 0x1B8 + cursor * 2);
                string name = CommandNames.TryGetValue(id, out var s) ? W($"cmd.{id}", s) : ModWords.Fill("shop.option_n", "Option {s1}", ("s1", id));
                if (!CommandNames.ContainsKey(id)) LogDebug($"[Shop] unknown command {id}");
                line = $"{name}, {ModWords.Of(cursor + 1, n)}";
                if (fresh) line = $"{P(shop, "menu", shop.Menu)} {line}";
                spoken = (state, cursor, 0, 0);
                lastMember = lastTab = -1;
                break;
            }
            case Member:
            {
                int cursor = *(short*)(w + 0x1FC), n = *(short*)(w + 0x1F8);
                if ((uint)cursor >= (uint)n || n > 12 || spoken == (state, cursor, 0, 0)) return null;
                string? who = Party.Name(member);
                if (who is null) return null;
                var gear = new List<string>();
                for (int slot = 0; slot < 4; slot++)
                    if (Party.Equipped(member, slot) is var id and > 0 && ItemText.ItemName(id) is { } name)
                        gear.Add($"{Party.SlotNames[slot]}: {name}");
                line = $"{who}, {ModWords.Of(cursor + 1, n)}. {string.Join(". ", gear)}.";
                if (fresh) line = $"{P(shop, "who", shop.Who)} {line}";
                spoken = (state, cursor, 0, 0);
                lastMember = member;
                break;
            }
            case List:
            case AccessoryList:
            case Compare:
            case SellList:
            {
                bool sell = state == SellList;
                int tab = sell ? *(short*)(w + 0x222) : -1;
                if (count is < 0 or > 400 || rows < 0x10000) return null;
                var head = new List<string>();
                if (sell && tab != lastTab) { head.Add(Tab(tab) ?? ModWords.Fill("shop.tab_n", "Tab {s1}", ("s1", tab))); lastTab = tab; }
                if (!sell && category < 4 && member > 0 && member != lastMember && Party.Name(member) is { } who)
                { head.Add(who); lastMember = member; }
                if (count == 0)
                {
                    if (spoken == (state, -1, tab, member)) return null;
                    head.Add(ModWords.Get("nav.cur.nothing_here", "Nothing here."));
                    spoken = (state, -1, tab, member);
                }
                else
                {
                    if ((uint)index >= (uint)count) return null;
                    var row = Row(rows, index);
                    if (row is null) return null;
                    // The gear shop's "×N" counts the copies the party wears as well (Iron Pipe ×1 once
                    // Ryuji had equipped it, with none in the bag).
                    int have = sell ? row.Value.Max
                             : ItemData.Owned(row.Value.Id) + (category < 4 ? EquippedCount(w, row.Value.Id) : 0);
                    var key = (state, index, tab * 1000 + member, have);
                    if (key == spoken && head.Count == 0) return null;
                    // B out of Compare lands on the row just heard: no need to hear it again.
                    if (state == List && previous == Compare && spoken.Item2 == index && head.Count == 0)
                    {
                        spoken = key;
                        return null;
                    }
                    string? rowLine = sell
                        ? SellRowLine(row.Value, index, count, tab)
                        : BuyRowLine(row.Value, index, count, have, category < 4 ? member : -1, category);
                    if (rowLine is null) return null;
                    head.Add(rowLine);
                    spoken = key;
                }
                line = string.Join(". ", head);
                if (fresh && state == Compare) line = $"{W("compare", "Compare")}. {EquippedLine(member, category)} {line}";
                else if (fresh && previous != Compare) line = $"{(sell ? P(shop, "selling", shop.Selling) : P(shop, "browse", shop.Browse))} {line}";
                break;
            }
            case CustomGuns:
            {
                if (count is <= 0 or > 64 || rows < 0x10000 || (uint)index >= (uint)count || Row(rows, index) is not { } gun) return null;
                var head = new List<string>();
                // Q / E: another member's guns
                if (member > 0 && member != lastMember && Party.Name(member) is { } who) { head.Add(who); lastMember = member; }
                var key = (state, index, member, gun.Id);
                if (key == spoken && head.Count == 0) return null;
                if (CustomGunLine(gun, index, count, member) is not { } gunLine) return null;
                head.Add(gunLine);
                spoken = key;
                line = string.Join(". ", head);
                if (fresh && previous != CustomParts)
                    line = $"{W("iwai.which", "Which one?")}{(ConfidantAbility.Active(OnTheHouse) == true ? ModWords.Get("shop.custom_free", " Custom price: free.") : "")} {line}";
                break;
            }
            case CustomParts:
            {
                if (count is <= 0 or > 16 || rows < 0x10000 || (uint)index >= (uint)count || spoken == (state, index, 0, 0)) return null;
                if (PartRow(rows, index) is not { } part || PartLine(part, index, count) is not { } partLine) return null;
                // entering: the gun as it stands now, as the screen's top left draws it
                line = fresh && previous != CustomConfirm ? ModWords.Fill("shop.what_job", "{s1} What job it'll be? {s2}", ("s1", GunNow(part.Gun)), ("s2", partLine)) : partLine;
                spoken = (state, index, 0, 0);
                break;
            }
            case CustomConfirm:
            {
                int cursor = *(short*)(w + 0x1FE);
                if (spoken == (state, cursor, index, 0)) return null;
                string choice = cursor == 1 ? W("doit", "Do it") : W("cancel", "Cancel");
                line = choice;
                if (fresh && PartRow(rows, index) is { } part && ItemText.ItemName(part.Gun) is { } gunName)
                {
                    string job = part.Remove ? ModWords.Get("shop.remove_part", "Remove Custom Part") : ItemData.PartName(part.Part) ?? "";
                    line = $"{W("iwai.custom", "This how you want it?")} {gunName}, {job}. {choice}";
                    _customOrder = (part.Gun, ItemData.FittedPart(part.Gun));
                }
                spoken = (state, cursor, index, 0);
                break;
            }
            case Quantity:
            case SellQuantity:
            {
                bool sell = state == SellQuantity;
                int qty = *(short*)(w + (sell ? 0x22C : 0x204));
                if ((uint)index >= (uint)count || spoken == (state, qty, index, 0)) return null;
                var row = Row(rows, index);
                if (row is null) return null;
                line = sell ? ModWords.Fill("shop.qty_get", "{s1}, you get {s2}", ("s1", qty), ("s2", Yen((uint)(qty * row.Value.Price))))
                                : ModWords.Fill("shop.qty_total", "{s1}, total {s2}", ("s1", qty), ("s2", Yen((uint)(qty * row.Value.Price))));
                if (fresh)
                    line = sell ? $"{P(shop, "howmany", shop.SellHowMany)} {line}.{ModWords.Fill("shop.you_have", " You have {s1}.", ("s1", row.Value.Max))}"
                                : $"{P(shop, "howmany", shop.HowMany)} {line}.{ModWords.Fill("shop.up_to", " Up to {s1}.", ("s1", row.Value.Max))}";
                spoken = (state, qty, index, 0);
                break;
            }
            case Confirm:
            case AccessoryConfirm:
            case SellConfirm:
            {
                bool sell = state == SellConfirm;
                int cursor = *(short*)(w + (sell ? 0x228 : 0x1FE));
                if ((uint)index >= (uint)count || spoken == (state, cursor, index, 0)) return null;
                var row = Row(rows, index);
                if (row is null) return null;
                string choice = sell ? (cursor == 1 ? W("sell", "Sell") : W("dontsell", "Don't Sell")) : (cursor == 1 ? W("buy", "Buy") : W("cancel", "Cancel"));
                if (fresh)
                {
                    int qty = sell ? *(short*)(w + 0x22C) : state == Confirm && *(short*)(w + 0x204) > 0 ? *(short*)(w + 0x204) : 1;
                    string name = ItemText.ItemName(row.Value.Id) ?? ModWords.Get("shop.item", "item");
                    string what = qty > 1 ? ModWords.Fill("shop.qty_name", "{s1} {s2}", ("s1", qty), ("s2", name)) : name;
                    line = $"{(sell ? P(shop, "sellsure", shop.SellSure) : P(shop, "sure", shop.Sure))} {what}, {Yen((uint)(qty * row.Value.Price))}. {choice}";
                    moneyBefore = money;
                    deal = (what, row.Value.Id, sell);
                }
                else line = choice;
                spoken = (state, cursor, index, 0);
                break;
            }
            case SellAllConfirm:
            {
                int cursor = *(short*)(w + 0x22A);
                if ((uint)index >= (uint)count || spoken == (state, cursor, index, 0)) return null;
                var row = Row(rows, index);
                if (row is null) return null;
                string choice = cursor == 1 ? W("sell", "Sell") : W("dontsell", "Don't Sell");
                if (fresh)
                {
                    int tab = *(short*)(w + 0x222);
                    string what = Tab(tab) is { } tabName ? ModWords.Fill("shop.sell_all_of", "Sell all {s1}", ("s1", tabName)) : ModWords.Get("shop.sell_all_it", "Sell all of it");
                                    line = $"{P(shop, "sellsure", shop.SellSure)} {what}, {Yen(row.Value.Price)}. {choice}";
                    moneyBefore = money;
                    deal = (what, row.Value.Id, true);
                }
                else line = choice;
                spoken = (state, cursor, index, 0);
                break;
            }
            case Equip:
            {
                int cursor = *(short*)(w + 0x200);
                if (spoken == (state, cursor, 0, 0)) return null;
                string choice = cursor == 1 ? W("equip", "Equip") : W("dontequip", "Don't Equip");
                line = fresh ? $"{P(shop, "puton", shop.PutOn)} {choice}" : choice;
                spoken = (state, cursor, 0, 0);
                break;
            }
            case Appraisal:
            {
                int cursor = *(short*)(w + 0x202);
                if (spoken == (state, cursor, 0, 0)) return null;
                string choice = cursor == 1 ? W("sell", "Sell") : W("dontsell", "Don't Sell");
                if (fresh)
                {
                    int old = *(ushort*)(w + 0x208), price = *(int*)(w + 0x20C);
                    string name = ItemText.ItemName(old) ?? ModWords.Get("shop.old_one", "the old one");
                    line = $"{P(shop, "takeold", shop.TakeOld)} {name}, {Yen((uint)Math.Max(price, 0))}. {choice}";
                    moneyBefore = money;
                    deal = (name, old, true);
                }
                else line = choice;
                spoken = (state, cursor, 0, 0);
                break;
            }
        }
        return line;
    }

    /// <summary>I J K L (<see cref="ShopPanel"/>): on "who's it for" the member and their gear, on a list the item under the
    /// cursor — kept through its quantity and confirm —, the money last; none on the commands.</summary>
    private void Offer(int state, byte* w, uint money)
    {
        switch (state)
        {
            case Commands:
                _panel.Withdraw();
                break;
            case Member:
            {
                int member = MemberId(w), cursor = *(short*)(w + 0x1FC), n = *(short*)(w + 0x1F8);
                if (member <= 0 || Party.Name(member) is not { } who) break;
                _panel.Show($"member|{member}|{money}", () =>
                {
                    var rows = new List<Battle.PanelCursor.Row> { ShopPanel.Items(who, $"{ModWords.Of(cursor + 1, n)}") };
                    for (int slot = 0; slot < 4; slot++)
                        if (Party.Equipped(member, slot) is var id and > 0 && ItemText.ItemName(id) is { } name)
                            rows.Add(ShopPanel.Items(new[] { $"{Party.SlotNames[slot]}: {name}" }.Concat(StatItems(id, 0)).ToArray()));
                    rows.Add(ShopPanel.Items(Yen(money)));
                    return rows;
                });
                break;
            }
            case CustomGuns:
            {
                int count = *(int*)(w + 0x90), index = *(short*)(w + 0x4A) + *(short*)(w + 0x4C), member = MemberId(w);
                nint list = *(nint*)(w + 0x88);
                if (count is <= 0 or > 64 || list < 0x10000 || (uint)index >= (uint)count || Row(list, index) is not { } gun
                    || ItemText.ItemName(gun.Id) is not { } name)
                {
                    _panel.Withdraw();
                    break;
                }
                _panel.Show($"customgun|{index}|{gun.Id}|{member}|{money}|{ItemData.FittedPart(gun.Id)}", () =>
                {
                    int equipped = member > 0 ? Party.Equipped(member, RangedSlot) : 0;
                    var stats = StatItems(gun.Id, equipped);
                    int part = ItemData.FittedPart(gun.Id);
                    return ShopPanel.Rows(
                        ShopPanel.Items(name, gun.Id == equipped && equipped > 0 ? "equipped" : null, Yen(gun.Price), $"{ModWords.Of(index + 1, count)}"),
                        stats.Count > 0 ? ShopPanel.Items(stats.ToArray()) : null,
                        ShopPanel.Text(part >= 0 && ItemData.PartName(part) is { } fitted ? ModWords.Fill("shop.fitted", "Fitted: {s1}", ("s1", fitted)) : null),
                        ShopPanel.Text(ItemData.Effect(gun.Id) is { } effect ? ModWords.Fill("shop.effect", "Effect: {s1}", ("s1", effect)) : null),
                        ShopPanel.Text(ItemText.ItemDescription(gun.Id)), ShopPanel.Items(Yen(money)));
                });
                break;
            }
            case CustomParts or CustomConfirm:
            {
                int count = *(int*)(w + 0x90), index = *(short*)(w + 0x4A) + *(short*)(w + 0x4C);
                nint list = *(nint*)(w + 0x88);
                if (count is <= 0 or > 16 || list < 0x10000 || (uint)index >= (uint)count || PartRow(list, index) is not { } p
                    || (p.Remove ? ModWords.Get("shop.remove_part", "Remove Custom Part") : ItemData.PartName(p.Part)) is not { } name)
                {
                    _panel.Withdraw();
                    break;
                }
                _panel.Show($"custompart|{index}|{p.Gun}|{p.Part}|{p.Remove}|{money}", () =>
                {
                    bool fitted = !p.Remove && ItemData.FittedPart(p.Gun) == p.Part;
                    return ShopPanel.Rows(
                        ShopPanel.Items(name, fitted ? "fitted" : null, $"{ModWords.Of(index + 1, count)}"),
                        ShopPanel.Items(PartResults(p).ToArray()),
                        ShopPanel.Text(ItemData.EffectName(p.Effect) is { } effect ? ModWords.Fill("shop.effect", "Effect: {s1}", ("s1", effect)) : null),
                        ShopPanel.Text(p.Remove ? null : ItemData.PartDescription(p.Part)),
                        ShopPanel.Text(GunNow(p.Gun)), ShopPanel.Items(Yen(money)));
                });
                break;
            }
            case List or AccessoryList or Compare or Quantity or Confirm or AccessoryConfirm or SellList or SellQuantity or SellConfirm or SellAllConfirm:
            {
                bool sell = state is SellList or SellQuantity or SellConfirm or SellAllConfirm;
                int count = *(int*)(w + 0x90), index = *(short*)(w + 0x4A) + *(short*)(w + 0x4C), category = *(short*)(w + 0x1FA);
                nint list = *(nint*)(w + 0x88);
                if (count is <= 0 or > 400 || list < 0x10000 || (uint)index >= (uint)count || Row(list, index) is not { } row)
                {
                    _panel.Withdraw();
                    break;
                }
                int tab = sell ? *(short*)(w + 0x222) : -1, member = !sell && category < 4 ? MemberId(w) : -1;
                int have = sell ? row.Max : ItemData.Owned(row.Id) + (category < 4 ? EquippedCount(w, row.Id) : 0);
                bool compare = state == Compare;
                _panel.Show($"{(sell ? "sell" : "buy")}|{compare}|{tab}|{index}|{row.Id}|{have}|{member}|{money}",
                    () => ItemRows(row, index, count, have, sell, tab, compare, member, category, money));
                break;
            }
        }
    }

    /// <summary>An item's rows: its name, price, how many you have, its mark and place · its numbers · in Compare what is worn ·
    /// its effect · its description · the money.</summary>
    private static List<Battle.PanelCursor.Row> ItemRows(ShopRow row, int index, int count, int have, bool sell, int tab, bool compare,
                                                         int member, int slot, uint money)
    {
        string place = $"{ModWords.Of(index + 1, count)}";
        var cash = ShopPanel.Items(Yen(money));
        if (sell && (row.Id & 0xFFF) == 0)
            return ShopPanel.Rows(ShopPanel.Items(SellAll(tab), Yen(row.Price), place), cash);
        if (ItemText.ItemName(row.Id) is not { } name) return new();
        int equipped = member > 0 && slot is >= 0 and < 4 ? Party.Equipped(member, slot) : 0;
        string? mark = sell ? null : row.Id == equipped && equipped > 0 ? ModWords.Get("camp.eq.equipped", "equipped") : row.New ? ModWords.Get("camp.eq.new", "new") : null;
                    var head = ShopPanel.Items(name, Yen(row.Price), sell ? ModWords.Fill("shop.you_have_n", "you have {s1}", ("s1", have)) : ModWords.Fill("shop.have_lower", "have {s1}", ("s1", have)), mark, place);
        var stats = StatItems(row.Id, equipped);
        Battle.PanelCursor.Row? worn = !compare ? null
            : equipped > 0 && ItemText.ItemName(equipped) is { } on ? ShopPanel.Items(new[] { ModWords.Fill("camp.eq.equipped_row", "Equipped: {s1}", ("s1", on)) }.Concat(StatItems(equipped, 0)).ToArray())
                            : ShopPanel.Items(ModWords.Fill("camp.eq.equipped_row", "Equipped: {s1}", ("s1", ModWords.Get("camp.eq.nothing", "nothing"))));
        return ShopPanel.Rows(head, stats.Count > 0 ? ShopPanel.Items(stats.ToArray()) : null, worn,
            ShopPanel.Text(ItemData.Effect(row.Id) is { } effect ? ModWords.Fill("shop.effect", "Effect: {s1}", ("s1", effect)) : null), ShopPanel.Text(ItemText.ItemDescription(row.Id)), cash);
    }

    /// <summary>"Equipped: Dark Undershirt. Defense 22, Evasion 6. Plain black tee." — the top of Compare.</summary>
    private static string EquippedLine(int member, int slot)
    {
        int id = member > 0 && slot is >= 0 and < 4 ? Party.Equipped(member, slot) : 0;
        if (id <= 0 || ItemText.ItemName(id) is not { } name) return ModWords.Fill("camp.eq.equipped_row", "Equipped: {s1}", ("s1", ModWords.Get("camp.eq.nothing", "nothing"))) + ".";
        var parts = new List<string> { ModWords.Fill("camp.eq.equipped_row", "Equipped: {s1}", ("s1", name)) };
        if (Stats(id, 0) is { } stats) parts.Add(stats);
        if (ItemData.Effect(id) is { } effect) parts.Add(effect);
        if (ItemText.ItemDescription(id) is { } help) parts.Add(help);
        return Sentence(string.Join(". ", parts));
    }

    /// <summary>How many of the shop's party (+ 0x1E2, count + 0x1F8) wear this item.</summary>
    private static int EquippedCount(byte* w, int id)
    {
        int n = *(short*)(w + 0x1F8), worn = 0;
        if (n is <= 0 or > 12) return 0;
        for (int i = 0; i < n; i++)
        {
            int member = *(short*)(w + 0x1E2 + i * 2);
            for (int slot = 0; slot < 4; slot++)
                if (Party.Equipped(member, slot) == id) worn++;
        }
        return worn;
    }

    // ---- Untouchable's Customize ----

    private static (int Gun, int Before) _customOrder;   // the gun and its part when "Do it?" opened
    private static long _customAt;

    private readonly record struct PartRowData(int Gun, bool Remove, int Part, int Attack, int Accuracy, int Rounds, int Effect, uint Price);

    /// <summary>A row of "What job it'll be?": u32 the price, u16 + 4 the gun, u16 + 0x16 the part, + 0x1A … + 0x20 the gun after it. The Remove
    /// row is the FIRST row while the gun has a part fitted (<see cref="CustomPartRules"/>): byte + 6 is how many you could buy, not the kind.</summary>
    private static PartRowData? PartRow(nint rows, int index)
    {
        byte* r = stackalloc byte[0x24];
        if (!TryReadRaw(rows + (nint)index * 0x24, r, 0x24)) return null;
        int gun = *(ushort*)(r + 4);
        if (((gun >> 12) & 0xF) != ItemData.TypeRanged) return null;
        return new PartRowData(gun, CustomPartRules.IsRemove(index, ItemData.FittedPart(gun)), *(ushort*)(r + 0x16), *(ushort*)(r + 0x1A), *(ushort*)(r + 0x1C), *(ushort*)(r + 0x1E),
                               *(ushort*)(r + 0x20), *(uint*)r);
    }

    /// <summary>The job's numbers against the gun's now, as the screen's arrows: "Attack 130 up", "Accuracy 85", "Rounds 8 up".</summary>
    private static List<string> PartResults(PartRowData p)
    {
        var now = ItemData.Stats(p.Gun);
        int[] after = { p.Attack, p.Accuracy, p.Rounds };
        string[] labels = { ScreenWords.Get("gear.attack", "Attack"), ScreenWords.Get("gear.accuracy", "Accuracy"), ScreenWords.Get("gear.rounds", "Rounds") };
        return labels.Select((label, i) =>
        {
            string cmp = i < now.Count && now[i].Value != after[i] ? (after[i] > now[i].Value ? ModWords.Get("camp.eq.up", " up") : ModWords.Get("camp.eq.down", " down")) : "";
            return $"{label} {after[i]}{cmp}";
        }).ToList();
    }

    /// <summary>"Long Barrel [LB], 2 of 7. Attack 130 up, Accuracy 92 up, Rounds 8 up. Custom part that increases accuracy."</summary>
    private static string? PartLine(PartRowData p, int index, int count)
    {
        string? name = p.Remove ? ModWords.Get("shop.remove_part", "Remove Custom Part") : ItemData.PartName(p.Part);
        if (name is null) return null;
        bool fitted = !p.Remove && ItemData.FittedPart(p.Gun) == p.Part;
        var parts = new List<string>
        {
            $"{name}{(fitted ? ", " + ModWords.Get("shop.iwai.fitted", "fitted") : "")}{(p.Price > 0 ? $", {Yen(p.Price)}" : "")}, {ModWords.Of(index + 1, count)}",
            string.Join(", ", PartResults(p)),
        };
        string? effect = ItemData.EffectName(p.Effect);
        if (effect != null) parts.Add(ModWords.Fill("shop.effect", "Effect: {s1}", ("s1", effect)));
        else if (ItemData.Effect(p.Gun) != null) parts.Add(ModWords.Get("shop.no_effect", "No effect"));   // the gun's effect goes with the part it has now
        if (!p.Remove && ItemData.PartDescription(p.Part) is { } help) parts.Add(help);
        return Sentence(string.Join(". ", parts.Select(s => s.TrimEnd('.'))));
    }

    /// <summary>"Riot Police E: Attack 104, Accuracy 85, Rounds 4, High Shock, Electric Camo [E] fitted." — the screen's top left.</summary>
    private static string GunNow(int gun)
    {
        var parts = new List<string> { ItemText.ItemName(gun) ?? ModWords.Get("shop.the_gun", "The gun") };
        string tail = string.Join(", ", ItemData.Stats(gun).Select(s => $"{s.Label} {s.Value}"));
        if (ItemData.Effect(gun) is { } effect) tail += $", {effect}";
        if (ItemData.FittedPart(gun) is var part and >= 0 && ItemData.PartName(part) is { } name) tail += ModWords.Fill("shop.name_fitted", ", {s1} fitted", ("s1", name));
        return $"{parts[0]}: {tail}.";
    }

    /// <summary>A gun of the Customize list: the buy row's line, with the part fitted to it.</summary>
    private static string? CustomGunLine(ShopRow gun, int index, int count, int member)
    {
        if (BuyRowLine(gun, index, count, -1, member, RangedSlot) is not { } line) return null;
        return ItemData.FittedPart(gun.Id) is var part and >= 0 && ItemData.PartName(part) is { } name ? $"{line} {ModWords.Fill("shop.fitted", "Fitted: {s1}", ("s1", name))}." : line;
    }

    /// <summary>The clinic's own HALF OFF mark: <c>fcl_shop_item</c> work + 0xDDD8 (set from Takemi's Discount as the shop opens).</summary>
    private static bool ClinicHalfOff()
    {
        nint item = TaskRegistry.WorkOf(TaskRegistry.FindNode("fcl_shop_item"));
        byte on = 0;
        return item != 0 && TryReadRaw(item + 0xDDD8, &on, 1) && on == 1;
    }

    private static int MemberId(byte* w)
    {
        int cursor = *(short*)(w + 0x1FC), n = *(short*)(w + 0x1F8);
        return (uint)cursor < (uint)n && n <= 12 ? *(short*)(w + 0x1E2 + cursor * 2) : -1;
    }

    private readonly record struct ShopRow(uint Price, int Id, int Max, bool New);

    private static ShopRow? Row(nint rows, int index)
    {
        byte* r = stackalloc byte[0x0C];
        if (!TryReadRaw(rows + (nint)index * 0x24, r, 0x0C)) return null;
        return new ShopRow(*(uint*)r, *(ushort*)(r + 4), r[6], (r[8] & 1) != 0);
    }

    /// <summary>"New, Fundo-Kusari, 3,600 yen, have 0, 1 of 2. Attack 58 up, Accuracy 99 up. A chain…"</summary>
    private static string? BuyRowLine(ShopRow row, int index, int count, int have, int member, int slot)
    {
        string? name = ItemText.ItemName(row.Id);
        if (name is null) { LogDebug($"[Shop] no name for item {row.Id:X4}"); return null; }
        int equipped = member > 0 && slot is >= 0 and < 4 ? Party.Equipped(member, slot) : 0;
        string mark = row.Id == equipped && equipped > 0 ? ModWords.Get("camp.eq.equipped_mark", "Equipped, ") : row.New ? ModWords.Get("camp.eq.new_mark", "New, ") : "";
        var parts = new List<string>
        {
            $"{mark}{name}, {Yen(row.Price)}{(have >= 0 ? ", " + ModWords.Fill("item.have", "have {s1}", ("s1", have)) : "")}, {ModWords.Of(index + 1, count)}"
        };
        if (Stats(row.Id, equipped) is { } stats) parts.Add(stats);
        if (ItemData.Effect(row.Id) is { } effect) parts.Add(effect);
        if (ItemText.ItemDescription(row.Id) is { } help) parts.Add(help);
        return Sentence(string.Join(". ", parts));
    }

    /// <summary>"Medicine, 160 yen, you have 4, 1 of 20. Restores 50 HP…" · "Sell all Treasure, 5,330 yen".</summary>
    private static string? SellRowLine(ShopRow row, int index, int count, int tab)
    {
        if ((row.Id & 0xFFF) == 0)
            return $"{SellAll(tab)}, {Yen(row.Price)}, {ModWords.Of(index + 1, count)}.";
        string? name = ItemText.ItemName(row.Id);
        if (name is null) { LogDebug($"[Shop] no name for item {row.Id:X4}"); return null; }
        var parts = new List<string> { ModWords.Fill("shop.row_have", "{s1}, {s2}, you have {s3}, {s4}", ("s1", name), ("s2", Yen(row.Price)), ("s3", row.Max), ("s4", ModWords.Of(index + 1, count))) };
        if (Stats(row.Id, 0) is { } stats) parts.Add(stats);
        if (ItemData.Effect(row.Id) is { } effect) parts.Add(effect);
        if (ItemText.ItemDescription(row.Id) is { } help) parts.Add(help);
        return Sentence(string.Join(". ", parts));
    }

    /// <summary>"Attack 58 up, Accuracy 99 up" — against what the member wears, as the game's arrows show.</summary>
    private static string? Stats(int id, int equipped) => StatItems(id, equipped) is { Count: > 0 } stats ? string.Join(", ", stats) : null;

    /// <summary>The numbers one by one: "Attack 58 up", "Accuracy 99 up".</summary>
    private static List<string> StatItems(int id, int equipped)
    {
        var stats = ItemData.Stats(id);
        var now = equipped > 0 && equipped != id ? ItemData.Stats(equipped) : null;
        return stats.Select((s, i) =>
        {
            string cmp = now != null && i < now.Count && now[i].Value != s.Value ? (s.Value > now[i].Value ? ModWords.Get("camp.eq.up", " up") : ModWords.Get("camp.eq.down", " down")) : "";
            return $"{s.Label} {s.Value}{cmp}";
        }).ToList();
    }

    /// <summary>Ends a line with a full stop unless it already ends in punctuation.</summary>
    private static string Sentence(string s) => s.Length > 0 && ".!?".Contains(s[^1]) ? s : s + ".";

    private static string Yen(uint amount) => $"{ModWords.Number(amount)} {ScreenWords.Yen}";
}
