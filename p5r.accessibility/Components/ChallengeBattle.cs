using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// CHALLENGE BATTLES — the twins' "A special battle..." in the Velvet Room (RE_FINDINGS §51f, §85),
/// checked 2026-09-27 on Haru's slot 3 and 2026-10-20 on slot 6. Task <c>FCL_CMB_CLG_BTL_SEL_PROC</c> (update FUN_140E43B70):
///
///   work + 0x02 u16 state   10 = choosing the MODE, 16 = its pages
///   work + 0x08 short MODE (A / D; 7 modes) · + 0x0A short level TIER (Q / E)
///   work + 0x0C short PAGE  0 Reward, 1 Bonus, 2 Round (W / S)
///   work + 0x270 + mode*0x18: tier array ptr (0x16 a tier; + 2 short = the BATTLE id) · + 8 int tiers
///
/// The battle's data (rewards, bonuses, rounds, high score, rewards won) is <see cref="ChallengeData"/>'s. Mode names are artwork
/// (combine/challenge_mode.spd, read); each mode's description is message mode+1 of facility/msg_challenge_battle_select.bmd,
/// loaded into a message-window slot. Checked: Trial level 10 = Ember Ring 25,000 / Duke's Coat 15,000 (done) / Copper Lump
/// 10,000 (done), high score 15,667; bonuses "Within 20 actions +10,000, Wind Attack Score ×3, Ann Attack Score ×7".
/// The long pages are also rows on I J K L (Haru, 2026-10-20: "make IJKL cursor for them as well because they are long info
/// panels"): 1 the mode, level and high score · 2 the rewards · 3 the bonuses · 4 the rounds (<see cref="MenuPanel"/>).
/// </summary>
internal unsafe class ChallengeBattle
{
    private const string TaskName = "FCL_CMB_CLG_BTL_SEL_PROC";
    private const int StateModes = 10, StatePages = 16;

    private static readonly string[] Pages = { "Reward. You wish to know the achievement rewards?",
                                               "Bonus. You wish to confirm the Score Bonuses?",
                                               "Round. You wish to confirm your opponents?" };

    /// <summary>A mode's name and a page's title and question in the game's language, off its own art (COMBINE\CHALLENGE_MODE.SPD 103-109
    /// the modes, 43-45 the titles, 4 6 9 the questions; ScreenWords "challenge.*", RE §153).</summary>
    private static string Mode(int mode) => ScreenWords.Get($"challenge.mode.{mode}", ChallengeData.Modes[mode]);

    private static string Page(int page)
    {
        string english = Pages[page];
        int dot = english.IndexOf(". ", StringComparison.Ordinal);
        return $"{ScreenWords.Get($"challenge.page.{page}", english[..dot])}. {ScreenWords.Get($"challenge.question.{page}", english[(dot + 2)..])}";
    }

    private readonly Thread _thread;

    internal ChallengeBattle()
    {
        MenuPanel.Init();
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ChallengeBattle" };
        _thread.Start();
    }

    private void Poll()
    {
        nint spokenWork = 0;
        (int State, int Mode, int Tier, int Page) spoken = (-1, -1, -1, -1);
        bool panel = false;
        string panelKey = "";
        long panelAt = 0;

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                ushort state = 0;
                short mode = 0, tier = 0, page = 0;
                if (work == 0 || !TryReadRaw(work + 0x02, &state, 2) || !TryReadRaw(work + 0x08, &mode, 2)
                    || !TryReadRaw(work + 0x0A, &tier, 2) || !TryReadRaw(work + 0x0C, &page, 2))
                {
                    if (work == 0) { spokenWork = 0; spoken = (-1, -1, -1, -1); }
                    if (panel) { MenuPanel.Clear(this); panel = false; }
                    continue;
                }
                if (state != StateModes && state != StatePages || (uint)mode >= ChallengeData.Modes.Length)
                {
                    spoken.State = state;
                    if (panel) { MenuPanel.Clear(this); panel = false; }
                    continue;
                }
                LearnModes(work);
                var now = (State: (int)state, Mode: (int)mode, Tier: (int)tier, Page: (int)page);
                if (BattleId(work, mode, tier, out int tiers) is not (> 0 and var id))
                {
                    if (panel) { MenuPanel.Clear(this); panel = false; }
                    continue;
                }
                // the rows: at once for another tier, else twice a second (they read the message file)
                string key = $"challenge|{mode}|{tier}";
                long at = Environment.TickCount64;
                if (!panel || key != panelKey || at - panelAt >= 500)
                {
                    MenuPanel.Set(this, key, Rows(id, mode, tier, tiers));
                    panel = true;
                    panelKey = key;
                    panelAt = at;
                }
                if (work == spokenWork && now == spoken) continue;

                string line;
                if (state == StateModes)
                {
                    string level = ModWords.Fill("chal.for_level", "For {s1} {s2}, {s3}.", ("s1", ScreenWords.Level), ("s2", ChallengeData.Level(ChallengeData.Record(id))), ("s3", ModWords.Of(tier + 1, tiers))) + High(id);
                    if (work == spokenWork && spoken.State == StateModes && spoken.Mode == mode) line = level;
                    else
                    {
                        // the level and high score before the long description (Haru, 2026-10-20: the high score at the end went unnoticed)
                        line = $"{Mode(mode)}, {ModWords.Of(mode + 1, ChallengeData.Modes.Length)}. {level} {Description(mode)}";
                        if (work != spokenWork) line = KeyHelp.WithKeys(ModWords.Fill("chal.open", "Challenge Battle. Take your pick, Inmate! {s1}", ("s1", line)), "challenge", rows: true);
                    }
                }
                else
                {
                    if ((uint)page >= Pages.Length) continue;
                    string title = $"{ChallengeData.Title(id)}.{High(id)} ";
                    string body = page switch
                    {
                        0 => Sentences(ChallengeData.Rewards(id).Select(ChallengeData.Words)),
                        1 => Sentences(BonusItems(id)),
                        _ => Sentences(ChallengeData.Rounds(id)),
                    };
                    line = (spoken.State != StatePages || spoken.Page != page ? Page(page) + " " : "") + title + body;
                }
                spokenWork = work;
                spoken = now;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Challenge] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The I J K L rows of the chosen tier.</summary>
    private static List<Battle.PanelCursor.Row> Rows(int id, int mode, int tier, int tiers)
    {
        var head = new List<string> { Mode(mode), $"{ScreenWords.LevelCap} {ChallengeData.Level(ChallengeData.Record(id))}, {ModWords.Of(tier + 1, tiers)}" };
        if (Description(mode) is { Length: > 0 } d) head.Insert(1, d);
        if (ChallengeData.HighScore(id) is { } high) head.Add(ModWords.Fill("bat.ch.high", "High score {s1}", ("s1", high)));
        var rewards = ChallengeData.Rewards(id).Select(ChallengeData.Words).ToList();
        var bonuses = BonusItems(id);
        var rounds = ChallengeData.Rounds(id);
        return new()
        {
            new(Sentences(head), head),
            new(ModWords.Get("chal.rewards", "Rewards. ") + Sentences(rewards), rewards),
            new(ModWords.Get("chal.bonuses", "Bonuses. ") + Sentences(bonuses), bonuses),
            new(ModWords.Get("chal.rounds", "Rounds. ") + Sentences(rounds), rounds),
        };
    }

    /// <summary>"Within 20 actions, plus 10,000" then the score bonuses.</summary>
    private static List<string> BonusItems(int id)
    {
        var items = new List<string>();
        if (ChallengeData.ActionGoal(id) is { } goal) items.Add(ModWords.Fill("chal.within", "Within {s1} actions, plus {s2}", ("s1", goal.Actions), ("s2", goal.Bonus)));
        items.AddRange(ChallengeData.Bonuses(id));
        return items;
    }

    private static string High(int id) => ChallengeData.HighScore(id) is { } high and > 0 ? " " + ModWords.Fill("bat.ch.high", "High score {s1}", ("s1", high)) + "." : "";

    private static string Sentences(IEnumerable<string> items)
    {
        var list = items.Where(i => i.Length > 0).ToList();
        return list.Count > 0 ? string.Join(". ", list.Select(i => i.TrimEnd('.'))) + "." : "";
    }

    /// <summary>The selected tier's battle id and the mode's tier count, or 0.</summary>
    private static int BattleId(nint work, int mode, int tier, out int tiers)
    {
        tiers = 0;
        nint tierArray = 0;
        int count = 0;
        short id = 0;
        if (!TryReadRaw(work + 0x270 + (nint)mode * 0x18, &tierArray, 8) || tierArray < 0x10000) return 0;
        if (!TryReadRaw(work + 0x278 + (nint)mode * 0x18, &count, 4) || count is <= 0 or > 20 || (uint)tier >= (uint)count) return 0;
        if (!TryReadRaw(tierArray + (nint)tier * 0x16 + 2, &id, 2) || id is <= 0 or > 200) return 0;
        tiers = count;
        return id;
    }

    /// <summary>Every mode's battle ids, so the battle and its result can name the mode (the menu's task is gone by then).</summary>
    private static void LearnModes(nint work)
    {
        if (ChallengeData.ModeOf.Count > 0) return;
        for (int m = 0; m < ChallengeData.Modes.Length; m++)
            for (int t = 0; t < 20; t++)
                if (BattleId(work, m, t, out int tiers) is > 0 and var id) ChallengeData.ModeOf[id] = m;
                else if (t >= tiers) break;
    }

    // The mode descriptions: message mode+1 of the challenge file, in whichever message-window slot
    // holds it (slot 37 when measured) — found by the name of message 1.
    private static int _slot = -1;

    private static string Description(int mode)
    {
        _slot = VelvetData.FindMessageSlot("msg_cbs_mode_help_001", 1, _slot);
        return _slot >= 0 && MessagePanel.ReadMessage(_slot, mode + 1) is { } text ? text : "";
    }
}
