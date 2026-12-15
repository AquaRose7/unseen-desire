namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// Is a Shadow LOOKING JOKER's WAY? (Haru, 2026-10-17: "we also want to know if the shadows are looking in our way or not
/// like p4g".) Its facing is its model's rotation (RE_FINDINGS §68: the transform node's (-[+0x28], [+0x20]), within 0.2
/// degrees of the way it walks); the angle between that and the line from the Shadow to Joker: under 50 degrees "facing
/// you", over 130 "facing away", else "facing sideways". Pure (modtests).
/// </summary>
internal static class ShadowFacing
{
    private const float TowardDeg = 50f, AwayDeg = 130f;

    /// <summary>The words, or null when the facing is unknown or Joker stands on the Shadow.</summary>
    internal static string? Words(float shadowX, float shadowZ, float facingX, float facingZ, float jokerX, float jokerZ)
        => Kind(shadowX, shadowZ, facingX, facingZ, jokerX, jokerZ) is var k and >= 0
            ? ModWords.List("nav.facing", "facing you", "facing sideways", "facing away")[k] : null;

    /// <summary>0 it faces Joker, 1 sideways, 2 away; -1 unknown.</summary>
    private static int Kind(float shadowX, float shadowZ, float facingX, float facingZ, float jokerX, float jokerZ)
    {
        float tx = jokerX - shadowX, tz = jokerZ - shadowZ, toward = MathF.Sqrt(tx * tx + tz * tz);
        float face = MathF.Sqrt(facingX * facingX + facingZ * facingZ);
        if (toward < 50f || face < 0.1f) return -1;
        float cos = (facingX * tx + facingZ * tz) / (face * toward);
        float deg = MathF.Acos(Math.Clamp(cos, -1f, 1f)) * 180f / MathF.PI;
        return deg < TowardDeg ? 0 : deg > AwayDeg ? 2 : 1;
    }

    internal static bool IsFacingYou(float shadowX, float shadowZ, float facingX, float facingZ, float jokerX, float jokerZ)
        => Kind(shadowX, shadowZ, facingX, facingZ, jokerX, jokerZ) == 0;

    /// <summary>P4G's "it sees you" pitch (EnemyRadar's SeesYouRate).</summary>
    internal const float SeenRate = 1.35f;

    /// <summary>The Shadow sound a Shadow makes while it FACES or CHASES Joker (Haru, 2026-10-17: "make the shadows make another
    /// sound when they face you like p4g"): P4G's shipped radar played the same shadowsound-001 pitched up x1.35 then. Made
    /// once at startup (linear interpolation), so the audio thread plays a plain sample.</summary>
    internal static float[] PitchUp(float[] mono, float rate)
    {
        if (mono.Length == 0) return Array.Empty<float>();
        var up = new float[(int)(mono.Length / rate)];
        for (int i = 0; i < up.Length; i++)
        {
            float at = i * rate;
            int a = Math.Min((int)at, mono.Length - 1), b = Math.Min(a + 1, mono.Length - 1);
            up[i] = mono[a] + (mono[b] - mono[a]) * (at - (int)at);
        }
        return up;
    }

    /// <summary>Is a Shadow CHASING Joker: facing him and closing in at <see cref="ClosingCmPerSec"/> or more over the last
    /// second; held <see cref="HoldMs"/> after the closing stops, so it does not flicker. Fed every poll per Shadow slot.</summary>
    internal sealed class Chase
    {
        private const float ClosingCmPerSec = 120f;
        private const long WindowMs = 1000, HoldMs = 1500;
        private readonly Dictionary<int, Queue<(long t, float d)>> _trail = new();
        private readonly Dictionary<int, long> _until = new();

        internal bool Update(int slot, long nowMs, float distanceCm, bool facingYou)
        {
            if (!_trail.TryGetValue(slot, out var q)) _trail[slot] = q = new Queue<(long, float)>();
            q.Enqueue((nowMs, distanceCm));
            while (q.Count > 0 && nowMs - q.Peek().t > WindowMs) q.Dequeue();
            var (t0, d0) = q.Peek();
            float seconds = (nowMs - t0) / 1000f;
            if (facingYou && seconds >= 0.8f && (d0 - distanceCm) / seconds >= ClosingCmPerSec) _until[slot] = nowMs + HoldMs;
            return _until.TryGetValue(slot, out long until) && nowMs < until;
        }

        /// <summary>Forget the Shadows no longer around (their slots are reused).</summary>
        internal void Keep(IReadOnlyCollection<int> slots)
        {
            foreach (int s in _trail.Keys.Where(s => !slots.Contains(s)).ToList()) { _trail.Remove(s); _until.Remove(s); }
        }
    }
}
