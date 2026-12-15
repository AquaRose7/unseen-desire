using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// A Challenge Battle's RESULT page (Haru, 2026-10-20: "the reward menu there when finishing" — it was silent): the battle's phase
/// turns <c>ChallengeEnd@phase</c> (BattleState.ChallengeEnded) and the page draws the mode and level, the high score, the score
/// and the rewards with their DONE stamps. Said once as it opens — "Trial level 10 result. Score 3,515. High score 15,667.
/// Rewards. Ember Ring, required score 25,000. Duke's Coat, required score 15,000, done. …" — and on I J K L (BattlePanels).
/// When the fight begins it notes the high score and the rewards already won (BattleText.ChallengeBegan), so the page can say
/// "New high score" and a reward "won" by this run.
/// </summary>
internal sealed class ChallengeResult
{
    private readonly Thread _thread;

    internal ChallengeResult()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.ChallengeResult" };
        _thread.Start();
    }

    private void Poll()
    {
        nint spokenFor = 0;                                         // the battle whose result was said
        long endedAt = 0;                                           // when its ChallengeEnd phase was first seen
        while (true)
        {
            Thread.Sleep(60);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                if (package == 0 || !BattleState.IsChallenge) { BattleText.ChallengeBegan = null; spokenFor = 0; continue; }
                int id = ChallengeData.Current;
                if (BattleText.ChallengeBegan is null && id > 0 && BattleState.Fighting(package))
                    BattleText.ChallengeBegan = new(id, ChallengeData.HighScore(id) ?? 0,
                        ChallengeData.Rewards(id).Where(r => r.Won).Select(r => r.Index).ToHashSet());
                if (spokenFor == package || !BattleState.ChallengeEnded(package)) { endedAt = 0; continue; }
                // The phase turns at the killing blow, before the feed has worded it (the result was said before "… took 57
                // damage. Defeated.", 2026-10-20): wait for the feed (4 s at most), then queue behind its line.
                long now = Environment.TickCount64;
                if (endedAt == 0) endedAt = now;
                // (≥ 1.2 s: the killing blow's number can be drawn a moment after the phase turns, before the feed knows of it)
                if (now - endedAt < 1200 || BattleText.ActionInFlight && now - endedAt < 4000) continue;
                if (BattleText.ChallengeResultRows() is not { Count: > 0 } rows) continue;
                spokenFor = package;
                Speech.SayAsync(string.Join(" ", rows.Select(r => r.Text)), interrupt: !Speech.FeedProtected);
            }
            catch (Exception ex)
            {
                LogError($"[ChallengeResult] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
