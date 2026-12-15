using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// A PERSONA'S LEVEL-UP after a battle — the Persona status page the results open for each level the equipped Persona gains
/// (task <c>shdPersonaLvUpSeq</c> beside <c>shdPersonaStatusDraw</c>; the battle test of 2026-10-20: Koppa Tengu 11 → 12 after
/// Madarame — the mod said nothing). Said when the page shows: "Koppa Tengu, level 12. Strength 9, up 2. Endurance 9, up 1. New
/// skill: Growth 1. Next level in 92 EXP." From the page (<see cref="PersonaStatusPage"/>: the Persona + 0x40, its level, the
/// five stats + 0x4A, next EXP + 0xAC, the skills + 0x132) and:
///   status page + 0x63: the five stats' RISES, one byte each (2 0 1 0 0 as St 7 → 9, En 8 → 9 were drawn yellow; Ryuji's
///   Captain Kidd 2 2 3 2 3, all five yellow); + 0x40 the owner (1 Joker, 2 Ryuji);
///   shdPersonaLvUpSeq work + 0x38 → the LEVEL-UP RECORD, filled before the page opens: + 0x00 levels gained, + 0x02 the skills
///   learned, up to 32 u16 ending at 0, + 0x84 the five rises (Morgana's Zorro 12 → 13: 1, 205 Lucky Punch, 0 1 0 1 1). The
///   sequence's own + 0x0E holds only the skill being learned NOW, written at its step 6 after the stats count up (FUN_1415BFBA0):
///   read as the page opened it was still 0 and the skill went unsaid (Haru, 2026-10-25).
/// The page's I J K L rows come from <see cref="StatusPagePanel"/> (it also opens on this page inside the battle).
/// </summary>
internal sealed unsafe class PersonaLevelUp
{
    private static string[] StatNames => ScreenWords.StatNames;
    private readonly Thread _thread;

    internal PersonaLevelUp()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PersonaLevelUp" };
        _thread.Start();
    }

    /// <summary>The level-up sequence's work while it runs, else 0.</summary>
    internal static nint Sequence => TaskRegistry.WorkOf(TaskRegistry.FindNode("shdPersonaLvUpSeq"));

    private void Poll()
    {
        string said = "";
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                nint seq = Sequence;
                WatchStock(seq != 0);
                nint status = seq != 0 ? PersonaStatusPage.Work : 0;
                if (status == 0 || PersonaStatusPage.ShownFlags(status) is null || PersonaStatusPage.Fields(status) is not { } f)
                {
                    if (seq == 0) said = "";
                    continue;
                }
                string key = $"{f.Id}|{f.Level}";
                if (key == said) continue;
                said = key;
                _pageSaid.Add(key);
                Speech.SayAsync(Line(seq, status, f.Id, f.Level, f.Stats, f.NextExp));
            }
            catch (Exception ex)
            {
                LogError($"[PersonaLevelUp] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    // ── a level-up with NO new skill (Haru, 2026-10-28: "joker's persona when it level up the mod don't read it if it didn't get
    // a new skill") — the battle's results apply it WITHOUT a page: FUN_140B16D40 (lvup_battle_callers_1029.out) walks Joker's
    // stock with its level-up records, and a record whose learned-skill list (+ 0x02) is empty only adds its levels to the stock
    // entry (+ 4) and its five rises to the stats (+ 0x1C); only a record with a skill opens shdPersonaLvUpSeq (the page, above).
    // So Joker's stock is noted as a battle begins and watched until it is over: a level that rises is held a moment
    // (<see cref="SettleMs"/>, longer while a level-up sequence runs) and said from the stock entry unless the page said it — the
    // stock can rise a few frames before the sequence task exists, and the page would then have been doubled by a short line
    // (review, 2026-10-29).
    private const int JokerStock = 14;                     // slots 0 – 13: slot 14 on is Ryuji's record (0x2A0 = 14 × 0x30)
    private const long SettleMs = 800;
    private readonly Dictionary<int, PersonaData.Entry> _stock = new();
    private readonly Dictionary<int, (PersonaData.Entry Was, PersonaData.Entry Now, long At)> _rises = new();
    private readonly HashSet<string> _pageSaid = new();   // the page said these (id|level): never again from the stock
    private long _watchUntil;

    private void WatchStock(bool sequence)
    {
        long now = Environment.TickCount64;
        if (BattleState.InBattle) _watchUntil = now + 8000;   // the results run on a moment after the battle's own state
        if (_rises.Count > 0) _watchUntil = Math.Max(_watchUntil, now + SettleMs);   // a held rise is never dropped unsaid
        if (now > _watchUntil) { _stock.Clear(); _pageSaid.Clear(); _rises.Clear(); return; }
        for (int slot = 0; slot < JokerStock; slot++)
        {
            if (PersonaData.Get(slot) is not { } e) { _stock.Remove(slot); _rises.Remove(slot); continue; }
            if (_stock.TryGetValue(slot, out var was) && was.Id == e.Id && e.Level > was.Level)
                _rises[slot] = _rises.TryGetValue(slot, out var held) && held.Now.Id == e.Id ? (held.Was, e, now) : (was, e, now);
            _stock[slot] = e;
        }
        if (sequence) return;   // the page may still claim them
        foreach (var (slot, r) in _rises.Where(kv => now - kv.Value.At >= SettleMs).ToList())
        {
            _rises.Remove(slot);
            if (Enumerable.Range(r.Was.Level + 1, r.Now.Level - r.Was.Level).Any(level => _pageSaid.Contains($"{r.Now.Id}|{level}"))) continue;
            string line = SilentLine(r.Was, r.Now);
            Speech.SayEventAsync(line);
            Log($"[PersonaLevelUp] no new skill: {line}");
        }
    }

    /// <summary>"Arsene, level 5. Magic 6, up 1. Agility 5, up 1." — as the page's line, from the stock entry before and after.</summary>
    private static string SilentLine(PersonaData.Entry was, PersonaData.Entry now)
    {
        var parts = new List<string> { $"{now.Name}, {ScreenWords.Level} {now.Level}" };
        for (int i = 0; i < 5; i++)
            if (now.Stats[i] - was.Stats[i] is > 0 and < 20 and var up) parts.Add(ModWords.Fill("ps.stat_rise", "{s1} {s2}, up {s3}", ("s1", StatNames[i]), ("s2", now.Stats[i]), ("s3", up)));
        return string.Join(". ", parts) + ".";
    }

    private static string Line(nint seq, nint status, int id, int level, int[] stats, uint next)
    {
        // + 0x40 the OWNER (1 Joker, 2 Ryuji's Captain Kidd — the page draws the owner's name above a teammate's Persona)
        ushort owner = 0;
        TryReadRaw(status + 0x40, &owner, 2);
        string persona = ItemText.Name(ItemText.SectionPersona, id) ?? "Persona";
        if (owner is >= 2 and <= 12 && Party.Name(owner) is { } who) persona = ModWords.Fill("ps.whose", "{s1}'s {s2}", ("s1", who), ("s2", persona));
        var parts = new List<string> { $"{persona}, {ScreenWords.Level} {level}" };
        byte* rise = stackalloc byte[5];
        if (TryReadRaw(status + 0x63, rise, 5))
            for (int i = 0; i < 5; i++)
                if (rise[i] is > 0 and < 20) parts.Add(ModWords.Fill("ps.stat_rise", "{s1} {s2}, up {s3}", ("s1", StatNames[i]), ("s2", stats[i]), ("s3", rise[i])));
        var learned = Learned(seq);
        if (learned.Count == 1) parts.Add(ModWords.Fill("ps.new_skill", "New skill: {s1}", ("s1", learned[0])));
        else if (learned.Count > 1) parts.Add(ModWords.Fill("ps.new_skills", "New skills: {s1}", ("s1", string.Join(", ", learned.Take(learned.Count - 1)) + ModWords.Get("nav.fn.and", " and ") + learned[^1])));
        if (next > 0) parts.Add($"{ScreenWords.NextLevel} {ModWords.Number(next)} {ScreenWords.Exp}");
        return string.Join(". ", parts) + ".";
    }

    /// <summary>The skills this level-up teaches, by name, from the record at sequence + 0x38 (+ 0x02, u16 each, ending at 0).</summary>
    private static List<string> Learned(nint seq)
    {
        var names = new List<string>();
        nint record = 0;
        ushort* ids = stackalloc ushort[32];
        if (!TryReadRaw(seq + 0x38, &record, 8) || record < 0x10000 || !TryReadRaw(record + 2, ids, 64)) return names;
        for (int i = 0; i < 32 && ids[i] != 0; i++)
            if (ids[i] < 1000 && ItemText.Name(ItemText.SectionSkill, ids[i]) is { } skill) names.Add(skill);
        return names;
    }
}
