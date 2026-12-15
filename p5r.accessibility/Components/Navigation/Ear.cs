using System.Numerics;
using p5r.accessibility.Native;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// THE EAR: where the field's sounds are heard from, and which way is ahead. Joker and the camera - except while the TOP-DOWN map cursor is open
/// (Haru, 2026-11-25: "we already have the mod cursor, so can we improve it so it can bring this feeling of the top down, then the player can learn
/// the places"; "always north"): then the CURSOR's spot, NORTH ahead, whatever the game's camera does - the player is the cursor. The wall sounds,
/// the opening winds and the spot sounds place their voices from it; the route beacon goes quiet while the cursor has it (its way is Joker's).
/// Set only by <see cref="MapCursor"/>, whose every way of closing puts it back on Joker.
/// </summary>
internal static class Ear
{
    private sealed class Spot
    {
        public readonly Vector3 At;
        public readonly bool Fog;
        public Spot(Vector3 at, bool fog) => (At, Fog) = (at, fog);
    }

    private static Spot? _cursor;

    /// <summary>The top-down cursor's spot while it is the ear; null = Joker. One read: a tick that takes it once hears one place.</summary>
    internal static Vector3? Cursor => Volatile.Read(ref _cursor)?.At;

    /// <summary>The cursor's spot as the ear; <paramref name="fog"/>: it stands where a Palace's map is still unexplored - there the field's sounds
    /// keep quiet, as the cursor says only "Unexplored." (Haru, 2026-10-27: "some things are behind unexplored but we're showing them, we don't want
    /// that"): its walls, doors, winds and things would draw the part not seen yet.</summary>
    internal static void MoveTo(Vector3 at, bool fog) => Volatile.Write(ref _cursor, new Spot(at, fog));

    /// <summary>The top-down cursor stands in the unexplored (<see cref="MoveTo"/>): the field's sounds there keep quiet.</summary>
    internal static bool CursorInFog => Volatile.Read(ref _cursor)?.Fog == true;
    internal static void BackToJoker() => Volatile.Write(ref _cursor, null);

    /// <summary>The frame for a tick that read <see cref="Cursor"/>: north at the cursor, the camera's yaw at Joker.</summary>
    internal static float YawFor(bool atCursor) => atCursor ? Bearing.NorthYaw : Camera.Yaw;
}
