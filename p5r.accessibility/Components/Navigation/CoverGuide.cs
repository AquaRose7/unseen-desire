using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE JUMP FROM COVER (Haru, 2026-10-18: "we also have the hide points and the way to jump between them"; RE_FINDINGS §70).
/// While Joker is hidden in a Palace the game keeps the jump it would make — another cover, or a Shadow to ambush — and draws
/// a red circle there ("Space: ACTION! Hide"; Left / Right pick among several). Whenever that target changes (taking cover,
/// the arrows, moving along the cover, a Shadow coming into reach) this says it — "Jump: cover, south west, 6 meters." /
/// "Jump: ambush the Shadow, north, 3 meters." / "No jump from here." — queued, never interrupting, and plays the Metaverse
/// beacon once from the target. Free reads (<see cref="Cover"/>) on its own thread; quiet outside the Metaverse, in a battle
/// and while the game is unfocused. Mod menu: "Say cover jumps".
/// </summary>
internal sealed class CoverGuide
{
    internal const string EnabledKey = "cover_jumps";
    internal static bool Enabled => ModSettings.GetBool(EnabledKey, Defaults.CoverJumps);
    private const float PingGain = 0.5f;
    private const int NoRepeat = 44100 * 60;

    private readonly BeaconVoice _ping;
    private uint _said = uint.MaxValue, _coverSaid = uint.MaxValue;
    // On taking cover the game's target is 0 for a moment — a second, longer while a tutorial line is up — before its jump
    // appears: "No jump from here" waits that out (Haru, 2026-10-26: "in the hideing spot the mod says no jump while there is";
    // the log: "No jump" at 19:40:36, "Jump: cover, south east, 6 meters" at 19:40:39).
    private uint _noneCover = uint.MaxValue;
    private long _noneSince;
    private const long NoneSettleMs = 1200;
    private long _pingEnds;

    internal CoverGuide()
    {
        _ping = new BeaconVoice(NavAudio.Format, BeaconVoice.TryLoadMono("beacon3.wav", out var m) ? m : Array.Empty<float>()) { Muffle = BackMuffle.Strong };
        NavAudio.AddInput(_ping);   // once, at startup
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.CoverGuide" }.Start();
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(60);
            try { Tick(); }
            catch (Exception ex) { LogError($"[Cover] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        if (_pingEnds != 0 && Environment.TickCount64 >= _pingEnds) { _ping.Playing = false; _pingEnds = 0; NavAudio.SetWant(this, false); }
        if (!Enabled || !Field.TryGetCurrent(out int major, out _, out _) || !Field.IsMetaverse(major) || BattleState.InBattle
            || !Cover.TryGet(out var s) || !s.Hidden || s.Step != Cover.StepHidden)
        {
            _said = _coverSaid = uint.MaxValue;
            _noneCover = uint.MaxValue;
            return;
        }
        if (s.Target == _said && s.CoverId == _coverSaid) return;
        if (s.Target == 0)
        {
            long now = Environment.TickCount64;
            if (_noneCover != s.CoverId || DialogueReader.DialogueOnScreen) { (_noneCover, _noneSince) = (s.CoverId, now); return; }
            if (now - _noneSince < NoneSettleMs) return;
        }
        else _noneCover = uint.MaxValue;
        // marked said only once Joker's position reads: a failed read left this jump never spoken (full review, 2026-10-26)
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float px, out float py, out float pz)) return;
        _said = s.Target; _coverSaid = s.CoverId;
        string line = s.TargetAt is { } t ? CoverWords.Jump(s.Kind, t.X - px, t.Z - pz)
                    : CoverWords.Jump(s.Kind == CoverWords.Target.None ? CoverWords.Target.None : CoverWords.Target.Other, 0, 0);
        Speech.SayEventAsync(line);
        LogDebug($"[Cover] hidden at {s.CoverId:X8}, target {s.Target:X8} at {(s.TargetAt is { } a ? $"({a.X:F0}, {a.Y:F0}, {a.Z:F0})" : "-")}: {line}");
        if (s.TargetAt is { } at) Ping(at.X - px, at.Y - py, at.Z - pz);
    }

    private void Ping(float dx, float dy, float dz)
    {
        Camera.Request();
        var (az, el) = Camera.SourceDirection(dx, dy, dz);
        _ping.Place(PingGain * SoundSettings.Gain(ModSound.BeaconMetaverse), az, el);
        _ping.GapFrames = NoRepeat;
        _ping.Playing = true;
        _ping.Restart();
        _pingEnds = Environment.TickCount64 + _ping.Frames * 1000L / NavAudio.Format.SampleRate + 100;
        NavAudio.SetWant(this, true);
    }
}
