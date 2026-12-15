using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The field's MISSION BANNER, top right — "Days until Expulsion: 9 / Steal Kamoshida's heart / Send
/// the calling card" (RE_FINDINGS §49). Task <c>draw mission list(FLD)</c> (update FUN_14128E9A0) loads
/// field/panel/mission_list/mission_list.tbl and keeps what it shows in SLOTS of 0x118 bytes:
///
///   work + 0x38  → main_mission_title.ftd (the red bar's words) · work + 0x58 → fld_mission_title.ftd
///   work + 0xB0  the MAIN slot: flags (bit 0 = shown) · + 0xB4 index into mainTable / the main ftd
///   work + 0x1C0 the deadline title image, field/panel/mission_list/title_%02d.dds (words below)
///   work + 0x1C8 + k*0x118, k 0..5: goal slots — flags (bit 0 = shown) · + 4 goal index (fld ftd)
///   COUNT[6] (the flowscript counts at 0x142855840) = the DAYS LEFT the banner draws (read by the
///   banner's own code, FUN_141292430 and four more)
///
/// FTD text: table + 0x10 + u32 at (table + 0x10 + index*4); the entry count is the u16 at + 0x0E.
/// The title images are artwork — their words are copied below (all 24 rendered and read).
/// </summary>
internal static unsafe class MissionBanner
{
    private const string TaskName = "draw mission list(FLD)";
    private const int BannerFunction = 0x128E9A0;
    private static readonly nint DaysLeft = unchecked((nint)0x142855858L);   // COUNT[6]

    private static readonly string[] Titles =
    {
        "Days until Expulsion", "Days until Expulsion", "Days until Exhibit Ends", "Days until Exhibit Ends",
        "Days until Pics Leaked", "Days until Pics Leaked", "Days until The Cleanse", "Days until The Cleanse",
        "Days until Haru is Sold Off", "Days until Haru is Sold Off", "Days until Investigation", "Days until Investigation",
        "Days until Ballot Count", "Days until Ballot Count", "Days until Legal Action", "Days until Legal Action",
        "Days until Reported to Police", "Days until PM Shido is Born", "Days until PM Shido is Born", "Days until Rearrest",
        "Day of Reckoning", "Days until Maruki Acts", "Days until Maruki Acts", "Day of Fates",
    };

    /// <summary>"Days until Expulsion: 9. Steal Kamoshida's heart. Send the calling card." — null when
    /// the banner is not up (events, menus) or shows nothing.</summary>
    internal static string? Line()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, BannerFunction));
        if (work == 0) return null;
        nint mainFtd = 0, goalFtd = 0;
        uint mainFlags = 0;
        int mainIndex = 0, title = 0, days = 0;
        if (!TryReadRaw(work + 0x38, &mainFtd, 8) || !TryReadRaw(work + 0x58, &goalFtd, 8)) return null;

        var parts = new List<string>();
        if (TryReadRaw(work + 0xB0, &mainFlags, 4) && (mainFlags & 1) != 0 && TryReadRaw(work + 0xB4, &mainIndex, 4))
        {
            if (TryReadRaw(work + 0x1C0, &title, 4) && (uint)title < (uint)Titles.Length)
            {
                // in the game's language, off its own picture (ScreenWords "mission.title.NN", RE §153); 20 and 23 are a day, no count
                string words = Components.ScreenWords.Get($"mission.title.{title}", Titles[title]);
                if (title is 20 or 23) parts.Add(words);
                else if (TryReadRaw(DaysLeft, &days, 4) && days > 0) parts.Add($"{words}: {days}");
            }
            if (Text(mainFtd, mainIndex) is { } main) parts.Add(main);
        }
        parts.AddRange(GoalSlots(work, goalFtd));
        return parts.Count == 0 ? null : string.Join(". ", parts) + ".";
    }

    /// <summary>The field's GOAL lines as the banner shows them, in slot order ("Get some food on your plate", "Get some
    /// fish") — null when the banner is not up or is in its battle mode (<see cref="BattleGoals"/>).</summary>
    internal static List<string>? Goals()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, BannerFunction));
        int mode = 0;
        nint goalFtd = 0;
        if (work == 0 || !TryReadRaw(work + 8, &mode, 4) || mode == ModeBattle || !TryReadRaw(work + 0x58, &goalFtd, 8)) return null;
        return GoalSlots(work, goalFtd);
    }

    private static List<string> GoalSlots(nint work, nint goalFtd)
    {
        var goals = new List<string>();
        for (int k = 0; k < 6; k++)
        {
            uint flags = 0;
            int goal = 0;
            nint slot = work + 0x1C8 + k * 0x118;
            if (TryReadRaw(slot, &flags, 4) && (flags & 1) != 0 && TryReadRaw(slot + 4, &goal, 4)
                && Text(goalFtd, goal) is { } g)
                goals.Add(g);
        }
        return goals;
    }

    /// <summary>
    /// The BATTLE's goals as the list draws them ("Defeat Kamoshida", "Steal the Treasure") — (row, text) of each shown goal slot,
    /// in slot order — while the banner is in its BATTLE mode, else null. The task's work + 8 is its mode (FUN_14128E9A0's switch:
    /// 1 battle, 2 field, 3 dungeon): in mode 1 it loads btlTable.bin and btl_mission_title.ftd into work + 0x58, the goal slots'
    /// text, and fills no main slot (that branch runs only outside mode 1). The boss scripts add and remove the rows:
    /// BTL_MISSION_ADD(14) = row 14 "Steal the Treasure", 13 "Stop him from healing", 0x20 "Beware the super attack!" (the
    /// Kamoshida fight's script, BATTLE/EVENT/SCRIPT/0301.BF; the rows read from the extracted table, 2026-10-20).
    /// </summary>
    internal static List<(int Row, string Text)>? BattleGoals()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, BannerFunction));
        int mode = 0;
        nint ftd = 0;
        if (work == 0 || !TryReadRaw(work + 8, &mode, 4) || mode != ModeBattle || !TryReadRaw(work + 0x58, &ftd, 8)) return null;
        var goals = new List<(int, string)>();
        for (int k = 0; k < 6; k++)
        {
            uint flags = 0;
            int row = 0;
            nint slot = work + 0x1C8 + k * 0x118;
            if (TryReadRaw(slot, &flags, 4) && (flags & 1) != 0 && TryReadRaw(slot + 4, &row, 4) && Text(ftd, row) is { } g)
                goals.Add((row, g));
        }
        return goals;
    }

    private const int ModeBattle = 1;

    private static string? Text(nint ftd, int index)
    {
        ushort count = 0;
        uint off = 0;
        if (ftd < 0x10000 || index <= 0 || !TryReadRaw(ftd + 0x0E, &count, 2) || index >= count) return null;
        if (!TryReadRaw(ftd + 0x10 + (nint)index * 4, &off, 4) || off == 0 || off > 0x100000) return null;
        string? s = ItemText.Decode(ftd + 0x10 + (nint)off, 0x60);
        return s is null or "NULL" ? null : s;
    }
}
