using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The SOCIAL STATS STAR after a stat rises — "POINT UP!!" / "RANK UP!!" over the five stats.
/// Task <c>STATUS_HERO_PARAMUP</c> (update FUN_140CC5F80, created by FUN_140CC5A70(old ranks, new
/// ranks)), confirmed on Guts at Leblanc 2026-09-26 (RE_FINDINGS §48b):
///
///   work + 0x00 flags   bit 0 = POINT UP (every rank unchanged; camp/p5_pointup.spd), clear = RANK UP
///   work + 0x08 int     state   5 = showing, waiting for "Next"
///   work + 0x0C + i*2   short   rank BEFORE, stat i (the game's order: 0 Knowledge, 1 Charm,
///                               2 Proficiency, 3 Guts, 4 Kindness — Native\SocialStats)
///   work + 0x16 + i*2   short   rank AFTER
///   work + 0x20 + i*2   short   non-zero on the stat that gained points (Guts: +0x26 = 2)
///
/// The star is artwork; ranks and titles come from <see cref="SocialStats"/>. I J K L (<see cref="MenuPanel"/>): what changed, then the
/// five stats, as the camp's Stats.
///
/// The STARS (1 - 3) the stat's icon over Joker drew before the star screen (Haru, 2026-12-05): task <c>effPCStuUpProc</c> (update
/// FUN_141714F50, created by FUN_141715760) runs the whole gain - the icon (task cmm_pc_icon, one cpstar sprite per its work + 0x41),
/// then this screen, one stat after another:
///   work + 0x1B9 byte  level 0 / 1 / 2 (FUN_141714CD0: the points gained, + 0x194 + stat * 4, against the stat's two thresholds for
///                      its rank, DAT_14196A260) - the icon draws level + 1 stars and plays sound 0x19A / 0x19B / 0x19C
///   work + 0x1BA byte  the stat being shown
/// A stat raised with no such task (the rank-up check FUN_141715EC0) drew no stars: nothing is said of them.
/// </summary>
internal unsafe class StatUpPanel
{
    private const string TaskName = "STATUS_HERO_PARAMUP";
    private const int PanelFunction = 0xCC5F80;
    private const string GainTask = "effPCStuUpProc";
    private const int GainFunction = 0x1714F50;
    private const int StateShowing = 5;
    /// <summary>The star clockwise from the top, as drawn: Knowledge, Guts, Proficiency, Kindness, Charm.</summary>
    private static readonly int[] DrawOrder = { 0, 3, 2, 4, 1 };

    private const string Look =
        "A big grey star spreads across a black band over the scene, POINT UP!! flashing in yellow over the gold star at its " +
        "heart; at each of its points a social stat's name and rank in yellow hand-cut letters, its title below and a dark " +
        "emblem behind.";

    private readonly Thread _thread;

    internal StatUpPanel()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.StatUpPanel" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x30];
        nint spokenWork = 0;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, PanelFunction));
                if (work == 0 || !TryReadRaw(work, w, 0x30)) { spokenWork = 0; MenuPanel.Clear(this); continue; }
                if (*(int*)(w + 0x08) != StateShowing) { MenuPanel.Clear(this); continue; }   // "Next" pressed: the star goes, and its rows
                if (work == spokenWork) continue;
                spokenWork = work;

                short* before = (short*)(w + 0x0C), after = (short*)(w + 0x16), gained = (short*)(w + 0x20);
                bool pointUp = (*(uint*)w & 1) != 0;
                var (starStat, stars) = Stars();
                var head = new List<string>();
                for (int s = 0; s < 5; s++)
                {
                    string name = SocialStats.Name(s) ?? ModWords.Fill("stat.n", "Stat {s1}", ("s1", s + 1));
                    string star = s == starStat ? ", " + StarWords(stars) : "";
                    if (after[s] > before[s])
                        head.Add(SocialStats.Get(s) is { } st ? ModWords.Fill("stat.rank_title", "{s1}{s2}, rank {s3}: {s4}", ("s1", name), ("s2", star), ("s3", after[s]), ("s4", st.Title))
                                                      : ModWords.Fill("stat.rank", "{s1}{s2}, rank {s3}", ("s1", name), ("s2", star), ("s3", after[s])));
                    else if (pointUp && gained[s] != 0)
                        head.Add(name + star);
                }
                // the star's words in the game's language, off its own art (CAMP\P5_POINTUP.SPD 1, P5_RANKUP.SPD 1; ScreenWords, RE §153)
                string line = (pointUp ? ScreenWords.Get("statup.point", "Point up!") : ScreenWords.Get("statup.rank", "Rank up!")) + (head.Count > 0 ? " " + string.Join(". ", head) + "." : "");

                var all = new List<string>();
                foreach (int s in DrawOrder)
                    if (SocialStats.Get(s) is { } st)
                        all.Add($"{SocialStats.Name(s)} {st.Rank}, {st.Title}");
                if (all.Count > 0) line += " " + string.Join(". ", all) + ".";
                Speech.SayAsync(Looks.After(line, "stat.up", Look));

                // I J K L, as the camp's Stats (Haru, 2026-11-04: "only add there with IJKL that the stat that get upgraded like kindness point up, and if it
                // levels up kindness up from x to x"): what changed first, then the five stats in the star's order
                var changed = new List<string>();
                for (int s = 0; s < 5; s++)
                {
                    string name = SocialStats.Name(s) ?? ModWords.Fill("stat.n", "Stat {s1}", ("s1", s + 1));
                    string star = s == starStat ? ", " + StarWords(stars) : "";
                    if (after[s] > before[s]) changed.Add(ModWords.Fill("stat.up_from", "{s1} up from {s2} to {s3}{s4}", ("s1", name), ("s2", before[s]), ("s3", after[s]), ("s4", star)));
                    else if (pointUp && gained[s] != 0) changed.Add(ModWords.Fill("stat.point_up", "{s1} point up{s2}", ("s1", name), ("s2", star)));
                }
                var rows = new List<Battle.PanelCursor.Row>();
                if (changed.Count > 0) rows.Add(new(string.Join(". ", changed) + ".", changed));
                rows.AddRange(CampText.SocialRows(DrawOrder));
                MenuPanel.Set(this, $"stat.up.{work:X}", rows);
            }
            catch (Exception ex)
            {
                LogError($"[StatUp] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The stat whose icon drew stars and how many (1 - 3); (-1, 0) when no gain task runs.</summary>
    private static (int Stat, int Stars) Stars()
    {
        nint gain = TaskRegistry.WorkOf(TaskRegistry.FindNode(GainTask, GainFunction));
        ushort v = 0;   // + 0x1B9 level, + 0x1BA stat
        if (gain == 0 || !TryReadRaw(gain + 0x1B9, &v, 2)) return (-1, 0);
        int level = v & 0xFF, stat = v >> 8;
        return level <= 2 && stat <= 4 ? (stat, level + 1) : (-1, 0);
    }

    private static string StarWords(int stars) => ModWords.Plural("stat.stars", stars, "{n} star", "{n} stars").Replace("{n}", ModWords.Number(stars));   // lang: id (a slot)
}
