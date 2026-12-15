using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The CONFIDANT EVENT — "I am thou, thou art I…" and the tarot card that follows a new Confidant,
/// a rank up or MAX rank (RE_FINDINGS §47c). Two tasks, both created by the event:
///
/// <c>cmmEventPoem</c> (update FUN_140D26490, created by FUN_140D262A0) — the poem, one line at a
/// time, each line an IMAGE (community/event/poem/…/*.dds), so the words below are copied off
/// those images (all of them rendered and read 2026-09-26):
///   work + 0x308 int  kind   0 new Confidant ("rankup" files) · 1 MAX rank · 2 game over
///   work + 0x30C int  id     the Confidant id (= the arcana's number + 1 for the main 21) — picks
///                            line 3; ids 36 (rank) / 33 (max) also swap lines 1 and 2
///   work + 0x314 int  state  5 / 6 = lines showing
///   work + 0x318 int  line   0, 1, 2 — each new line is added under the others
///
/// <c>cmmEvent</c> (update FUN_140D28AB0) — the card. work + 0xBC == 5 runs the kind's handler
/// (table 0x14188AD50), whose step is work + 0xC0; the step that waits for "Close" is the one
/// entered through FUN_140D35A70, read off each handler:
///   work + 0x00 int Confidant id (cmmName.ctd, as <see cref="CampConfidant.Name"/>)
///   work + 0x0C int kind   0 new (FUN_140D2F240, waits at 0x0B) · 1 rank up (…2E9E0, 0x0A) ·
///                          2 MAX (…2DC00, 0x0D) · 3 doubt · 4 recovered · 5 broken (message only —
///                          the dialogue reader speaks it) · 6 change (…29620, 0x10) ·
///                          7 MAX without a Persona (…2D0A0, 0x0D)
///   work + 0x10 int arcana, from 0 (NAME.TBL section 0 index - 1) · work + 0x14 int rank
///   work + 0x54 int[10] new abilities' NAME ids (cmmFunctionName.ctd) · + 0x7C int[10] their HELP
///   (cmmFunctionHelp.bmd) · + 0xA4 count · + 0xA8 the one on the card now (several step through)
/// Measured on Takemi's first rank (2026-09-26): id 14, arcana 13 "Death", rank 1, name 131
/// "Rejuvenation", help 111 — exactly what the card draws.
/// </summary>
internal unsafe class ConfidantCard
{
    private const string CardTask = "cmmEvent", PoemTask = "cmmEventPoem";
    private const int CardFunction = 0xD28AB0, PoemFunction = 0xD26490;
    private const int KindRunning = 5;
    /// <summary>The "card up, waiting for Close" step of each kind; -1 = no card to read.</summary>
    private static readonly int[] InputStep = { 0x0B, 0x0A, 0x0D, -1, -1, -1, 0x10, 0x0D };
    private static string[] KindName => new[] { "", ModWords.Get("card.rank_up", "Rank up. "), ModWords.Get("card.max_rank", "Max rank. "), "", "", "", "", ModWords.Get("card.max_rank", "Max rank. ") };
    /// <summary>The card's banner in the game's language (COP_RANKUP.SPD 1 RANK UP!, 6 MAX): English keeps its words.</summary>
    private static string Kind(int kind) => kind switch
    {
        1 => ScreenWords.Get("coop.rankup", "Rank up") + ". ",   // "Rank up. Confidant: ..." (the period lost in game-words, review 2026-12-13)
        2 or 7 => GameLanguage.Code == "EN" ? KindName[kind] : $"{ScreenWords.Rank} MAX. ",   // lang: id
        _ => kind >= 0 && kind < KindName.Length ? KindName[kind] : "",
    };

    private static readonly nint AbilityNames = unchecked((nint)0x1428C4468L);
    private static readonly NamedMessages AbilityHelp = new(0x1428C4408L);

    /// <summary>The card's look with its own row of stars: ten, or a special Confidant's (FUN_140D28040: its cmmSpDataTable row - work
    /// + 0xB8 bit 8, the row at work + 0x950, its max at row + 2): Kasumi's card before her reveal draws five (rank 4: four lit; live,
    /// 2026-12-01, E722_042), after it ten (E722_062).</summary>
    /// <summary>Its opening as a burst showed a rank up (E722_042, 2026-12-06): RANK UP! is said only on that kind (1) - a new or a
    /// max card's stamp was not seen.</summary>
    private static string Look(int stars, int kind) => kind == 1
        ? Describe.DescWords.Fill("Confidant card. The scene dims and the arcana's tarot card flies in to the left; white chains lash across the screen and red " +
          "bands sweep in behind them, RANK UP! stamped in yellow; beside the card, the Confidant's name, the arcana in yellow, and the rank in a " +
          "big yellow number over a row of {count} stars, lit up to the rank.", ("count", StarWords(stars)))
        : Describe.DescWords.Fill("Confidant card. The scene dims and the arcana's tarot card flies in to the left; white chains lash across the screen and red " +
          "bands sweep in behind them; beside the card, the Confidant's name, the arcana in yellow, and the rank in a " +
          "big yellow number over a row of {count} stars, lit up to the rank.", ("count", StarWords(stars)));

    // the count in words in English ("ten stars"), in digits in another language (its template orders the words)
    private static string StarWords(int n) => !GameLanguage.IsEnglish ? n.ToString(System.Globalization.CultureInfo.InvariantCulture)
        : new[] { "", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" }[Math.Clamp(n, 0, 10)];

    /// <summary>How many stars the card draws: a special Confidant's max, else ten.</summary>
    private static int Stars(nint card, byte* c)
    {
        if ((*(uint*)(c + 0xB8) & 8) == 0) return 10;
        nint row = 0; ushort max = 0;
        return TryReadRaw(card + 0x950, &row, 8) && row > 0x10000 && TryReadRaw(row + 2, &max, 2) && max is >= 1 and <= 10 ? max : 10;
    }

    // ── The poem, copied off community/event/poem/{rankup,max,gameover}/*_minchou.dds ──
    /// <summary>Arcana named in line 3, by Confidant id (poem files 03_01 … 03_35).</summary>
    private static readonly Dictionary<int, string> PoemArcana = new()
    {
        [1] = "Fool", [2] = "Magician", [3] = "Priestess", [4] = "Empress", [5] = "Emperor", [6] = "Hierophant",
        [7] = "Lovers", [8] = "Chariot", [9] = "Justice", [10] = "Hermit", [11] = "Fortune", [12] = "Strength",
        [13] = "Hanged Man", [14] = "Death", [15] = "Temperance", [16] = "Devil", [17] = "Tower", [18] = "Star",
        [19] = "Moon", [20] = "Sun", [21] = "Judgement", [33] = "Faith", [35] = "Councillor",
    };
    /// <summary>The max poem drops "the" before some arcana ("of Justice", "of Death").</summary>
    private static readonly HashSet<int> NoArticle = new() { 9, 11, 12, 14, 15, 21 };

    private static readonly string[][] GameOver =
    {
        new[] { "Thou hast fallen and lost thy life, unbeknownst to thee the name of the thief.",
                "Thou hast lost thy wager and becomest but a cog of the strong.",
                "So thy rehabilitation endeth incomplete, and thy baseless indignity shall becometh reality..." },
        new[] { "Thou hast fallen and lost thy life. The path to rehabilitation stayeth incomplete.",
                "Thy baseless dishonor shall becometh reality, and thy soul of justice shall be known as the madness of a sinner.",
                "The hero raiseth not a cry of victory, but disappeareth as a cog of the strong..." },
        new[] { "Thou hast fallen and lost thy noble life.",
                "The hero hath crumbled over the weight of his own justice. His story of revolution reacheth not the ears of the people.",
                "The torch of courage that hath begun to kindle hath now been extinguished by tainted winds..." },
        new[] { "Thou hast fallen, thy soul reduced to ashes.",
                "The blazing defiance that once guided thee hath been quenched by a mirage's maelstrom.",
                "And thus, the hero meeteth his end, his passing marked by a dying flame's vigil..." },
        new[] { "Thou hast fallen, thy will scattered to the winds.",
                "Distortion hath grounded thy cause's noble banner, thy conviction vanished like an awoken dream.",
                "And thus, the hero meeteth his end; his rebellion quelled, his call to arms silenced..." },
    };

    private readonly Thread _thread;

    internal ConfidantCard()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ConfidantCard" };
        _thread.Start();
    }

    /// <summary>The line in the game's language, read off the same picture (ScreenWords "poem.{rankup,max,gameover}.&lt;the picture's
    /// name&gt;", RE §153); English when the game's language has none.</summary>
    private static string? Translated(int kind, int id, int line, string? english)
    {
        if (english == null) return null;
        string? picture = kind switch
        {
            0 => line == 2 ? $"rankup.03_{id:00}" : $"rankup.0{line + 1}_{(id == 36 ? "36" : "00")}",
            1 => line == 2 ? $"max.03_{id:00}" : $"max.0{line + 1}_{(id == 33 ? "33" : "00")}",
            2 => $"gameover.{id:00}_{line + 1}",
            _ => null,
        };
        return picture == null ? english : ScreenWords.Get("poem." + picture, english);
    }

    private static string? PoemLine(int kind, int id, int line)
    {
        if (kind == 2)
            return id is >= 1 and <= 5 && line is >= 0 and <= 2 ? GameOver[id - 1][line] : null;
        if (kind == 0)
            return line switch
            {
                0 => id == 36 ? "I am thou, thou art I... My vow stands renewed in pursuit of the truth."
                              : "I am thou, thou art I... Thou hast acquired a new vow.",
                1 => id == 36 ? "In breaking free of doubt, the chain that impedes thee, is thy strength of heart made manifest."
                              : "It shall become the wings of rebellion that breaketh thy chains of captivity.",
                2 => id == 36 ? "With the rebirth of the Faith Persona, thou hast obtained the winds of blessing that shall guide thee to the furthest depths..."
                     : PoemArcana.TryGetValue(id, out string? a)
                       ? $"With the birth of the {a} Persona, I have obtained the winds of blessing that shall lead to freedom and new power..."   // lang: id (the English of a poem line: ScreenWords says its picture's words)
                       : null,
                _ => null,
            };
        if (kind == 1)
            return line switch
            {
                0 => id == 33 ? "I am thou, thou art I... Thou hast birthed a bond clad in the heart's strength."
                              : "I am thou, thou art I... Thou hast turned a vow into a blood oath.",
                1 => id == 33 ? "This union, born and embraced by will unyielding, shall become the balefire that lights thy path."
                              : "Thy bond shall become the wings of rebellion and break the yoke of thy heart.",
                2 => id == 33 ? "Thou hast gained a glimpse of the Faith's truth, granting thee further power to tread the abyss..."
                     : id == 36 ? "Thou hast awakened to the ultimate secret of the Faith, granting thee infinite power..."
                     : PoemArcana.TryGetValue(id, out string? a)
                       ? $"Thou hast awakened to the ultimate secret of {(NoArticle.Contains(id) ? "" : "the ")}{a}, granting thee infinite power..."   // lang: id (the English of a poem line: ScreenWords says its picture's words)
                       : null,
                _ => null,
            };
        return null;
    }

    private void Poll()
    {
        byte* p = stackalloc byte[0x20];
        byte* c = stackalloc byte[0xC8];
        int poemLine = -1;
        long cardKey = -1;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                // The poem: one utterance per new line (the earlier lines stay on screen).
                nint poem = TaskRegistry.WorkOf(TaskRegistry.FindNode(PoemTask, PoemFunction));
                if (poem == 0 || !TryReadRaw(poem + 0x308, p, 0x14)) poemLine = -1;
                else
                {
                    int kind = *(int*)p, id = *(int*)(p + 4), state = *(int*)(p + 0x0C), line = *(int*)(p + 0x10);
                    if (state is 5 or 6 && line is >= 0 and <= 2 && line != poemLine)
                    {
                        poemLine = line;
                        string? text = Translated(kind, id, line, PoemLine(kind, id, line));
                        if (text is null) LogDebug($"[Coop] poem kind {kind} id {id} line {line}: no text");
                        // the new-Confidant and MAX poems are VOICED (FUN_140D26490 plays cue 500 + line / 0x226 + line with each line,
                        // Kasumi's Faith poems too): the dialogue reader's switch rules them (Haru, 2026-12-05); the game-over poem has none
                        else if (kind == 2 || DialogueReader.ReaderOn) Speech.SayAsync(text);
                        else Speech.RecordForBraille(text);
                    }
                }

                // The card: spoken once it waits for Close, and again for each further ability.
                nint card = TaskRegistry.WorkOf(TaskRegistry.FindNode(CardTask, CardFunction));
                if (card == 0 || !TryReadRaw(card, c, 0xC8)) { cardKey = -1; MenuPanel.Clear(this); continue; }
                int cKind = *(int*)(c + 0x0C), step = *(int*)(c + 0xC0), index = *(int*)(c + 0xA8);
                if (*(int*)(c + 0xBC) != KindRunning) { MenuPanel.Clear(this); continue; }   // the card's handler is done: its rows go with it
                if ((uint)cKind >= (uint)InputStep.Length || step != InputStep[cKind]) continue;   // between two abilities: the rows stay
                long key = ((long)cKind << 40) | ((long)*(int*)c << 24) | ((long)*(int*)(c + 0x14) << 8) | (uint)(index & 0xFF);
                if (key == cardKey) continue;
                bool first = cardKey >> 8 != key >> 8;
                cardKey = key;

                string? line2 = CardLine(c, first, Stars(card, c));
                if (line2 is not null) Speech.SayAsync(line2);
                // I J K L (Haru, 2026-11-04: "the panel with rank up/name/rank/ability we want to split things with IJKL like all the other menus ... but
                // still make it all read in the first time"): one key for the card, so a further ability adds its row and the cursor stays where it is
                if (CardRows(c) is { Count: > 0 } rows) MenuPanel.Set(this, $"confidant.card.{key >> 8:X}", rows);
            }
            catch (Exception ex)
            {
                LogError($"[Coop] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"Confidant: Back-Alley Doctor. Arcana: Death. Rank 1. New ability: Rejuvenation. …" —
    /// the whole card the first time, only the ability when the card steps to the next one.</summary>
    private string? CardLine(byte* c, bool first, int stars)
    {
        int id = *(int*)c, kind = *(int*)(c + 0x0C), arcana = *(int*)(c + 0x10), rank = *(int*)(c + 0x14);
        int count = *(int*)(c + 0xA4), index = *(int*)(c + 0xA8);
        string line = "";
        if (first)
        {
            line += Kind(kind);
            if (CampConfidant.Name(id) is { } title) line += ModWords.Fill("card.confidant", "Confidant: {s1}", ("s1", title)) + ". ";
            if (ArcanaOf(id, arcana) is { } arc) line += $"{ScreenWords.ArcanaWord}: {arc}. ";
            if (rank is >= 1 and <= 10) line += $"{ScreenWords.Rank} {rank}. ";
        }
        if (count is > 0 and <= 10 && (uint)index < (uint)count)
        {
            int nameId = *(int*)(c + 0x54 + index * 4), helpId = *(int*)(c + 0x7C + index * 4);
            if (FtdTable.Text(AbilityNames, (uint)nameId, 0x40) is { } ability)
            {
                line += (count > 1 ? ModWords.Fill("card.new_ability_n", "New ability, {s1}: {s2}", ("s1", ModWords.Of(index + 1, count)), ("s2", ability))
                                   : ModWords.Fill("card.new_ability", "New ability: {s1}", ("s1", ability))) + ".";
                if (helpId >= 0 && AbilityHelp.Read(helpId) is { } help) line += " " + help.Trim();
            }
        }
        line = line.Trim();
        // the ten-star card keeps its old id (heard already); another count is described once on its own
        if (first && line.Length > 0) line = Looks.After(line, stars == 10 ? "confidant.card" : $"confidant.card.{stars}", Look(stars, kind));
        // the tarot's own PICTURE, once per card (Haru, 2026-12-02); its "Card" row says it any time
        if (first && line.Length > 0 && Picture(kind, arcana) is { } picture)
            line = Looks.After(line, kind == 6 ? "confidant.tarot.change" : $"confidant.tarot.{arcana:X2}", picture);
        return line.Length == 0 ? null : line;
    }

    /// <summary>The card's arcana. The card counts arcana from 0 (its texture is c_card%02x: Death = 0x0D); NAME.TBL section 0
    /// from 1 ("00", "Fool", …). Faith and Councillor are not in that section: the poem's name for the id.</summary>
    private static string? ArcanaOf(int id, int arcana)
    {
        string? arc = ItemText.Name(0, arcana + 1);
        if (arc is null or "???" or "00") PoemArcana.TryGetValue(id, out arc);
        return arc;
    }

    /// <summary>The tarot's picture on this card: the arcana field is its texture's index (c_card%02x). Kind 6 is the card CHANGE - only Faith
    /// has its textures (camp\cardTex\change: 1C into 1E), Kasumi's card turning into Sumire's (CMM_CHANGE_ARCANA_YOSIZAWA). Null: none written.</summary>
    private static string? Picture(int kind, int arcana)
        => kind == 6 ? (Describe.ConfidantArt.Tarot(0x1E) is { } faith ? Describe.DescWords.Fill("The Faith card turns over and changes; it now shows {picture}", ("picture", faith)) : null)
                     : Describe.ConfidantArt.CardPicture(arcana, false, false);

    /// <summary>The card's I J K L rows: "Rank up." · "Confidant: Ann Takamaki." · "Arcana: Lovers." · "Rank 3." · "Card. The card shows ..."
    /// · each new ability the card has shown so far, its name then its description on J / L.</summary>
    private static List<Battle.PanelCursor.Row> CardRows(byte* c)
    {
        int id = *(int*)c, kind = *(int*)(c + 0x0C), arcana = *(int*)(c + 0x10), rank = *(int*)(c + 0x14);
        int count = *(int*)(c + 0xA4), index = *(int*)(c + 0xA8);
        var rows = new List<Battle.PanelCursor.Row>();
        void Add(string text) => rows.Add(new(text + ".", new[] { text }));
        if (Kind(kind).Trim().TrimEnd('.') is { Length: > 0 } what) Add(what);
        if (CampConfidant.Name(id) is { } title) Add(ModWords.Fill("card.confidant", "Confidant: {s1}", ("s1", title)));
        if (ArcanaOf(id, arcana) is { } arc) Add($"{ScreenWords.ArcanaWord}: {arc}");
        if (rank is >= 1 and <= 10) Add($"{ScreenWords.Rank} {rank}");
        // the card's picture as a row of its own (Haru, 2026-12-02: "yes do it")
        if (Picture(kind, arcana) is { } picture) rows.Add(new(ModWords.Fill("camp.cf.card", "Card. {s1}", ("s1", picture)), new[] { picture }));
        if (count is > 0 and <= 10)
            for (int i = 0; i <= index && i < count; i++)
            {
                int nameId = *(int*)(c + 0x54 + i * 4), helpId = *(int*)(c + 0x7C + i * 4);
                if (FtdTable.Text(AbilityNames, (uint)nameId, 0x40) is not { } ability) continue;
                string head = count > 1 ? ModWords.Fill("card.new_ability_n", "New ability, {s1}: {s2}", ("s1", ModWords.Of(i + 1, count)), ("s2", ability))
                                        : ModWords.Fill("card.new_ability", "New ability: {s1}", ("s1", ability));
                var items = new List<string> { head };
                if (helpId >= 0 && AbilityHelp.Read(helpId) is { } help && help.Trim() is { Length: > 0 } words) items.Add(words);
                rows.Add(new(string.Join(". ", items).TrimEnd('.') + ".", items));
            }
        return rows;
    }
}
