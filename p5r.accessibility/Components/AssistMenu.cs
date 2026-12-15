using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The ASSIST menu — Alt in the field (pad View): Confidants / Hideout / Status / Network / Cancel,
/// each a button of its own, and the one-row page Confidants and Status open ("Leblanc — Sojiro",
/// "Leblanc — Clean Up — Kindness", then Go / Cancel). Task <c>FLD_PANEL_ASSIST</c> (update
/// FUN_1411F4210), confirmed in Leblanc's attic 2026-09-27 (RE_FINDINGS §50c):
///
///   work + 0x08  uint   flags   bit 9 = the Hideout can be chosen (else drawn dim, the key buzzes)
///   work + 0x0E  short  state   10 = the buttons, waiting · 12 = a page (Go / Cancel)
///   work + 0x40 + i*0x18   the CONFIDANT suggestions (count int at + 0x280, built by FUN_1411F6B30):
///                          u16 Confidant id · … · int major @ + 8 · int minor @ + 0xC
///   work + 0x3C0 + i*0x18  the STATUS suggestions (built by FUN_1411F6800): u16 social stat · u16
///                          activity (26 = "Clean Up", 28 = "Craft Tools") · int major / minor
///   work + 0x428 short     the page open: 0 Confidants, 1 Status · + 0x42A short its entry
///
/// Network is offered only with flag 0x40000001 set and 0x400000FC clear (FUN_1411B0890 — the
/// Thieves Guild connection). Button captions, place labels and activities are ARTWORK (authored
/// below from the rendered pictures, picked the way the game picks them); the Confidant is named
/// from cmmName.ctd (<see cref="CampConfidant.Name"/> — the screen draws the NPC's field name,
/// "Languid Doctor", whose lookup is not found yet), the stat by <see cref="SocialStats"/>.
/// Keys are the player's own bindings (<see cref="KeyBindings"/>): actions 38–41.
/// </summary>
internal unsafe class AssistMenu
{
    private const string TaskName = "FLD_PANEL_ASSIST";
    private const int AssistFunction = 0x11F4210;
    private const short StateButtons = 10, StatePage = 12;
    private const int ActionNetwork = 38, ActionStatus = 39, ActionConfidants = 40, ActionHideout = 41;

    private const string Look =
        "Red and black slashes burst out around Joker, who glows red where he stands, and the choices fan out beside him on " +
        "black spiked labels, each with its key; one not available now is greyed out.";

    private readonly Thread _thread;

    internal AssistMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.AssistMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        nint spokenWork = 0;
        short spokenState = 0;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, AssistFunction));
                short state = 0;
                if (work == 0 || !TryReadRaw(work + 0x0E, &state, 2)) { spokenWork = 0; spokenState = 0; continue; }
                if (state != StateButtons && state != StatePage) { if (work == spokenWork) spokenState = state; continue; }
                if (work == spokenWork && state == spokenState) continue;

                string? line = state == StateButtons ? Buttons(work) : Page(work);
                if (line == null) continue;
                spokenWork = work;
                spokenState = state;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Assist] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"Assist. Tab: Confidants, find available Confidants. … C or Escape: close."</summary>
    private string? Buttons(nint work)
    {
        uint flags = 0;
        if (!TryReadRaw(work + 0x08, &flags, 4)) return null;
        bool hideout = (flags & 0x200) != 0;
        bool network = GameFlags.IsSet(0x40000001) == true && GameFlags.IsSet(0x400000FC) != true;

        var parts = new List<string>
        {
            // the buttons in the game's language, off its own art (P5_FIELD_DAY.SPD 170 171 172 174; ScreenWords "assist.*", RE §153)
            Button(ActionConfidants, ScreenWords.Get("assist.confidants", "Confidants, find available Confidants"), true),
            Button(ActionStatus, ScreenWords.Get("assist.status", "Status, open social stats"), true),
            Button(ActionHideout, ScreenWords.Get("assist.hideout", "Hideout, go to the hideout"), hideout),
            Button(ActionNetwork, ScreenWords.Get("assist.network", "Network, everyone's activity log"), network),
            Button(KeyBindings.Cancel, ModWords.Get("assist.close", "close"), true),
        };
        return Looks.After(ModWords.Fill("assist.line", "Assist. {s1}", ("s1", string.Join(" ", parts))), "assist", Look);
    }

    private static string Button(int action, string what, bool available)
    {
        string keys = KeyBindings.Keys(action) is { } k ? k + ": " : "";
        return $"{keys}{what}{(available ? "" : ModWords.Get("assist.unavailable", ", unavailable now"))}.";
    }

    /// <summary>"Confidants. Sojiro Sakura, Leblanc. Space or Enter: go. C or Escape: back."</summary>
    private static string? Page(nint work)
    {
        short kind = -1, index = -1;
        if (!TryReadRaw(work + 0x428, &kind, 2) || !TryReadRaw(work + 0x42A, &index, 2)) return null;
        if (index < 0) return null;

        byte* e = stackalloc byte[0x18];
        string head, what;
        if (kind == 0)
        {
            int count = 0;
            if (!TryReadRaw(work + 0x280, &count, 4) || index >= count || count > 24) return null;
            if (!TryReadRaw(work + 0x40 + (nint)index * 0x18, e, 0x18)) return null;
            head = ModWords.Get("assist.confidants_head", "Confidants.");
            what = CampConfidant.Name(*(ushort*)e) ?? ModWords.Fill("assist.confidant_n", "Confidant {s1}", ("s1", (int)*(ushort*)e));
        }
        else if (kind == 1)
        {
            if (index >= 3 || !TryReadRaw(work + 0x3C0 + (nint)index * 0x18, e, 0x18)) return null;
            head = ModWords.Get("assist.status_head", "Status.");
            string stat = SocialStats.Name(*(ushort*)e) ?? "";
            string? activity = Activity(*(ushort*)(e + 2));
            if (activity == null) Log($"[Assist] status entry: stat {*(ushort*)e}, activity {*(ushort*)(e + 2)} has no picture");
            what = activity == null ? stat : stat.Length > 0 ? $"{stat}: {activity}" : activity;
        }
        else return null;

        what += ", " + District(*(int*)(e + 8), *(int*)(e + 0xC));
        string go = KeyBindings.Keys(KeyBindings.Confirm) is { } c ? ModWords.Fill("assist.go", " {s1}: go.", ("s1", c)) : "";
        string back = KeyBindings.Keys(KeyBindings.Cancel) is { } b ? ModWords.Fill("assist.back", " {s1}: back.", ("s1", b)) : "";
        return $"{head} {what}.{go}{back}";
    }

    // The white place label over a suggestion is ARTWORK picked by FUN_1411F6B30 from a 13-row
    // table at 0x14241F1D0 {int major, int minor (-1 = any), int label}; unlisted fields draw label 3.
    // 0 and 1 are seen drawn ("Leblanc", "Yongen-Jaya"); the others are the area the game names
    // for the fields mapped to them (FLDPLACENO): 2 Shujin (major 2), 3 Shibuya (major 1, the airsoft
    // shop), 4 Shinjuku (major 6, the bar), 5 Akihabara (major 7, the arcade), 6 Ichigaya (the
    // fishing pond), 7 Kichijoji (major 5), 8 Kanda (the church).
    private static readonly nint DistrictTable = unchecked((nint)0x14241F1D0L);
    private static string[] Districts => ModWords.List("assist.district",
        "Leblanc", "Yongen-Jaya", "Shujin Academy", "Shibuya", "Shinjuku", "Akihabara", "Ichigaya", "Kichijoji", "Kanda");

    private static string District(int major, int minor)
    {
        int* row = stackalloc int[3];
        int label = 3;
        for (int i = 0; i < 13; i++)
        {
            if (!TryReadRaw(DistrictTable + i * 12, row, 12)) break;
            if (row[0] == major && (row[1] == -1 || row[1] == minor)) { label = row[2]; break; }
        }
        return (uint)label < (uint)Districts.Length ? Districts[label] : "";
    }

    // The activity is a PICTURE too (field/panel/assist/status/p5_field_assist_paramup_NN.dds, all
    // rendered and read): FUN_1411F5700 finds the activity's row (100 bytes: short id, …, short
    // picture @ + 4) in the table *(0x142900A78) and draws picture NN; 18 is swapped for 18_01 with
    // flag 0x4000009B. (The text table FLDPARAMUPFUNCNAME.FTD is NOT usable: its "Craft Tools" rows
    // are untranslated bytes.)
    private static readonly nint ActivityTable = unchecked((nint)0x142900A78L);
    private static readonly string[] Pictures =
    {
        "Craft Tools", "Study", "Bathhouse", "Batting Cages", "Store Job", "Beef Bowl Job", "Florist Job",
        "Big Bang Burger", "Diner", "Crossroads Job", "Maid Café", "Fishing Pond", "Movie Theater",
        "Training", "Temple", "Darts", "Billiards", "Jazz Club", "Justine & Caroline", "Clean Up",
    };

    private static string? Activity(int id)
    {
        nint table = 0;
        uint dataOff = 0, count = 0;
        if (!TryReadRaw(ActivityTable, &table, 8) || table < 0x10000) return null;
        if (!TryReadRaw(table + 0x10, &dataOff, 4) || dataOff > 0x1000) return null;
        nint data = table + (nint)dataOff;
        if (!TryReadRaw(data + 8, &count, 4) || count > 1000) return null;
        short* row = stackalloc short[3];
        for (uint i = 0; i < count; i++)
        {
            if (!TryReadRaw(data + 0x10 + (nint)(i * 100), row, 6)) return null;
            if (row[0] != id) continue;
            int picture = row[2];
            // the activity in the game's language, off its own picture (ScreenWords "assist.activity.N", RE §153)
            if (picture == 18 && GameFlags.IsSet(0x4000009B) == true) return ScreenWords.Get("assist.activity.lavenza", "Lavenza");
            return (uint)picture < (uint)Pictures.Length ? ScreenWords.Get($"assist.activity.{picture}", Pictures[picture]) : null;
        }
        return null;
    }
}
