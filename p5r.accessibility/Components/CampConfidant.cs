using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Camp → CONFIDANT (command 5): "Whose details do you want to view?", a Confidant's details, and
/// their abilities. Handler FUN_140C1D5E0; block = CAMP_MAIN work + 0x4FA48 (RE_FINDINGS §43i).
/// The camp's list state (work + 0x04) — LB / RB turn the page in 6, 7 and 8, all on ONE cursor:
///
///   4 the list · 6 details · 7 abilities page (Right from 6; "View Confidant Abilities?")
///   8 abilities list (A from 7): cursor short block + 0x284, count short block + 0xEA8
///
///   block + 0x280 short cursor (window) · + 0x282 short scroll → row; count block + 0x960
///   block + 0x708 rows, 0x18 each: byte +1 ARCANA (NAME section 0) · byte +2 CONFIDANT id · u16 +4 RANK · byte +0 bit 0 a
///   TURNED plate (cmmSpDataTable's Confidants, Kasumi's: black, white letters, fewer stars - the count at u16 + 2 of the entry
///   the pointer at + 0x10 names) · int +8 the card: 1 MAX, 2 / 3 the Royal's doubt states (FUN_140C039F0)
///
/// The PAGE'S LOOK (Haru, 2026-11-27): this Confidant's portrait (c_chara by the profile row) and the plate as THIS page draws it - hearts
/// where the game draws hearts, Kasumi's black plate - by the menu descriptions setting, again at a new rank; the rank as the plate
/// draws it ("max", "hearts": <see cref="ConfidantMarks"/>, <see cref="Describe.ConfidantArt"/>). I J K L: who, the rank's line, the
/// profile, the abilities, the look; the opening of the page names the keys (Haru: "we want IJKL cursor for this menu").
///
/// Name: FUN_140D39EE0's rule — cmmName.ctd (static 0x1428C4410, 0x40 stride) by Confidant id,
/// except id 9 with flag 0xA4 and id 12 with flag 0x4000009B, which read cmmName_EXTRA.ctd
/// (0x1428C4418) entries 0 and 1. Status line: cmmHelp.bmd (static 0x1428C4328) message
/// "commu%02d_lv%02d" for the CURRENT rank only — ⚠ later ranks' lines are story spoilers.
///
/// PROFILE (the character's name + description, bottom left; draw function FUN_140C09D40, which
/// takes block + 8): the game writes the shown character's row to short block + 0xCE0 on every
/// page turn (measured: Prison Master 30, Morgana 3, Ann 4, Ryuji 2 — it can change a sample
/// BEFORE the cursor does, so every line is spoken only once it reads the same twice running).
/// message = cmmHelpMember.ctd (static 0x1428C4360, 10 u16 per row = one per rank)[row][rank - 1],
/// an index into cmmHelp.bmd ("const24_01"); its name is "const24_01_name". Row 9 with flag
/// 0x40000110 set reads the one-row cmmHelpMember_EXTRA.ctd (0x1428C4400) instead.
///
/// ABILITIES (measured on Prison Master: 3 learned + next, and Ann: none + next, each against the
/// drawn screen): learned at block + 0xD10, 0x14 each, count u32 block + 0xDD4 (≤ 10); the NEXT
/// ability is one more such entry at block + 0xDDC. Entry: u16 +0 RANK · u16 +2 Confidant ·
/// u16 +4 NAME id (cmmFunctionName.ctd, static 0x1428C4468, 0x40 stride) · u16 +0xC HELP message
/// (cmmFunctionHelp.bmd, static 0x1428C4408). State 8 lists the learned ones, then the next one
/// (count = learned + 1; = learned alone once nothing is left to learn).
///
/// "CHECK BOND WITH …" (a hangout invitation's choice, Haru 2026-10-30): the same page as its own task CMM_COMMU_FUNC_CONF
/// (handler FUN_140BFA080, init FUN_140BFAAF0; started by the script builtin FUN_140BF9BD0 with the Confidant and its rank at
/// work + 4 / + 6). It keeps the camp's whole block at work + 0x180 (init clears + 0x188 = block + 8, the draw functions'
/// argument; ability cursor + 0x404 = block + 0x284, count + 0x1028 = block + 0xEA8): ONE row (count block + 0x960 = 1, its
/// row at block + 0x708). State work + 0: 4 details · 2 the abilities page (Right from 4) · 3 the abilities list · 5 closing.
/// </summary>
internal unsafe class CampConfidant
{
    private const string TaskName = "CAMP_MAIN";
    private const int StateCommand = 6, CommandConfidant = 5;
    private const int ListInput = 4, Details = 6, AbilityPage = 7, AbilityList = 8;
    private const int Block = 0x4FA48;
    private const string BondTask = "CMM_COMMU_FUNC_CONF";
    private const int BondBlock = 0x180;
    private const int Learned = 0xD10, LearnedCount = 0xDD4, NextAbility = 0xDDC, AbilityStride = 0x14;
    private static readonly nint NameTable = unchecked((nint)0x1428C4410L);
    private static readonly nint NameTableExtra = unchecked((nint)0x1428C4418L);
    private static readonly nint MemberTable = unchecked((nint)0x1428C4360L);
    private static readonly nint MemberTableAlt = unchecked((nint)0x1428C4400L);
    private static readonly nint AbilityNames = unchecked((nint)0x1428C4468L);
    private const uint MemberAltFlag = 0x40000110;
    private static readonly NamedMessages Help = new(0x1428C4328L);
    private static readonly NamedMessages AbilityHelp = new(0x1428C4408L);

    private const string Look =
        "Joker swings in and glances back over his shoulder on the right, the scene behind him turned red; the Confidants " +
        "stack down the left, each with its arcana, name and rank in big hand-cut numbers, and a sign at the bottom right " +
        "reads Menu: Confidant.";

    private readonly Thread _thread;

    internal CampConfidant()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.CampConfidant" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x10];
        byte* row = stackalloc byte[0x18];
        string? seen = null, spoken = null;
        int spokenStep = -1, spokenIndex = -1;
        bool entering = true;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                if (!Source(w, out nint block, out int step, out bool bond))
                {
                    seen = spoken = null;
                    spokenStep = spokenIndex = -1;
                    entering = true;
                    _details = default;
                    _marks = default;
                    Panel(null, () => new());
                    continue;
                }

                if (step is not (ListInput or Details or AbilityPage or AbilityList)) { seen = spoken = null; _details = default; _marks = default; Panel(null, () => new()); continue; }

                short cursor = 0, scroll = 0, count = 0;
                if (!TryReadRaw(block + 0x280, &cursor, 2) || !TryReadRaw(block + 0x282, &scroll, 2)
                    || !TryReadRaw(block + 0x960, &count, 2)) continue;
                int index = cursor + scroll;
                if (count <= 0 || count > 40 || (uint)index >= (uint)count) continue;
                if (!TryReadRaw(block + 0x708 + index * 0x18, row, 0x18)) continue;

                int arcanaId = row[1], id = row[2], rank = *(ushort*)(row + 4);
                string? name = Name(id);
                string? arcana = ItemText.Name(0, arcanaId);
                if (name is null) continue;
                var marks = Marks(block, row, id, rank, arcanaId);
                // an arcana that does not read is left out, never ", Arcana," (full review, 2026-10-26)
                string header = arcana is null ? $"{name}, {marks.Rank}" : $"{name}, {ScreenWords.ArcanaOf(arcana)}, {marks.Rank}";
                // the I J K L rows on the details and abilities pages (the list itself is one short line)
                if (step == ListInput) Panel(null, () => new());
                else Panel($"confidant|{id}|{rank}", () => Rows(block, id, marks, rank, name, arcana, arcanaId));

                string? line = step switch
                {
                    ListInput => $"{(arcana is null ? "" : arcana + ", ")}{name}, {ScreenWords.Rank} {rank}, {ModWords.Of(index + 1, count)}",   // the game's word (English "Rank": the same said)
                    Details => CachedDetails(block, id, rank, header),
                    AbilityPage => AbilitySummary(block),
                    _ => AbilityItem(block),
                };
                if (line is null) continue;

                // Speak a line only once it reads the same on two polls running (the page data
                // can land a sample before the cursor), and only when it differs from the last.
                bool settled = line == seen;
                seen = line;
                if (!settled || line == spoken) continue;
                spoken = line;

                string say = line;
                if (step == ListInput && spokenStep != ListInput) say = $"{ScreenWords.Get("camp.q.confidant", "Whose details do you want to view?")} {say}";
                if (step is AbilityPage or AbilityList && (spokenIndex != index || spokenStep < Details))
                    say = $"{header}. {say}";     // a page turned: say whose abilities these are
                // the rows' keys only as the page opens (from the list or as the bond check), not on every page turn
                bool pageOpens = spokenStep is not (Details or AbilityPage or AbilityList);
                spokenStep = step;
                spokenIndex = index;
                if (step == Details)
                {
                    if (PageLook(block, arcana, arcanaId, rank, marks) is { } look) say = Looks.After(say, look.Id, look.Text);
                    if (pageOpens) say = KeyHelp.WithRows(say);
                }

                if (entering)
                {
                    entering = false;
                    // the bond check opens on the details, chosen by name: no camp title, and not the camp's picture
                    if (!bond) say = KeyHelp.WithKeys(Looks.After($"{ScreenWords.Get("camp.name.5", "Confidant")}. {say}", "camp.confidant", Look), "camp.confidant");
                }
                Speech.SayAsync(say);
            }
            catch (Exception ex)
            {
                LogError($"[Confidant] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The page on screen: the camp's Confidant command, or a hangout's "Check bond with …" (its own task; its
    /// states as the camp's steps, any other state = -1).</summary>
    private static bool Source(byte* w, out nint block, out int step, out bool bond)
    {
        block = 0; step = -1; bond = false;
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
        if (work != 0 && TryReadRaw(work, w, 0x10) && *(int*)w == StateCommand && *(short*)(w + 0x0A) == CommandConfidant)
        {
            block = work + Block;
            step = *(int*)(w + 0x04);
            return true;
        }
        work = TaskRegistry.WorkOf(TaskRegistry.FindNode(BondTask));
        if (work == 0 || !TryReadRaw(work, w, 4)) return false;
        block = work + BondBlock;
        step = *(int*)w switch { 4 => Details, 2 => AbilityPage, 3 => AbilityList, _ => -1 };
        bond = true;
        return true;
    }

    private string _panelKey = "";
    private long _panelAt;

    /// <summary>Offer the rows for <paramref name="key"/> (<see cref="MenuPanel"/>), or withdraw them (null): at once for another
    /// Confidant, else twice a second.</summary>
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

    /// <summary>The plate's marks: the rank as it draws it ("rank 10 max, hearts"), MAX, hearts for stars, a turned plate's star count
    /// (0 = a white plate), the greyed stars of card state 3 (its card from camp\cardTex\broken), card state 2's gray card (cardTex\doubt).</summary>
    private readonly record struct Mark(string Rank, bool Max, bool Hearts, int Turned, bool Grey, bool Doubt = false);

    // The marks of the row on screen, worked out again only when the row changes (the hearts read two tables): the poll thread only.
    private static (nint Block, int Id, int Rank, int Arcana, int Special, int State, Mark Marks) _marks;

    private static Mark Marks(nint block, byte* row, int id, int rank, int arcana)
    {
        int special = row[0] & 1, state = *(int*)(row + 8);
        if (_marks.Block == block && _marks.Id == id && _marks.Rank == rank && _marks.Arcana == arcana
            && _marks.Special == special && _marks.State == state && _marks.Marks.Rank != null)
            return _marks.Marks;
        ushort stars = 0;
        if (special != 0 && *(nint*)(row + 0x10) is var entry && entry > 0x10000 && TryReadRaw(entry + 2, &stars, 2) && stars > 10) stars = 0;
        bool? read = ConfidantMarks.Hearts(arcana);
        bool hearts = read == true;
        var marks = new Mark(Describe.ConfidantArt.Rank(rank, state == 1, hearts), state == 1, hearts, stars, state == 3, state == 2);
        // a failed read is not kept: the next poll asks again (the line settles only when two polls agree; review, 2026-11-27)
        if (read != null) _marks = (block, id, rank, arcana, special, state, marks);
        return marks;
    }

    /// <summary>The page's look (Haru, 2026-11-27: one for each, "heart when it appears and stars when not"): this Confidant's portrait,
    /// then the plate as this page draws it. Its id carries the rank and marks, so a new rank is described again once. Null: no picture.</summary>
    /// <param name="arcanaId">NAME.TBL's arcana (from 1): the plate's tarot picture is c_card of it minus 1 (ConfidantArt.Tarot).</param>
    private static (string Id, string Text, string Portrait, string Plate)? PageLook(nint block, string? arcana, int arcanaId, int rank, Mark marks)
    {
        short profile = -1;
        if (!TryReadRaw(block + 0xCE0, &profile, 2)) return null;
        string? key = Describe.ConfidantArt.Key(profile, GameFlags.IsSet);
        string? portrait = key is null ? null : Describe.ConfidantArt.Look(key);
        if (portrait is null) return null;
        // the plate alone for the Description row; the card's picture has a row of its own ("Card", Haru 2026-12-02) - the look said once
        // carries both, as before
        string plate = Describe.ConfidantArt.Plate(arcana, rank, marks.Max, marks.Hearts, marks.Turned, marks.Grey);
        string? picture = Describe.ConfidantArt.CardPicture(arcanaId - 1, marks.Grey, marks.Doubt);
        string id = $"camp.confidant.art.{key}.{rank}{(marks.Hearts ? "h" : "")}{(marks.Turned > 0 ? "t" : "")}{(marks.Grey ? "g" : "")}{(marks.Doubt ? "d" : "")}";
        return (id, picture is null ? $"{portrait} {plate}" : $"{portrait} {plate} {picture}", portrait, plate);
    }

    /// <summary>A Confidant as rows (Haru, 2026-10-20: the camp's long items on I J K L): 1 who, arcana, rank · 2 the rank's status
    /// line · 3 the profile · 4 the abilities, each with its description, and the next one · 5 the page's look, the portrait and
    /// the plate (Haru, 2026-11-27: "it has a lot of details and descriptions") · 6 the tarot card's picture.</summary>
    private static List<Battle.PanelCursor.Row> Rows(nint block, int id, Mark marks, int rank, string name, string? arcana, int arcanaId)
    {
        var head = new List<string> { name };
        if (arcana != null) head.Add(ScreenWords.ArcanaOf(arcana));
        head.Add(marks.Rank);
        var rows = new List<Battle.PanelCursor.Row> { new($"{string.Join(", ", head)}.", head) };
        if (rank is >= 1 and <= 10 && Help.Read($"commu{id:D2}_lv{rank:D2}") is { } status) rows.Add(new(status, new[] { status }));
        short profile = -1;
        if (TryReadRaw(block + 0xCE0, &profile, 2) && Profile(profile, rank) is { } about) rows.Add(new(about, new[] { about }));
        if (Abilities(block, out int learned, out int total))
        {
            var items = new List<string>();
            for (int i = 0; i < learned; i++)
                if (Ability(block + Learned + i * AbilityStride, out _, out string? n, out string? help))
                    items.Add(help is null ? n! : $"{n}. {help}");
            if (total > learned && Ability(block + NextAbility, out int next, out string? nn, out string? nh))
                items.Add($"{ScreenWords.NextAbility}, {ScreenWords.RankLower} {next}: {nn}{(nh is null ? "" : $". {nh}")}");
            rows.Add(new(items.Count > 0 ? ModWords.Fill("camp.cf.abilities_row", "Abilities. {s1}", ("s1", string.Join(" ", items.Select(i => i.EndsWith('.') ? i : i + ".")))) : ModWords.Get("camp.cf.no_abilities", "No abilities yet."), items));
        }
        if (PageLook(block, arcana, arcanaId, rank, marks) is { } look)
            rows.Add(new(ModWords.Fill("camp.cf.description", "Description. {s1} {s2}", ("s1", look.Portrait), ("s2", look.Plate)), new[] { look.Portrait, look.Plate }));
        // the tarot card's picture, a row of its own (Haru, 2026-12-02: "did you make it in a new row in the IJKL cursor?" - "yes do it")
        if (Describe.ConfidantArt.CardPicture(arcanaId - 1, marks.Grey, marks.Doubt) is { } card) rows.Add(new(ModWords.Fill("camp.cf.card", "Card. {s1}", ("s1", card)), new[] { card }));
        return rows;
    }

    /// <summary>The Confidant's name as FUN_140D39EE0 picks it (also the Confidant card's title).</summary>
    internal static string? Name(int id)
    {
        if (id == 9 && GameFlags.IsSet(0xA4) == true) return FtdTable.Text(NameTableExtra, 0, 0x40);
        if (id == 12 && GameFlags.IsSet(0x4000009B) == true) return FtdTable.Text(NameTableExtra, 1, 0x40);
        return FtdTable.Text(NameTable, (uint)id, 0x40);
    }

    // The details line (two message reads and the profile's name lookups) was built on every 40 ms poll: kept while the
    // Confidant, rank and profile row stay (full review, 2026-10-26). The poll thread only.
    private static (string Header, short Profile, string? Line) _details;

    private static string? CachedDetails(nint block, int id, int rank, string header)
    {
        short profile = -1;
        if (!TryReadRaw(block + 0xCE0, &profile, 2)) return null;
        if (_details.Line != null && _details.Header == header && _details.Profile == profile) return _details.Line;
        string? line = DetailsLine(block, id, rank, header);
        _details = (header, profile, line);
        return line;
    }

    private static string? DetailsLine(nint block, int id, int rank, string header)
    {
        short profile = -1;
        if (!TryReadRaw(block + 0xCE0, &profile, 2)) return null;
        string line = header;
        if (rank is >= 1 and <= 10 && Help.Read($"commu{id:D2}_lv{rank:D2}") is { } status) line += $". {status}";
        if (Profile(profile, rank) is { } about) line += $" {about}";
        return line + ModWords.Get("camp.cf.right_abilities", " Right: abilities.");
    }

    /// <summary>"Igor. Master of the Velvet Room…" — the profile block, as FUN_140C09D40 picks it.</summary>
    private static string? Profile(int row, int rank)
    {
        if (row < 0 || rank is < 1 or > 10) return null;
        nint entry = row == 9 && GameFlags.IsSet(MemberAltFlag) == true
            ? FtdTable.EntryAddress(MemberTableAlt, 0, 0x14)
            : FtdTable.EntryAddress(MemberTable, (uint)row, 0x14);
        ushort message = 0;
        if (entry == 0 || !TryReadRaw(entry + (rank - 1) * 2, &message, 2) || message == 0) return null;

        string? about = Help.Read(message);
        if (about is null) return null;
        string? who = Help.NameOf(message) is { } key ? Help.Read(key + "_name") : null;
        if (who is null && Help.NameOf(message - 1) is { } prev && prev.EndsWith("_name")) who = Help.Read(message - 1);   // lang: id
        return who is null ? about : $"{who}. {about}";
    }

    /// <summary>State 7: the learned abilities and the next one, as the page lists them.</summary>
    private static string? AbilitySummary(nint block)
    {
        if (!Abilities(block, out int learned, out int total)) return null;
        var names = new List<string>();
        for (int i = 0; i < learned; i++)
            if (Ability(block + Learned + i * AbilityStride, out _, out string? n, out _)) names.Add(n!);
        string line = names.Count > 0 ? ModWords.Fill("camp.cf.abilities", "Abilities: {s1}.", ("s1", string.Join(", ", names))) : ModWords.Get("camp.cf.no_abilities", "No abilities yet.");
        if (total > learned && Ability(block + NextAbility, out int rank, out string? next, out _))
            line += ModWords.Fill("camp.cf.next_at", " {s1}: {s2}, at {s3} {s4}.", ("s1", ScreenWords.NextAbility), ("s2", next), ("s3", ScreenWords.RankLower), ("s4", rank));
        return line + ModWords.Get("camp.cf.view", " View Confidant Abilities?");
    }

    /// <summary>State 8: the highlighted ability and its description.</summary>
    private static string? AbilityItem(nint block)
    {
        short cursor = 0;
        if (!Abilities(block, out int learned, out int total) || !TryReadRaw(block + 0x284, &cursor, 2)) return null;
        if ((uint)cursor >= (uint)total) return null;
        bool isNext = cursor >= learned;
        nint entry = isNext ? block + NextAbility : block + Learned + cursor * AbilityStride;
        if (!Ability(entry, out int rank, out string? name, out string? help)) return null;
        string line = isNext ? $"{ScreenWords.NextAbility}, {ScreenWords.RankLower} {rank}: {name}" : name!;
        line += $", {ModWords.Of(cursor + 1, total)}.";
        return help is null ? line : $"{line} {help}";
    }

    private static bool Abilities(nint block, out int learned, out int total)
    {
        int l = 0; short t = 0;
        learned = total = 0;
        if (!TryReadRaw(block + LearnedCount, &l, 4) || !TryReadRaw(block + 0xEA8, &t, 2)) return false;
        if (l is < 0 or > 10 || t < l || t > l + 1) return false;
        learned = l; total = t;
        return true;
    }

    private static bool Ability(nint entry, out int rank, out string? name, out string? help)
    {
        byte* e = stackalloc byte[AbilityStride];
        rank = 0; name = help = null;
        if (!TryReadRaw(entry, e, AbilityStride)) return false;
        rank = *(ushort*)e;
        name = FtdTable.Text(AbilityNames, *(ushort*)(e + 4), 0x40);
        if (name is null) return false;
        help = AbilityHelp.Read(*(ushort*)(e + 0x0C));
        return true;
    }
}
