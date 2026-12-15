using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The twins' CHALLENGE BATTLES as the game keeps them (RE_FINDINGS §51f, §85) — shared by the select menu
/// (<see cref="Components.ChallengeBattle"/>), the battle's own HUD row and points, and the result page.
///   battle record = *(0x1428DF2A0) + id × 0xA4: + 0x0C "win within N actions", + 0x10 its bonus, + 0x14 score bonuses of 0xC
///     {type, param, float}, + 0x50 u32 encounter per round (0-ended), + 0x78 level, + 0x80 three rewards of 0xC {u32 score, …,
///     u16 item @ + 8}.  ids: Trial 1–5, Chain 6, Technical 7, Survival 8, Trickster 9, Full Moon 10–11, Foggy Day 12–13.
///   per battle id at 0x142869AF4 + id × 8: u32 HIGH SCORE, then a u32 whose high half has bit i set for each reward i WON
///     (Trial level 10: 15,667, 0x00060003 — Duke's Coat and Copper Lump drawn DONE).
///   the challenge being played: a block at 0x142855D10 — + 0x4 the ROUND (1, then 2 with the second wave), + 0x8 the battle id,
///     + 0x10 the SCORE, live as each hit lands and final on the result page (the HUD element guiChallenge@btl, vtable
///     0x14198B938, keeps the same at + 0x3C0 and counts its drawn number + 0x3B8 up to it — FUN_140AABAD0).
///   btl::Package + 0x2BC = the party's ACTIONS so far ("Win in 16 action(s)" at 4 of 20; a 1 More is no new action). The result
///     page = the battle's phase ChallengeEnd@phase (Package + 0x60, vtable 0x141987540) — the battle task is still up.
///   Measured 2026-10-20 (Claude, two Trial level 10 runs on Haru's slot 6).
/// </summary>
internal static unsafe class ChallengeData
{
    private static readonly nint BattleTable = unchecked((nint)0x1428DF2A0L);
    private static readonly nint EncounterTable = unchecked((nint)0x1428DF290L);
    private static readonly nint Records = unchecked((nint)0x142869AF4L);
    private static readonly nint CurrentId = unchecked((nint)0x142855D18L);
    private static readonly nint RoundAt = unchecked((nint)0x142855D14L);
    private static readonly nint ScoreAt = unchecked((nint)0x142855D20L);

    internal static readonly string[] Modes = { "Trial", "Chain", "Technical", "Survival", "Trickster", "Full Moon", "Foggy Day" };
    private static readonly string[] Elements =
        { "Physical", "Gun", "Fire", "Ice", "Electricity", "Wind", "Psychokinesis", "Nuclear", "Bless", "Curse", "Almighty" };

    /// <summary>The mode each battle id belongs to, learned from the select menu's tier arrays (the menu's task is gone in battle).</summary>
    internal static readonly System.Collections.Concurrent.ConcurrentDictionary<int, int> ModeOf = new();

    /// <summary>The battle record's address, or 0.</summary>
    internal static nint Record(int id)
    {
        nint table = 0;
        return id is > 0 and <= 200 && TryReadRaw(BattleTable, &table, 8) && table >= 0x10000 ? table + (nint)id * 0xA4 : 0;
    }

    /// <summary>The battle being played (or last chosen), 0 when unreadable.</summary>
    internal static int Current
    {
        get { int id = 0; return TryReadRaw(CurrentId, &id, 4) && id is > 0 and <= 200 ? id : 0; }
    }

    /// <summary>The SCORE of the challenge being played — live as each hit lands (163, 308, 356 … watched 2026-10-20), its final
    /// score on the result page. Only meaningful in a Challenge Battle (it keeps the last one's afterwards).</summary>
    internal static uint? Score
    {
        get { uint s = 0; return TryReadRaw(ScoreAt, &s, 4) && s < 100_000_000 ? s : null; }
    }

    /// <summary>The ROUND being fought, 1-based (1 → 2 as the second wave came), or null.</summary>
    internal static int? Round
    {
        get { int r = 0; return TryReadRaw(RoundAt, &r, 4) && r is > 0 and < 20 ? r : null; }
    }

    /// <summary>"Trial level 10" — the mode when the menu was seen, else "Challenge".</summary>
    internal static string Title(int id) =>
        $"{(ModeOf.TryGetValue(id, out int m) && (uint)m < Modes.Length ? Components.ScreenWords.Get($"challenge.mode.{m}", Modes[m]) : Components.ModWords.Get("challenge.unknown", "Challenge"))} {Components.ScreenWords.Level} {Level(Record(id))}";

    internal static int Level(nint record)
    {
        int level = 0;
        return record != 0 && TryReadRaw(record + 0x78, &level, 4) && level is > 0 and < 100 ? level : 0;
    }

    internal static uint? HighScore(int id)
    {
        uint s = 0;
        return id is > 0 and < 64 && TryReadRaw(Records + (nint)id * 8, &s, 4) && s < 100_000_000 ? s : null;
    }

    /// <summary>Reward <paramref name="index"/> (0–2) already won — drawn DONE on the Reward page and the result.</summary>
    internal static bool Won(int id, int index)
    {
        uint w = 0;
        return id is > 0 and < 64 && TryReadRaw(Records + (nint)id * 8 + 4, &w, 4) && ((w >> 16) & (1u << index)) != 0;
    }

    internal readonly record struct Reward(int Index, string Item, uint Score, bool Won);

    internal static List<Reward> Rewards(int id)
    {
        var list = new List<Reward>();
        nint b = Record(id);
        for (int i = 0; b != 0 && i < 3; i++)
        {
            uint score = 0;
            ushort item = 0;
            if (!TryReadRaw(b + 0x80 + i * 0xC, &score, 4) || !TryReadRaw(b + 0x88 + i * 0xC, &item, 2) || item == 0) continue;
            list.Add(new(i, ItemText.ItemName(item) ?? Components.ModWords.Fill("bat.pan.item", "item {s1}", ("s1", item.ToString("X4"))), score, Won(id, i)));
        }
        return list;
    }

    /// <summary>"Ember Ring, required score 25,000" (+ ", done").</summary>
    internal static string Words(Reward r) => Components.ModWords.Fill("chal.reward", "{s1}, required score {s2}", ("s1", r.Item), ("s2", r.Score)) + (r.Won ? Components.ModWords.Get("chal.done", ", done") : "");

    /// <summary>(actions, bonus) of "win within N actions", or null.</summary>
    internal static (int Actions, uint Bonus)? ActionGoal(int id)
    {
        nint b = Record(id);
        uint actions = 0, bonus = 0;
        return b != 0 && TryReadRaw(b + 0x0C, &actions, 4) && TryReadRaw(b + 0x10, &bonus, 4) && actions is > 0 and < 1000
            ? ((int)actions, bonus) : null;
    }

    /// <summary>The score bonuses as the game words them: "Wind Attack Score, times 3".</summary>
    internal static List<string> Bonuses(int id)
    {
        var parts = new List<string>();
        nint b = Record(id);
        for (int i = 0; b != 0 && i < 6; i++)
        {
            int type = 0, param = 0;
            float times = 0;
            nint e = b + 0x14 + i * 0xC;
            if (!TryReadRaw(e, &type, 4) || type == 0 || !TryReadRaw(e + 4, &param, 4) || !TryReadRaw(e + 8, &times, 4)) break;
            string element = (uint)param < Elements.Length ? Elements[param] : $"element {param}";
            string member = Party.Name(param) ?? $"member {param}";
            string? what = type switch
            {
                1 => Components.ModWords.Fill("chal.attack_score", "{s1} Attack Score", ("s1", element)),
                2 => Components.ModWords.Fill("chal.takedown_score", "{s1} Takedown Score", ("s1", element)),
                3 => Components.ModWords.Get("chal.tech_attack", "Tech. Attack Score"),
                4 => Components.ModWords.Get("chal.tech_takedown", "Tech. Takedown Score"),
                5 => Components.ModWords.Fill("chal.attack_score", "{s1} Attack Score", ("s1", member)),
                6 => Components.ModWords.Fill("chal.takedown_score", "{s1} Takedown Score", ("s1", member)),
                8 => Components.ModWords.Get("chal.attack_baton", "Attack after Baton Pass"),
                9 => Components.ModWords.Get("chal.defeat_baton", "Defeat after Baton Pass"),
                _ => null,
            };
            if (what is null) { Log($"[Challenge] battle {id}: unknown bonus type {type}, param {param}, x{times}"); continue; }
            parts.Add(Components.ModWords.Fill("chal.times", "{s1}, times {s2}", ("s1", what), ("s2", Components.ModWords.Decimal(times, "0.#"))));
        }
        return parts;
    }

    /// <summary>"Round 1: Mocking Snowman, Leafy Old Man …" per round (the Shadows' own names, NAME.TBL section 3).</summary>
    internal static List<string> Rounds(int id)
    {
        var rounds = new List<string>();
        nint b = Record(id), table = 0;
        if (b == 0 || !TryReadRaw(EncounterTable, &table, 8) || table < 0x10000) return rounds;
        ushort* units = stackalloc ushort[5];
        for (int r = 0; r < 8; r++)
        {
            uint encounter = 0;
            if (!TryReadRaw(b + 0x50 + r * 4, &encounter, 4) || encounter is 0 or > 1000) break;
            if (!TryReadRaw(table + (nint)encounter * 0x2C + 8, units, 10)) break;
            var names = new List<string>();
            for (int k = 0; k < 5; k++)
                if (units[k] != 0 && ItemText.Name(3, units[k]) is { } n) names.Add(n);
            rounds.Add(Components.ModWords.Fill("chal.round_names", "Round {s1}: {s2}", ("s1", r + 1), ("s2", string.Join(", ", names))));
        }
        return rounds;
    }

    /// <summary>The party's actions so far (btl::Package + 0x2BC), or null.</summary>
    internal static int? ActionsUsed(nint package)
    {
        int n = 0;
        return package != 0 && TryReadRaw(package + 0x2BC, &n, 4) && n is >= 0 and < 10_000 ? n : null;
    }

    /// <summary>The next reward not yet won above <paramref name="score"/> — what the HUD's "REWARD" shows — or null.</summary>
    internal static Reward? NextReward(int id, uint score) =>
        Rewards(id).Where(r => !r.Won && r.Score > score).OrderBy(r => r.Score).Cast<Reward?>().FirstOrDefault();
}
