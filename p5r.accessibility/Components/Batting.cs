using p5r.accessibility.Audio;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// BATTING (the batting cages; CALL_BATTING_CENTER) — the pitches were silent (2026-10-21, RE_FINDINGS §91). Haru: "a sound where
/// to aim and shoot with text to help"; P4G's rule: inform, the game plays as for a sighted player. Task
/// <c>BattingSceneCreate</c> (update FUN_14146AAF0; the pitch FUN_141469AE0 / FUN_141468450, the contact test FUN_141467AB0;
/// `C:\p5r_re\scripts\batting*.out`). Its work:
///   + 0x58 int the scene (7 = pitching) · + 0x5C int the pitch's step (0 the pitcher winds up, 1 the ball is on its way — the
///   bat can be angled in both, the swing is taken in 1) · + 0x64 float the BAT'S ANGLE (−0.21 … 0.42, W lowers it, S raises it,
///   0.9 a second, 0.105 at each pitch) · + 0x6C uint / + 0x74 float: the ball meets the plate + 0x74 / (30 × + 0x6C) s into its
///   flight (0.82) · + 0x354 / + 0x364 its start height / climb a unit: at the plate it is y + vy × + 0x74 + (t × 19.8 − 98 t²)
///   · + 0x370 float the pitch's clock: the ball leaves at R + tc − 0.533 (R a whole second) and the SWING must come at
///   R + tc − 0.067, ± 0.1 s · + 0xE0 uint the pitch (0–4) · + 0x290 + pitch × 0x20 int its RESULT: 1 swung and missed, 2 no
///   swing, 3 / 4 a hit, 5 a home run (the target).
/// What is heard: at each pitch "Low ball, bat down", "High ball, bat up" or "Middle" (against the bat's angle now) and the <see cref="AimTone"/> for the bat against
/// that angle (steady when it is right); the <see cref="MinigameCue"/> early enough that a swing in reaction to it lands on the
/// moment (P4G's bug-catching cue: Haru's reaction ≈ 0.27 s, the output's delay ≈ 0.12 s); then "Hit! 2 hits.", "Home run!",
/// "Missed.", "No swing.".
/// </summary>
internal sealed unsafe class Batting
{
    private const string TaskName = "BattingSceneCreate";
    private const int ScenePitching = 7, StepWindup = 0, StepFlight = 1, Read = 0x400, Pitches = 5;
    private const float Reaction = 0.27f, OutputDelay = 0.12f, AngleRange = 0.3f, AngleTolerance = 0.04f;

    private readonly AimTone _tone = new();
    private readonly byte[] _buf = new byte[Read];

    internal Batting()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.Batting" }.Start();
    }

    private void Poll()
    {
        nint lastWork = 0;
        int lastPitch = -1, cuedPitch = -1, aimSaid = -1, hits = 0, homeRuns = 0;
        bool keysSaid = false;
        float ideal = float.NaN;
        bool toneOn = false;
        while (true)
        {
            Thread.Sleep(toneOn ? 10 : 30);
            try
            {
                nint work = GameHasFocus() ? Native.TaskRegistry.WorkOf(Native.TaskRegistry.FindNode(TaskName)) : 0;
                bool ok;
                fixed (byte* p = _buf) ok = work != 0 && TryReadRaw(work, p, Read);
                if (!ok) { StopTone(ref toneOn); lastWork = 0; continue; }
                if (work != lastWork) { lastPitch = cuedPitch = aimSaid = -1; hits = homeRuns = 0; lastWork = work; keysSaid = false; }

                int scene = I(0x58), step = I(0x5C), pitch = I(0xE0);
                if (scene < ScenePitching - 1 || scene > ScenePitching + 1) { StopTone(ref toneOn); continue; }
                // its keys once as the pitching starts: the batting has no opening line of its own (KeyHelp; Haru, 2026-11-25: "every time you open")
                if (!keysSaid) { keysSaid = true; if (KeyHelp.OnOpen) Speech.SayAsync(KeyHelp.WithKeys(ModWords.Get("batting.title", "Batting."), "batting")); }

                // a new pitch (the count moves on ~1.3 s before the ball leaves, its path already set): the last one's
                // final result (+ 0x298: a hit becomes a home run only when the ball reaches the target), then where to aim
                if (pitch != lastPitch)
                {
                    var line = new System.Text.StringBuilder();
                    if ((uint)lastPitch < Pitches)
                    {
                        int result = I(0x298 + lastPitch * 0x20);
                        if (result >= 3) hits++;
                        if (result == 5) homeRuns++;
                        line.Append(result switch
                        {
                            5 => $"{ScreenWords.Get("batting.homerun", "Home run")}! {Count(homeRuns, ModWords.Plural("batting.home_runs", homeRuns, "{n} home run", "{n} home runs"))}. ",   // the HOME RUN board (MINIGAME_BATTING.SPD 23 / 52)
                            3 or 4 => $"{ScreenWords.Get("batting.hit", "Hit")}! {Count(hits, ModWords.Plural("batting.hits", hits, "{n} hit", "{n} hits"))}. ",   // the HIT board (MINIGAME_BATTING.SPD 50)
                            1 => ModWords.Get("batting.missed", "Missed.") + " ",
                            2 => ModWords.Get("batting.no_swing", "No swing.") + " ",
                            _ => "",
                        });
                    }
                    lastPitch = pitch;
                    ideal = float.NaN;
                    if (line.Length > 0) Speech.SayAsync(line.ToString().Trim());
                }

                if (scene != ScenePitching || (uint)pitch >= Pitches || step is not (StepWindup or StepFlight)) { StopTone(ref toneOn); continue; }
                // the first pitch's path is set a moment after its count (its height read −49.8 before): wait for it
                if (F(0x354) <= 0f || F(0x364) == 0f) { StopTone(ref toneOn); continue; }
                float need = Want(), angle = F(0x64);
                if (float.IsNaN(need)) { StopTone(ref toneOn); continue; }
                if (aimSaid != pitch)
                {
                    // what to do: S raises the angle (the bat goes down, for a low ball), W lowers it; after the result line
                    Speech.SayEventAsync(MathF.Abs(need - angle) <= AngleTolerance ? ModWords.Get("batting.middle", "Middle.") : need > angle ? ModWords.Get("batting.low", "Low ball, bat down.") : ModWords.Get("batting.high", "High ball, bat up."));
                    aimSaid = pitch;
                }
                // up / down has no side: the tone stays centred, its pitch falls as the bat nears the angle, steady on it
                _tone.Set(MathF.Abs(angle - need) / AngleRange, 0f, MathF.Abs(angle - need) <= AngleTolerance);
                toneOn = true;

                // the swing cue, heard the reaction time before the moment (R = the whole second the release was timed by)
                if (step == StepFlight && cuedPitch != pitch)
                {
                    float clock = F(0x370), tc = ContactTime();
                    if (float.IsNaN(ideal)) ideal = MathF.Round(clock - tc + 0.5333f) + tc - 0.0667f;
                    // seen too late (the poll joined mid-flight, after a focus change): a late chime would mislead (review)
                    if (clock > ideal - OutputDelay) cuedPitch = pitch;
                    else if (clock >= ideal - Reaction - OutputDelay)
                    {
                        MinigameCue.Cue?.Play();
                        cuedPitch = pitch;
                    }
                }
            }
            catch (Exception ex)
            {
                StopTone(ref toneOn);
                LogError($"[Batting] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private void StopTone(ref bool toneOn)
    {
        _tone.Off();
        toneOn = false;
    }

    /// <summary>The flight time to the plate: + 0x74 / (30 × + 0x6C) (FUN_141469AE0).</summary>
    private float ContactTime() => F(0x74) / (30f * Math.Max(1, I(0x6C)));

    /// <summary>The angle this pitch wants, from the ball's height at the plate.</summary>
    private float Want()
    {
        float tc = ContactTime();
        return NeededAngle(F(0x354) + F(0x364) * F(0x74) + (tc * 19.799f - 98f * tc * tc));
    }

    private static string Count(int n, string template) => template.Replace("{n}", ModWords.Number(n));   // lang: id (a slot)

    /// <summary>The bat's angle that meets a ball at <paramref name="height"/> at the plate. MEASURED, 2026-10-21: 36 night pitches
    /// swung on the moment (± 0.04 s) at angles −0.06 … 0.33 (RE_FINDINGS §91): the hits lie along this line, ± 0.06 of it (101 →
    /// 0.14, 105 → 0.09, 110 → 0.02, 114 → −0.02, 117.7 → −0.07; e.g. 101.7 hit at 0.105 and 0.176, missed at 0.25). The contact
    /// itself is the game's (FUN_141467AB0, the swing animation against the ball): not computable outside it.</summary>
    internal static float NeededAngle(float height) => 0.14f - 0.0126f * (height - 101f);

    private int I(int o) => BitConverter.ToInt32(_buf, o);
    private float F(int o) => BitConverter.ToSingle(_buf, o);
}
