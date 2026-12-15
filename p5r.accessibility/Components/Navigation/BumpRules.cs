using System.Numerics;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// The rules behind <see cref="WallBump"/>, pure (modtests): which Windows key a bound key is (the game stores USB HID
/// usages, KeyBindings), the push direction against the camera, and WHEN a push is a bump — Joker pushed for
/// <see cref="PushMs"/> yet moved under <see cref="StuckCm"/> in that time (walking covers ~50 cm, starting off ~25), then
/// again every <see cref="RepeatMs"/> while he keeps pushing.
/// </summary>
internal static class BumpRules
{
    internal const long PushMs = 160, RepeatMs = 700;
    internal const float StuckCm = 6f;

    /// <summary>Clockwise from the camera's forward (degrees) of a push forward / right (-1..1 each).</summary>
    internal static float AzimuthOf(float forward, float right)
    {
        float a = MathF.Atan2(right, forward) * 180f / MathF.PI;
        return a < 0f ? a + 360f : a;
    }

    /// <summary>Away from any wall the walk map knows (furniture, a person in the way) a push must stall this long: Joker
    /// TURNS ON THE SPOT before he walks back the other way, and the 160 ms rule bumped in the open (Haru, 2026-10-17:
    /// "if you are walking in a way then you turn … then pressed left the bump sound will play").</summary>
    internal const long FreePushMs = 450;
    private const float SameDirectionDeg = 45f;

    /// <summary>Fed every poll: true when this poll is a bump. <paramref name="pushDeg"/> = the push direction (any frame,
    /// degrees); a change of more than 45 degrees starts the wait over. <paramref name="wallNear"/> = a wall of the walk map
    /// within reach that way: then <see cref="PushMs"/>, else <see cref="FreePushMs"/>.</summary>
    internal sealed class Stuck
    {
        private long _pushSince = -1, _nextBump;
        private float _pushDeg;
        private readonly Queue<(long t, Vector2 p)> _trail = new();

        internal bool Update(long nowMs, bool pushing, Vector2 position, float pushDeg, bool wallNear)
        {
            _trail.Enqueue((nowMs, position));
            while (_trail.Count > 0 && nowMs - _trail.Peek().t > FreePushMs) _trail.Dequeue();
            if (!pushing) { _pushSince = -1; return false; }
            float turn = MathF.Abs(((pushDeg - _pushDeg) % 360f + 540f) % 360f - 180f);
            if (_pushSince < 0 || turn > SameDirectionDeg) { _pushSince = nowMs; _pushDeg = pushDeg; return false; }
            long wait = wallNear ? PushMs : FreePushMs;
            if (nowMs - _pushSince < wait) return false;
            Vector2 then = position;
            foreach (var (t, p) in _trail) if (t >= nowMs - wait) { then = p; break; }   // where Joker was `wait` ago
            if (Vector2.Distance(then, position) >= StuckCm) return false;
            if (nowMs < _nextBump) return false;
            _nextBump = nowMs + RepeatMs;
            return true;
        }
    }
}
