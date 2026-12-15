using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// WHAT A TUTORIAL BATTLE WAITS FOR (Haru, 2026-12-06: "a sighted player sees the button that he should press, but a blind knows nothing";
/// "reading what you should press at first then every 3 seconds"; only Showtime, Changing Personas, Gun Attacks and Bullet Hail). In those
/// four battles the game refuses every command but the one it teaches - in its own code, FUN_140A8BD50's checks on the encounter (Package
/// + 0x278) and on Package + 0x7CC, the battle's tutorial step (0 until the lesson is done; live 2026-12-06, F9 battles 644 / 649 / 765 / 834):
///   Gun Attacks (0x284), Bullet Hail (0x289): while the step is 0, the gun - "Use your gun: W.", then in the aim "Fire: Space."
///   Changing Personas (0x2FD): while it is 0, Joker opens Persona, changes it (Q / E, then the page's Persona Change) and uses a skill -
///     the change is known by his Persona slot changing (BattleState.PersonaSlot).
///   Showtime (0x342): its offer (step 28) leaves only Z on the command screen; Z starts it at once.
/// The line comes once when the game starts waiting (never over a dialogue or a tutorial window), then every 3 s of quiet while it still
/// waits, queued behind other speech - always (Haru, 2026-12-06: "keep it on and no need for turning it off"); it stops as the step moves on.
/// </summary>
internal sealed class TutorialPrompts
{
    private const int Gun = 61, Skill = 68, PageLeft = 16, PageRight = 17, Showtime = 75;
    private const int GunLesson = 0x284, BulletHail = 0x289, PersonaLesson = 0x2FD, ShowtimeLesson = 0x342;
    private const int PollMs = 200, RepeatMs = 3000, SettleMs = 700, GoneMs = 1000;   // a battle missed for 1 s is gone (review 26: one missed poll reset it)   // a new screen's own line first (live: the prompt came before it)

    internal TutorialPrompts() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.TutorialPrompts" }.Start();

    private void Run()
    {
        string? said = null, pending = null;
        long saidAt = 0, pendingAt = 0, missedSince = 0;
        int encounter = 0, startPersona = -1;
        nint offeredTo = 0;   // the member the Showtime was offered to (review 26: an offer must not outlive its turn)
        while (true)
        {
            Thread.Sleep(PollMs);
            try
            {
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                int enc = BattleState.EncounterOf(package);
                long now = Environment.TickCount64;
                if (enc is not (GunLesson or BulletHail or PersonaLesson or ShowtimeLesson))
                {
                    // another battle at once; no battle read only after a second of misses (a lesson's state must survive one missed poll)
                    if (enc != 0 || missedSince == 0) missedSince = now;
                    if (enc != 0 || now - missedSince >= GoneMs) (said, encounter, startPersona, offeredTo) = (null, 0, -1, 0);
                    continue;
                }
                missedSince = 0;
                if (enc != encounter) (said, encounter, startPersona, offeredTo) = (null, enc, -1, 0);
                nint gui = BattleState.Gui(package);
                int step = BattleState.TutorialStep(package), phase = BattleState.CommandPhase(gui).Phase;
                var actor = BattleState.Actor(gui);
                if (enc == ShowtimeLesson)
                {
                    if (phase == BattleState.PhaseShowtimeOffer && actor is { } offeredActor) offeredTo = offeredActor.Participate;
                    else if (phase == -1 || actor is { } other && other.Participate != offeredTo) offeredTo = 0;   // it plays, or another turn
                }
                bool offered = offeredTo != 0;
                if (enc == PersonaLesson && actor is { IsEnemy: false, Id: 1 } joker && startPersona < 0
                    && BattleState.PersonaSlot(joker) is { } slot) startPersona = slot.PersonaId;
                string? prompt = Prompt(enc, step, phase, actor, startPersona, offered);
                if (prompt == null) { said = pending = null; continue; }
                if (DialogueReader.DialogueOnScreen)
                {
                    if (prompt != said) pending = null;   // the settle starts again once the window or line is gone (review 26)
                    continue;   // a tutorial window or a line first; the prompt after it
                }
                if (prompt != said && prompt != pending) (pending, pendingAt) = (prompt, now);
                if (prompt != said)
                {
                    if (now - pendingAt < SettleMs) continue;   // the screen's own line first, then this behind it
                    Speech.SayAsync(prompt, interrupt: false);
                    (said, saidAt) = (prompt, now);
                }
                else if (now - saidAt >= RepeatMs && now - Speech.LastOutputAt >= RepeatMs)
                {
                    Speech.SayAsync(prompt, interrupt: false);
                    saidAt = now;
                }
            }
            catch (Exception ex)
            {
                LogError($"[TutorialPrompts] {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string Key(int action, string fallback) => KeyBindings.Keys(action) ?? fallback;
    private static string Confirm => Key(KeyBindings.Confirm, "Confirm");

    /// <summary>What the game waits for now, or null when it waits for nothing in particular.</summary>
    private static string? Prompt(int enc, int step, int phase, BattleState.Unit? actor, int startPersona, bool offered)
    {
        bool command = BattleState.IsCommandScreen(phase);
        switch (enc)
        {
            case GunLesson or BulletHail when step == 0:
                if (command) return ModWords.Fill("bat.tut.gun", "Use your gun: {s1}.", ("s1", Key(Gun, "Aim Gun")));
                return phase == BattleState.PhaseGunAim ? ModWords.Fill("bat.tut.fire", "Fire: {s1}.", ("s1", Confirm)) : null;
            case PersonaLesson when step == 0 && actor is { IsEnemy: false, Id: 1 } joker:
                bool changed = startPersona >= 0 && BattleState.PersonaSlot(joker) is { } slot && slot.PersonaId != startPersona;
                if (command) return changed ? ModWords.Fill("bat.tut.use_skill", "Use a skill: {s1}.", ("s1", Key(Skill, "Skill"))) : ModWords.Fill("bat.tut.open_persona", "Open Persona: {s1}.", ("s1", Key(Skill, "Skill")));
                if (phase == BattleState.PhaseSkillList)
                    return changed ? ModWords.Fill("bat.tut.choose_skill", "Choose a skill, then {s1}.", ("s1", Confirm))
                                   : ModWords.Fill("bat.tut.change_persona", "Change Persona: {s1} or {s2}.", ("s1", Key(PageLeft, "Page Left")), ("s2", Key(PageRight, "Page Right")));
                if (phase == BattleState.PhaseStatusPage) return changed ? null : ModWords.Fill("bat.tut.persona_change", "Persona Change: {s1}.", ("s1", Confirm));
                return changed && phase is BattleState.PhaseTarget or BattleState.PhaseListToTarget ? ModWords.Fill("bat.tut.choose_target", "Choose a target, then {s1}.", ("s1", Confirm)) : null;
            case ShowtimeLesson:
                // Z starts it on the Shadow already aimed at: no target step to wait on (Haru, 2026-12-06: "showtime doesn't need targeting")
                return offered && command ? ModWords.Fill("bat.tut.showtime", "Only Showtime can be used now: {s1}.", ("s1", Key(Showtime, "Showtime"))) : null;
        }
        return null;
    }
}
