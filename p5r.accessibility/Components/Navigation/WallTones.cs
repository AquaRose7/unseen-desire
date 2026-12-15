using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// WALL SOUNDS — Haru's own set from P4G Access, same meaning: four looping sounds, one per
/// direction AGAINST THE CAMERA (wallNorth = ahead, wallSouth = behind, wallWest = left,
/// wallEast = right), each louder as the wall on that side gets closer and silent toward open
/// ways. A DOOR (an exit of this area, or a door Joker opens — a Palace's "Open Door" spots, RE_FINDINGS §57d) in a
/// direction plays wallDoor there instead of the wall. So does a Palace flight of STAIRS — its foot going up, its top going
/// down (CorridorGuide's stairs spots; Haru, 2026-10-17).
/// Toggled with O (or the mod menu's Sounds row — the same switch, this session); off at launch
/// unless the mod menu's "Always turn on wall sounds" is on; silent while the game is unfocused.
/// Never ambient by itself. Wall and door volumes / the door's on-off come from the mod menu.
///
/// The sensor is where P5R differs from P4G. P4G had to run the game's swept-sphere collision
/// on the game thread; here <see cref="WalkMap.ClearDistance"/> measures the walkable ground
/// from our own copy of the field's collision — pure arithmetic on this thread, nothing in
/// the game is called. Doors come from the scanner's exit list, already filtered by the game's
/// own presence flags.
/// </summary>
internal sealed class WallTones
{
    private const int PollMs = 80;
    // ⚠ P4G's numbers (wall range 600, squared falloff) were OVERWHELMING here (Haru, first test).
    // Measured on the walk map, not guessed: Leblanc's aisle is under a metre wide and a school
    // hallway about three, so with a 6 m range every direction sat near full volume all the time
    // — a chord that never changes says nothing. Now a wall is silent beyond 3 m and the curve
    // is cubic: quiet in the middle of a room, swelling only over the last metre.
    //
    // Second test: a wide street was then almost SILENT (walls 5 m off are past a 3 m range). One
    // range cannot serve a 1 m aisle and a 15 m street, so the range now follows the space: 0.6 x
    // the narrower of the two clear spans (ahead+behind, left+right), between 3 and 10 m, eased.
    // Doors follow the same idea (Haru: "put the door to go with it"): heard from 2.3 x the wall
    // range — P4G's own 1400 : 600 proportion — so 7 m in a small room, up to 23 m in a street.
    private const float MinRange = 300f, MaxRange = 1000f, DoorPerWall = 2.33f;   // cm
    // MEMENTOS: the car covers ~17 m a second and the track is wide (Haru, 2026-10-23: "the car is pretty fast and half a second
    // is makeing it defrent we want to whiteing the area that can catch the wall sound so you can hear it from both side") —
    // the range is 1.2 × the narrower span (both side walls inside it, well up the curve), 6 to 30 m
    private const float MementosMinRange = 600f, MementosMaxRange = 3000f, MementosSpan = 1.2f, Span = 0.6f;
    // and its doors and exits from 50 m (Haru, 2026-10-23: "we want to hear the shadows and dowrs from farther plaice")
    private const float MementosDoorRange = 5000f;
    private float _range = MinRange;

    /// <summary>The last measurement, for the "Where am I" log line.</summary>
    internal static string LastReading = "off";
    // Haru, 2026-09-22: "decrease the wall sounds a little" — 0.45 / 0.40 / 0.40 -> 0.32 / 0.28 / 0.28.
    internal const float SideMax = 0.32f, AheadMax = 0.28f, BehindMax = 0.28f, DoorMax = 0.55f;   // internal: the mod menu previews at these

    private readonly BeaconVoice[] _walls = new BeaconVoice[4], _doors = new BeaconVoice[4];
    private static readonly float[] Caps = { AheadMax, BehindMax, SideMax, SideMax };
    private static readonly string[] Sides = { "ahead", "behind", "left", "right" };   // for the log reading
    private readonly bool _loaded;
    private static volatile bool _enabled = ModSettings.GetBool(AlwaysOnKey, Defaults.AlwaysWallSounds);
    internal const string AlwaysOnKey = "always_wall_sounds";

    /// <summary>On / off this session — Shift + period and the mod menu's Sounds row.</summary>
    internal static bool Enabled { get => _enabled; set => _enabled = value; }

    internal WallTones()
    {
        string[] files = { "wallNorth.wav", "wallSouth.wav", "wallWest.wav", "wallEast.wav" };
        var samples = new float[4][];
        bool ok = true;
        for (int i = 0; i < 4; i++) ok &= BeaconVoice.TryLoadMono(files[i], out samples[i]);
        ok &= BeaconVoice.TryLoadMono("wallDoor.wav", out float[] door);
        if (!ok) { Log("[WallTones] wall sound files missing — wall sounds disabled"); return; }

        for (int i = 0; i < 4; i++)
        {
            // ~150 ms fades: a wall giving way to a door (and back) swells instead of cutting
            // pan mode: today's sides (+-0.9) at the quarter centres, no muffle; a wall or door between them pans between
            NavAudio.AddInput(_walls[i] = new BeaconVoice(NavAudio.Format, samples[i]) { Smooth = 0.00015f, PanWidth = 0.9f });
            NavAudio.AddInput(_doors[i] = new BeaconVoice(NavAudio.Format, door) { Smooth = 0.00015f, PanWidth = 0.9f });
        }
        _loaded = true;

        // Shift + period (Haru, 2026-10-19: "shift . to turn off and on the wall sounds"; it was O)
        Hotkeys.Register("wall sounds", Hotkeys.VkPeriod, () =>
        {
            _enabled = !_enabled;
            Speech.SayAsync(_enabled ? ModWords.Get("nav.wall.wall_sounds_on", "Wall sounds on.") : ModWords.Get("nav.wall.wall_sounds_off", "Wall sounds off."));
        }, shift: true);
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.WallTones" }.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { Silence(); LogError($"[WallTones] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    /// <param name="release">Give the shared audio output up (off, unfocused, battle, no field). A MOMENT's silence —
    /// no position this tick, the place list catching up — keeps it: stopping and re-opening the device each time was
    /// an audible cut, and every voice faded in again from nothing.</param>
    private void Silence(bool release = true)
    {
        if (!_loaded) return;
        for (int i = 0; i < 4; i++) _walls[i].Playing = _doors[i].Playing = false;
        if (release) NavAudio.SetWant(this, false);
    }

    private void Tick()
    {
        if (!_loaded) return;
        // in the top-down map cursor ALWAYS (Haru, 2026-11-25: "walls sound always on for the G cursor"): they are its map
        if (!(_enabled || Ear.Cursor != null) || !Field.JokerCanMove() || !Field.TryGetCurrent(out int major, out int minor, out int div))
        { Silence(); if (!_enabled) LastReading = "off"; return; }

        // The handle and the exit list belong to the scanner; when they are for another field
        // (or stale), ask it to catch up, and stay quiet until it has.
        var places = FieldNavigator.Places;
        bool current = (places.Major, places.Minor, places.Div) == (major, minor, div);
        // the EAR: Joker, or the top-down map cursor's spot (north ahead) while it is open - the walls around the cursor (Ear)
        var cursor = Ear.Cursor;
        // the cursor in the unexplored: no walls nor doors there (they would draw the part not seen yet)
        if (cursor != null && Ear.CursorInFog) { Silence(release: false); LastReading = "map cursor in the unexplored"; return; }
        float x = 0, y = 0, z = 0;
        if (cursor is { } c) (x, y, z) = (c.X, c.Y, c.Z);
        if (!current || cursor == null && !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out x, out y, out z))
        {
            FieldNavigator.RequestRefresh();   // idle-only, and a no-op once the list is current
            Silence(release: false);
            return;
        }

        // WalkMap.For, not FieldNavigator.MapFor: ClearDistance measures the mesh alone (no door state), and MapFor reads the
        // scanner's list on the Flow worker — the map is the same shared instance either way
        var map = WalkMap.For(major, minor);
        if (map == null) { Silence(release: false); return; }

        Camera.Request();
        float yaw = Ear.YawFor(cursor != null);
        var here = new Vector3(x, y, z);

        // The four sides STRAIGHT OUT, so silence means a free way. ⚠ Tried and REMOVED 2026-10-17: each voice playing the
        // nearest wall in its 90-degree quarter from that wall's angle ("walls in 360") — a slanted wall then sounded where
        // the way straight out was open, 20 % of the time on a West Building walk (walktest), and Haru: "while I move I can't
        // really say what's the free way". Doors and stairs keep their exact angles (single points); walking into a wall
        // plays the bump (WallBump).
        var spots = DoorSpots(places, major, minor);
        var (f, r) = Bearing.Axes(yaw);
        (float x, float z)[] dirs = { f, (-f.x, -f.z), (-r.x, -r.z), r };
        var clear = new float[4];
        bool mementos = WalkMap.IsAssembled(major);
        float maxRange = mementos ? MementosMaxRange : MaxRange;
        for (int i = 0; i < 4; i++) clear[i] = map.ClearDistance(here, dirs[i].x, dirs[i].z, maxRange);
        float span = MathF.Min(clear[0] + clear[1], clear[2] + clear[3]);
        _range += (mementos ? Math.Clamp(span * MementosSpan, MementosMinRange, MementosMaxRange) - _range
                            : Math.Clamp(span * Span, MinRange, MaxRange) - _range) * 0.15f;
        string reading = $"{(cursor != null ? "map cursor, north up" : $"camera yaw {yaw:F0}")} | ahead {clear[0]:F0} behind {clear[1]:F0} left {clear[2]:F0} right {clear[3]:F0} cm | range {_range:F0}";   // lang: id (logged)

        NavAudio.SetWant(this, true);
        float doorRange = mementos ? MathF.Max(MementosDoorRange, _range * DoorPerWall) : _range * DoorPerWall;
        var doors = PickDoors(spots, here, yaw, doorRange, map);
        for (int i = 0; i < 4; i++)
        {
            var (doorAt, doorDistance, doorAz) = doors[i];
            _held[i] = doorAt;
            // A Palace door's PITCH says what the mod knows of it (Haru, 2026-09-28, as P4G): higher = walked through,
            // lower = the game said it is locked, natural = not tried (DoorStates).
            bool stairs = doorAt is { Name: StairsName, IsExit: false };
            var state = doorAt is { IsDoor: true } dp && !stairs ? DoorStates.Of(major, minor, dp.X, dp.Z) : DoorStates.State.Unknown;
            float rate = state switch { DoorStates.State.Passed => PassedRate, DoorStates.State.Locked => LockedRate, _ => 1f };
            if (float.IsFinite(doorDistance)) reading += $" | {(stairs ? "stairs" : "door")} {Sides[i]}@{doorAz:F0} {doorDistance:F0} cm{(state == DoorStates.State.Unknown ? "" : " " + state)}";
            float wall = Falloff(clear[i], _range);
            // (1 - d/range)^1.5: still swelling in the last steps, but a wall 1.5 m away in a narrow corridor plays at a
            // third of full, not an eighth (Haru, 2026-09-28: "1/8 for 2 meters and under is low"; was ^3).
            float wallGain = MathF.Pow(wall, 0.75f) * Caps[i];
            bool door = float.IsFinite(doorDistance);

            _walls[i].Place(door ? 0f : wallGain * SoundSettings.Gain(ModSound.Walls), WallSectors.Centres[i], 0f);
            _doors[i].Place(door ? Falloff(doorDistance, doorRange) * DoorMax * SoundSettings.Gain(ModSound.Door) : 0f, door ? doorAz : WallSectors.Centres[i], 0f, rate);
            _walls[i].Playing = _doors[i].Playing = true;
        }
        LastReading = reading;
        // ⚠ TEMPORARY PROBE (the top-down cursor's first nights, 2026-11-25): what the walls say at each cursor step - out once Haru's ears settle it
        if (cursor is { } at && at != _probedAt) { _probedAt = at; LogDebug($"[WallTones] {reading}"); }
    }

    private const float PassedRate = 1.26f, LockedRate = 0.79f;     // four semitones up / down
    private Vector3 _probedAt;

    // STAIRS play the door sound too (Haru, 2026-10-17: "let them have the same sound, the mod will tell you stairs … when they
    // walk up it'll help because they will hear the sound go far and down"): a Palace flight's foot (going up) and top (going
    // down), from CorridorGuide's stairs spots, as doors Joker opens — same pitch, same floor rule (2 m up or down = gone).
    private const string StairsName = "Stairs";
    private FieldNavigator.PlaceSet? _spotsFor;
    private MementosFloor.State? _floorFor;
    private CorridorGuide.StairSet? _stairsFor;
    private FieldNavigator.Place[] _spots = Array.Empty<FieldNavigator.Place>();

    private FieldNavigator.Place[] DoorSpots(FieldNavigator.PlaceSet places, int major, int minor)
    {
        // a MEMENTOS floor: its chained doors still shut (Haru, 2026-10-23: "the doors in mementos that you open doesn't have
        // sounds") and its escalators as exits ("put the exits here to hafve the doors sound") — the floor's state is published
        // anew a few times a second
        if (MementosFloor.For(major, minor) is { } floor)
        {
            if (!ReferenceEquals(floor, _floorFor) || !ReferenceEquals(places, _spotsFor))
            {
                _spots = places.Spots.Concat(floor.ClosedGates.Select(g => new FieldNavigator.Place(MementosFloor.DoorName, false, g.X, g.Y, g.Z, IsDoor: true)))
                                     .Concat(MementosFloor.Escalators(floor).Select(e => new FieldNavigator.Place(e.Down ? "Escalator down" : "Escalator up", true, e.At.X, e.At.Y, e.At.Z)))
                                     .ToArray();
                (_floorFor, _spotsFor, _stairsFor) = (floor, places, null);
            }
            return _spots;
        }
        var stairs = CorridorGuide.Stairs;
        // with their own sound on (SpotSounds; Haru, 2026-11-01), stairs are no doors here: the door sound means a door again
        if (SoundSettings.Gain(ModSound.Stairs) > 0f || stairs.Major != major || stairs.Minor != minor || stairs.Spots.Length == 0) return places.Spots;
        if (!ReferenceEquals(places, _spotsFor) || !ReferenceEquals(stairs, _stairsFor))
        {
            _spots = places.Spots.Concat(stairs.Spots.Select(s => new FieldNavigator.Place(StairsName, false, s.X, s.Y, s.Z, IsDoor: true))).ToArray();
            _spotsFor = places;
            _stairsFor = stairs;
        }
        return _spots;
    }

    // The door each voice plays now: it keeps it until it is clearly out of its quarter (60 degrees off the quarter's centre,
    // a longer range) — at a cone's edge the tone flickered between wall and door, 10 swaps in 3 s in Kamoshida's west rooms.
    private readonly FieldNavigator.Place?[] _held = new FieldNavigator.Place?[4];
    private const float HoldDeg = 60f, HoldRange = 1.15f;

    /// <summary>Per voice: the door (or stairs spot) it plays — the nearest in its QUARTER by the door's real angle, the held
    /// ones first so one door is never played by two voices — its distance (infinity = none) and its azimuth.</summary>
    private (FieldNavigator.Place? door, float distance, float azimuth)[] PickDoors(FieldNavigator.Place[] places, Vector3 here, float yaw, float range, WalkMap map)
    {
        var picked = new (FieldNavigator.Place? door, float distance, float azimuth)[4];
        for (int i = 0; i < 4; i++) picked[i] = (null, float.PositiveInfinity, WallSectors.Centres[i]);
        var taken = new List<FieldNavigator.Place>(4);
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 4; i++)
            {
                if (picked[i].door != null) continue;
                foreach (var d in pass == 0 ? (_held[i] is { } h ? new[] { h } : Array.Empty<FieldNavigator.Place>()) : places)
                {
                    if (!d.IsExit && !d.IsDoor) continue;       // exits, and the doors a Palace makes you open (Haru: "doors in dungeons don't have sounds")
                    if (d.IsDoor && MathF.Abs(d.Y - here.Y) > 200f) continue;   // a Palace door on another floor is not a door here
                    if (taken.Contains(d) || (pass == 0 && !places.Contains(d))) continue;
                    float vx = d.X - here.X, vz = d.Z - here.Z, dist = MathF.Sqrt(vx * vx + vz * vz);
                    if (dist < 30f || dist > (pass == 0 ? range * HoldRange : range) || dist >= picked[i].distance) continue;
                    float az = Native.Bearing.Of(yaw, vx, 0f, vz).azimuthDeg;
                    bool inQuarter = pass == 0 ? MathF.Abs(((az - WallSectors.Centres[i]) % 360f + 540f) % 360f - 180f) <= HoldDeg
                                               : WallSectors.QuarterOf(az) == i;
                    if (!inQuarter) continue;
                    // A door only where the way there is OPEN, measured along the door's own direction: one past a wall is not
                    // a door here — the wall is (Haru, 2026-09-28: "it has more issues"). Doors are not in the collision.
                    if (map.ClearDistance(here, vx / dist, vz / dist, dist + 100f) + 100f < dist) continue;
                    picked[i] = (d, dist, az);
                }
                if (picked[i].door is { } chosen) taken.Add(chosen);
            }
        return picked;
    }

    /// <summary>0 beyond range -> 1 at contact, squared so the last steps swell (P4G's curve).</summary>
    private static float Falloff(float distance, float range)
    {
        if (distance >= range) return 0f;
        float t = 1f - MathF.Max(distance, 50f) / range;
        return t * t;
    }
}
