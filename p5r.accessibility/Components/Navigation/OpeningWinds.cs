using System.Numerics;
using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>
/// OPENING WINDS (Haru, 2026-11-05: "a switch wind sound when a direction was blocked by a wall then it unblocks … all 4 directions
/// … a sound for left and right and … in front and behind the same sound but different octave … only sound no speech, also hazards
/// like lasers"; plan 2026-11-05-opening-winds): one wind when a wall Joker walked along ends in a way through, from where the way
/// is — the side wind for a way left or right, the whistle for a way ahead (an octave up) or behind, by the camera's quarter at that
/// moment. <see cref="OpeningRules"/> decides; this polls (80 ms) and plays.
///
/// The sensor is the wall sounds' own (<see cref="WalkMap.ClearDistance"/>, the shared map of <see cref="WalkMap.For"/>), the
/// lasers on now counted as walls once the game has shown them (<see cref="Beams.Shown"/>, as the hazard sound). Its own Sounds row
/// (<see cref="ModSound.Opening"/>, on by default), apart from the wall sounds. Movement-caused: never speech, quiet while Joker cannot
/// move, hidden in cover, in the mod menu or the map cursor; each of those, a new field or an unreadable poll starts it over.
/// THE TOP-DOWN MAP CURSOR (Ear; Haru, 2026-11-25: "the cursor to be the map version for a blind player"): there the winds tell the cursor's
/// own steps, from the cursor, north ahead - the way they tell Joker's walk; the cursor opening or closing starts them over.
/// </summary>
internal sealed class OpeningWinds
{
    private const int PollMs = 80, LaserMs = 300;
    internal const string SideFile = "openingSide.wav", AheadFile = "openingAhead.wav";
    internal const float Gain = 0.5f;
    private const float AheadRate = 1.5f, BehindRate = 0.75f;   // an octave apart (Haru: "the same sound but different octave")
    private static readonly string[] Sides = { "ahead", "behind", "left", "right" };

    /// <summary>Where it plays (Haru, 2026-11-06: "make it in general a choice: play the free sound in Metaverse only or everywhere,
    /// Metaverse includes Palaces and Mementos").</summary>
    internal const string WhereKey = "opening_where";
    internal const int MetaverseOnly = 0, Everywhere = 1;
    internal static readonly string[] WhereNames = { "Metaverse only", "Everywhere" };
    internal static int Where => Math.Clamp(ModSettings.GetInt(WhereKey, Defaults.OpeningWhere), MetaverseOnly, Everywhere);

    private readonly BeaconVoice?[] _voices = new BeaconVoice?[4];   // WallSectors' order: ahead, behind, left, right
    private readonly long[] _endsAt = new long[4];
    private readonly OpeningRules _rules = new();
    private (int, int, int) _field = (-1, -1, -1);
    private List<BeamLine.Beam> _lasers = new();
    private long _lasersAt;
    private bool _wanted;
    private FieldNavigator.PlaceSet? _doorsFor;
    private Vector3[] _doors = Array.Empty<Vector3>();
    private bool _atCursor;   // the last poll's ear: a change starts the rules over

    internal OpeningWinds()
    {
        for (int i = 0; i < 4; i++) _voices[i] = Voice(i < 2 ? AheadFile : SideFile);
        if (_voices.Any(v => v == null)) { Log("[Opening] sound files missing — opening winds off"); return; }
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.OpeningWinds" }.Start();
    }

    private static BeaconVoice? Voice(string file)
    {
        if (!BeaconVoice.TryLoadMono(file, out var mono)) return null;
        var v = new BeaconVoice(NavAudio.Format, mono) { GapFrames = int.MaxValue / 2 };   // once per Restart
        NavAudio.AddInput(v);   // at startup: never an input added to a live mixer
        return v;
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(PollMs);
            try { Tick(); }
            catch (Exception ex) { _rules.Reset(); LogError($"[Opening] {ex.GetType().Name}: {ex.Message}"); Thread.Sleep(1000); }
        }
    }

    private void Tick()
    {
        long now = Environment.TickCount64;
        bool sounding = false;
        for (int i = 0; i < 4; i++)
        {
            var v = _voices[i]!;
            if (v.Playing && now >= _endsAt[i]) v.Playing = false;
            sounding |= v.Playing;
        }
        if (!sounding && _wanted) { NavAudio.SetWant(this, false); _wanted = false; }

        // the ear: Joker, or the top-down cursor (the old cursor and the map screen keep them quiet, as before)
        var cursor = Ear.Cursor;
        if (cursor.HasValue != _atCursor) { _rules.Reset(); _atCursor = cursor.HasValue; }
        if (SoundSettings.Gain(ModSound.Opening) <= 0f || ModMenu.IsOpen || cursor == null && p5r.accessibility.Input.Hotkeys.MapMode || cursor != null && Ear.CursorInFog
            || !Field.JokerCanMove()
            || (cursor == null && Cover.TryGet(out var cover) && cover.Hidden) || !Field.TryGetCurrent(out int major, out int minor, out int div)
            || (Where == MetaverseOnly && !Field.IsMetaverse(major)))
        { _rules.Reset(); return; }
        if ((major, minor, div) != _field) { _rules.Reset(); _field = (major, minor, div); _lasers = new(); _lasersAt = 0; }

        // the scanner's handle, as the wall sounds read Joker: only once its list is this field's
        var places = FieldNavigator.Places;
        float x = 0, y = 0, z = 0;
        if (cursor is { } c) (x, y, z) = (c.X, c.Y, c.Z);
        if ((places.Major, places.Minor, places.Div) != (major, minor, div)
            || cursor == null && !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out x, out y, out z)
            || WalkMap.For(major, minor) is not { } map)
        { _rules.Reset(); return; }

        bool car = WalkMap.IsAssembled(major);
        var tuning = car ? OpeningRules.Car : OpeningRules.Foot;
        if (now - _lasersAt >= LaserMs)
        {
            _lasers = Beams.Shown ? Beams.Live(major, minor).Select(l => l.Beam).ToList() : new();
            _lasersAt = now;
        }
        var lasers = _lasers;
        float maxRange = tuning.MaxRangeCm;
        float Clear(Vector3 from, Vector2 dir)
        {
            float d = map.ClearDistance(from, dir.X, dir.Y, maxRange);
            foreach (var b in lasers)
                if (MathF.Abs(b.Y - from.Y) <= 200f)
                    d = MathF.Min(d, OpeningRules.RayToQuad(new Vector2(from.X, from.Z), dir, b.A, b.B, b.C, b.D));
            return d;
        }

        // REAL WAYS (Haru, 2026-11-06: "no matter the count as long as they are real ways"): in a Palace on foot the walk map's room
        // cut (the one RoomGuide builds, shared) says what lies beyond — another room, corridor or passage is a real way; a gap back
        // into the same space (pillars, clutter, a long hall the cut calls one corridor) keeps the careful rules (tried: every way off
        // a corridor counted as real — a hall's objects told left and right at every step, the sweep's 1061 bursts)
        // In the REAL WORLD the same INDOORS (whatever its size), and OUTDOORS (ZoneTracker.IsOutdoors) the street graph ZoneTracker
        // names streets by: another street or crossing beyond is a real way. The sweep on the 124 real-world floors (F001 – F022), the
        // night of 2026-11-06, pockets left out: real ways told 74 % with the careful rules in a big indoor space, 81 % with the room cut
        // there (2.6 % more winds — each added one drawn was a real way: the Underground Walkway's stairs, Shinjuku's and a street's side
        // alleys; the street graph there instead also told a pillared hall's gaps); never more than 4 winds in 10 m.
        var here = new Vector3(x, y, z);
        Func<Vector3, Vector3, bool>? real = null;
        if (!car && places.Complete)
        {
            if (!ReferenceEquals(places, _doorsFor))
            {
                _doors = places.Spots.Where(s => s.IsDoor || s.IsExit).Select(s => new Vector3(s.X, s.Y, s.Z)).ToArray();
                _doorsFor = places;
            }
            if (Field.IsMetaverse(major) || !ZoneTracker.IsOutdoors(major, minor, div))
            {
                // … and not a POCKET (a niche, a dead-end alcove: WalkMap.IsPocket, the cut's own rule): 153_7's corridor told the
                // niches in its walls, six winds in 10 m; the sweep without them: 6.6 % fewer winds, a third fewer bunches, 8 of 1468
                // real ways fewer told (the night of 2026-11-06)
                if (map.Rooms(here, _doors) is { } rooms)
                    real = (h, p) => map.SpaceAt(rooms, h) is { } a && map.SpaceAt(rooms, p) is { } b
                                     && !ReferenceEquals(a, b) && !map.IsPocket(rooms, b);
            }
            else if (ZoneTracker.StreetsAt(map, major, minor, div, places, here) is { } streets)
                real = (h, p) => map.RegionAt(streets, h) is { } a && map.RegionAt(streets, p) is { } b && a.Id != b.Id;
        }
        var opened = _rules.Step(here, Clear, tuning, real);
        // (the temporary "[Opening] not told" log went 2026-11-15 - the winds settled in nine days of Haru's play; OpeningRules.NotTold
        // stays for walktest --openings)
        if (opened.Count == 0) return;

        Camera.Request();
        float yaw = Ear.YawFor(cursor != null);
        float gain = Gain * SoundSettings.Gain(ModSound.Opening);
        var said = new List<string>(opened.Count);
        foreach (var dir in opened)
        {
            float az = Bearing.Of(yaw, dir.X, 0f, dir.Y).azimuthDeg;
            if (!float.IsFinite(az)) continue;                       // the camera not read yet: no direction to give it (review, 2026-11-06)
            int q = WallSectors.QuarterOf(az);
            var v = _voices[q]!;
            float rate = q == 0 ? AheadRate : q == 1 ? BehindRate : 1f;
            v.Place(gain, az, 0f, rate);
            v.Restart();
            v.Playing = true;
            _endsAt[q] = now + (long)(v.Frames * 1000f / NavAudio.Format.SampleRate / rate) + 150;
            said.Add($"{Sides[q]} (azimuth {az:F0})");   // lang: id (logged)
        }
        if (said.Count == 0) return;
        if (!_wanted) { NavAudio.SetWant(this, true); _wanted = true; }
        Log($"[Opening] {string.Join(", ", said)} at ({x:F0}, {y:F0}, {z:F0}) {(cursor != null ? "map cursor" : car ? "car" : "on foot")}");
    }
}
