using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle's START and the enemies you face (RE_FINDINGS §55i): "Ambush! Gallows-Flower, Gallows-Flower." when the party
/// struck first — Package + 0x28C = 2 (Haru's ambush of a Palace Shadow, 2026-09-27; every Trial Challenge battle had 0) —
/// "Danger! Pixie, Pixie, Pixie." when a Shadow caught the party (1), a Challenge Battle's "Round 1. …", else "Battle. Mocking
/// Snowman, …". Said when the game SHOWS
/// it (Haru: the line came "before its time"): the units arrive ~2 s into the Load phase, the game's "AMBUSH!" word ~2.5 s
/// after them, the fight (Fight@phase) ~3 s later — the line waits for every new enemy to APPEAR (datUnit + 0 bit 0x00800000
/// clears; the word has no GUI element: it is an effect), or the fight. Enemies that join later (a Challenge's next wave, reinforcements):
/// "New enemies: Corpse Bird, …" in ONE line once they stop arriving — a defeated enemy's slot is used again by the next
/// wave, so an enemy leaves the known set when it is gone. Other + 0x28C values are logged, and the line says "Battle.".
/// </summary>
internal unsafe class BattleStart
{
    /// <summary>Counts the battles: one more each time a battle begins (a new battle package after none) - "once per battle"
    /// (<see cref="Describe.SkillLooks"/>) keys on it.</summary>
    internal static int Serial;

    private const uint NotShownYet = 0x00800000;                // datUnit + 0: set until the enemy appears on screen
    private readonly Thread _thread;

    internal BattleStart()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleStart" };
        _thread.Start();
    }

    private void Poll()
    {
        nint battle = 0;
        bool announced = false;
        string candidate = "";
        int stable = 0;
        var known = new HashSet<nint>();
        var props = new HashSet<nint>();                     // seen standing without the combatant bit (a boss fight's props)
        var joining = new List<BattleState.Unit>();          // later arrivals, said together
        long joinedAt = 0;
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package == 0) { battle = 0; continue; }
                if (package != battle)
                {
                    battle = package; announced = false; known.Clear(); props.Clear(); joining.Clear(); candidate = ""; stable = 0;
                    Interlocked.Increment(ref Serial);
                }

                // Only COMBATANTS are enemies (BattleState.Unit.IsCombatant): Kamoshida's fight began "Battle. Trophy of Obsession,
                // Suguru Asmodeus Kamoshida." and then "New enemies: Cognitive Yuuki Mishima, Cognitive Shiho Suzui." — two
                // props no one could target (Haru: "I didn't see it"). A prop the game later makes a target is "Now a target".
                var standing = BattleState.Units(package, enemies: true).Where(e => !e.IsDead).ToList();
                foreach (var e in standing) if (!e.IsCombatant) props.Add(e.Participate);
                // a prop that falls leaves the set: a later wave in its slot is "New enemies", not "Now a target" (review)
                props.RemoveWhere(p => !standing.Any(e => e.Participate == p));
                var enemies = standing.Where(e => e.IsCombatant).ToList();
                // A defeated enemy's slot is used again by the next wave (a Challenge's second wave was "New enemies: Night-Walking
                // Warrior." — the one of four in a fresh slot; then the Corpse Bird went unsaid in the slot of the enemy killed
                // last, taken while the list read no living enemy): an enemy leaves `known` once it is DEAD or gone.
                known.RemoveWhere(p => !enemies.Any(e => e.Participate == p));
                string key = string.Join("|", enemies.Select(e => e.Participate));
                stable = key == candidate ? stable + 1 : 0;
                candidate = key;
                if (enemies.Count == 0 || stable < 2) continue;                // ~100 ms with the same list

                var fresh = enemies.Where(e => !known.Contains(e.Participate)).ToList();
                if (announced)
                {
                    // Later arrivals come one at a time (a Challenge's second wave: four joins ~0.3 s apart were four lines):
                    // one line once nobody has joined for 0.8 s and each has appeared (≤ 3 s).
                    foreach (var e in fresh) { known.Add(e.Participate); joining.Add(e); joinedAt = Environment.TickCount64; }
                    joining.RemoveAll(j => !enemies.Any(e => e.Participate == j.Participate));
                    long quiet = Environment.TickCount64 - joinedAt;
                    var waiting = joining.Select(j => enemies.First(e => e.Participate == j.Participate)).ToList();
                    // only those that have APPEARED: Sae's fight said "New enemies: Sae Leviathan Niijima." at its start — a unit
                    // that carried the combatant bit for a moment and was never shown (+ 0 0x10A00001, test of 2026-10-20)
                    var now = waiting.Where(e => (e.Flags & NotShownYet) == 0).ToList();
                    if (now.Count == 0 || quiet < 800 || (quiet < 3000 && waiting.Count > now.Count)) continue;
                    // a Challenge Battle's next wave is its next ROUND (the HUD's "Round 1 of 2" row; the challenge block's round)
                    string round = BattleState.IsChallenge && ChallengeData.Round is { } r && r > 1 ? ModWords.Fill("bat.start.round", "Round {s1}. ", ("s1", r)) : "";
                    var targets = now.Where(e => props.Contains(e.Participate)).ToList();
                    var newcomers = now.Where(e => !props.Contains(e.Participate)).ToList();
                    var lines = new List<string>();
                    if (newcomers.Count > 0) lines.Add(round + ModWords.Fill("bat.start.new_enemies", "New enemies: {s1}.", ("s1", string.Join(", ", newcomers.Select(e => BattleState.Name(e) ?? ModWords.Get("bat.unknown_name", "Unknown"))))));
                    if (targets.Count > 0)
                    {
                        string list = string.Join(", ", targets.Select(e => BattleState.Name(e) ?? ModWords.Get("bat.unknown_name", "Unknown")));
                        lines.Add(targets.Count == 1 ? ModWords.Fill("bat.start.now_target", "Now a target: {s1}.", ("s1", list)) : ModWords.Fill("bat.start.now_targets", "Now targets: {s1}.", ("s1", list)));
                    }
                    Speech.SayAsync(string.Join(" ", lines), interrupt: !Speech.FeedProtected);
                    joining.RemoveAll(j => now.Any(e => e.Participate == j.Participate));   // one still hidden waits to appear
                    continue;
                }
                if (fresh.Count == 0) continue;
                foreach (var e in fresh) known.Add(e.Participate);
                string names = string.Join(", ", fresh.Select(e => BattleState.Name(e) ?? ModWords.Get("bat.unknown_name", "Unknown")));
                uint advantage = 0;
                TryReadRaw(package + 0x28C, &advantage, 4);
                // When they APPEAR (Haru: first "read before their time", then "a little late" at the fight): each enemy's
                // datUnit + 0 bit 0x00800000 clears as it materialises — with the "AMBUSH!" word, ~2 s before the Load
                // phase ends, in every battle recorded (normal, ambush, Trial). The fight beginning is the fallback.
                bool appeared = fresh.All(e => (e.Flags & NotShownYet) == 0);
                if (!appeared && !BattleState.Fighting(package)) { foreach (var e in fresh) known.Remove(e.Participate); continue; }
                announced = true;
                if (advantage > 2) Log($"[BattleStart] advantage {advantage} — not worded yet");
                // The game's own words: 2 "AMBUSH!" (the party struck first), 1 "DANGER!" (a Shadow caught the party —
                // Haru let three Pixies ambush them, 2026-09-27). Held as a feed line: the first turn line waits for it.
                // A Challenge Battle shows "ROUND 1" in ransom-note letters as its enemies appear (burst frames, 2026-10-20; Haru:
                // "a text like the ambush and dangerous text") — and "ROUND 2" in the Series phase before the next wave (above).
                // (always round 1 here: the challenge block's round still holds the last run's 2 for a few seconds — review)
                string word = BattleState.IsChallenge ? ModWords.Get("bat.start.round1", "Round 1.")
                    // the banners' own words (the 3D letters inside BATTLE\GUI\BES_UI_P_ADVANTAGE.EPL / BES_UI_PINCH.EPL; RE §153)
                    : advantage switch { 2 => ScreenWords.Get("battle.ambush", "Ambush!"), 1 => ScreenWords.Get("battle.danger", "Danger!"), _ => ModWords.Get("bat.start.battle", "Battle.") };
                Speech.SayFeedAsync($"{word} {names}.");
            }
            catch (Exception ex)
            {
                LogError($"[BattleStart] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
