using p5r.accessibility.Audio;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>What a spot sound belongs to: a Shadow, a Treasure Demon (the golden one), a loot spot of the Treasures list, a person,
/// a Palace action (climb, jump …).</summary>
internal enum SpotKind { Shadow, TreasureDemon, Loot, Npc, Action, Stamp, StairsUp, StairsDown, WayOut, WayNew, Laser = 11, LaserWall = 12, You = 13 }   // 10 is the Shadow seeing Joker

/// <summary>
/// SPOT SOUNDS — Shadows, loot and people, heard from where they are (was ShadowSounds; loot joined 2026-09-28, Haru: "for
/// items … make for them a sound in the third eye like the shadows"; people the same night, "now let's put the NPC sound").
/// The game's Shadows already make their own sound as they walk, so the mod adds NONE while Joker simply walks ("walking
/// normally should be normal"). A spot's sound plays only
///   - once, from where it stands, when it is SELECTED in the scanner (<see cref="Target"/>) and within
///     <see cref="SoundRange"/>, following a Shadow while it plays (the item tick plays on every row too);
///   - while the THIRD EYE is held, for everything within <see cref="SoundRange"/>, louder the closer it is, silent again on
///     release: every SHADOW loops back to back (Haru: "I want the shadows sound to loop when holding the third eye"), while
///     loot TAKES TURNS (<see cref="Sequence"/>);
///   - PEOPLE the other way round (Haru, 2026-09-28: "let the npc sound play without the third eye, it play normally, with
///     the third eye it don't play, only item and shadows"): while walking normally, the people within range take turns;
///     holding the Third Eye silences them. The mod menu's "NPC sound" switches it off (no work is done then).
/// TAKING TURNS: one sound every 300–400 ms (random), nearest first, round and round (Haru: "if 2 items played together the
/// sound will mix and it'll play like mono, let's randomize so every 300 ms, 400 ms play one of them so they don't enter in
/// each other"; both samples have their energy in the first 0.2 s), and the same spot at most every
/// <see cref="RepeatMs"/> (one person alone would otherwise beep three times a second).
///   - ACTIONS always (Haru, 2026-10-19: "a sighted player can see the jump and climb things … so a player knows with no
///     beacon or anything"): every entry of the scanner's Actions list Joker can walk to — its own walk rule — within range
///     takes turns, walking or with the Third Eye; one sound for them all (Haru: "one sound for all the actions").
///   - In a Palace, only what the minimap draws: a treasure or an action still under the fog is silent, as the scanner leaves
///     it out (<see cref="Shown"/>; Haru, 2026-10-27).
/// Shadows, loot and actions only in the Metaverse; people in both worlds.
/// MEMENTOS: the items lying on the road (MementosFloor's pickups not yet taken) take turns ALWAYS, Third Eye or not (Haru,
/// 2026-10-23: "we'll make the item sounds turn on by defalte in mementos since you need to drive on them to get them").
/// Sounds: P4G's shadowsound-001 (a Shadow), goldhand-001 (a Treasure Demon), Haru's itemBeacon (loot) and npcBeacon (a person),
/// Claude's actionSound (an action; tools\make_action_sound.py, Haru's pick of two).
/// The Shadows LIST reaches farther (<see cref="ListRange"/>): Haru — "the sound play from 20 meter but the pathfinder can
/// see from 35". Placed like the route beacon: left / right against the camera, muffled and quieter behind. Positions from
/// <see cref="Shadows"/>, <see cref="LootSpots"/> and the live NPC array (free reads) on this component's own thread;
/// nothing here speaks.
/// ⚠ Haru's first listen: "overwhelming" at 35 m with a flat 30–100 % volume — now 20 m, a far spot 30 dB under a near one
/// (<see cref="Loudness"/>) and a lower top volume.
/// SHADOWS SEEING JOKER (Haru, 2026-10-17: "make the shadows make another sound when they face you like p4g … a setting …
/// only third eye, only third eye and when they face you and chase you, and everywhere"): a Shadow that FACES Joker or
/// CHASES him (<see cref="ShadowFacing"/>, on his floor) plays its sound pitched up x1.35, as P4G's radar did. The mod
/// menu's "Shadow sounds" (<see cref="ShadowMode"/>) says when Shadows sound without a selection: with the Third Eye only, or
/// always; and its "Shadows facing or chasing you" (<see cref="SeenOn"/>, default on — Haru, 2026-10-18: "a toggle below it
/// and default on") lets the ones seeing Joker sound without the Third Eye too, pitched up.
/// STAIRS (Haru, 2026-11-01: "make a sound for stares up and down so it won't confuze"): three wooden steps, rising for up and
/// falling for down. A flight's end on Joker's floor within <see cref="StairsHearCm"/> takes its turn with the others, as an
/// action does; a Stairs row of the scanner plays it once; and starting up or down a slope plays it from the way he goes
/// (<see cref="StairsCue"/>). Their own row in the Sounds; the wall sounds leave stairs to it while it is on.
/// MEMENTOS (Haru, 2026-10-23): the Shadows sound always there, whatever "Shadow sounds" says, and the items and flowers lying
/// on the road take turns always — the car takes them by driving through them; the chests with them (2026-10-25: listed with
/// the items now, opened from the car at their dead end).
/// </summary>
internal sealed class SpotSounds
{
    internal const string ShadowFile = "shadowsound-001.wav", TreasureFile = "goldhand-001.wav", LootFile = "itemBeacon.wav", NpcFile = "npcBeacon.wav",
                          ActionFile = "actionSound.wav", StairsUpFile = "stairsUp.wav", StairsDownFile = "stairsDown.wav", WayFile = "wayOut.wav",
                          LaserFile = "laserHum.wav", LaserWallFile = "laserWall.wav";
    // HAZARDS (Haru, 2026-11-03: "the game make yes but it's faint, so with the third eye we put another sound ... like the sighted experyence where withouth
    // third eye they see it faintly and with see it clearly"): while the Third Eye is held, every laser on within HazardRange hums from the nearest point of
    // its line, back to back; one with a way through (Slide, Jump) and one without each have their own (tools\make_laser_sounds.py; RMS 0.148 and 0.242,
    // set near the action sound's loudness). Only once the game has shown lasers (Native.Beams.Shown), only what the minimap shows.
    internal const float LaserGain = 0.36f, LaserWallGain = 0.22f, HazardRange = 1500f, HazardFloorCm = 300f;
    private const long HazardReadMs = 300;
    internal const float StairsGain = 0.8f, WayGain = 0.8f;
    // THE TOP-DOWN MAP CURSOR (Ear; Haru, 2026-11-25: "always north and 10 is good"): heard at the cursor, everything within CursorRange of it takes its
    // turn - the treasures and the people both, every Shadow near it, the hazards once shown - and JOKER himself ("You"), wherever he stands
    // (YouReach for his loudness), once the cursor is YouNearCm from him
    internal const float CursorRange = 1000f, YouReach = 3000f, YouNearCm = 150f, YouGain = 0.5f;
    private const int YouRepeatMs = 3000;
    private const float WayNewRate = 1.5f;   // a way into the unexplored: a fifth higher
    private const float StairsHearCm = 1200f, StairsFloorCm = 200f;
    private const int StairsKeys = 200_000;
    // Right next to Joker, before the player's volume. itemBeacon is ~4.6x quieter than the Shadow sample (RMS 0.035 / 0.163),
    // npcBeacon quieter still (RMS 0.027, peak 0.37); actionSound RMS 0.089, peak 0.5, brighter — set near the loot's level.
    internal const float TargetGain = 0.4f, TreasureGain = 0.6f, LootGain = 1.8f, NpcGain = 2.0f, ActionGain = 0.6f;
    /// <summary>How far the Shadows LIST reaches (cm): the minimap's own reach — it drew a Shadow 33 m away and none at 36 or 41 m
    /// (West Building 1F, 2026-09-28).</summary>
    internal const float ListRange = 3500f;
    /// <summary>How far a spot is HEARD (cm) — on select and with the Third Eye: Haru, 2026-09-28, "make it 20 meter" (35 m of
    /// sounds was overwhelming).</summary>
    internal const float SoundRange = 2000f;
    // MEMENTOS: the Shadows from twice as far (Haru, 2026-10-23: "we want to hear the shadows and dowrs from farther plaice for
    // the same reason as items" — the car's speed), the same loudness curve stretched over it
    internal const float MementosShadowRange = 4000f;
    private const float EdgeDecibels = 30f;   // how much quieter a spot at the edge of the range is than one at Joker's side
    private const int TurnMinMs = 300, TurnMaxMs = 400;   // one loot / person sound every 300–400 ms (Haru)
    private const int TakingTurns = 8;                    // the nearest this many loot spots / people share the turns
    private const int RepeatMs = 1500;                    // the same spot plays again at most this often
    // MEMENTOS: the car is fast (Haru, 2026-10-23: "increase the loop for all the items and actions sound so you can react
    // fastly") — a sound every 150–200 ms, the same spot again after 600 ms
    private const int FastTurnMinMs = 150, FastTurnMaxMs = 200, FastRepeatMs = 600;
    private const float StampRate = 0.75f;                // a stamp podium: the item sound a fourth lower
    private const float SeenFloorCm = 250f;               // a Shadow sees Joker only on his own floor
    private const long SeenHoldMs = 400;                  // facing flickers at the cone's edge: hold "sees you" this long

    internal const int OnlyThirdEye = 0, Always = 1;
    // A NEW key for the two-way setting: the three-way one's "1" ("Third Eye, and when one faces or chases you" — Haru's
    // choice, 2026-10-17) would read as "Always" now; that choice is "Only with the Third Eye" + the toggle, both defaults.
    internal const string ShadowModeKey = "shadow_sound_mode", SeenKey = "shadow_seen";
    internal static readonly string[] ShadowModeNames = { "Only with the Third Eye", "Always" };
    internal static int ShadowMode => Math.Clamp(ModSettings.GetInt(ShadowModeKey, Defaults.ShadowSounds), OnlyThirdEye, Always);
    internal static bool SeenOn => ModSettings.GetBool(SeenKey, Defaults.ShadowsSeeingYou);

    /// <summary>Far = low, near = high (Haru): the gain falls evenly in DECIBELS with the distance — 1 beside Joker, 1/31 at
    /// <see cref="SoundRange"/> — which the ear hears as a steady rise while a thing comes closer.</summary>
    internal static float Loudness(float distance) => MathF.Pow(10f, -EdgeDecibels / 20f * Math.Clamp(distance / SoundRange, 0f, 1f));
    private const int NoRepeat = 44100 * 60;   // a one-shot plays ONCE: a minute's gap before the loop would come round

    /// <summary>One kind's voices: the one-shot for a selection, and the Third Eye pool (each voice keyed by what it plays for:
    /// a Shadow's slot, a loot spot's object id, a person's FBN id; -1 = free).</summary>
    private sealed class Voices
    {
        public readonly BeaconVoice Target;
        public readonly BeaconVoice[] Eye;
        public readonly int[] Keys;
        public readonly long[] EndsAt;   // a one-shot eye voice (loot, people): when its sample has played
        public readonly float Gain;
        public float Reach = SoundRange;   // the distance its loudness curve runs over
        public bool FixedReach;            // kept in the map cursor too (Joker: heard from anywhere)
        public readonly ModSound Sound;
        public Voices(string file, int eyeVoices, float gain, ModSound sound)
            : this(BeaconVoice.TryLoadMono(file, out var m) ? m : Array.Empty<float>(), eyeVoices, gain, sound) { }
        public Voices(float[] mono, int eyeVoices, float gain, ModSound sound)
        {
            (Target, Gain, Sound) = (Voice(mono), gain, sound);
            Eye = new BeaconVoice[eyeVoices];
            Keys = new int[eyeVoices];
            EndsAt = new long[eyeVoices];
            for (int i = 0; i < eyeVoices; i++) { Eye[i] = Voice(mono); Keys[i] = -1; }
        }
        public long Length => Target.Frames * 1000L / NavAudio.Format.SampleRate;
    }

    private static SpotSounds? _inst;
    private readonly Voices[] _kinds;   // indexed by SpotKind, then [Seen]
    private const int Seen = 10;        // the Shadow sound pitched up: a Shadow facing or chasing Joker
    private readonly ShadowFacing.Chase _chase = new();
    private readonly Dictionary<int, long> _seenUntil = new();
    private readonly List<Shadows.Symbol> _symbols = new();
    private readonly Random _random = new();

    private readonly object _lock = new();
    private SpotKind _targetKind;
    private int _targetKey = -1;
    private float _targetX, _targetY, _targetZ;   // a loot spot's or a person's position (a Shadow's is read live by its slot)
    private long _targetUntil;

    internal SpotSounds()
    {
        _kinds = new[]
        {
            new Voices(ShadowFile, 6, TargetGain, ModSound.Shadow),
            new Voices(TreasureFile, 2, TreasureGain, ModSound.TreasureDemon),
            new Voices(LootFile, 3, LootGain, ModSound.Loot),
            new Voices(NpcFile, 3, NpcGain, ModSound.Npc),
            new Voices(ActionFile, 3, ActionGain, ModSound.Action),
            new Voices(ShadowFacing.PitchUp(BeaconVoice.TryLoadMono(LootFile, out var l) ? l : Array.Empty<float>(), StampRate),
                       3, LootGain, ModSound.Loot),
            new Voices(StairsUpFile, 2, StairsGain, ModSound.Stairs),
            new Voices(StairsDownFile, 2, StairsGain, ModSound.Stairs),
            new Voices(WayFile, 1, WayGain, ModSound.WayOut),
            new Voices(ShadowFacing.PitchUp(BeaconVoice.TryLoadMono(WayFile, out var wn) ? wn : Array.Empty<float>(), WayNewRate), 1, WayGain, ModSound.WayOut),
            new Voices(ShadowFacing.PitchUp(BeaconVoice.TryLoadMono(ShadowFile, out var s) ? s : Array.Empty<float>(), ShadowFacing.SeenRate),
                       6, TargetGain, ModSound.Shadow) { FixedReach = true },   // a Shadow seeing Joker keeps its walking loudness in the cursor
            new Voices(LaserFile, 4, LaserGain, ModSound.Hazard) { Reach = HazardRange },
            new Voices(LaserWallFile, 4, LaserWallGain, ModSound.Hazard) { Reach = HazardRange },
            new Voices(MenuSounds.YouSamples(), 1, YouGain, ModSound.CursorYou) { Reach = YouReach, FixedReach = true },
        };
        _cueUp = Voice(BeaconVoice.TryLoadMono(StairsUpFile, out var cu) ? cu : Array.Empty<float>());
        _cueDown = Voice(BeaconVoice.TryLoadMono(StairsDownFile, out var cd) ? cd : Array.Empty<float>());
        _inst = this;
        new Thread(Run) { IsBackground = true, Name = "P5RAccess.SpotSounds" }.Start();
    }

    private static BeaconVoice Voice(float[] mono)
    {
        var v = new BeaconVoice(NavAudio.Format, mono) { Muffle = BackMuffle.Strong };
        NavAudio.AddInput(v);   // once, at startup: never an input added to a live mixer
        return v;
    }

    /// <summary>The scanner selected a spot (a Shadow by its slot, loot by its object id, a person by FBN id) at world (x, y, z),
    /// Joker at (px, py, pz): its sound, once, from where it is.</summary>
    internal static void Target(SpotKind kind, int key, float x, float y, float z, float px, float py, float pz)
    {
        var me = _inst;
        if (me == null) return;
        var voices = me._kinds[(int)kind];
        Camera.Request();
        lock (me._lock)   // the same lock as a tick: a tick going quiet must not silence a selection made meanwhile
        {
            // heard at the ear: Joker, or the map cursor with the scanner inside it (the caller passes its spot)
            bool atCursor = Ear.Cursor != null;
            (me._yaw, me._cursorReach) = (Ear.YawFor(atCursor), atCursor ? CursorRange : 0f);
            foreach (var k in me._kinds) if (k != voices) k.Target.Playing = false;
            (me._targetKind, me._targetKey, me._targetX, me._targetY, me._targetZ) = (kind, key, x, y, z);
            me._targetUntil = Environment.TickCount64 + voices.Length + 100;
            me.Place(voices.Target, x - px, y - py, z - pz, voices);
            voices.Target.GapFrames = NoRepeat;
            voices.Target.Playing = true;
            voices.Target.Restart();
            NavAudio.SetWant(me, true);
        }
    }

    private void Run()
    {
        while (true)
        {
            Thread.Sleep(25);
            try { lock (_lock) Tick(); }
            catch (Exception ex) { LogError($"[SpotSounds] {ex.GetType().Name}: {ex.Message}"); lock (_lock) Silence(); Thread.Sleep(1000); }
        }
    }

    private long _nextRefresh, _nextShadowRead;
    private const int ShadowReadMs = 45;   // every other 25 ms tick

    /// <summary>Runs under <see cref="_lock"/>.</summary>
    private void Tick()
    {
        bool targetOn = _targetKey >= 0 && Environment.TickCount64 < _targetUntil;
        bool eye = Field.ThirdEyeHeld();
        // the top-down map cursor is the ear (Ear): heard there, north ahead, everything near it takes its turn
        var cursorAt = Ear.Cursor;
        bool cursor = cursorAt != null, fogged = cursor && Ear.CursorInFog;   // in the unexplored: only Joker, and a Shadow seeing him
        bool people = (!eye || cursor) && SoundSettings.Gain(ModSound.Npc) > 0f;   // people sound while walking normally, and around the cursor
        bool actions = SoundSettings.Gain(ModSound.Action) > 0f;       // actions with or without the Third Eye
        bool stairsOn = SoundSettings.Gain(ModSound.Stairs) > 0f;
        bool known = Field.TryGetCurrent(out int major, out int minor, out int div);
        // MEMENTOS (Haru, 2026-10-23): the items and flowers on the road always ("you need to drive on them to get them"), and
        // the Shadows always ("make shadows sound always play in mementos") — each still under its own volume
        bool mementos = known && WalkMap.IsAssembled(major);
        int mode = mementos || cursor ? Always : ShadowMode;
        bool seenOn = SeenOn;
        bool roadItems = mementos && SoundSettings.Gain(ModSound.Loot) > 0f;
        if (!targetOn && !eye && !cursor && !people && !actions && !stairsOn && !roadItems && mode == OnlyThirdEye && !seenOn) { Silence(); return; }

        // Only in the field, with the game in front, Joker free to move (no menu, talk or scene) and found. Shadows exist
        // only in the Metaverse, and are read only when a Shadow sound can play.
        if (!Field.JokerCanMove() || !known) { Silence(); return; }
        bool shadowTarget = targetOn && _targetKind is SpotKind.Shadow or SpotKind.TreasureDemon;
        // The Shadow table is read every OTHER tick (50 ms; review, 2026-10-17: the whole Palace walk read it every 25 ms) — the
        // voices are still placed every tick, from Joker's and the camera's fresh positions.
        if (!(eye || shadowTarget || mode == Always || seenOn) || !Field.IsMetaverse(major)) _symbols.Clear();
        else if (Environment.TickCount64 >= _nextShadowRead)
        {
            _nextShadowRead = Environment.TickCount64 + ShadowReadMs;
            if (!Shadows.TryGet(_symbols)) _symbols.Clear();
        }
        if (!Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float jx, out float jy, out float jz))
        {
            // The handle belongs to the scanner: ask it to catch up (idle-only), as the walls do — at most once a second, this
            // thread now runs whenever people can sound.
            if (Environment.TickCount64 >= _nextRefresh) { _nextRefresh = Environment.TickCount64 + 1000; FieldNavigator.RequestRefresh(); }
            Silence();
            return;
        }
        Camera.Request();
        // where it is heard from: Joker, or the cursor (Joker's own place still decides who sees him)
        var (px, py, pz) = cursorAt is { } ca ? (ca.X, ca.Y, ca.Z) : (jx, jy, jz);
        (_yaw, _cursorReach) = (Ear.YawFor(cursor), cursor ? CursorRange : 0f);
        float hear = cursor ? CursorRange : SoundRange;

        // The selection: a Shadow followed by its slot while its sound plays (gone = silent); loot, stamps and people stay put
        // (a stamp fell to the Shadow branch: cut in 25 ms, or following a Shadow of its index — review, 2026-10-23).
        if (targetOn)
        {
            var voices = _kinds[(int)_targetKind];
            (float X, float Y, float Z)? at = _targetKind is SpotKind.Loot or SpotKind.Npc or SpotKind.Stamp or SpotKind.StairsUp or SpotKind.StairsDown or SpotKind.WayOut or SpotKind.WayNew or SpotKind.Laser or SpotKind.LaserWall or SpotKind.You ? (_targetX, _targetY, _targetZ)
                : _symbols.FindIndex(s => s.Slot == _targetKey) is int t && t >= 0 ? (_symbols[t].X, _symbols[t].Y, _symbols[t].Z) : null;
            if (at is { } p) Place(voices.Target, p.X - px, p.Y - py, p.Z - pz, voices);
            else { voices.Target.Playing = false; _targetKey = -1; targetOn = false; }
        }
        else foreach (var k in _kinds) k.Target.Playing = false;

        float Dist(float x, float z) => MathF.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
        long now = Environment.TickCount64;
        float shadowReach = mementos ? MementosShadowRange : SoundRange;
        _kinds[(int)SpotKind.Shadow].Reach = _kinds[(int)SpotKind.TreasureDemon].Reach = _kinds[Seen].Reach = shadowReach;
        // in the cursor: the Shadows near IT - and, wherever it is, every one that sees JOKER within his own reach: the game runs on while the cursor
        // is open, so a Shadow coming for him is heard from where it is, pitched up, whatever the cursor is looking at
        float FromJoker(float x, float z) => MathF.Sqrt((x - jx) * (x - jx) + (z - jz) * (z - jz));
        var shadows = _symbols.Select(s => (key: s.Slot, s.X, s.Y, s.Z, d: Dist(s.X, s.Z), s.TreasureDemon, seen: seenOn && Sees(s, jx, jy, jz, now)))
                              .Where(n => (cursor ? !fogged && n.d <= CursorRange || n.seen && FromJoker(n.X, n.Z) <= shadowReach : n.d <= shadowReach)
                                          && (eye || mode == Always || n.seen))
                              .OrderBy(n => n.d).ToList();
        _chase.Keep(_symbols.Select(s => s.Slot).ToList());
        foreach (int gone in _seenUntil.Keys.Where(k => !_symbols.Any(s => s.Slot == k)).ToList()) _seenUntil.Remove(gone);
        Follow(_kinds[(int)SpotKind.Shadow], shadows.Where(n => !n.TreasureDemon && !n.seen).Select(n => (n.key, n.X, n.Y, n.Z)).ToList(), px, py, pz);
        // seeing Joker, heard from the cursor's side but as loud as it is near HIM (review: 30 m from the cursor it was at the curve's edge, silent)
        Follow(_kinds[Seen], shadows.Where(n => !n.TreasureDemon && n.seen).Select(n => (n.key, n.X, n.Y, n.Z)).ToList(), px, py, pz, fromStart: true,
               loudFrom: cursor ? (x, z) => MathF.Min(Dist(x, z), FromJoker(x, z)) : null);
        Follow(_kinds[(int)SpotKind.TreasureDemon], shadows.Where(n => n.TreasureDemon).Select(n => (n.key, n.X, n.Y, n.Z)).ToList(), px, py, pz);

        // the lasers near him while the Third Eye is held, each from the nearest point of its line
        bool hazards = (eye || cursor) && !fogged && !mementos && Field.IsMetaverse(major) && SoundSettings.Gain(ModSound.Hazard) > 0f;
        var lasers = hazards ? LasersNear(major, minor, div, px, py, pz, now, cursor ? CursorRange : HazardRange) : NoLasers;
        Follow(_kinds[(int)SpotKind.Laser], lasers.Where(l => !l.wall).Select(l => (l.key, l.X, l.Y, l.Z)).ToList(), px, py, pz);
        Follow(_kinds[(int)SpotKind.LaserWall], lasers.Where(l => l.wall).Select(l => (l.key, l.X, l.Y, l.Z)).ToList(), px, py, pz);

        // Who takes turns: the loot with the Third Eye, the people without it; the actions either way; in Mementos the items
        // and flowers on the road always.
        var floor = mementos ? MementosFloor.For(major, minor) : null;
        var items = roadItems && floor != null
            ? floor.Pickups.Select((p, i) => (p, i)).Where(t => (t.p.OnRoad || t.p.Kind is MementosFloor.PickupKind.Stamp or MementosFloor.PickupKind.Chest) && !t.p.Taken)
                   .Select(t => (kind: t.p.Kind == MementosFloor.PickupKind.Stamp ? SpotKind.Stamp : SpotKind.Loot, key: t.i, t.p.X, t.p.Y, t.p.Z))
            : null;
        var none = Enumerable.Empty<(SpotKind kind, int key, float X, float Y, float Z)>();
        var turns = (items ?? (eye || cursor ? LootSpots.For(major, minor, div).Where(l => Dist(l.X, l.Z) <= hear && LootSpots.Available(l)).Select(l => (kind: SpotKind.Loot, key: l.ObjectId, l.X, l.Y, l.Z)) : none)
                               .Concat(people ? People(major, minor, div).Select(n => (kind: SpotKind.Npc, n.key, n.X, n.Y, n.Z)) : none))
                    .Concat(actions && floor != null ? CarActions(floor)
                        : actions && Field.IsMetaverse(major)
                        ? Actions(major, minor, div, px, py, pz).GroupBy(a => a.key).Select(g => g.MinBy(a => Dist(a.X, a.Z))).Select(a => (kind: SpotKind.Action, a.key, a.X, a.Y, a.Z))
                        : Enumerable.Empty<(SpotKind kind, int key, float X, float Y, float Z)>())
                    .Concat(stairsOn && !mementos && Field.IsMetaverse(major) ? StairsNear(major, minor, py) : Enumerable.Empty<(SpotKind kind, int key, float X, float Y, float Z)>())
                    .Select(n => (n.kind, n.key, n.X, n.Y, n.Z, d: Dist(n.X, n.Z)))
                    .Where(n => n.d <= hear && (n.kind is not (SpotKind.StairsUp or SpotKind.StairsDown) || n.d <= StairsHearCm)
                                && (mementos || n.kind is not (SpotKind.Loot or SpotKind.Action or SpotKind.StairsUp or SpotKind.StairsDown) || Shown(n.kind, n.key, n.X, n.Y, n.Z, major, minor, div)))
                    .OrderBy(n => n.d).Take(TakingTurns).ToList();
        if (fogged) turns.Clear();
        // Joker, heard from the cursor: where the player's body is (a turn of his own, after the nearest things)
        if (cursor && SoundSettings.Gain(ModSound.CursorYou) > 0f && Dist(jx, jz) >= YouNearCm) turns.Add((SpotKind.You, 0, jx, jy, jz, Dist(jx, jz)));
        bool sounding = Sequence(turns, px, py, pz, fast: mementos);

        int shadowCount = _kinds[0].Keys.Count(k => k >= 0) + _kinds[1].Keys.Count(k => k >= 0) + _kinds[Seen].Keys.Count(k => k >= 0);
        int lootCount = turns.Count(n => n.kind is SpotKind.Loot or SpotKind.Stamp), actionCount = turns.Count(n => n.kind == SpotKind.Action);
        int stairsCount = turns.Count(n => n.kind is SpotKind.StairsUp or SpotKind.StairsDown);
        int npcCount = turns.Count(n => n.kind == SpotKind.Npc);
        // starting up or down is JOKER's walk: not while the cursor is the ear (the cue playing ends on time)
        bool cue = stairsOn && !mementos && !cursor && StairsCue(jx, jy, jz, now);
        if (cursor && _cueEnds != 0 && now >= _cueEnds) { _cueUp.Playing = _cueDown.Playing = false; _cueEnds = 0; }
        if (cursor) _trail.Clear();
        if ((shadowCount, lootCount, npcCount, actionCount) != _eyeSounding)   // Claude cannot hear the voices: the log says what plays
        {
            _eyeSounding = (shadowCount, lootCount, npcCount, actionCount);
            LogDebug($"[SpotSounds] {(cursor ? "map cursor" : eye ? "Third Eye" : "walking")}: {shadowCount} Shadow loops ({_kinds[Seen].Keys.Count(k => k >= 0)} seeing Joker); taking turns: {lootCount} treasures, {npcCount} people, {actionCount} actions, {stairsCount} stairs ({string.Join(", ", turns.Select(n => $"{n.kind} {n.d / 100f:F0} m"))})");
        }
        int hazardCount = _kinds[(int)SpotKind.Laser].Keys.Count(k => k >= 0) + _kinds[(int)SpotKind.LaserWall].Keys.Count(k => k >= 0);
        if (hazardCount != _hazardsSounding)
        {
            _hazardsSounding = hazardCount;
            LogDebug($"[SpotSounds] lasers sounding: {hazardCount} ({string.Join(", ", lasers.Select(l => $"{(l.wall ? "wall" : "way through")} {l.d / 100f:F0} m"))})");
        }
        NavAudio.SetWant(this, targetOn || shadowCount > 0 || sounding || cue || hazardCount > 0);
    }

    // ── the lasers (Native.Beams), read every HazardReadMs: the beams' rows and the laser lines' records are a few hundred reads ──
    private static readonly List<(bool wall, int key, float X, float Y, float Z, float d)> NoLasers = new();
    private List<(int Key, BeamLine.Beam Beam)> _lasers = new();
    private List<Cameras.Camera> _cameras = new();
    private (int, int) _lasersField = (-1, -1);
    private long _lasersAt;
    private int _hazardsSounding;

    private List<(bool wall, int key, float X, float Y, float Z, float d)> LasersNear(int major, int minor, int div, float px, float py, float pz, long now, float range)
    {
        if (_lasersField != (major, minor) || now - _lasersAt >= HazardReadMs)
        {
            _lasers = Beams.Shown ? Beams.Live(major, minor) : new();
            // KANESHIRO'S CAMERAS with the Third Eye, the lasers' own sounds (Haru, 2026-11-11: "make it only in the third eye with the same sounds as the
            // lazer"): from the nearest point of each spot that is ON now — a trap camera's the wall's, the others' the way through; silent while one is off
            _cameras = Cameras.Shown ? Cameras.Read().Where(c => c.On).ToList() : new();
            (_lasersField, _lasersAt) = ((major, minor), now);
        }
        var near = new List<(bool wall, int key, float X, float Y, float Z, float d)>();
        foreach (var c in _cameras)
        {
            if (MathF.Abs(c.Y - py) > HazardFloorCm) continue;
            var p = Cameras.Nearest(c, new(px, pz));
            float d = MathF.Sqrt((p.X - px) * (p.X - px) + (p.Y - pz) * (p.Y - pz));
            bool wall = c.Kind == Cameras.Kind.Trap;
            if (d <= range && Shown(wall ? SpotKind.LaserWall : SpotKind.Laser, Cameras.Key + c.Row, p.X, c.Y, p.Y, major, minor, div))
                near.Add((wall, Cameras.Key + c.Row, p.X, c.Y, p.Y, d));
        }
        foreach (var (key, b) in _lasers)
        {
            if (MathF.Abs(b.Y - py) > HazardFloorCm) continue;
            var p = BeamLine.NearestOnCentre(b, new(px, pz));
            float d = MathF.Sqrt((p.X - px) * (p.X - px) + (p.Y - pz) * (p.Y - pz));
            var kind = b.CanPass ? SpotKind.Laser : SpotKind.LaserWall;
            if (d <= range && Shown(kind, key, p.X, b.Y, p.Y, major, minor, div)) near.Add((!b.CanPass, key, p.X, b.Y, p.Y, d));
        }
        return near.OrderBy(n => n.d).ToList();
    }

    /// <summary>The flights' ends on Joker's floor: the foot of one going up, the top of one going down (CorridorGuide's spots).</summary>
    private static IEnumerable<(SpotKind kind, int key, float X, float Y, float Z)> StairsNear(int major, int minor, float py)
    {
        var s = CorridorGuide.Stairs;
        if (s.Major != major || s.Minor != minor) yield break;
        for (int i = 0; i < s.Spots.Length; i++)
            if (MathF.Abs(s.Spots[i].Y - py) < StairsFloorCm)
                yield return (s.Up[i] ? SpotKind.StairsUp : SpotKind.StairsDown, StairsKeys + i, s.Spots[i].X, s.Spots[i].Y, s.Spots[i].Z);
    }

    // ── starting up or down a flight: the height changing as he walks ─────────────────────────────────────────────────────
    private readonly BeaconVoice _cueUp, _cueDown;
    private readonly Queue<(long T, float X, float Y, float Z)> _trail = new();
    private int _going;              // 1 up, -1 down, 0 level
    private long _slopedAt, _cueEnds;
    private const long TrailMs = 450, LevelAfterMs = 700;
    private const float TrailMinCm = 30f, SlopeShare = 0.35f, TrailJumpCm = 500f;   // 5 m within the trail's 0.45 s: faster than a run

    /// <summary>Plays the stairs sound once when Joker starts up or down (a rise of 35 % or more over the last 0.45 s), from the way
    /// he is going, above or below with 3D sound; level for 0.7 s ends the flight. True while it sounds.</summary>
    private bool StairsCue(float px, float py, float pz, long now)
    {
        _trail.Enqueue((now, px, py, pz));
        while (now - _trail.Peek().T > TrailMs) _trail.Dequeue();
        var (t0, x0, y0, z0) = _trail.Peek();
        float dx = px - x0, dy = py - y0, dz = pz - z0, flat = MathF.Sqrt(dx * dx + dz * dz);
        // faster than any run is no flight of stairs: a teleport, or 153_9's scripted swing parking Joker under the hall (20 m and a 12 m
        // drop at once: "going down" played mid-swing, 2026-11-06) — the trail starts over from here
        if (flat > TrailJumpCm)
        {
            _trail.Clear();
            _trail.Enqueue((now, px, py, pz));
            return _cueEnds != 0;
        }
        int going = now - t0 >= TrailMs / 2 && flat >= TrailMinCm && MathF.Abs(dy) >= flat * SlopeShare ? MathF.Sign(dy) : 0;
        if (going != 0) _slopedAt = now;
        else if (_going != 0 && now - _slopedAt >= LevelAfterMs) _going = 0;
        if (going != 0 && going != _going)
        {
            _going = going;
            var voice = going > 0 ? _cueUp : _cueDown;
            (going > 0 ? _cueDown : _cueUp).Playing = false;
            float scale = 100f / MathF.Max(flat, 1f);
            var (az, el) = Camera.Direction(dx * scale, dy * scale, dz * scale);
            voice.Place(StairsGain * SoundSettings.Gain(ModSound.Stairs), az, el);
            voice.GapFrames = NoRepeat;
            voice.Playing = true;
            voice.Restart();
            _cueEnds = now + voice.Frames * 1000L / NavAudio.Format.SampleRate + 50;
            LogDebug($"[SpotSounds] stairs cue: going {(going > 0 ? "up" : "down")} at ({px:F0}, {py:F0}, {pz:F0})");
        }
        if (_cueEnds != 0 && now >= _cueEnds) { _cueUp.Playing = _cueDown.Playing = false; _cueEnds = 0; }
        return _cueEnds != 0;
    }

    // ── the fog (a Palace): a treasure or an action the minimap does not draw yet makes no sound, as the scanner does not list
    // it (Haru, 2026-10-27: "some things are behind unexplored but we're showing them, we don't want that"); each asked again
    // every FogMs, not every 25 ms tick (an area's flag is two or three memory reads)
    private readonly Dictionary<(SpotKind, int), (bool Shown, long Until)> _shown = new();
    private (int, int, int) _shownField = (-1, -1, -1);
    private const long FogMs = 500;

    private bool Shown(SpotKind kind, int key, float x, float y, float z, int major, int minor, int div)
    {
        if (_shownField != (major, minor, div)) { _shown.Clear(); _shownField = (major, minor, div); }
        long now = Environment.TickCount64;
        if (_shown.TryGetValue((kind, key), out var known) && now < known.Until) return known.Shown;
        bool shown = PalaceMap.For(major, minor, div) is not { } pm || pm.Shows(x, y, z);
        _shown[(kind, key)] = (shown, now + FogMs);
        return shown;
    }

    // ── people (both worlds): the live NPC array matched to the field's placements — the scanner's own N P Cs rule ─────────
    private readonly Dictionary<int, Field.LiveNpc> _live = new();
    private (int, int, int, int, int) _peopleField = (-1, -1, -1, -1, -1);
    private readonly Dictionary<int, (float X, float Y, float Z)> _placements = new();
    // The crowd is read every PeopleEveryMs, not every 25 ms tick (a street's NPC array is hundreds of reads), and whether the
    // scanner lists a name is asked once per name per field (full review, 2026-10-26).
    private readonly List<(int key, float X, float Y, float Z)> _people = new();
    private readonly Dictionary<(int NameId, bool Listen, bool Prompts), bool> _nameListed = new();
    private long _peopleAt;
    private const long PeopleEveryMs = 150;

    private List<(int key, float X, float Y, float Z)> People(int major, int minor, int div)
    {
        Field.TryGetFieldEvent(out int evMajor, out int evMinor);
        if (_peopleField != (major, minor, div, evMajor, evMinor))
        {
            _placements.Clear();
            // a field event's own people first (they win where both place one FBN id), as the scanner's (FieldNavigator.Rebuild):
            // the Kamoshida investigation's were never sounded (2026-10-27)
            if (evMajor > 0)
                foreach (var (id, x, y, z) in FieldTargets.LoadFieldEvent(evMajor, evMinor, div, Array.Empty<FieldTarget>()).Npcs) _placements.TryAdd(id, (x, y, z));
            foreach (var (id, x, y, z) in FieldTargets.LoadNpcs(major, minor, div)) _placements.TryAdd(id, (x, y, z));
            _peopleField = (major, minor, div, evMajor, evMinor);
            _nameListed.Clear();
            _peopleAt = 0;
        }
        long now = Environment.TickCount64;
        if (now - _peopleAt < PeopleEveryMs) return _people;
        _peopleAt = now;
        _people.Clear();
        if (!Field.TryGetLiveNpcs(_live)) return _people;
        foreach (var (id, live) in _live)
        {
            if (!_placements.TryGetValue(id, out var spot)) continue;
            // a given name (the bandit) depends on his state, not his name id: asked each time (FieldNavigator.GivenName)
            bool listed;
            if (FieldNavigator.GivenName(live) != null) listed = true;
            else if (!_nameListed.TryGetValue((live.NameId, live.Listen, live.Prompts), out listed))
                _nameListed[(live.NameId, live.Listen, live.Prompts)] = listed = FieldNavigator.ListedNpcName(live) != "";
            if (!listed) continue;
            if (WalkMap.IsAssembled(major) && !live.Shown) continue;   // a Mementos rest area: only the party member shown
            var at = FieldNavigator.PlaceOf(live, spot);
            _people.Add((id, at.X, at.Y, at.Z));
        }
        return _people;
    }

    // ── actions (the Metaverse): the scanner's Actions entries Joker can walk to, by the scanner's own walk rule ────────────
    private FieldNavigator.PlaceSet? _actionsFor;
    private WalkMap? _actionsMap;
    private WalkMap.DistanceField? _actionsField;
    private readonly List<(int key, float X, float Y, float Z)> _actions = new();
    private long _nextPlacesAsk;

    /// <summary>
    /// The spots of the Actions category (the scanner's <see cref="FieldNavigator.Places"/>: an action, not an exit or a door)
    /// that Joker can walk to — <see cref="FieldNavigator.WalkTo"/> over the walking distances from where he stands, on the
    /// shared map (<see cref="WalkMap.For"/> carries the locked doors the Flow worker closed). Keyed by the scanner entry (a
    /// jump's spots share one). Being connected does not change while he walks on the same piece of ground, so the set is
    /// kept while his cell is in the distance field it came from, and found again when he leaves it (a jump, a climb, a
    /// door), when the list is published again or the map changes. Empty while he is off the map (in mid-jump).
    /// </summary>
    private List<(int key, float X, float Y, float Z)> Actions(int major, int minor, int div, float px, float py, float pz)
    {
        var places = FieldNavigator.Places;
        if ((places.Major, places.Minor, places.Div) != (major, minor, div))
        {
            // the list is the scanner's: ask it to catch up (idle-only), at most once a second
            if (Environment.TickCount64 >= _nextPlacesAsk) { _nextPlacesAsk = Environment.TickCount64 + 1000; FieldNavigator.RequestRefresh(); }
            _actions.Clear();
            _actionsFor = null;
            return _actions;
        }
        var map = WalkMap.For(major, minor);
        var joker = new System.Numerics.Vector3(px, py, pz);
        if (map != null && ReferenceEquals(places, _actionsFor) && ReferenceEquals(map, _actionsMap) && _actionsField is { } known
            && map.TrySnap(joker, out var cell) && known.Dist.ContainsKey(cell)) return _actions;

        (_actionsFor, _actionsMap) = (places, map);
        _actions.Clear();
        _actionsField = map?.DistancesFrom(joker);
        if (map == null || _actionsField == null) return _actions;
        foreach (var p in places.Spots)
            if (p.IsAction && !p.IsExit && !p.IsDoor && !FieldNavigator.LandsNowhere(map, p.Pair)
                && FieldNavigator.WalkTo(map, _actionsField, new(p.X, p.Y, p.Z), action: true) != null)
                _actions.Add((p.Thing, p.X, p.Y, p.Z));
        return _actions;
    }

    /// <summary>Keep each looping voice on the Shadow it already follows (no jumps), give new ones the free voices.</summary>
    /// <param name="loudFrom">The distance a voice's loudness takes, by its spot (x, z); null: from the ear, as its direction.</param>
    private void Follow(Voices voices, List<(int key, float X, float Y, float Z)> near, float px, float py, float pz, bool fromStart = false,
                        Func<float, float, float>? loudFrom = null)
    {
        if (near.Count > voices.Eye.Length) near = near.Take(voices.Eye.Length).ToList();   // the nearest ones
        for (int v = 0; v < voices.Eye.Length; v++)
            if (voices.Keys[v] >= 0 && !near.Any(n => n.key == voices.Keys[v])) { voices.Eye[v].Playing = false; voices.Keys[v] = -1; }
        foreach (var (key, x, y, z) in near)
        {
            int v = Array.IndexOf(voices.Keys, key);
            if (v < 0)
            {
                v = Array.IndexOf(voices.Keys, -1);
                if (v < 0) continue;
                voices.Keys[v] = key;
                voices.Eye[v].Playing = true;
                // out of step with the others; a Shadow that has just seen Joker from the start (it is news)
                voices.Eye[v].Restart(fromStart ? 0 : _random.Next(Math.Max(1, voices.Eye[v].Frames)));
            }
            voices.Eye[v].GapFrames = 0;   // back to back (Haru)
            Place(voices.Eye[v], x - px, y - py, z - pz, voices, loudFrom?.Invoke(x, z));
        }
    }

    /// <summary>Does this Shadow see Joker: facing him or chasing him, on his floor; held <see cref="SeenHoldMs"/> so the
    /// sound does not flicker at the edge of its view. Fed every tick (the chase needs the history). It plays while he stands still too, when
    /// StillHidden has the Shadow unable to see him (Haru, 2026-12-06: "so if a player trying to get closer to the shadow slowly they can hear
    /// the sound when they face him so they can stop and wait till they face away").</summary>
    private bool Sees(Shadows.Symbol s, float px, float py, float pz, long now)
    {
        bool facing = MathF.Abs(s.Y - py) < SeenFloorCm && ShadowFacing.IsFacingYou(s.X, s.Z, s.FacingX, s.FacingZ, px, pz);
        float d = MathF.Sqrt((s.X - px) * (s.X - px) + (s.Z - pz) * (s.Z - pz));
        if (_chase.Update(s.Slot, now, d, facing) || facing) _seenUntil[s.Slot] = now + SeenHoldMs;
        return _seenUntil.TryGetValue(s.Slot, out long until) && now < until;
    }

    private static readonly SpotKind[] TurnKinds = { SpotKind.Loot, SpotKind.Npc, SpotKind.Action, SpotKind.Stamp, SpotKind.StairsUp, SpotKind.StairsDown, SpotKind.You };
    private long _nextTurn;
    private (SpotKind kind, int key) _lastTurn = (SpotKind.Loot, -1);
    private readonly Dictionary<(SpotKind, int), long> _lastPlayed = new();

    /// <summary>A Mementos floor's ACTIONS: where the car can be left while driving, the car itself on foot (the scanner's
    /// Actions; Haru, 2026-10-23: "put the action sound for it").</summary>
    private static IEnumerable<(SpotKind kind, int key, float X, float Y, float Z)> CarActions(MementosFloor.State floor)
    {
        if (!floor.InCar) return floor.Car is { } car ? new[] { (SpotKind.Action, CarKey, car.X, car.Y, car.Z) } : Array.Empty<(SpotKind, int, float, float, float)>();
        return MementosFloor.GetOutSpots(floor).Select((o, i) => (SpotKind.Action, GetOutKey + i, o.X, o.Y, o.Z));
    }
    private const int CarKey = 100_000, GetOutKey = 100_001;

    /// <summary>
    /// Loot / people / actions TAKE TURNS: every 300–400 ms (random; <paramref name="fast"/>, in Mementos: 150–200 ms, a spot again
    /// after 600 ms) the next one after the last played, in order of distance (nearest
    /// first, round and round), plays its sound once from where it is — never two starting together (Haru) — and no spot
    /// again within <see cref="RepeatMs"/>. A sound still playing follows its spot (people walk) and frees its voice when it
    /// is done. True while anything is (or is about to be) sounding.
    /// </summary>
    private bool Sequence(List<(SpotKind kind, int key, float X, float Y, float Z, float d)> spots, float px, float py, float pz, bool fast)
    {
        int repeatMs = fast ? FastRepeatMs : RepeatMs;
        long now = Environment.TickCount64;
        bool playing = false;
        foreach (var kind in TurnKinds)
        {
            var voices = _kinds[(int)kind];
            for (int v = 0; v < voices.Eye.Length; v++)
            {
                if (voices.Keys[v] < 0) continue;
                if (now >= voices.EndsAt[v]) { voices.Eye[v].Playing = false; voices.Keys[v] = -1; continue; }
                playing = true;
                int s = spots.FindIndex(n => n.kind == kind && n.key == voices.Keys[v]);
                if (s >= 0) Place(voices.Eye[v], spots[s].X - px, spots[s].Y - py, spots[s].Z - pz, voices);
            }
        }
        if (spots.Count == 0) return playing;
        if (now < _nextTurn) return true;

        // the next in the round that has rested long enough (from the one after the last played)
        int last = spots.FindIndex(n => (n.kind, n.key) == _lastTurn), pick = -1;
        for (int i = 1; i <= spots.Count && pick < 0; i++)
        {
            int c = (last + i) % spots.Count;
            // Joker's knock in the map cursor rests longer: a reminder of where he stands, not a beat
            if (!_lastPlayed.TryGetValue((spots[c].kind, spots[c].key), out long at) || now - at >= (spots[c].kind == SpotKind.You ? YouRepeatMs : repeatMs)) pick = c;
        }
        if (pick < 0) return true;
        var next = spots[pick];
        var pool = _kinds[(int)next.kind];
        int free = Array.IndexOf(pool.Keys, -1);
        if (free < 0) free = Array.IndexOf(pool.EndsAt, pool.EndsAt.Min());   // all busy: the one closest to done
        pool.Keys[free] = next.key;
        pool.EndsAt[free] = now + pool.Length + 50;
        var voice = pool.Eye[free];
        voice.GapFrames = NoRepeat;
        Place(voice, next.X - px, next.Y - py, next.Z - pz, pool);
        voice.Playing = true;
        voice.Restart();
        _lastTurn = (next.kind, next.key);
        _lastPlayed[_lastTurn] = now;
        if (_lastPlayed.Count > 64) foreach (var k in _lastPlayed.Where(p => now - p.Value > Math.Max(repeatMs, YouRepeatMs)).Select(p => p.Key).ToList()) _lastPlayed.Remove(k);
        _nextTurn = now + (fast ? _random.Next(FastTurnMinMs, FastTurnMaxMs + 1) : _random.Next(TurnMinMs, TurnMaxMs + 1));
        return true;
    }

    // the frame of this tick (Ear): the camera's yaw at Joker, north at the top-down cursor; and there every loudness curve runs over CursorRange
    private float _yaw, _cursorReach;

    /// <summary>From its direction against the ear's frame (the camera, or north in the top-down cursor; above / below too, with 3D sound), muffled
    /// and quieter behind (the beacon's rules), <see cref="Loudness"/> by the distance on the ground.</summary>
    private void Place(BeaconVoice voice, float dx, float dy, float dz, Voices kind, float? loudCm = null)
    {
        var (ahead, _) = Bearing.Relative(_yaw, dx, dz);
        float front = BeaconVoice.Front(ahead);
        var (az, el) = Bearing.Source(_yaw, dx, dy, dz);
        float reach = _cursorReach > 0f && !kind.FixedReach ? _cursorReach : kind.Reach;
        voice.Place(gain: kind.Gain * Loudness((loudCm ?? MathF.Sqrt(dx * dx + dz * dz)) * SoundRange / reach) * (0.6f + 0.4f * front) * SoundSettings.Gain(kind.Sound), az, el);
    }

    private (int, int, int, int) _eyeSounding;

    private void StopEye()
    {
        if (_eyeSounding != (0, 0, 0, 0)) { _eyeSounding = (0, 0, 0, 0); LogDebug("[SpotSounds] sounds off"); }
        foreach (var k in _kinds)
            for (int v = 0; v < k.Eye.Length; v++) { k.Eye[v].Playing = false; k.Keys[v] = -1; }
        (_nextTurn, _lastTurn) = (0, (SpotKind.Loot, -1));
    }

    /// <summary>Runs under <see cref="_lock"/>.</summary>
    private void Silence()
    {
        foreach (var k in _kinds) k.Target.Playing = false;
        _targetKey = -1;
        StopEye();
        _cueUp.Playing = _cueDown.Playing = false;
        _cueEnds = 0;
        _going = 0;
        _trail.Clear();
        _nextShadowRead = 0;   // the first tick back reads the Shadows fresh (a battle or a scene may have changed them)
        NavAudio.SetWant(this, false);
    }
}
