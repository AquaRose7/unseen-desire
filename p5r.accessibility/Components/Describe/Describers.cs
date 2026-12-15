using p5r.accessibility.Components.Navigation;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Describe;

/// <summary>
/// How often a description speaks BY ITSELF — the same four choices as the menu descriptions (<see cref="Looks"/>), a setting of its own.
/// The keys always answer. Haru, 2026-11-27: "like the menu and animation read once each time or off, but the key will be always".
/// </summary>
internal sealed class DescribeMode
{
    private readonly string _modeKey, _seenKey;
    private readonly int _default;
    private readonly object _lock = new();
    private readonly HashSet<string> _session = new();
    private HashSet<string>? _ever;

    internal DescribeMode(string modeKey, string seenKey, int defaultMode) { _modeKey = modeKey; _seenKey = seenKey; _default = defaultMode; }

    internal int Mode
    {
        get => Math.Clamp(ModSettings.GetInt(_modeKey, _default), Looks.Always, Looks.Never);
        set => ModSettings.SetInt(_modeKey, value);
    }

    internal void Reset() => Mode = _default;

    /// <summary>True when the description <paramref name="id"/> should speak now (and records it heard).</summary>
    internal bool Take(string id)
    {
        int mode = Mode;
        lock (_lock)
        {
            _ever ??= new HashSet<string>(ModSettings.GetStrings(_seenKey));
            bool speak = mode switch
            {
                Looks.Always => true,
                Looks.OncePerSession => !_session.Contains(id),
                Looks.OnceEver => !_ever.Contains(id),
                _ => false,
            };
            if (!speak) return false;
            _session.Add(id);
            if (_ever.Add(id)) ModSettings.SetStrings(_seenKey, _ever);
            return true;
        }
    }
}

/// <summary>
/// Y: the PLACE you are in (plan database\plans\2026-11-27-describe-keys.md). Its line from place_looks.txt, written from the area's own
/// models; on entering an area it speaks by itself (the "Place descriptions" setting) once Joker can move there, never over a scene.
/// </summary>
internal static class PlaceDescriptions
{
    internal static readonly DescribeMode Auto = new("place_descriptions", "places_seen", Defaults.PlaceDescriptions);
    private static LookTable? _table;
    private static (int major, int minor, int div)? _pending;   // ZoneTracker thread only (Entered and CanMove run from its Tick)
    private static long _waitSince;                                // ZoneTracker thread only: since when CanMove waits for the attic's pieces

    private static LookTable Table => _table ??= LookFile.Load("place_looks.txt", "[PlaceLooks]");

    /// <summary>The field's line, null when none is written.</summary>
    internal static string? Of(int major, int minor, int div) => Table.Place(major, minor, div);

    /// <summary>The season the city is dressed for today (<see cref="Seasons"/>), null when the date cannot be read.</summary>
    private static string? Season() => GameCalendar.Now() is { Day: > 0 } now ? Seasons.Of(now.Day) : null;   // 0: zeroed during a load

    /// <summary>What the field adds in today's season (Haru, 2026-11-27: the places by season), null when nothing.</summary>
    private static string? SeasonOf(int major, int minor, int div)
        => Table.PlaceKey(major, minor, div) is { } key ? Table.SeasonLine(key, Season()) : null;

    /// <summary>The time of day and the weather the area SHOWS, by the lighting the game has loaded for it (FieldLight; Haru,
    /// 2026-12-01: the evening, the night and the weather); none in the Metaverse, or while the loaded lighting is another area's
    /// (a load, the day change) or cannot be read.</summary>
    private static (string? Time, string[] Weathers) Light(int major, int minor)
    {
        if (major >= 100 || FieldLight.Now() is not { } v || v.Major != major || v.Minor != minor) return (null, Array.Empty<string>());
        return (PlaceVariants.TimeWord(v.Time), PlaceVariants.WeatherWords(v.Weather, GameCalendar.WeatherCode() ?? 0));
    }

    /// <summary>The area's evening / night / weather lines written for now (no season: <see cref="SeasonOf"/> has it).</summary>
    private static List<(string Id, string Text)> LightLines(string key, int major, int minor)
    {
        var (time, weathers) = Light(major, minor);
        return PlaceLines.Additions(Table, key, null, time, weathers);
    }

    /// <summary>Ctrl + Y (and Y with nothing else in front of you): the area's name and its description.</summary>
    internal static void Speak()
    {
        if (!Field.TryGetCurrent(out int major, out int minor, out int div)) return;
        string name = FieldNames.Of(major, minor, div) ?? "";
        string? look = Of(major, minor, div);
        // in a Palace, the room Joker stands in after the area (the room guide's cut: RoomGuide.Map)
        string? room = RoomGuide.Map is { } m && m.Major == major && m.Minor == minor && m.Here is { } here ? RoomLook(major, minor, m.Walk, m.Rooms, here)?.Text : null;
        room ??= StreetLook(major, minor, div);
        string head = name.Length > 0 ? name + ". " : "";
        var light = Table.PlaceKey(major, minor, div) is { } key ? LightLines(key, major, minor) : new List<(string Id, string Text)>();
        // the generic "It is evening, and rain is falling." where the area has no evening / night / weather line of its own; with a time
        // line but no rain line, the rain alone (a night line hid it: the night's review, minor 4)
        string? generic = SceneWeather.Outdoors(major, minor, div, light);
        string? story = StoryPieces.Present(major, minor) is { Count: > 0 } p ? string.Join(" ", p.Select(x => x.Text)) : null;
        string body = string.Join(" ", new[] { look, SeasonOf(major, minor, div) }.Concat(light.Select(l => (string?)l.Text))
            .Concat(new[] { AtticNow(major, minor, div), story, room, generic }).Where(s => s != null));
        Speech.SayAsync(body.Length > 0 ? head + body : head + ModWords.Get("desc.none", "No description yet."));
    }

    /// <summary>In the attic, the pieces the story has put there now (AtticPieces: Haru, 2026-12-01), null elsewhere or none.</summary>
    private static string? AtticNow(int major, int minor, int div)
        => AtticPieces.Here(major, minor, div) && AtticPieces.Present() is { Count: > 0 } now ? string.Join(" ", now.Select(p => p.Text)) : null;

    /// <summary>In the real world, the line anchored in the STREET region Joker stands in (ZoneTracker's own cut: StreetsAt, the
    /// same cache key, so the map is not rebuilt), null when none. Y only - walking into a street says its name, not its look.</summary>
    private static string? StreetLook(int major, int minor, int div)
    {
        var anchors = Table.Anchors(major, minor);
        if (major >= 100 || anchors.Count == 0 || !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float x, out float y, out float z)
            || WalkMap.For(major, minor) is not { } walk) return null;
        var at = new System.Numerics.Vector3(x, y, z);
        if (ZoneTracker.StreetsAt(walk, major, minor, div, FieldNavigator.Places, at) is not { } sm || walk.RegionAt(sm, at) is not { } here) return null;
        foreach (var a in anchors)
            if (walk.RegionAt(sm, new System.Numerics.Vector3(a.X, a.Y, a.Z)) is { } r && r.Id == here.Id) return a.Text;
        return null;
    }

    /// <summary>The room line anchored in <paramref name="room"/> (its point lies in that room of the cut), null when none.</summary>
    internal static LookTable.Anchor? RoomLook(int major, int minor, WalkMap walk, WalkMap.RoomMap rooms, WalkMap.Room room)
    {
        foreach (var a in Table.Anchors(major, minor))
            if (ReferenceEquals(walk.SpaceAt(rooms, new System.Numerics.Vector3(a.X, a.Y, a.Z)), room)) return a;   // a room or a corridor
        return null;
    }

    /// <summary>RoomGuide, on walking into a room (after its own line): the room's look, once, by the "Place descriptions" setting.</summary>
    internal static void RoomEntered(int major, int minor, WalkMap walk, WalkMap.RoomMap rooms, WalkMap.Room room)
    {
        if (RoomLook(major, minor, walk, rooms, room) is { } a && Auto.Take("room:" + a.Key)) Speech.SayEventAsync(a.Text);
    }

    /// <summary>ZoneTracker: a new area (or floor) - its description waits until Joker can move there.</summary>
    internal static void Entered(int major, int minor, int div) => _pending = (major, minor, div);

    /// <summary>ZoneTracker, while Joker can move: the pending area's description, once, by the setting - with what today's season
    /// adds; a season's addition not heard yet is said on its own when the description was (the trees gone gold, once).</summary>
    internal static void CanMove(int major, int minor, int div)
    {
        // a story piece laid out a moment after the arrival line (the Velvet door): said for 3 s after it, once (review, 2026-12-02)
        if (_pending is null && _late is { } w && w.Area == (major, minor, div) && Environment.TickCount64 < w.Until)
        {
            var late = PlaceLines.LatePieces(StoryPieces.Present(major, minor), w.Said, k => Auto.Take($"place:{w.Key}+{k}"));
            if (late.Count > 0) Speech.SayEventAsync(string.Join(" ", late));
            return;
        }
        if (_pending is not { } p || p != (major, minor, div)) return;
        // the attic: its pieces are laid out a moment after Joker can move - wait for them (up to 3 s), or they would be marked heard unsaid
        if (AtticPieces.Here(major, minor, div) && !AtticPieces.Ready())
        {
            long now0 = Environment.TickCount64;
            if (_waitSince == 0) _waitSince = now0;
            if (now0 - _waitSince < 3000) return;
        }
        _waitSince = 0;
        _pending = null;
        if (Table.PlaceKey(major, minor, div) is not { } key || Of(major, minor, div) is not { } look) return;
        // the season, the time of day and the weather add to the line; each one new to the setting is said on its own (the night
        // city once, even after many days there: Haru, 2026-12-01)
        var (time, weathers) = Light(major, minor);
        var adds = PlaceLines.Additions(Table, key, Season(), time, weathers);
        string placeId = "place:" + key;
        bool whole = false;
        string? lines = PlaceLines.OnArrival(look, placeId, adds, id =>
        {
            bool take = Auto.Take(id);
            if (id == placeId) whole = take;
            return take;
        });
        // the attic's pieces (AtticPieces): all of them with the room's line; on a later visit the ones not heard yet (the TV the day it came)
        var pieces = new List<string>();
        if (AtticPieces.Here(major, minor, div))
            foreach (var piece in AtticPieces.Present())
                if (Auto.Take($"place:{key}+{piece.Model:D3}") || whole) pieces.Add(piece.Text);
        // the story's pieces in the city (the Velvet Room's door): the same rule, heard per area; a piece laid a moment later is watched for
        var visit = new HashSet<string>();
        foreach (var piece in StoryPieces.Present(major, minor))
            if (visit.Add(piece.Key) && (Auto.Take($"place:{key}+{piece.Key}") || whole)) pieces.Add(piece.Text);
        _late = (key, (major, minor, div), Environment.TickCount64 + LateWatchMs, visit);
        string said = string.Join(" ", new[] { lines }.Concat(pieces).Where(s => s != null));
        if (said.Length > 0) Speech.SayEventAsync(said);
    }

    /// <summary>ZoneTracker thread only: the arrival just said, watched for a story piece laid out after it.</summary>
    private static (string Key, (int, int, int) Area, long Until, HashSet<string> Said)? _late;
    private const long LateWatchMs = 3000;
}

/// <summary>
/// OBJECT DESCRIPTIONS (Haru, 2026-12-01: "when you walk to the check and it apear it descripe it as well"; plan
/// 2026-12-02-object-descriptions.md): what the thing at a check prompt looks like, from object_looks.txt by the area and the check table's
/// name id. After the prompt's own words the first time (the "Object descriptions" setting); Y while its prompt is up, or while the scanner
/// has it selected.
/// </summary>
internal static class ObjectDescriptions
{
    internal static readonly DescribeMode Auto = new("object_descriptions", "objects_seen", Defaults.ObjectDescriptions);
    private static LookTable? _table;
    private static LookTable Table => _table ??= LookFile.Load("object_looks.txt", "[ObjectLooks]");

    /// <summary>Prompt kinds whose name is the check table's: 1 Examine, 0xB Enter (a shop's prompt), 9 Steal (a Palace's loot: the casino's
    /// present boxes; its name from the Palace check table) - CheckPrompt.TableFor.</summary>
    internal static bool CheckKind(int kind) => kind is 1 or 0xB or 9;

    private static (string Key, string Text)? Of(int id)
        => Field.TryGetCurrent(out int major, out int minor, out _) ? Table.Object(major, minor, id) : null;

    /// <summary>CheckPrompt, as a prompt appears: its look when the setting says it is due now (marks it heard), else null.</summary>
    internal static string? AtPrompt(int kind, int id)
        => CheckKind(kind) && Of(id) is { } look && Auto.Take("object:" + look.Key) ? look.Text : null;

    /// <summary>Y: the thing whose prompt is up, else the one the scanner has selected - "Vending Machine. A tall ..."; null when neither has
    /// a look.</summary>
    internal static string? Here()
    {
        var (kind, id) = CheckPrompt.Current;
        if (CheckKind(kind) && Of(id) is { } up) return $"{CheckPrompt.CurrentName}. {up.Text}";
        if (FieldNavigator.SelectedObject is { } sel && Of(sel) is { } picked) return $"{CheckPrompt.NameOf(1, sel)}. {picked.Text}";
        return null;
    }
}

/// <summary>
/// Y: the PERSON TALKING, as their portrait shows them now. A dialogue page names its portrait (func_4_6: character,
/// expression, outfit - 65535 = picked by the date); the outfit actually drawn is read from the portrait loader's slots
/// (FUN_14161F980 writes slot × 3000 + 0x14294D530: + 6 character, + 8 expression, + 0x0A outfit). The first time a look appears it
/// is said before the line (the "Character descriptions" setting), as a scene's description is.
/// </summary>
internal static unsafe class SpeakerDescriptions
{
    internal static readonly DescribeMode Auto = new("character_descriptions", "characters_seen", Defaults.CharacterDescriptions);
    private const string SilhouetteLook = "A black silhouette, only its outline showing.";
    private const long SlotBase = 0x14294D530;
    private const int SlotStride = 3000, Slots = 5;   // 5 × 3000 bytes end at 0x142950FB8, just before the globals at 0x142950FD8
    private static LookTable? _table;
    private static volatile string? _current;          // the portrait of the message on screen ("Ann. …"), for Y
    private static volatile int _currentCharacter = -1; // … and whose it is (a party member's costume in the Metaverse)
    private static (nint, nint) _message;               // the message (context, record) _current came from - resolver thread only
    private static readonly HashSet<(int, int)> _retried = new();   // resolver thread only

    private static LookTable Table => _table ??= LookFile.Load("speaker_looks.txt", "[SpeakerLooks]");

    /// <summary>DialogueReader's resolver, for every spoken page: the look to say ahead of the line (null: none due), and the current
    /// portrait for Y.</summary>
    internal static string? OnLine(Portrait? portrait, string? speaker, (nint, nint) message, bool firstPage)
    {
        // a page with no portrait keeps its message's (its first page shows it, the pages after it go on); a new message without
        // one has nobody pictured: Y must not name the last dialogue's speaker (review, 2026-11-27) - nor the same message
        // shown again from its first page (the same talk once more: its (context, record) repeats; merge review, 2026-11-27)
        if (portrait is not { } p) { if (firstPage || message != _message) NoPortrait(); return null; }
        _message = message;
        if (p.Silhouette)
        {
            // a black outline the game shows before the speaker is known: nothing of who it is (the spoiler rule)
            string head0 = string.IsNullOrEmpty(speaker) ? "" : speaker + ". ";
            _current = head0 + DescWords.Say(SilhouetteLook);
            _currentCharacter = -1;
            return Auto.Take($"look:silhouette:{p.Character:D3}") ? head0 + DescWords.Say(SilhouetteLook) : null;   // once for each voice
        }
        bool exact = true;
        int outfit = p.Outfit != Portrait.ByDate ? p.Outfit : DrawnOutfit(p, out exact);
        // a first appearance can reach the resolver before the loader has filled its slot (or only an older slot of the same
        // character and group is there: merge review): one short wait, once per portrait
        if ((outfit < 0 || !exact) && p.Outfit == Portrait.ByDate && _retried.Add((p.Character, p.Expression)))
        {
            Thread.Sleep(80);
            int again = DrawnOutfit(p, out bool exactNow);
            if (again >= 0 && (exactNow || outfit < 0)) outfit = again;
        }
        string? look = outfit >= 0 ? Table.Look(p.Character, p.Group, outfit) : null;
        string? text = look ?? Table.Face(p.Character);
        string head = string.IsNullOrEmpty(speaker) ? "" : speaker + ". ";
        _current = text != null ? head + text : null;
        _currentCharacter = p.Character;
        return look != null && Auto.Take($"look:{p.Character:D3}_{p.Group}_{outfit:D2}") ? head + look : null;
    }

    /// <summary>A line with no portrait of its own (a passer-by, a tutorial page, a new message that pictures nobody).</summary>
    internal static void NoPortrait() { _current = null; _currentCharacter = -1; _message = default; }

    /// <summary>A character's FACE line (speaker_looks.txt "CCC": hair, eyes, glasses - no clothes), null when none is written.</summary>
    internal static string? Face(int character) => Table.Face(character);

    /// <summary>A character's line in one expression group and outfit, null when none is written.</summary>
    internal static string? LookOf(int character, int group, int outfit) => Table.Look(character, group, outfit);

    /// <summary>The person talking as their portrait shows them now ("Ann. …"), null with no portrait on screen (Y). In the Metaverse
    /// a party member's costume follows: the portrait keeps their own clothes, the body on screen wears the outfit you gave them
    /// (Haru, 2026-11-27).</summary>
    internal static string? Current
    {
        get
        {
            if (!DialogueReader.DialogueOnScreen || _current is not { } cur) return null;
            int ch = _currentCharacter;
            if (ch is >= 1 and <= OutfitLooks.MemberCount && Field.TryGetCurrent(out int major, out _, out _) && Field.IsMetaverse(major)
                && OutfitLooks.Costume(ch) is { } costume) return $"{cur} {costume}";
            return cur;
        }
    }

    /// <summary>The outfit the game drew for a by-date portrait: the loader's slot holding this character and expression (else this
    /// character in the same expression group). -1 when no slot holds it. Checked live 2026-11-27 (slot 2, May 4 evening, E805_021 by
    /// F8): Makoto's 6/4/65535 read outfit 4, the teal jacket the screen showed.</summary>
    private static int DrawnOutfit(Portrait p, out bool exact)
    {
        int best = -1;
        exact = false;
        short* v = stackalloc short[6];   // once, outside the loop (CLAUDE.md: never stackalloc in a loop)
        for (int s = 0; s < Slots; s++)
        {
            if (!TryReadRaw((nint)(SlotBase + (long)s * SlotStride), v, 12)) continue;
            int ch = v[3], ex = v[4], of = v[5];
            if (ch != p.Character || of < 0 || of > 99) continue;
            if (ex == p.Expression) { best = of; exact = true; break; }
            if (ex / 100 == p.Group && best < 0) best = of;
        }
        return best;
    }
}

/// <summary>
/// The patrolling Shadows' NAMES and LOOKS by the guard model the game draws them as (shadow_looks.txt, <see cref="ShadowLookTable"/>;
/// Haru, 2026-11-27: "we want to add their type, like knight shadow, dog shadow" - the Third Eye's colour before it, "Reaper" alone).
/// </summary>
internal static class ShadowLooks
{
    internal const int ReaperModel = 200, TreasureGemModel = 100;
    private static ShadowLookTable? _table;

    private static ShadowLookTable Table => _table ??= Load();

    private static ShadowLookTable Load()
    {
        try
        {
            string path = DataPath("shadow_looks.txt", "gamedata");
            if (!File.Exists(path)) { Log("[ShadowLooks] shadow_looks.txt missing - every Shadow is \"Shadow\""); return ShadowLookTable.Parse(""); }
            var t = ShadowLookTable.Parse(File.ReadAllText(path), DescWords.Say);   // the names and looks in the game's language
            Log($"[ShadowLooks] {t.Count} guard models");
            return t;
        }
        catch (Exception ex)
        {
            LogError($"[ShadowLooks] load failed: {ex.GetType().Name}: {ex.Message}");
            return ShadowLookTable.Parse("");
        }
    }

    /// <summary>What a Shadow is called in every list: "Treasure Demon", "knight Shadow", "Reaper"; plain "Shadow" for a model the
    /// file does not name.</summary>
    internal static string Name(Shadows.Symbol s) => s.TreasureDemon ? "Treasure Demon" : Table.Name(s.Model) ?? "Shadow";

    /// <summary>What a room or a Mementos floor COUNTS it as ("2 Shadows"): the Treasure Demon and the Reaper by name, every guard
    /// "Shadow".</summary>
    internal static string Kind(Shadows.Symbol s) => s.TreasureDemon ? "Treasure Demon" : s.Model == ReaperModel ? "Reaper" : "Shadow";

    /// <summary>Its look; a Treasure Demon's only when it is drawn as the gem (what one looks like in a Palace was never seen:
    /// silence beats a wrong look).</summary>
    internal static string? Look(Shadows.Symbol s) => s.TreasureDemon && s.Model != TreasureGemModel ? null : Table.Look(s.Model);

    [ThreadStatic] private static List<Shadows.Symbol>? _symbols;

    /// <summary>Y: the Shadow the scanner has selected, while it is still in the scanner's list - alive and within its range
    /// (SpotSounds.ListRange, LiveShadows' own rule; review, 2026-11-27: one walked away from still answered) - "knight Shadow, Savage.
    /// A knight in …"; null when the selection is not a Shadow, it is gone, or it is out of the list's range.</summary>
    internal static string? Selected()
    {
        int slot = FieldNavigator.SelectedShadowSlot;
        if (slot < 0 || !Shadows.TryGet(_symbols ??= new())
            || !Field.TryGetPlayerPosition(FieldNavigator.PlayerHandle, out float jx, out _, out float jz)) return null;
        foreach (var s in _symbols)
            if (s.Slot == slot)
            {
                if ((s.X - jx) * (s.X - jx) + (s.Z - jz) * (s.Z - jz) > SpotSounds.ListRange * SpotSounds.ListRange) return null;
                bool plain = s.TreasureDemon || s.Model == ReaperModel;   // the Reaper is "Reaper" alone (Haru)
                string name = !plain && s.Kind == Shadows.KindSavage ? ModWords.Fill("nav.shadow.savage", "{s1}, Savage", ("s1", Name(s))) : Name(s);
                return $"{char.ToUpperInvariant(name[0])}{name[1..]}. {Look(s) ?? ModWords.Get("desc.none", "No description yet.")}";
            }
        return null;
    }
}

/// <summary>
/// What a party member WEARS in the Metaverse and in battle: the Outfit they have equipped (Party.Equipped slot 4), drawn as the model
/// <see cref="OutfitLookTable.Model"/> gives - its look from outfit_looks.txt. Haru, 2026-11-27: in the Metaverse "only the character on
/// screen wears what you gave them": the portrait keeps their own clothes.
/// </summary>
/// <summary>
/// A BOSS SKILL's look, said after its banner (skill_looks.txt: <c>skill id\tlook</c>; Haru, 2026-11-29: "short lines for boss
/// skills"; plan 2026-11-29-battle-moments.md): written from the boss using every skill in turn in a real battle. A setting of its own,
/// "Skill descriptions" (Haru: "reading the descriptions each time they happen will be spammy so we want to make a separate setting
/// for it, default once in battle"): every time, once per battle (<see cref="Battle.BattleStart.Serial"/>), once per session, never.
/// </summary>
internal static class SkillLooks
{
    internal const int Always = 0, OncePerBattle = 1, OncePerSession = 2, Never = 3;
    internal static readonly string[] ModeNames = { "Always", "Once per battle", "Once per session", "Never" };
    internal const string ModeKey = "skill_descriptions";

    private static readonly object Lock = new();
    private static readonly HashSet<int> Battle = new(), Session = new();
    private static int _battleSerial = -1;
    private static LookTable? _table;

    internal static int Mode
    {
        get => Math.Clamp(ModSettings.GetInt(ModeKey, Defaults.SkillDescriptions), Always, Never);
        set => ModSettings.SetInt(ModeKey, value);
    }

    /// <summary>True when skill <paramref name="skill"/>'s look should be said now (and records it said).</summary>
    private static bool Take(int skill)
    {
        int mode = Mode;
        lock (Lock)
        {
            int serial = Volatile.Read(ref Components.Battle.BattleStart.Serial);
            if (serial != _battleSerial) { _battleSerial = serial; Battle.Clear(); }
            bool speak = mode switch
            {
                Always => true,
                OncePerBattle => !Battle.Contains(skill),
                OncePerSession => !Session.Contains(skill),
                _ => false,
            };
            if (speak) { Battle.Add(skill); Session.Add(skill); }
            return speak;
        }
    }

    private static LookTable Table => _table ??= Load();

    private static LookTable Load()
    {
        try
        {
            string path = DataPath("skill_looks.txt", "gamedata");
            if (!File.Exists(path)) { Log("[SkillLooks] skill_looks.txt missing - no skill descriptions"); return LookTable.Parse(""); }
            var t = LookTable.Parse(File.ReadAllText(path), DescWords.Say);   // the looks in the game's language
            Log($"[SkillLooks] {t.Count} skills");
            return t;
        }
        catch (Exception ex)
        {
            LogError($"[SkillLooks] load failed: {ex.GetType().Name}: {ex.Message}");
            return LookTable.Parse("");
        }
    }

    /// <summary>A boss's DEATH look (skill_looks.txt "defeat:&lt;unit id&gt;"): the short animation its defeat plays (Haru, 2026-11-29:
    /// "can we describe the boss when it died because it plays a small animation"). An animation, so under the "Menu and animation
    /// descriptions" setting (<see cref="Looks"/>), as the All-Out's finish. Null when the unit has none.</summary>
    internal static string? Defeat(int unit)
        => unit > 0 && Table.Get($"defeat:{unit}") is { } look && Looks.Take($"battle.defeat.{unit}") ? look : null;

    /// <summary>The banner, then the skill's look when it has one and the "Skill descriptions" setting says so.</summary>
    internal static string After(string banner, int skill)
        => banner.Length > 0 && Table.Get(skill.ToString()) is { } look && Take(skill) ? $"{banner} {look}" : banner;
}

internal static class OutfitLooks
{
    internal const int MemberCount = 10;   // 1 Joker … 10 Kasumi: the unit ids, the model folders and the portrait characters alike
    private static OutfitLookTable? _table;

    private static OutfitLookTable Table => _table ??= Load();

    private static OutfitLookTable Load()
    {
        try
        {
            string path = DataPath("outfit_looks.txt", "gamedata");
            if (!File.Exists(path)) { Log("[OutfitLooks] outfit_looks.txt missing - no outfit descriptions"); return OutfitLookTable.Parse(""); }
            var t = OutfitLookTable.Parse(File.ReadAllText(path), DescWords.Say);   // the looks in the game's language
            Log($"[OutfitLooks] {t.Count} outfits");
            return t;
        }
        catch (Exception ex)
        {
            LogError($"[OutfitLooks] load failed: {ex.GetType().Name}: {ex.Message}");
            return OutfitLookTable.Parse("");
        }
    }

    /// <summary>The look of <paramref name="member"/> in the outfit item <paramref name="itemId"/>, null when none is written.</summary>
    internal static string? Of(int member, int itemId) => OutfitLookTable.Model(itemId) is { } model ? Table.Look(member, model) : null;

    /// <summary>A member's outfit as the Metaverse draws them: "Christmas Outfit: a red coat …"; the item's name alone when no look is
    /// written; null when nothing can be read.</summary>
    internal static string? Worn(int member)
    {
        int item = member is >= 1 and <= MemberCount ? Party.Equipped(member, 4) : -1;
        if (item <= 0) return null;
        string? name = ItemText.ItemName(item), look = Of(member, item);
        // the thief clothes by their look alone: their item name ("Phantom Suit") is no costume the player chose (Haru, 2026-11-27, Y on
        // Joker in the prologue's battle); a costume says its name first
        if (look != null && OutfitLookTable.Model(item) is < 151) return look;
        return look != null ? (name != null ? $"{name}: {look}" : look) : name;
    }

    /// <summary>A COSTUME (not the thief attire): what Y adds after a portrait in the Metaverse ("Wearing: Christmas Outfit."), null
    /// when they wear their thief clothes or it cannot be read.</summary>
    internal static string? Costume(int member)
    {
        int item = member is >= 1 and <= MemberCount ? Party.Equipped(member, 4) : -1;
        if (item <= 0) return null;
        if (OutfitLookTable.Model(item) is not (>= 151)) return null;
        return ItemText.ItemName(item) is { } name ? $"Wearing: {name}." : null;
    }

    /// <summary>Y in battle: the member whose turn it is, as the battle draws them - "Skull. Christmas Outfit: …".</summary>
    internal static void SpeakTurn()
    {
        try
        {
            long member = Volatile.Read(ref Battle.BattleText.TurnMember);
            if (member == 0 || BattleState.UnitOf((nint)member) is not { IsEnemy: false } u) { Speech.SayAsync(ModWords.Get("bat.no_turn_yet", "No one's turn yet.")); return; }
            string who = Party.BattleName(u.Id) ?? "";
            string? wears = Worn(u.Id);
            Speech.SayAsync(wears is null ? $"{who}. No description yet." : who.Length > 0 ? $"{who}. {wears}" : wears);
        }
        catch (Exception ex) { LogError($"[OutfitLooks] Y in battle failed: {ex.GetType().Name}: {ex.Message}"); }
    }
}

/// <summary>
/// Y on a PERSON the scanner has selected (Haru, 2026-11-27: "a character if you target and press y"): their face line from their
/// portraits (speaker_looks.txt), by the character their field model is drawn as. The party's model numbers are their portraits' (1 - 10,
/// the model registry's own, RE §57f); a Confidant's model folder is 1000 + their portrait's number less 100 (1003 is Sojiro's "cafejiji",
/// portrait 103; 1009 the "class teacher", 109; 1007 carries Ohya's camera, 107; 1001 / 1002 share the twins' textures, 101 / 102;
/// RE §142) - the 2000s do not follow it (2002 is the black-mask Akechi, portrait 202 Kamoshida): no look for them. A party member in one
/// of their everyday outfits (field model 001 - 006 = portrait outfit 01 - 06, Field.OutfitOf) gets that portrait's whole line, face and
/// clothes (Haru, 2026-12-01: item 4, "party members in the street"); anyone else the face only. Kasumi past her reveal (flag 0x849, her
/// name tag's) as her portraits then show her, the face only.
/// </summary>
internal static class PersonLooks
{
    private const uint SumireFlag = 0x849;
    /// <summary>Morgana's outfit lines describe his whole body ("A small black cat-like figure standing upright ..."): his replaces the face
    /// line, which said the same (the safe room's Y, live 2026-12-01).</summary>
    private const int MorganaCharacter = 3;

    /// <summary>Morgana's CAT models (their textures are c0003_t01_cat*: 000 in the field, 071 / 102 in events) - in the real world he is drawn as
    /// model 000 (162 log lines; 051 or a costume in the Metaverse) and looks like a plain black cat: Y says his real-world portrait's line
    /// (expression group 6, "A black cat ..."), not the face line of his Metaverse form (Haru, 2026-12-06).</summary>
    private static bool IsCatModel(int model) => model is 0 or 71 or 102;


    /// <summary>Y: "Sojiro. Slicked-back black hair, small round glasses, a short beard."; null when the selection is not a person or
    /// they have no portrait look (a passer-by: Y says the place, Haru's rule).</summary>
    internal static string? Selected()
    {
        if (FieldNavigator.SelectedPerson is not { } p) return null;
        int ch = OutfitLookTable.PortraitOf(p.Character);
        if (ch <= 0) return null;
        bool sumire = ch == 10 && GameFlags.IsSet(SumireFlag) == true;
        string? face = sumire && SpeakerDescriptions.LookOf(10, 9, 0) is { } past ? FaceOnly(past)
            : ch == MorganaCharacter && IsCatModel(p.Outfit) && SpeakerDescriptions.LookOf(MorganaCharacter, 6, 0) is { } cat ? cat
            : !sumire && ch is >= 2 and <= OutfitLooks.MemberCount && p.Outfit is >= 1 and <= 6
              && SpeakerDescriptions.LookOf(ch, 0, p.Outfit) is { } worn ? worn
            : SpeakerDescriptions.Face(ch);
        // in the Metaverse (a safe room's meeting) a member is drawn in their outfit - the thief model 051 or a costume 151 + (the pattern
        // `is 51 or >= 151` tests p.Outfit for both) - and Y
        // adds it as Y in battle says it (OutfitLooks.Worn: the equipped outfit, which the model is drawn as; the night of 2026-12-01)
        if (face != null && !sumire && ch is >= 2 and <= OutfitLooks.MemberCount && p.Outfit is 51 or >= 151
            && OutfitLooks.Worn(ch) is { } costume) face = ch == MorganaCharacter ? costume : $"{face} {costume}";
        return face is null ? null : p.Name.Length > 0 ? $"{p.Name}. {face}" : face;
    }

    /// <summary>A portrait line's face part: the text before its "; " (the clothes follow), with its full stop.</summary>
    private static string FaceOnly(string line)
    {
        int cut = line.IndexOf("; ", StringComparison.Ordinal);
        return cut > 0 ? line[..cut] + "." : line;
    }
}

/// <summary>Y and Ctrl + Y; the pad's RT + LB / RT + RB press them (PadKeys). Haru, 2026-11-27 (the swap): "y will describe a character if
/// there is its portrait, a shadow if you are targeting one in [ ] ... ctrl y for the places, and if there is no character or target y will
/// describe the place".</summary>
internal sealed class DescribeKeys
{
    internal const int VkY = 0x59;

    internal DescribeKeys()
    {
        // what you are dealing with; any Shift (Shift is Run)
        Hotkeys.Register("describe", VkY, Speak, ctrl: false);
        // the place: comma's rule - while Joker can move or a dialogue is up, silent in menus and the title. Ctrl, not Shift: Shift
        // advances the dialogue (Haru, 2026-11-27)
        Hotkeys.Register("describe place", VkY, () => { if (Field.JokerCanMove() || DialogueReader.DialogueOnScreen) PlaceDescriptions.Speak(); },
                         ctrl: true);
        // in a battle: the member whose turn it is, in the outfit you gave them (Haru, 2026-11-27); a portrait's line first (a boss talks)
        Hotkeys.Register("describe (battle)", VkY, () =>
        {
            if (SpeakerDescriptions.Current is { } person) Speech.SayAsync(person);
            else OutfitLooks.SpeakTurn();
        }, battle: true, ctrl: false);
    }

    /// <summary>Y: the person talking as their portrait shows them; else the Shadow the scanner has selected; else the place.</summary>
    private static void Speak()
    {
        if (SpeakerDescriptions.Current is { } person) { Speech.SayAsync(person); return; }
        if (Field.JokerCanMove() && ShadowLooks.Selected() is { } shadow) { Speech.SayAsync(shadow); return; }
        if (Field.JokerCanMove() && PersonLooks.Selected() is { } person2) { Speech.SayAsync(person2); return; }
        // the thing at the prompt, or selected in the scanner (Haru, 2026-12-01: "when you target one of them")
        if (Field.JokerCanMove() && ObjectDescriptions.Here() is { } thing) { Speech.SayAsync(thing); return; }
        if (Field.JokerCanMove() || DialogueReader.DialogueOnScreen) PlaceDescriptions.Speak();
    }
}

/// <summary>
/// The day at the start of an outdoor scene that plays on ANY day (a Confidant rank, a hangout): their descriptions name no weather or
/// time (RE §140), and the game plays them in the day's own weather - rain or snow, or an evening sky. The scenes are listed in
/// scene_weather.txt (generated: tools\scene_weather.py, the scene's field outdoors by the game's place name).
/// </summary>
internal static class SceneWeather
{
    private static HashSet<string>? _scenes;

    private static HashSet<string> Scenes
    {
        get
        {
            if (_scenes != null) return _scenes;
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = DataPath("scene_weather.txt", "gamedata");
                if (File.Exists(path))
                    foreach (string l in File.ReadAllLines(path))
                        if (l.Length > 0 && l[0] != '#') set.Add(l.Split('\t')[0].Trim());
                Log($"[SceneWeather] {set.Count} outdoor any-day scenes");
            }
            catch (Exception ex) { LogError($"[SceneWeather] load failed: {ex.GetType().Name}: {ex.Message}"); }
            return _scenes = set;
        }
    }

    /// <summary>The day's line for this scene now (null: not listed, or a dry daytime).</summary>
    internal static string? For(string scene)
    {
        if (!Scenes.Contains(scene) || GameCalendar.Now() is not { } now) return null;
        return DayWords.Line(GameCalendar.WeatherText(now.Day, now.Slot), now.Slot);
    }

    /// <summary>The day's line in an outdoor real-world area (Y) after the area's light lines <paramref name="light"/> (<see cref="PlaceLines.GenericAfter"/>), null indoors, in a Palace, on a dry day or when a line says it already.</summary>
    internal static string? Outdoors(int major, int minor, int div, IReadOnlyList<(string Id, string Text)> light)
    {
        if (major >= 100 || !ZoneTracker.IsOutdoors(major, minor, div) || GameCalendar.Now() is not { } now) return null;
        return PlaceLines.GenericAfter(light, GameCalendar.WeatherText(now.Day, now.Slot), now.Slot);
    }
}

/// <summary>Loading a look file from the mod folder (DataPath), logged; an empty table when missing.</summary>
internal static class LookFile
{
    internal static LookTable Load(string name, string tag)
    {
        try
        {
            string path = DataPath(name, "gamedata");
            if (!File.Exists(path)) { Log($"{tag} {name} missing - no descriptions"); return LookTable.Parse(""); }
            var t = LookTable.Parse(File.ReadAllText(path), DescWords.Say);   // the looks in the game's language
            Log($"{tag} {t.Count} lines");
            return t;
        }
        catch (Exception ex)
        {
            LogError($"{tag} load failed: {ex.GetType().Name}: {ex.Message}");
            return LookTable.Parse("");
        }
    }
}
