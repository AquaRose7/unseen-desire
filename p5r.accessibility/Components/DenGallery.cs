using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The THIEVES DEN's GALLERY — "View Gallery" in the Den (START_IMAGE_VIEWER): task <c>MYP_IMAGE_VIEWER_PROC</c> (update
/// FUN_1414B3EA0; the card carousel's input FUN_1414BC470, the purchase FUN_1414BC070; C:\p5r_re\scripts\den_image*.out),
/// measured live on 2026-10-22 (RE_FINDINGS §100). The movie viewer's twin:
///
///   work + 0x02  u16  STEP      11 the three categories · 14 a category's groups · 17 the image cards · 20 "Purchase this image?"
///   work + 0x08  s16  the CARD · + 0x0A the CATEGORY (Archive, Concept Art, Special) · + 0x0C the GROUP · + 0x10 a question's
///                     answer, 0 YES / 1 NO (Up / Down measured). Special has no groups: its group reads 0
///   a card's image = u16 at work + 0xC4E + ((category * 13 + group) * 40 + card) * 2 · the list's length = u16 at work + 0x187E +
///                     list * 2 · the PRICE = u16 at T + *(u32)(T + 0x10) + 0x1A + id * 0x14, T = *(0x142902C58) (the game's own)
///   the PC-wide bits by image id: 0x1428DC850 UNLOCKED, 0x1428DC834 OWNED, 0x1428DC8A4 SEEN (set as the cursor LEAVES a card)
///   the description = message 1 + id of mypImageMsg.bmd (task MYP_IMAGE_VIEWER_RES_PROC, work + 0x6C0); message 0 = the question
///   NAMES: MYPTABLE's mypImageNameTable; the groups' names = the exe's English table (pointers at 0x142472820: Protagonist … Metaverse
///   Denizens for Concept Art, Battle Cut-ins … Others for the Archive); the categories and their lines are artwork.
/// A locked card / group draws "???", as the mod says it.
/// </summary>
internal sealed unsafe class DenGallery
{
    private const string TaskName = "MYP_IMAGE_VIEWER_PROC", ResTaskName = "MYP_IMAGE_VIEWER_RES_PROC";
    private const int StepCategories = 11, StepGroups = 14, StepCards = 17, StepBuy = 20;
    private const int OffStep = 0x02, OffCard = 0x08, OffCategory = 0x0A, OffGroup = 0x0C, OffAnswer = 0x10;
    private const int OffIds = 0xC4E, ListLength = 40, GroupsPerCategory = 13, OffCounts = 0x187E;
    private const int PriceTable = 0x2902C58, ImageStride = 0x14, PriceAt = 0x1A;
    private const int Unlocked = 0x28DC850, Owned = 0x28DC834, Seen = 0x28DC8A4;
    private const int ResOffMessages = 0x6C0;

    /// <summary>A category in the game's language, off its own art (MYPALACE\GALLERY\GALLERY.SPD; ScreenWords, RE §153).</summary>
    private static string CategoryName(int category) => ScreenWords.Get($"den.gallery.{category}", Categories[category].Name);

    private static readonly (string Name, string Line)[] Categories =
    {
        ("Archive", "View various images from the game."), ("Concept Art", "View concept art."), ("Special", "View bonus images."),
    };
    /// <summary>A group in the game's language: the exe holds one table per language beside this English one (ScreenWords
    /// "den.gallery.group.*", read off them 2026-12-14 - Haru's Japanese game had heard them in English).</summary>
    private static string GroupName(int category, int group) => ScreenWords.Get($"den.gallery.group.{category}.{group}", Groups[category][group]);

    /// <summary>The groups as the exe names them (its English pointer table at 0x142472820, read 2026-10-22; the live lists agree: group 1 holds Ryuji's images, 2 Morgana's).</summary>
    private static readonly string[][] Groups =
    {
        new[] { "Battle Cut-ins", "Calling Cards", "Photos", "Ending", "Others" },
        new[] { "Protagonist", "Ryuji", "Morgana", "Ann", "Yusuke", "Makoto", "Futaba", "Haru", "Akechi", "Sumire", "Maruki", "Confidant", "Metaverse Denizens" },
        Array.Empty<string>(),
    };
    private const string Look =
        "After a moment of black, GALLERY in huge red and black letters takes the top left of a grey gallery room with a " +
        "gold-framed painting on its wall; the three categories sit below on red slashes with NEW stickers, a stack of framed " +
        "pictures on the right shows art from the game, and your P Medals are at the top right.";

    internal DenGallery()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.DenGallery" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0;
        int lastStep = -1, spokenCategory = -1, spokenGroup = -1, spokenCard = -1, cardsList = -1, spokenAnswer = -1, seenAnswer = -1;
        bool intro = false;
        short* head = stackalloc short[10];

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                if (work == 0 || !TryReadRaw(work, head, 20))
                {
                    if (openWork != 0) MenuPanel.Clear(this);
                    openWork = 0;
                    lastStep = spokenCategory = spokenGroup = spokenCard = cardsList = spokenAnswer = seenAnswer = -1;
                    continue;
                }
                if (work != openWork)
                {
                    openWork = work;
                    lastStep = spokenCategory = spokenGroup = spokenCard = cardsList = spokenAnswer = seenAnswer = -1;
                    intro = true;
                }

                int step = (ushort)head[OffStep / 2], card = head[OffCard / 2], category = head[OffCategory / 2], group = head[OffGroup / 2];
                if (step != lastStep)
                {
                    lastStep = step;
                    spokenAnswer = seenAnswer = -1;
                    if (step == StepCategories) { spokenCategory = spokenGroup = cardsList = -1; MenuPanel.Clear(this); }
                    if (step == StepGroups) { spokenGroup = cardsList = -1; MenuPanel.Clear(this); }
                    if (step == StepCards) spokenCard = -1;   // back on the cards from anywhere: the card again ("owned")
                }

                if (step == StepCategories)
                {
                    if ((uint)category >= (uint)Categories.Length || category == spokenCategory) continue;
                    spokenCategory = category;
                    string line = $"{CategoryName(category)}, {ModWords.Of(category + 1, Categories.Length)}. {ScreenWords.Get($"den.gallery.line.{category}", Categories[category].Line)}";
                    if (intro) { intro = false; line = KeyHelp.WithKeys(Looks.After(OpenLine() + " " + line, "den.gallery", Look), "den"); }
                    Speech.SayAsync(line);
                }
                else if (step == StepGroups)
                {
                    if ((uint)category >= (uint)Groups.Length || (uint)group >= (uint)Groups[category].Length || group == spokenGroup) continue;
                    spokenGroup = group;
                    var (unlocked, isNew) = ListState(work, category * GroupsPerCategory + group);
                    int count = Groups[category].Length;
                    Speech.SayAsync($"{(unlocked ? GroupName(category, group) : "???")}, {ModWords.Of(group + 1, count)}{(isNew ? ", " + ModWords.Get("camp.eq.new", "new") : "")}.");
                }
                else if (step == StepCards)
                {
                    int list = category * GroupsPerCategory + group;
                    int count = Count(work, list);
                    if (count <= 0 || (uint)card >= (uint)count) continue;
                    int key = list * 1000 + card;
                    if (key == spokenCard) continue;
                    spokenCard = key;
                    if (ImageAt(work, list, card) is not int image) continue;
                    string line = CardLine(image, card, count);
                    if (list != cardsList) line = $"{ListName(category, group)}. {line}";
                    cardsList = list;
                    Speech.SayAsync(line);
                    OfferPanel(image);
                }
                else if (step == StepBuy)
                {
                    short answer = 0;
                    if (!TryReadRaw(work + OffAnswer, &answer, 2)) continue;
                    int list = category * GroupsPerCategory + group;
                    if (DenShared.Answer(answer, ref seenAnswer, ref spokenAnswer, () => QuestionLine(work, list, card)) is { } line)
                        Speech.SayAsync(line);
                }
            }
            catch (Exception ex)
            {
                LogError($"[DenGallery] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string OpenLine()
    {
        string line = ModWords.Get("den.gallery", "Gallery.");
        line += ModWords.Get("den.buy_and_view_images", " Buy and view images.");
        if (DenShared.MedalsLine() is { Length: > 0 } medals) line += " " + medals;
        return line;
    }

    private static string ListName(int category, int group)
        => (uint)category < (uint)Groups.Length && (uint)group < (uint)Groups[category].Length ? GroupName(category, group)
         : (uint)category < (uint)Categories.Length ? CategoryName(category) : "";

    private static int Count(nint work, int list)
    {
        ushort count = 0;
        return list is >= 0 and < 3 * GroupsPerCategory && TryReadRaw(work + OffCounts + list * 2, &count, 2) && count <= ListLength ? count : 0;
    }

    private static int? ImageAt(nint work, int list, int card)
    {
        ushort id = 0;
        if (list is < 0 or >= 3 * GroupsPerCategory || card is < 0 or >= ListLength) return null;
        return TryReadRaw(work + OffIds + (list * ListLength + card) * 2, &id, 2) && id < 512 ? id : null;
    }

    /// <summary>A group is shown once one of its images is unlocked; NEW while one of those is not seen yet.</summary>
    private static (bool Unlocked, bool New) ListState(nint work, int list)
    {
        bool unlocked = false, isNew = false;
        int count = Count(work, list);
        for (int i = 0; i < count; i++)
        {
            if (ImageAt(work, list, i) is not int image || !DenShared.Bit(Unlocked, image)) continue;
            unlocked = true;
            if (!DenShared.Bit(Seen, image)) isNew = true;
        }
        return (unlocked, isNew);
    }

    /// <summary>The price as the game's own purchase check reads it (FUN_1414BC470).</summary>
    private static int? Price(int image)
    {
        nint table = 0;
        uint header = 0;
        ushort price = 0;
        return TryReadRaw(BaseAddress + PriceTable, &table, 8) && table >= 0x10000 && TryReadRaw(table + 0x10, &header, 4)
               && header < 0x1000 && TryReadRaw(table + (nint)header + PriceAt + image * ImageStride, &price, 2) && price <= 9999
            ? price : null;
    }

    private static string? Name(int image)
    {
        var names = MypTables.Names("mypImageNameTable.mtd");
        return image < names.Length && names[image].Length > 0 ? names[image] : null;
    }

    /// <summary>"Suguru Asmodeus Kamoshida, 5 of 13, 5 P Medals, new." · "…, owned." · a locked card: "???, 6 of 13."</summary>
    private static string CardLine(int image, int card, int count)
    {
        if (!DenShared.Bit(Unlocked, image)) return $"???, {ModWords.Of(card + 1, count)}.";
        var parts = new List<string> { Name(image) ?? "???", $"{ModWords.Of(card + 1, count)}" };
        bool priced = false;
        if (DenShared.Bit(Owned, image)) parts.Add(ModWords.Get("den.owned", "owned"));
        else if (Price(image) is int price) { parts.Add(DenShared.MedalsWord(price)); priced = true; }
        if (!DenShared.Bit(Seen, image)) parts.Add(ModWords.Get("camp.eq.new", "new"));
        // what there is to spend, after a row with a price (Haru, 2026-10-22: "like the velvet room compendium")
        return string.Join(", ", parts) + "." + (priced ? DenShared.YouHave() : "");
    }

    /// <summary>"Suguru Asmodeus Kamoshida, 5 P Medals. Purchase this image?" — the question is the game's message 0.</summary>
    private static string QuestionLine(nint work, int list, int card)
    {
        string question = DenShared.Message(ResTaskName, ResOffMessages, 0) ?? ModWords.Get("den.purchase_this_image", "Purchase this image?");
        if (ImageAt(work, list, card) is not int image) return question;
        string name = Name(image) ?? "";
        return Price(image) is int price ? ModWords.Fill("den.buy_line", "{s1}, {s2} P Medals. {s3}", ("s1", name), ("s2", price), ("s3", question)) : $"{name}. {question}";
    }

    /// <summary>I J K L: the image's description, the P Medals.</summary>
    private void OfferPanel(int image)
    {
        var rows = new List<Battle.PanelCursor.Row>();
        string text = DenShared.Bit(Unlocked, image) ? DenShared.Message(ResTaskName, ResOffMessages, 1 + image) ?? "" : "";
        if (text.Length > 0) rows.Add(new(text, new[] { text }));
        if (DenShared.MedalsLine() is { Length: > 0 } medals) rows.Add(new(medals, new[] { medals }));
        if (rows.Count > 0) MenuPanel.Set(this, $"den.gallery.{image}", rows);
        else MenuPanel.Clear(this);
    }
}
