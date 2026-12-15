using System.Buffers.Binary;
using System.Text;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Navigation;

/// <summary>One interaction spot of a field division, exactly as the game's files describe it.</summary>
internal sealed class FieldTarget
{
    public int Index;               // trigger index == hit index
    public bool FieldHit;           // one of the field's own FBN / HTB spots: Index is its record in the game's field list (Native.HitRecords.TryPrompt)
    public string Name = "";        // the game's own check name
    public int TextId, PromptType;
    public bool CheckTable;         // its name came from the CHECK table (not a place / action / talk one): an object's look is keyed by TextId (object_looks.txt)
    public bool IsExit;             // a way OUT of this area: a move prompt, a gate, stairs, an infiltration spot
    public bool IsPlace;            // somewhere you GO INTO or visit: a shop, a room, a building
    public bool IsAction;           // something Joker DOES there: Crawl, Pull Lever, Open Door, Go to Bed (sub-type 9)
    public bool IsDoor;             // a door he opens (Open Door, Unlock, Kick Down …): it gets the wall sounds' door tone
    public bool IsTalk;             // a person to TALK to (sub-type 10): named from the NPC table, listed with the people
    public bool IsThrough;          // its script moves Joker on in the SAME field (a ticket gate: navmesh\through_exits.txt)
    public bool IsWalkIn;           // a nameless walk-in way on (navmesh\walkin_exits.txt): walked INTO its trigger, whose centre can lie past a wall
    public bool StorySpot;          // a no-prompt hit that plays a story scene as Joker walks in (navmesh\story_spots.txt): Bookmarks' "Story spot"
    public int StoryGroup = -1;     // the scene that trigger is one of (story_spots.txt's third column, its lowest hit): Bookmarks lists its nearest only
    public bool NamedByPlace;       // named from FLDPLACENAME - a move prompt, or a walk-in / door by where it leads: renamed while the game hides the Palace
    public (int Major, int Minor, int Div)? LeadsTo;   // the field a walk-in exit or a door leads into, its name's source (FieldNames.HidesNow)
    public WarpRows.Row? Warp;      // its script moves Joker to another place in the SAME field (navmesh\palace_warps.txt): a route step, landing by the story flags
    public bool OneObject;          // every spot of its name in the field is ONE thing, however far apart (the castle's front door)
    public float PushX = float.NaN, PushZ;   // how far that script moves him (cm, flat; NaN = not known: linked both ways)
    public float FaceX = float.NaN, FaceZ;   // a traversal's way to FACE: toward its other end (the ledge, the drop); NaN = none
    public float DoorNX, DoorNZ;             // a Palace door's facing (unit, flat; 0 = unknown): which side of it Joker is on
    public int DoorId = -1;                  // a Palace door's id (room k x 1600 + resId; the game's live door list keeps its low 12 bits): -1 = none
    public float FileX = float.NaN, FileZ;   // a door the game moved (FieldNavigator.PlaceDoorsLive): where the file has it, for the Palace door map
    public float PairX = float.NaN, PairY, PairZ;   // a traversal's OTHER END: where the action lands Joker (routes through actions)
    public bool HitLanded;   // a trigger-list climb / jump whose pair is its script's landing (HitLandings): walked INTO its own live trigger, as a warp
    public float AnchorY = float.NaN;               // a Grappling Hook spot: its anchor's height (the landing's floor is found under it)
    public float LandFloorY = float.NaN;            // a TWO-WAY swing: the other zone's floor — the landing is found there, not on the highest ground
    public float LookX = float.NaN, LookZ;          // a Grappling Hook spot: its anchor: the way to face for the prompt
    public float X, Y, Z;           // trigger volume centre
    public PromptZone? ActionZone;  // a Palace Climb / Jump Down / Jump: the room model's own quad, where the game offers it (navmesh\action_zones.txt)
    public float ActionZoneY;       // its height
    public PromptZone? LandingZone; // a Jump's other end, a Jump too: the quad it lands in (no body stands there = the jump is dead too)
    public float LandingZoneY;
    public uint[] Flags = new uint[6];   // HTB condition slots, 0xFFFFFFFF = unused
    public int DigitRow = -1;            // a pedestal of a row that spells a code (navmesh\digit_rows.txt): its row in FieldTargets.DigitRowTable
    public int Procedure = -1;           // a field hit's script procedure (HTB + 0x1C, the index into FIELD\HIT\FHIT_<stem>.BF; -1 = none)
    public bool RightLever;              // one of a lever puzzle's right pair (navmesh\right_levers.txt): marked while the Third Eye is held
    public string? LeverColour;          // a lever's colour, its own procedure's name (navmesh\lever_colours.txt; the switch puzzles)
    public int LeverFlag = -1;           // the flag its switch keeps (a script's BIT number; lever_colours.txt's 4th column): "pulled" while on
    public (int Flag, int Cond, bool CondOn, bool Set)[] Toggles = Array.Empty<(int, int, bool, bool)>();   // what floating through it flips or sets (gate_toggles.txt)
}

/// <summary>
/// A field division's interaction spots, from the game's own files (RE_FINDINGS.md §21–§22):
/// positions from <c>FIELD\DATA\Fmmm_nnn_DD.FBN</c> block 1, the matching hit definition from
/// <c>FIELD\HIT\Fmmm_nnn_DD.HTB</c> block 5 (same index), and the name from the check-name FTD
/// through the hit's text id. Nothing here is authored.
///
/// ⚠ The files list every spot the area can EVER have. Whether one is there today is decided
/// by its condition flags — <see cref="FieldNavigator"/> asks the game (BIT_CHK) and filters.
/// Pure file parsing: call from a worker thread, never from a hook.
/// </summary>
internal static class FieldTargets
{
    private const uint Unused = 0xFFFFFFFF;
    internal const int SubTypeAction = 9, SubTypeTalk = 10, SubTypePlace = 11, SubTypeShop = 12;
    /// <summary>A hidden hit that reveals a fog area of the minimap when he walks on it; its flag slot <see cref="RevealSlot"/> is the area's flag (RE §64).</summary>
    internal const int SubTypeReveal = 14, RevealSlot = 3;

    // FLDCHECKNAME ids that are ways out ("Ride Train", "Emergency Exit", "Exit to the Square",
    // "To Station Building 2F", the ticket gates, "Wait for a Train", "Inogami Line Corridor").
    private static readonly HashSet<int> ExitIds = new() { 1, 45, 52, 53, 60, 61, 63, 64, 179, 270 };

    // FLDDNGCHECKNAME ids that are ways out ("Return Point", the car, "Infiltration Spot" x2, the elevators, "Escape
    // Point", "Stairway", "Gate"). ⚠ NOT 20 "Entrance": it exists only in Kamoshida's Palace (Castle Gate, Central Hall,
    // F151_016 — three each) and every one is the castle's LOCKED front door ("Huh. This door ain't openin'."); as exits
    // they filled the lobby's list with ways that do not work (Haru, 2026-09-28). They are Interactables now — and ONE entry:
    // the three are one door, the hit scripts say so (D01_MAIN_DOOR_C / _R / _L at the Castle Gate, all calling
    // D01_MAIN_DOOR; MAIN_DOOR_01 / 02 / 03 in the Central Hall), 9.5 m apart, too far for the 2 m merge ("Entrance 1, 2, 3",
    // Haru, 2026-10-28: "door is listed more than one").
    // 110 "Door to the Ruins" and 112 "Town in Distance": Futaba's Pyramid Entrance's two ways on, to the Great Corridor and the Desert Town
    // (Haru, 2026-11-13: "why the door to the ruins and town in the lobby are now in interactables not exits?"). The table's other door names
    // (Locked / Sealed / Authentication Door …) stay Interactables: a shut door is no way out; "Giant Hole" (116), "Collapsed Exit" (117) not
    // yet seen in play.
    private static readonly HashSet<int> DungeonExitIds = new() { 1, 12, 13, 21, 22, 92, 110, 112, 153, 170, 204, 263, 264 };
    private const int CastleFrontDoor = 20;

    // FLDACTIONNAME ids that are DOORS: Open Door, Unlock, Kick Down (two ids), Use Keycard, Open Vault.
    // A room model's door is listed as plain "Door", not the game's "Open Door": Palace doors STAY OPEN once used and the
    // files cannot tell which are open — Central Hall's door09 stood open with no prompt (2026-09-28). The game's prompt
    // still says "Open Door" at a shut one; the auto-walker counts that as arriving (StickWalker.PromptMeans).
    internal const string DoorName = "Door";
    internal const string DoorTo = "Door to ";   // a door into another field: "Door to West Building 1F" (RE_FINDINGS §57f)
    private const float SafeRoomDoorCm = 300f;   // a safe room's "Exit" hit this near a room-model door is that door
    internal const string ExamineName = "Examine";   // a prompt with no name: the panel's Examine alone (check prompt kind 1, id 0)
    private const int SafeRoomMinor = 51;        // a Palace's safe rooms are its fields 51 and up (151_51 …)
    private const int OpenDoor = 16, LandingTarget = 1;
    private const int ClimbAction = 2, JumpDownAction = 3, JumpAction = 4;
    private const float SlantDeg = 20f;   // a ledge way this far or more off square is squared (PromptZone.SquareTo)
    private const float PairRayCm = 2000f; // the game's zone test: a 20 m ray along his facing across the pair's quad (DAT_1419A1760)
    internal static readonly HashSet<int> DoorActions = new() { 16, 37, 39, 43, 45, 46 };

    // FLDCHECKNAME ids that are PLACES — rooms, shops, buildings — not objects.
    private static readonly HashSet<int> PlaceIds = Ranges(
        (9, 9), (16, 16), (30, 33), (36, 36), (38, 41), (47, 47), (50, 51), (56, 57), (59, 59), (62, 62), (66, 67),
        (70, 75), (78, 78), (80, 81), (83, 88), (90, 96), (99, 122), (130, 138), (144, 165), (173, 173), (175, 178),
        (186, 188), (191, 191), (193, 194), (198, 199), (204, 204), (207, 212), (218, 219), (221, 255), (258, 258),
        (267, 268), (271, 271));

    private static HashSet<int> Ranges(params (int from, int to)[] ranges)
    {
        var set = new HashSet<int>();
        foreach (var (from, to) in ranges) for (int i = from; i <= to; i++) set.Add(i);
        return set;
    }
    private static readonly Dictionary<string, string[]> _nameTables = new();

    internal static List<FieldTarget> Load(int major, int minor, int div)
    {
        var result = new List<FieldTarget>();
        string root = Config.ExtractedDataRoot;
        string stem = $"F{major:D3}_{minor:D3}_{div:D2}";
        string fbn = Path.Combine(root, "BASE", "FIELD", "DATA", stem + ".FBN");
        string htb = Path.Combine(root, "BASE", "FIELD", "HIT", stem + ".HTB");
        if (!File.Exists(fbn) || !File.Exists(htb))
        {
            Log($"[Targets] {stem}: no FBN/HTB pair on disk");
            return result;
        }

        byte[] fbnBytes = File.ReadAllBytes(fbn);
        var triggers = List(fbnBytes, 1, 0x64);
        var hits = List(File.ReadAllBytes(htb), 5, 0x3C);
        if (triggers.Count != hits.Count)
            Log($"[Targets] {stem}: {triggers.Count} triggers but {hits.Count} hits — pairing by index up to the shorter");

        // The DNG check table for the Metaverse: the Palace names it gives match the game's own prompts ("Return Point",
        // "Entrance", kind 1 in the check-prompt logs).
        string[] checkNames = Names(Field.IsMetaverse(major) ? "FLDDNGCHECKNAME.FTD" : "FLDCHECKNAME.FTD");
        string[] placeNames = Names("FLDPLACENAME.FTD");
        string[] actionNames = Names("FLDACTIONNAME.FTD");
        string[] npcNames = Names("FLDNPCNAME.FTD");
        var dead = Field.IsMetaverse(major) ? null : DeadTriggerTable();
        for (int i = 0; i < Math.Min(triggers.Count, hits.Count); i++)
        {
            ReadOnlySpan<byte> t = triggers[i], h = hits[i];
            // a trigger no arrival reaches (DeadTriggers: the attic's second "Inside" behind its wall): the game never offers it, so it is listed nowhere
            if (dead != null && dead.Contains((stem, i))) { LogDebug($"[Targets] {stem} hit {i}: its trigger lies where no arrival reaches - not listed"); continue; }
            var target = new FieldTarget
            {
                Index = i,
                FieldHit = true,
                X = BinaryPrimitives.ReadSingleBigEndian(t[0x08..]),
                Y = BinaryPrimitives.ReadSingleBigEndian(t[0x0C..]),
                Z = BinaryPrimitives.ReadSingleBigEndian(t[0x10..]),
                PromptType = h[0x19],
                TextId = BinaryPrimitives.ReadInt16LittleEndian(h[0x1A..]),
                Procedure = h[0x1C],
            };
            bool placeTable = h[0x1E] == SubTypePlace;
            target.IsAction = h[0x1E] == SubTypeAction;
            target.RightLever = target.IsAction && RightLeverTable().Contains((stem, i));
            if (target.IsAction && LeverColourTable().TryGetValue((stem, i), out var lever)) (target.LeverColour, target.LeverFlag) = lever;
            if (GateToggleTable().TryGetValue((stem, i), out var flips)) target.Toggles = flips.ToArray();
            target.IsTalk = h[0x1E] == SubTypeTalk;
            for (int s = 0; s < 6; s++) target.Flags[s] = BinaryPrimitives.ReadUInt32LittleEndian(h[(s * 4)..]);
            // Sub-type 11 takes its text id from the PLACE table: Leblanc's door is "Entryway"
            // there, and "Bakery" in the check table — the first scanner said "Bakery".
            // Sub-type 9 takes it from the ACTION table (RE_FINDINGS §57b): Kamoshida's Central Tower "Fare Adjustment
            // Machine" is a Pull Lever, the attic's "Storage" is Go to Bed — the game's own prompt says "Go to Bed"
            // (check-prompt log: kind 4, the action table, id 20).
            // Sub-type 10 is a TALK spot, named from the NPC table — the game's prompt there is kind 5 with the same id
            // ("Talk, Morgana", id 3). Read from the check table, the Underground Prison's safe room listed Morgana's spot as
            // "Justine", Ann and Ryuji were "Caroline" and "Velvet Room", Sae's bartenders "Treasure Location", Igor "Shelf"
            // (Haru, 2026-10-27: "I see Justine in the pathfinder but she shouldn't be here at all"; every sub-type 10 of every
            // field names a person by the NPC table).
            string[] names = placeTable ? placeNames : target.IsAction ? actionNames : target.IsTalk ? npcNames : checkNames;
            target.CheckTable = !placeTable && !target.IsAction && !target.IsTalk;   // a Palace's too: keyed by its own area (phase 4)
            if (target.TextId > 0 && target.TextId < names.Length) target.Name = names[target.TextId];
            target.NamedByPlace = placeTable && target.TextId > 0;
            // A NAMELESS way on (text id 0, mostly a walk-in trigger with no prompt) whose hit script calls another field:
            // Shibuya's subway platform up to the Underground Walkway, Shujin's stairs between floors (walkin_exits.py,
            // RE_FINDINGS §78). An exit named by where it leads, like a Palace door into another field.
            if (ThroughExits().TryGetValue((stem, i), out var push))
            {
                target.IsThrough = true;
                if (push is { } d) (target.PushX, target.PushZ) = d;
            }
            if (target.TextId == 0 && WalkinExits().TryGetValue((stem, i), out var to)
                && FieldNames.PlaceOf(to.Major, to.Minor, to.Div) is { } leadsTo)
            {
                (target.Name, placeTable, target.IsWalkIn) = (leadsTo, true, true);
                (target.NamedByPlace, target.LeadsTo) = (true, (to.Major, to.Minor, to.Div));
                // palace_links.py reads division 00's hits only
                if (div == 0 && WalkInStands().TryGetValue((stem[..8], i), out var stand)) (target.X, target.Y, target.Z) = stand;
            }
            // A TRIGGER-LIST CLIMB OR JUMP (navmesh\hit_actions.txt, tools\hit_actions.py): its landing is in its script, not in a pair - a route step like the room
            // models' (FieldNavigator.Edges). 153_3's trap: Climb 4 onto the crates is its only way out, and every row said "no walking route" (a player's log, 2026-12-13)
            // No facing: the walk goes INTO its own live trigger (ZoneOf's own record; a route step carries its hit, StepZone) - a facing would aim it past
            // the hit's centre toward the landing, where the game's zone test is not known to raise the prompt (the session review, 2026-12-15)
            // hit_actions.py reads division 00's hits only
            if (div == 0 && target.IsAction && HitLandings().TryGetValue((stem[..8], i), out var land))
                ((target.PairX, target.PairY, target.PairZ), target.HitLanded) = (land, true);
            // A MOVE INSIDE THE FIELD (RE_FINDINGS §117d): Madarame's paintings and Sayuri warps, nameless walk-ins, are named by the file's word ("Painting",
            // "Warp": Haru, 2026-11-04) and listed with the actions at their place to stand; a prompted one (the gallery's "Jump into Painting") keeps its
            // own name and place. Either is a route step (FieldNavigator.WarpEdges). palace_warps.py reads division 00's hits only.
            if (div == 0 && Warps().TryGetValue((stem[..8], i), out var warp))
            {
                target.Warp = warp;
                if (target.TextId == 0 && warp.Word != WarpOwnName)
                {
                    (target.Name, target.IsAction) = (warp.Word, true);
                    (target.X, target.Y, target.Z) = (warp.Stand.X, warp.Stand.Y, warp.Stand.Z);
                }
            }
            // A Mementos rest area's escalators: walk-in hits with no name, named by their script — on down = the game's own
            // "Head Down", back up = "Head Up" (Haru, 2026-10-23: "its exit only says exit"; navmesh\mementos_exits.txt)
            if (target.TextId == 0 && MementosExits().TryGetValue((stem, i), out bool next)
                && (next ? HeadDown : HeadUp) is var place && place < placeNames.Length && placeNames[place].Length > 0)
                (target.Name, placeTable) = (placeNames[place], true);
            // A way out whose name the GAME fills in at run time (text id 0): a Palace safe room's door, whose prompt says
            // where it leads ("Go to, Central Hall") only when Joker is there. Listed as "Exit" — it is the room's only one (a
            // safe room's turns "Door" below, with its room door).
            if (placeTable && target.PromptType == 2 && target.Name == "") target.Name = "Exit";
            // A prompt with NO name (sub-type 0, prompt 2, text id 0): the game's panel draws the Examine icon alone — the check
            // prompt kind 1 id 0, "Examine" (Yongen-Jaya 9_2 #18 and #24, live 2026-10-18). Kamoshida's King Book lies on one
            // (151_4 #24): left out as nameless, Haru could not find it anywhere (2026-10-28: "it's not listed in any plaice").
            // Listed by the prompt's own word; its presence flags decide as for every spot.
            if (!placeTable && target.PromptType == 2 && h[0x1E] == 0 && target.TextId == 0 && target.Name == "") target.Name = ExamineName;
            // A STORY SPOT (Haru, 2026-11-15: "places that need you to walk on a place to start a scene ... a little confusing to some players";
            // Madarame's window atop his Palace, 153_9 hit 5): no prompt, no name, and its script plays a story scene as Joker walks in
            // (navmesh\story_spots.txt, tools\story_spots.py). Bookmarks lists it while its own flags say the scene is still to come; the
            // walk goes INTO its trigger, as a walk-in way on's.
            if (target.PromptType == 0 && target.TextId == 0 && target.Name == "" && StorySpotTable().Contains((stem, i)))
            {
                (target.Name, target.StorySpot, target.IsWalkIn) = (StorySpotName, true, true);
                target.StoryGroup = _storyGroups.TryGetValue((stem, i), out int scene) ? scene : i;
            }

            // WHAT KIND OF THING IT IS. The game itself marks two kinds in the hit's prompt sub-type
            // (byte +0x1E): 11 = a MOVE prompt whose name comes from the place table — an exit —
            // and 12 = a SHOP prompt. Everything else is sub-type 0 whether it is a vending machine
            // or the bathhouse, so those are told apart by their NAME id: the check-name tables are
            // fixed lists (300 + 290 names), sorted once by hand below.
            target.IsDoor = target.IsAction && DoorActions.Contains(target.TextId);
            if (target.IsDoor && target.TextId == OpenDoor) target.Name = DoorName;   // one word for every plain door
            // An action's text id is an ACTION id: the check-name id sets below do not apply to it.
            bool metaverse = Field.IsMetaverse(major);
            // a talk spot's id is an NPC id: the check-name id sets below do not apply to it either
            target.IsExit = placeTable || (!target.IsAction && !target.IsTalk && (metaverse ? DungeonExitIds : ExitIds).Contains(target.TextId));
            target.IsPlace = !target.IsExit && !target.IsAction && !target.IsTalk && !metaverse && (h[0x1E] == SubTypeShop || PlaceIds.Contains(target.TextId));
            target.OneObject = metaverse && !placeTable && !target.IsAction && !target.IsTalk && target.TextId == CastleFrontDoor;
            target.DigitRow = metaverse ? DigitRowTable().FindIndex(r => r.Stem == stem && r.Hit == i) : -1;
            result.Add(target);
        }
        if (Field.IsMetaverse(major))
        {
            var rooms = RoomSpots(major, minor, actionNames);
            rooms.AddRange(GrappleSpots(fbnBytes, actionNames));
            // A safe room's door is ONE way out: its hit (the nameless prompt named "Exit" above) and the room model's door stand
            // 1.4 m apart — "2 ways out: east, Exit; east, door to Castle Gate" (Kamoshida's first safe room, 2026-10-28). The
            // room door (never named in a safe room: RoomSpots) gives the Exit its door tone and its word and goes — "One way out:
            // east, door." (Haru, 2026-10-28: "yeah please do the safe room door fix"; the prompt at the door names the place).
            foreach (var e in result.Where(e => e.Name == "Exit" && e.TextId == 0 && e.IsExit).ToList())   // lang: mod text
            {
                var d = rooms.FirstOrDefault(d => d.IsDoor && (d.X - e.X) * (d.X - e.X) + (d.Z - e.Z) * (d.Z - e.Z) < SafeRoomDoorCm * SafeRoomDoorCm);
                if (d is null) continue;
                rooms.Remove(d);
                (e.Name, e.IsDoor) = (DoorName, true);
                (e.DoorNX, e.DoorNZ) = (d.DoorNX, d.DoorNZ);
            }
            // ⚠ A nameless Examine standing ON a room door stays listed beside it (the Central Hall's 151_2 #14, 15 cm from Door 2):
            // it can be the way to open the door from this side (Haru, 2026-10-28: "next to the closed doors if you come to them
            // from the other side a butten/thing you can open the door from it, maybe it's this")
            result.AddRange(rooms);
        }
        return result;
    }

    // ── the GRAPPLING HOOK's places ───────────────────────────────────────────────────────

    private const int GrappleZoneBlock = 26, GrappleZoneSize = 0x64, GrappleAction = 64;

    /// <summary>
    /// Where the game offers the GRAPPLING HOOK (Royal; Haru, 2026-10-28: "the grapling hook plaices doesn't apear in the
    /// patfhinder"): not in the hit files nor the room models — the field's FBN block 26 (version 17011900), 0x64-byte ZONES:
    /// + 0x08 u16 the anchor's id (block 25, 0x30-byte rows: + 0x28 the same id, + 0x08 the anchor (x, y, z) — every anchor of
    /// Haru's log is one: 151_5 (4416, 1446, -4844) and (5647, 1448, -4847), 151_6 (960, 774, 1879) …), + 0x0C the zone's centre
    /// on the floor where Joker stands for the prompt (151_5: 14 m from its anchor, the far side — "Grapple: LB. East, 15
    /// meters, 6 meters up"), + 0x30 its four corners. Listed at the centre as the action table's "Grappling Hook" (id 64); the
    /// key is said by GrappleGuide when the game shows the prompt. ⚠ + 0x00 is 1 or 0x41 (two of 151_6's nine): not decoded.
    /// </summary>
    private static List<FieldTarget> GrappleSpots(byte[] fbn, string[] actionNames)
    {
        var list = new List<FieldTarget>();
        if (GrappleAction >= actionNames.Length || actionNames[GrappleAction] is not { Length: > 0 } name) return list;
        var anchors = GrappleAnchors(fbn);
        var zones = List(fbn, GrappleZoneBlock, GrappleZoneSize);
        var twinLanding = TwinLandings(anchors, zones);
        foreach (var z in zones)
        {
            float x = BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x0C)), y = BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x10)),
                  zz = BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x14));
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(zz)) continue;
            var t = new FieldTarget { Index = -1, TextId = GrappleAction, PromptType = 2, IsAction = true, X = x, Y = y, Z = zz, Name = name };
            Array.Fill(t.Flags, Unused);
            // where it LANDS Joker (a route edge): past the anchor by its distance, the far side from the throw — no edge until
            // FieldNavigator.ResolveGrapples finds the floor there under the anchor (the walk map is not read here)
            ushort anchorId = BinaryPrimitives.ReadUInt16BigEndian(z.AsSpan(0x08));
            if (anchors.TryGetValue(anchorId, out var a))
            {
                (t.LookX, t.LookZ) = (a.At.X, a.At.Z);
                bool isTwin = twinLanding.TryGetValue(anchorId, out var twin);
                (float X, float Z)? landing = isTwin ? (twin.X, twin.Z) : a.Landing;
                if (landing is { } l) (t.PairX, t.PairY, t.PairZ, t.AnchorY) = (l.X, a.At.Y, l.Z, a.At.Y);
                if (isTwin) t.LandFloorY = twin.Y;
            }
            list.Add(t);
        }
        return list;
    }

    /// <summary>
    /// A TWO-WAY SWING: two anchors at one place, one zone each — Madarame's hook behind 153_9's safe room (0xCA from the south zone, 0xCB from
    /// the north, both at (-4509, 1977, -5406), scripted, 1 m "past"): Joker swings across the pit and lands at the OTHER anchor's zone (Haru's
    /// log, 2026-11-05: thrown from the south zone, he landed at (-4501, 1200, -3403), half a metre from the north zone's centre). Read 1 m past
    /// the anchor, over the pit, the swing had no floor and gave no route step: "no walking route" to the lever beyond (Haru: "the mod can't
    /// know if there is route from there"). The only other twin place in the Palaces (162_3) has a twin with no zone: left as it was.
    /// He lands ON THAT ZONE'S FLOOR (its height, + 0x10): the highest ground under the anchor was a ledge 7 m over the floor there, and
    /// the route went "Grappling Hook, then Jump 5 times" from a ledge the swing never reaches (Haru, 2026-11-06, both swings at y 1200).
    /// </summary>
    private static Dictionary<ushort, (float X, float Y, float Z)> TwinLandings(Dictionary<ushort, (System.Numerics.Vector3 At, (float X, float Z)? Landing)> anchors,
        List<byte[]> zones)
    {
        var zoneOf = new Dictionary<ushort, List<(float X, float Y, float Z)>>();
        foreach (var z in zones)
        {
            ushort id = BinaryPrimitives.ReadUInt16BigEndian(z.AsSpan(0x08));
            float x = BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x0C)), y = BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x10)),
                  zz = BinaryPrimitives.ReadSingleBigEndian(z.AsSpan(0x14));
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(zz)) continue;
            (zoneOf.TryGetValue(id, out var l) ? l : zoneOf[id] = new()).Add((x, y, zz));
        }
        var twins = new Dictionary<ushort, (float, float, float)>();
        foreach (var (id, a) in anchors)
        {
            var others = anchors.Where(o => o.Key != id && System.Numerics.Vector3.Distance(o.Value.At, a.At) < 1f).Select(o => o.Key).ToList();
            if (others.Count == 1 && zoneOf.TryGetValue(id, out var mine) && mine.Count == 1
                && zoneOf.TryGetValue(others[0], out var theirs) && theirs.Count == 1)
                twins[id] = theirs[0];
        }
        return twins;
    }

    private const int GrappleAnchorBlock = 25, GrappleAnchorSize = 0x30;

    /// <summary>
    /// The grapple ANCHORS (FBN block 25, 0x30-byte rows): + 0x06 u16 the kind (0 = a swing across or up; else a SCRIPTED one, one
    /// or a few per Palace numbered by it: 0x65 / 0x66 Kamoshida's, 0xC9 – 0xCB Madarame's … — the tower's 55 m swing put Joker 20 m
    /// past its anchor; landed by the farther distance, only its island counts), + 0x08 the anchor (x, y, z), + 0x14
    /// its turn (quaternion x y z w: its local +z is the side Joker throws FROM), + 0x28 u16 its id, + 0x2C / + 0x2E u16 the
    /// distance past the anchor he lands at. Measured in Haru's log (2026-10-28): 151_5's two anchors (100 cm) put him at
    /// (4316, 800, -4844) and (5747, 800, -4847), 1 m past each on the floor below; 151_6's (960, 774, 1879) (200 cm) at (745,
    /// 900, 1879), on the ledge 2 m past. A landing only for kind 0 with both distances equal.
    /// </summary>
    private static Dictionary<ushort, (System.Numerics.Vector3 At, (float X, float Z)? Landing)> GrappleAnchors(byte[] fbn)
    {
        var anchors = new Dictionary<ushort, (System.Numerics.Vector3, (float, float)?)>();
        foreach (var r in List(fbn, GrappleAnchorBlock, GrappleAnchorSize))
        {
            float F(int o) => BinaryPrimitives.ReadSingleBigEndian(r.AsSpan(o));
            var at = new System.Numerics.Vector3(F(0x08), F(0x0C), F(0x10));
            float qx = F(0x14), qy = F(0x18), qz = F(0x1C), qw = F(0x20);
            ushort kind = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x06)), id = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x28));
            int d1 = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x2C)), d2 = BinaryPrimitives.ReadUInt16BigEndian(r.AsSpan(0x2E));
            if (!float.IsFinite(at.X) || !float.IsFinite(at.Y) || !float.IsFinite(at.Z)) continue;
            (float, float)? landing = null;
            float fx = 2f * (qx * qz + qw * qy), fz = 1f - 2f * (qx * qx + qy * qy), len = MathF.Sqrt(fx * fx + fz * fz);
            // past its anchor by the FIRST distance, whatever its kind: 151_5's (100, 100) land 1 m past, 151_6's (200, 200) 2 m, 153_2's scripted swing over the laser
            // net (0xC9, 500 / 100) in the west room Haru landed in. Only equal ones were landed, and 18 hooks gave no route step: 153_12's (200 / 50) up to the
            // ledge left everything past it "no walking route" (2026-11-04). FieldNavigator.ResolveGrapples finds the floor there, or drops it.
            if (d1 > 0 && len > 0.5f) landing = (at.X - fx / len * d1, at.Z - fz / len * d1);
            anchors[id] = (at, landing);
        }
        return anchors;
    }

    // ── Palace ROOM-MODEL spots ───────────────────────────────────────────────────────────

    /// <summary>
    /// A Palace field's CLIMBS, JUMPS and DOORS — not in the field's hit files at all: they live in the ROOM MODELS
    /// (RE_FINDINGS §57d). Extracted offline by <c>database\tools\action_hits.py --write</c> into
    /// <c>navmesh\palace_actions.txt</c>: "F151_001 2 -1761.5 0.0 -2953.7 -1" = field, FLDACTIONNAME id (1 Target,
    /// 2 Climb, 3 Jump Down, 4 Jump, 5 Slide, 16 Open Door), position, index of the traversal's OTHER END (-1 none) —
    /// kept for routes through actions. Verified live: the Castle Gate climb stands where the game said "Climb" (Haru's
    /// log), and Kamoshida's lock door at the very point the prompt panel targets (kind 4 id 16). No presence flags: they
    /// are part of the geometry; hidden doors are left out of the file (a secret must not be listed).
    /// </summary>
    private static List<FieldTarget> RoomSpots(int major, int minor, string[] actionNames)
    {
        var list = new List<FieldTarget>();
        if (!RoomSpotTable().TryGetValue((major, minor), out var rows)) return list;
        // The pair link is stored on ONE end (the child); either end faces the other: the climb faces the ledge it climbs,
        // the jump-down faces the drop. Measured at the Castle Gate: the game raises "Climb" only against the ledge,
        // 54 cm past the spot's centre, facing it.
        var other = new int[rows.Count];
        Array.Fill(other, -1);
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].pair >= 0 && rows[i].pair < rows.Count) { other[i] = rows[i].pair; if (other[rows[i].pair] < 0) other[rows[i].pair] = i; }
        for (int i = 0; i < rows.Count; i++)
        {
            var (id, x, y, z, _, nx, nz, toMajor, toMinor, doorId) = rows[i];
            var t = new FieldTarget
            {
                Index = -1, TextId = id, PromptType = 2, IsAction = true, IsDoor = DoorActions.Contains(id),
                X = x, Y = y, Z = z, Name = id == OpenDoor ? DoorName : id > 0 && id < actionNames.Length ? actionNames[id] : "",
                DoorNX = nx, DoorNZ = nz, DoorId = doorId,
            };
            // A door INTO another field (its door script's CALL_FIELD, written by action_hits.py): an exit as well as a door,
            // named by where it leads — the game's own prompt there says "Go to, West Building 1F" (Haru, 2026-09-28: "a door
            // which takes us to another area isn't audible or in the pathfinder").
            // ⚠ Never in a SAFE ROOM: the safe rooms share one room model, whose door script calls Kamoshida's Castle Gate (F152_051
            // and F156_051 read "Door to Castle Gate"), and every safe room of a Palace is the same field — the Central Hall 2F one
            // said "Door to Castle Gate" too (Haru's save, 2026-10-28). The game names the way out at run time, at the door.
            if (t.IsDoor && toMajor > 0 && minor < SafeRoomMinor && FieldNames.PlaceOf(toMajor, toMinor) is { } place)
            {
                // Another LEVEL of the same place — the Central Tower is 151_7, 9, 10 and 11, and "Door to Central Tower" in the
                // Central Tower was not heard as the door at the top of its stairs (Haru, 2026-10-28): named by the minimap's own
                // title of where it leads, "Door to Tower: Middle Level", as the map screen calls that level.
                if (place == FieldNames.PlaceOf(major, minor) && PalaceMap.Title(toMajor, toMinor) is { } level) place = level;
                (t.Name, t.IsExit) = (DoorTo + place, true);
                (t.NamedByPlace, t.LeadsTo) = (true, (toMajor, toMinor, 0));
            }
            if (other[i] >= 0)
            {
                float dx = rows[other[i]].x - x, dz = rows[other[i]].z - z, len = MathF.Sqrt(dx * dx + dz * dz);
                if (len > 10f) (t.FaceX, t.FaceZ) = (dx / len, dz / len);
                (t.PairX, t.PairY, t.PairZ) = (rows[other[i]].x, rows[other[i]].y, rows[other[i]].z);
            }
            var fieldZones = ActionZoneTable().TryGetValue((major, minor), out var zs) ? zs : null;
            if (fieldZones != null && fieldZones.TryGetValue(i, out var zone)) (t.ActionZone, t.ActionZoneY) = zone;
            // a Climb's or Jump Down's way SQUARE to its ledge when the way to its pair's spot runs slant across it: the game's Jump Down test casts 50 cm
            // along his facing for the ledge's lip (155_5's Jump Down 12, 41 degrees off: no prompt for either walker; PromptZone.SquareTo, RE §129) -
            // only where the square way still crosses the PAIR's quad, as the game's zone test wants (a landing Target has no quad on file: kept)
            if ((id == ClimbAction || id == JumpDownAction) && t.ActionZone is { } az && !float.IsNaN(t.FaceX) && other[i] >= 0
                && fieldZones != null && fieldZones.TryGetValue(other[i], out var pair)
                && az.SquareTo(new System.Numerics.Vector2(t.FaceX, t.FaceZ), SlantDeg) is { } square && pair.Zone.CrossedBy(az.Centre, square, PairRayCm))
                (t.FaceX, t.FaceZ) = (square.X, square.Y);
            // a Jump to a Jump: where it lands (155_5's Jump 3 lands in Jump 4's zone under a 1.2 m strip - no prompt for either walker, RE §129)
            if (id == JumpAction && other[i] >= 0 && rows[other[i]].id == JumpAction && fieldZones != null && fieldZones.TryGetValue(other[i], out var land))
                (t.LandingZone, t.LandingZoneY) = land;
            Array.Fill(t.Flags, Unused);
            // A "Target" (FLDACTIONNAME 1) is only where a Jump Down LANDS — no prompt, nothing to press (Haru, 2026-09-28:
            // "stuff I can't interact with in the lobby"). Not listed; the Jump Down still lands there (its Pair, the routes).
            if (id != LandingTarget) list.Add(t);
        }
        return list;
    }

    /// <summary>Every Palace door whose script names the field it leads to (not a safe room's: they share one model and its script,
    /// the note in RoomSpots) — <see cref="PalaceGraph"/>.</summary>
    internal static List<PalaceGraph.Door> PalaceExits()
    {
        var doors = RoomSpotTable().SelectMany(f => f.Value.Where(r => r.toMajor > 0 && DoorActions.Contains(r.id) && f.Key.Item2 < SafeRoomMinor)
                                                  .Select(r => new PalaceGraph.Door(f.Key.Item1, f.Key.Item2, r.x, r.y, r.z, r.toMajor, r.toMinor))).ToList();
        // the named hits that lead on, the Castle Gate's Entrance (tools\palace_links.py)
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "palace_links.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ');
                    if (p.Length < 6 || line.StartsWith('#')) continue;
                    float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
                    doors.Add(new PalaceGraph.Door(int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)), F(p[1]), F(p[2]), F(p[3]), int.Parse(p[4]), int.Parse(p[5])));
                }
        }
        catch (Exception ex) { LogError($"[Targets] palace_links.txt: {ex.Message}"); }
        return doors;
    }

    private static Dictionary<(int, int, int, int), HashSet<(int, int)>>? _doorReach;

    /// <summary>Can one of a field's doors be reached from another (walktest --door-reach, navmesh\palace_door_reach.txt)? A door the file
    /// does not hold: yes, the live route has the last word.</summary>
    internal static bool DoorReaches(PalaceGraph.Door a, PalaceGraph.Door b)
    {
        if (_doorReach == null)
        {
            var table = new Dictionary<(int, int, int, int), HashSet<(int, int)>>();
            try
            {
                string path = Path.Combine(ModDir, "navmesh", "palace_door_reach.txt");
                if (File.Exists(path))
                    foreach (string line in File.ReadLines(path))
                    {
                        string[] p = line.Split(' ');
                        if (p.Length < 3 || line.StartsWith('#')) continue;
                        var to = new HashSet<(int, int)>();
                        for (int i = 3; i + 1 < p.Length; i += 2) to.Add((int.Parse(p[i]), int.Parse(p[i + 1])));
                        table[(int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)), int.Parse(p[1]), int.Parse(p[2]))] = to;
                    }
            }
            catch (Exception ex) { LogError($"[Targets] palace_door_reach.txt: {ex.Message}"); }
            _doorReach = table;
        }
        return !_doorReach.TryGetValue((a.FromMajor, a.FromMinor, (int)MathF.Round(a.X), (int)MathF.Round(a.Z)), out var reached)
               || reached.Contains(((int)MathF.Round(b.X), (int)MathF.Round(b.Z)));
    }

    /// <summary>A Palace field's DOORS (the room-model spots above; hidden doors are not in the file) — the hiding spots
    /// leave out the point covers beside them (<see cref="CoverParse.ByDoor"/>).</summary>
    internal static List<System.Numerics.Vector3> PalaceDoors(int major, int minor)
        => RoomSpotTable().TryGetValue((major, minor), out var rows)
            ? rows.Where(r => DoorActions.Contains(r.id)).Select(r => new System.Numerics.Vector3(r.x, r.y, r.z)).ToList() : new();

    private static Dictionary<(string Stem, int Hit), (int Major, int Minor, int Div)>? _walkinExits;
    private static Dictionary<(string Stem, uint Flag), List<int>>? _fogTriggers;
    private static Dictionary<(string Stem, int Hit), bool>? _mementosExits;

    /// <summary>The walk-in hits whose script reveals a Palace fog area that has no hidden block of its own (navmesh\fog_triggers.txt,
    /// "F154_003_00 8 20000499" = field stem, hit index, the area's flag): Kaneshiro's guard room lifts at its encounter's trigger
    /// (2026-11-11). Empty when there is none.</summary>
    internal static IReadOnlyList<int> FogTriggers(string stem, uint flag)
    {
        if (_fogTriggers == null)
        {
            var table = new Dictionary<(string, uint), List<int>>();
            try
            {
                string path = Path.Combine(ModDir, "navmesh", "fog_triggers.txt");
                if (File.Exists(path))
                    foreach (string line in File.ReadLines(path))
                    {
                        string[] p = line.Split(' ');
                        if (p.Length < 3 || line.StartsWith('#')) continue;
                        var key = (p[0], Convert.ToUInt32(p[2], 16));
                        if (!table.TryGetValue(key, out var hits)) table[key] = hits = new();
                        hits.Add(int.Parse(p[1]));
                    }
                else Log("[Targets] navmesh\\fog_triggers.txt missing — fog with no block of its own waits for last");
            }
            catch (Exception ex) { LogError($"[Targets] fog_triggers.txt: {ex.Message}"); }
            _fogTriggers = table;
        }
        return _fogTriggers.TryGetValue((stem, flag), out var found) ? found : Array.Empty<int>();
    }
    private const int HeadUp = 468, HeadDown = 469;   // FLDPLACENAME: "Head Up", "Head Down" (Area 2's named exits)

    /// <summary>navmesh\mementos_exits.txt ("F191_065_00 3 next" = field stem, hit index, next | prev) — true = next (down).</summary>
    private static Dictionary<(string Stem, int Hit), bool> MementosExits()
    {
        if (_mementosExits != null) return _mementosExits;
        var table = new Dictionary<(string, int), bool>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "mementos_exits.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ');
                    if (p.Length < 3 || line.StartsWith('#')) continue;
                    table[(p[0], int.Parse(p[1]))] = p[2] == "next";   // lang: id
                }
            else Log("[Targets] navmesh\\mementos_exits.txt missing — Mementos rest areas' escalators say Exit");
        }
        catch (Exception ex) { LogError($"[Targets] mementos_exits.txt: {ex.Message}"); }
        return _mementosExits = table;
    }

    private static HashSet<(string Stem, int Hit)>? _deadTriggers;

    /// <summary>navmesh\dead_triggers.txt (tools\dead_triggers.py): the real-world hits whose trigger no arrival reaches (DeadTriggers).</summary>
    internal static HashSet<(string Stem, int Hit)> DeadTriggerTable()
    {
        if (_deadTriggers != null) return _deadTriggers;
        var set = new HashSet<(string Stem, int Hit)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "dead_triggers.txt");
            if (File.Exists(path)) set = DeadTriggers.Parse(File.ReadLines(path));
            else Log("[Targets] navmesh\\dead_triggers.txt missing - every trigger listed");
        }
        catch (Exception ex) { LogError($"[Targets] dead_triggers.txt: {ex.Message}"); }
        return _deadTriggers = set;
    }

    internal const string StorySpotName = "Story spot";   // Haru's word, 2026-11-15
    private static StoryWays? _storyWays;

    /// <summary>navmesh\story_ways.txt (tools\story_ways.py): a guided story day's refused ways and bookmarks (StoryWays).</summary>
    internal static StoryWays StoryWayTable()
    {
        if (_storyWays != null) return _storyWays;
        var ways = StoryWays.Parse(Array.Empty<string>());
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "story_ways.txt");
            if (File.Exists(path)) ways = StoryWays.Parse(File.ReadLines(path));
            else Log("[Targets] navmesh\\story_ways.txt missing - no story way known");
        }
        catch (Exception ex) { LogError($"[Targets] story_ways.txt: {ex.Message}"); }
        return _storyWays = ways;
    }

    private static HashSet<(string Stem, int Hit)>? _storySpots;
    private static Dictionary<(string Stem, int Hit), int> _storyGroups = new();   // published whole, before _storySpots (review, 2026-11-28)

    /// <summary>navmesh\story_spots.txt (tools\story_spots.py): the no-prompt hits whose scripts play a story scene as Joker walks in. The same
    /// "stem hit" lines as dead_triggers.txt, a third column the scene's group (its lowest hit: one scene, several triggers).</summary>
    internal static HashSet<(string Stem, int Hit)> StorySpotTable()
    {
        if (_storySpots != null) return _storySpots;
        var set = new HashSet<(string Stem, int Hit)>();
        var groups = new Dictionary<(string Stem, int Hit), int>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "story_spots.txt");
            if (File.Exists(path))
            {
                var lines = File.ReadAllLines(path);
                set = DeadTriggers.Parse(lines);
                foreach (string line in lines)
                {
                    var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (!line.StartsWith('#') && p.Length >= 3 && int.TryParse(p[1], out int hit) && int.TryParse(p[2], out int scene))
                        groups[(p[0], hit)] = scene;
                }
            }
            else Log("[Targets] navmesh\\story_spots.txt missing - no story spot listed");
        }
        catch (Exception ex) { LogError($"[Targets] story_spots.txt: {ex.Message}"); }
        _storyGroups = groups;
        return _storySpots = set;
    }

    private static HashSet<(string Stem, int Hit)>? _rightLevers;

    /// <summary>navmesh\right_levers.txt (tools\right_levers.py): the right pair of a lever puzzle, from the game's own scripts - each lever's
    /// procedure sets the puzzle's flag only once the other's is pulled (151_3's prison levers B and D, 151_15's dining room first pair). The same
    /// "stem hit" lines as dead_triggers.txt.</summary>
    internal static HashSet<(string Stem, int Hit)> RightLeverTable()
    {
        if (_rightLevers != null) return _rightLevers;
        var set = new HashSet<(string Stem, int Hit)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "right_levers.txt");
            if (File.Exists(path)) set = DeadTriggers.Parse(File.ReadLines(path));
            else Log("[Targets] navmesh\\right_levers.txt missing - no lever marked in the Third Eye");
        }
        catch (Exception ex) { LogError($"[Targets] right_levers.txt: {ex.Message}"); }
        return _rightLevers = set;
    }

    private static Dictionary<(string Stem, int Hit), (string Colour, int Flag)>? _leverColours;

    /// <summary>navmesh\lever_colours.txt (tools\lever_colours.py): a lever's colour from the game's own hit script, the procedure it runs
    /// (156_6's D05_GIM_BLUE_SWITCH01 - 03, D05_GIM_YELLOW_SWITCH: the blue ones switch one flag, the yellow another), and the flag its switch keeps
    /// ("-" unknown). "stem hit colour flag" lines.</summary>
    internal static Dictionary<(string Stem, int Hit), (string Colour, int Flag)> LeverColourTable()
    {
        if (_leverColours != null) return _leverColours;
        var table = new Dictionary<(string Stem, int Hit), (string Colour, int Flag)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "lever_colours.txt");
            if (File.Exists(path))
                foreach (var line in File.ReadLines(path))
                {
                    var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length >= 3 && !line.StartsWith('#') && int.TryParse(f[1], out int hit))
                        table[(f[0], hit)] = (f[2], f.Length > 3 && int.TryParse(f[3], out int flag) ? flag : -1);
                }
            else Log("[Targets] navmesh\\lever_colours.txt missing - levers say no colour");
        }
        catch (Exception ex) { LogError($"[Targets] lever_colours.txt: {ex.Message}"); }
        return _leverColours = table;
    }

    private static Dictionary<(string Stem, int Hit), List<(int Flag, int Cond, bool CondOn, bool Set)>>? _gateToggles;

    /// <summary>navmesh\gate_toggles.txt (tools\gate_toggles.py): the flag a float flips as Joker floats through (156_6's green airlocks call
    /// gate_green_chenge, 7998) - "+" when it turns it on instead (06 to 07's first pass) - and the condition it does so under ("8002=1"; -1 none).
    /// "stem hit [+]flag [cond=1|0]" lines.</summary>
    internal static Dictionary<(string Stem, int Hit), List<(int Flag, int Cond, bool CondOn, bool Set)>> GateToggleTable()
    {
        if (_gateToggles != null) return _gateToggles;
        var table = new Dictionary<(string Stem, int Hit), List<(int Flag, int Cond, bool CondOn, bool Set)>>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "gate_toggles.txt");
            if (File.Exists(path))
                foreach (var line in File.ReadLines(path))
                {
                    var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    bool set = f.Length >= 3 && f[2].StartsWith('+');
                    if (f.Length < 3 || line.StartsWith('#') || !int.TryParse(f[1], out int hit) || !int.TryParse(f[2].TrimStart('+'), out int flag)) continue;
                    (int cond, bool on) = (-1, false);
                    if (f.Length > 3 && f[3].Split('=') is { Length: 2 } c && int.TryParse(c[0], out int cf)) (cond, on) = (cf, c[1] == "1");
                    if (!table.TryGetValue((f[0], hit), out var list)) table[(f[0], hit)] = list = new();
                    list.Add((flag, cond, on, set));
                }
            else Log("[Targets] navmesh\\gate_toggles.txt missing - routes to levers plan no float that switches");
        }
        catch (Exception ex) { LogError($"[Targets] gate_toggles.txt: {ex.Message}"); }
        return _gateToggles = table;
    }

    private static Dictionary<(string Field, int Door), DoorLocks.Bit[]>? _doorLocks;

    /// <summary>navmesh\door_locks.txt (tools\door_locks.py): the doors a script keeps shut, and while which story bits (DoorLocks).</summary>
    internal static Dictionary<(string Field, int Door), DoorLocks.Bit[]> DoorLockTable()
    {
        if (_doorLocks != null) return _doorLocks;
        var table = new Dictionary<(string Field, int Door), DoorLocks.Bit[]>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "door_locks.txt");
            if (File.Exists(path)) table = DoorLocks.Parse(File.ReadLines(path));
            else Log("[Targets] navmesh\\door_locks.txt missing - doors a script keeps shut stay open ground");
        }
        catch (Exception ex) { LogError($"[Targets] door_locks.txt: {ex.Message}"); }
        return _doorLocks = table;
    }

    private static List<KickParts.Part>? _kickParts;

    /// <summary>navmesh\kick_parts.txt (tools\kick_parts.py): the Kick Downs that drop a part into the way they open (KickParts).</summary>
    internal static List<KickParts.Part> KickTable()
    {
        if (_kickParts != null) return _kickParts;
        var parts = new List<KickParts.Part>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "kick_parts.txt");
            if (File.Exists(path)) parts = KickParts.Parse(File.ReadLines(path));
            else Log("[Targets] navmesh\\kick_parts.txt missing - a Kick Down's way stays unknown until kicked");
        }
        catch (Exception ex) { LogError($"[Targets] kick_parts.txt: {ex.Message}"); }
        return _kickParts = parts;
    }

    private static List<DigitRows.Row>? _digitRows;

    /// <summary>navmesh\digit_rows.txt (tools\digit_rows.py): the pedestals whose rows spell a code - Futaba's Chamber of Guilt (DigitRows).</summary>
    internal static List<DigitRows.Row> DigitRowTable()
    {
        if (_digitRows != null) return _digitRows;
        var rows = new List<DigitRows.Row>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "digit_rows.txt");
            if (File.Exists(path)) rows = DigitRows.Parse(File.ReadLines(path));
            else Log("[Targets] navmesh\\digit_rows.txt missing - the Chamber of Guilt's pedestals stay Interactables");
        }
        catch (Exception ex) { LogError($"[Targets] digit_rows.txt: {ex.Message}"); }
        return _digitRows = rows;
    }

    /// <summary>navmesh\walkin_exits.txt ("F001_002_01 4 1 2 0" = field stem, hit index, the field it leads to).</summary>
    private static Dictionary<(string Stem, int Hit), (int Major, int Minor, int Div)> WalkinExits()
    {
        if (_walkinExits != null) return _walkinExits;
        var table = new Dictionary<(string, int), (int, int, int)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "walkin_exits.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ');
                    if (p.Length < 5 || line.StartsWith('#')) continue;
                    table[(p[0], int.Parse(p[1]))] = (int.Parse(p[2]), int.Parse(p[3]), int.Parse(p[4]));
                }
            else Log("[Targets] navmesh\\walkin_exits.txt missing — no nameless ways out");
        }
        catch (Exception ex) { LogError($"[Targets] walkin_exits.txt: {ex.Message}"); }
        return _walkinExits = table;
    }

    private static Dictionary<(string Field, int Hit), (float X, float Y, float Z)>? _walkInStands;

    /// <summary>A Palace walk-in's place to stand in its trigger, from navmesh\palace_links.txt ("F153_012 x y z 153 3 walkin 0": walktest --door-reach wrote
    /// it, on the side the field's doors reach). Its centre can lie past a wall: 153_12's way to 153_3 is centred on a ramp behind a barrier, and the list
    /// said "no walking route" to it (2026-11-04). The scanner, its routes and U go to the same place.</summary>
    private static Dictionary<(string Field, int Hit), (float X, float Y, float Z)> WalkInStands()
    {
        if (_walkInStands != null) return _walkInStands;
        var table = new Dictionary<(string, int), (float, float, float)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "palace_links.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ');
                    if (p.Length < 8 || line.StartsWith('#') || p[6] != "walkin") continue;   // lang: id
                    float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
                    table[(p[0], int.Parse(p[7]))] = (F(p[1]), F(p[2]), F(p[3]));
                }
        }
        catch (Exception ex) { LogError($"[Targets] palace_links.txt (walk-ins): {ex.Message}"); }
        return _walkInStands = table;
    }

    private static Dictionary<(string Field, int Hit), (float X, float Y, float Z)>? _hitLandings;

    /// <summary>navmesh\hit_actions.txt (tools\hit_actions.py): where a trigger-list climb or jump's script lands Joker - the field position its
    /// FLD_PC_MODEL_ACTION names, the place its FLD_PC_MODEL_REQ_ACTION writes, or Joker's last FLD_PC_COVER_RUN. Ten in all the Palaces.</summary>
    private static Dictionary<(string Field, int Hit), (float X, float Y, float Z)> HitLandings()
    {
        if (_hitLandings != null) return _hitLandings;
        var table = new Dictionary<(string, int), (float, float, float)>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "hit_actions.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length < 5 || line.StartsWith('#')) continue;
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    // one bad line is left out, not the whole table (the review, 2026-12-15)
                    if (int.TryParse(p[1], out int hit) && float.TryParse(p[2], System.Globalization.NumberStyles.Float, inv, out float x)
                        && float.TryParse(p[3], System.Globalization.NumberStyles.Float, inv, out float y) && float.TryParse(p[4], System.Globalization.NumberStyles.Float, inv, out float z))
                        table[(p[0], hit)] = (x, y, z);
                    else LogError($"[Targets] hit_actions.txt: a line not read, left out: {line}");
                }
        }
        catch (Exception ex) { LogError($"[Targets] hit_actions.txt: {ex.Message}"); }
        return _hitLandings = table;
    }

    private static Dictionary<(string Field, int Hit), WarpRows.Row>? _warps;
    internal const string WarpOwnName = "@";   // a prompted move: named by its hit, as its scanner row

    /// <summary>navmesh\palace_warps.txt (tools\palace_warps.py, placed by walktest --door-reach): the moves inside one Palace field (<see cref="WarpRows"/>).</summary>
    private static Dictionary<(string Field, int Hit), WarpRows.Row> Warps()
    {
        if (_warps != null) return _warps;
        var table = new Dictionary<(string, int), WarpRows.Row>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "palace_warps.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                    if (WarpRows.Parse(line) is { } row) table[(row.Field, row.Hit)] = row;
        }
        catch (Exception ex) { LogError($"[Targets] palace_warps.txt: {ex.Message}"); }
        return _warps = table;
    }

    private static Dictionary<(string Stem, int Hit), (float X, float Z)?>? _throughExits;

    /// <summary>navmesh\through_exits.txt ("F001_002_00 12 -300.0 0.0" = field stem, hit index, how far its script moves Joker, cm):
    /// the hits whose script moves Joker on in the same field and calls no other (tools\through_exits.py) — the ticket gates the
    /// real world's routes go through, each ONE way (Go Inside east, Go Outside west).</summary>
    private static Dictionary<(string Stem, int Hit), (float X, float Z)?> ThroughExits()
    {
        if (_throughExits != null) return _throughExits;
        var set = new Dictionary<(string, int), (float, float)?>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "through_exits.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ');
                    if (p.Length < 2 || line.StartsWith('#')) continue;
                    set[(p[0], int.Parse(p[1]))] = p.Length >= 4
                        ? (float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture))
                        : null;
                }
        }
        catch (Exception ex) { LogError($"[Targets] through_exits.txt: {ex.Message}"); }
        return _throughExits = set;
    }

    private static Dictionary<(int, int), List<(int id, float x, float y, float z, int pair, float nx, float nz, int toMajor, int toMinor, int doorId)>>? _roomSpots;

    private static Dictionary<(int, int), Dictionary<int, (PromptZone Zone, float Y)>>? _actionZones;

    /// <summary>The room models' own action QUADS (navmesh\action_zones.txt, action_hits.py --write): "F155_005 13 300 -2200 400 -2200 300 -1800 400 -1800 -600" =
    /// field, the row's index in the field's palace_actions.txt lines, corners C0 C1 C2 C3 (x z), height. The game offers the action only with Joker over its quad
    /// (RE_FINDINGS §117e) - FieldNavigator leaves out one no body can stand in.</summary>
    private static Dictionary<(int, int), Dictionary<int, (PromptZone Zone, float Y)>> ActionZoneTable()
    {
        if (_actionZones != null) return _actionZones;
        var table = new Dictionary<(int, int), Dictionary<int, (PromptZone, float)>>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "action_zones.txt");
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (line.StartsWith('#') || p.Length < 11 || p[0].Length != 8) continue;
                    try   // one bad line costs that line, not the rest of the table (the review, 2026-11-14)
                    {
                        var key = (int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)));
                        var c = new System.Numerics.Vector2[4];
                        for (int k = 0; k < 4; k++) c[k] = new(float.Parse(p[2 + 2 * k], inv), float.Parse(p[3 + 2 * k], inv));
                        var zone = new PromptZone(PromptZone.Quad, 0, (c[0] + c[1] + c[2] + c[3]) / 4f, 0f, c[0], c[1], c[2], c[3]);
                        if (!table.TryGetValue(key, out var rows)) table[key] = rows = new();
                        rows[int.Parse(p[1])] = (zone, float.Parse(p[10], inv));
                    }
                    catch (FormatException) { LogError($"[Targets] action_zones.txt: a bad line left out: {line}"); }
                }
        }
        catch (Exception ex) { LogError($"[Targets] action_zones.txt: {ex.Message}"); }
        return _actionZones = table;
    }

    private static Dictionary<(int, int), List<(int id, float x, float y, float z, int pair, float nx, float nz, int toMajor, int toMinor, int doorId)>> RoomSpotTable()
    {
        if (_roomSpots != null) return _roomSpots;
        var table = new Dictionary<(int, int), List<(int, float, float, float, int, float, float, int, int, int)>>();
        try
        {
            string path = Path.Combine(ModDir, "navmesh", "palace_actions.txt");
            if (File.Exists(path))
                foreach (string line in File.ReadLines(path))
                {
                    string[] p = line.Split(' ');
                    if (p.Length < 6 || p[0].Length != 8) continue;
                    var key = (int.Parse(p[0].Substring(1, 3)), int.Parse(p[0].Substring(5, 3)));
                    if (!table.TryGetValue(key, out var rows)) table[key] = rows = new();
                    rows.Add((int.Parse(p[1]), float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture),
                              float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture),
                              int.Parse(p[5]),
                              p.Length >= 8 ? float.Parse(p[6], System.Globalization.CultureInfo.InvariantCulture) : 0f,
                              p.Length >= 8 ? float.Parse(p[7], System.Globalization.CultureInfo.InvariantCulture) : 0f,
                              p.Length >= 10 ? int.Parse(p[8]) : 0, p.Length >= 10 ? int.Parse(p[9]) : 0,   // a door: the field it leads to (0 0 = none)
                              p.Length >= 11 ? int.Parse(p[10]) : -1));   // a door: its id, for the game's live door list
                }
            else Log("[Targets] navmesh\\palace_actions.txt missing — no Palace climbs / jumps / doors");
        }
        catch (Exception ex) { LogError($"[Targets] palace_actions.txt: {ex.Message}"); }
        return _roomSpots = table;
    }

    internal static bool IsUsed(uint flag) => flag != Unused;

    /// <summary>
    /// Where the field can place NPCs: FBN block 14, variable-size entries — FBN ID s16 @+0x1C,
    /// path-node count s16 @+0x2C, nodes (vec3) from +0x30; the first node is where they stand.
    /// ⚠ This is every NPC the area can EVER hold. Who is there NOW, and their NAME, is asked of
    /// the game per FBN id (FLD_NPC_GET_NAMEID) by <see cref="FieldNavigator"/>.
    /// </summary>
    internal static List<(int FbnId, float X, float Y, float Z)> LoadNpcs(int major, int minor, int div)
        => NpcsIn(Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "DATA", $"F{major:D3}_{minor:D3}_{div:D2}.FBN"));

    // ── FIELD EVENTS ─────────────────────────────────────────────────────────────────────

    private const int SubTypeFieldEvent = 13;

    /// <summary>
    /// A FIELD EVENT's own spots and people (the May 5 buffet: Rice Dishes … Salad Dishes, Ryuji, Ann). A field event
    /// ("key free event", CALL_KF_EVENT) lays its own files over the field: <c>FIELD\KF_EVENT\DATA\Ennn_mmm_DD.FBN</c> and
    /// <c>KF_EVENT\HIT\Ennn_mmm_DD.HTB</c>, DD = the field's division (KF_EVENT.BIN pairs each with one field division: the
    /// buffet 181_101 = 10_15 div 0). Only the hits of the event's OWN kind are taken — sub-type 13, named from
    /// FLDKFECHECKNAME (the field-event check table): an event's other hits name their text ids from a table the mod does
    /// not know (Shujin's event exits stand where the floor's own doors are, but id 11 reads "Kichijoji" in the place
    /// table where the School Gate is) — silence beats a wrong name; the floor's own spots stay listed. NPC placements:
    /// FBN block 14, as a field's.
    /// ONE exception, a RE-PLACED spot: an event hit whose name, by the check table or the place table, is the name of one of the
    /// field's own spots standing within <see cref="TwinCm"/> of it is that spot, put back for the event — listed as its twin
    /// is. Central Street's Airsoft Shop (the field's hit hidden while flag 3648 is on, the story's own at 0.9 m: ACT_FLD_HIT_005
    /// takes Joker in) was missing while Ryuji led the way there (Haru, 2026-10-28: "the aresoft shop isn't apearing in the
    /// pathfinder"); an event hit named "Drink Stand" by the check table (Station Square, AC_UNDER_CENTER) has no twin and stays out.
    /// </summary>
    internal static (List<FieldTarget> Spots, List<(int FbnId, float X, float Y, float Z)> Npcs) LoadFieldEvent(int evMajor, int evMinor, int div,
        IReadOnlyList<FieldTarget> field)
    {
        var spots = new List<FieldTarget>();
        string stem = $"E{evMajor:D3}_{evMinor:D3}_{div:D2}";
        string fbn = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "KF_EVENT", "DATA", stem + ".FBN");
        string htb = Path.Combine(Config.ExtractedDataRoot, "BASE", "FIELD", "KF_EVENT", "HIT", stem + ".HTB");
        if (!File.Exists(fbn)) return (spots, new());
        if (File.Exists(htb))
        {
            var triggers = List(File.ReadAllBytes(fbn), 1, 0x64);
            var hits = List(File.ReadAllBytes(htb), 5, 0x3C);
            string[] names = Names("FLDKFECHECKNAME.FTD");
            for (int i = 0; i < Math.Min(triggers.Count, hits.Count); i++)
            {
                ReadOnlySpan<byte> t = triggers[i], h = hits[i];
                if (h[0x1E] != SubTypeFieldEvent)
                {
                    if (Twin(h, t, field) is { } twin)
                    {
                        twin.Index = i;
                        spots.Add(twin);
                    }
                    continue;
                }
                int textId = BinaryPrimitives.ReadInt16LittleEndian(h[0x1A..]);
                string name = textId > 0 && textId < names.Length ? names[textId] : "";
                if (name.StartsWith("KFECHK")) continue;   // the table's unused rows: KFECHK011 …; lang: id
                var target = new FieldTarget
                {
                    Index = i, Name = name, TextId = textId, PromptType = h[0x19],
                    X = BinaryPrimitives.ReadSingleBigEndian(t[0x08..]),
                    Y = BinaryPrimitives.ReadSingleBigEndian(t[0x0C..]),
                    Z = BinaryPrimitives.ReadSingleBigEndian(t[0x10..]),
                };
                for (int s = 0; s < 6; s++) target.Flags[s] = BinaryPrimitives.ReadUInt32LittleEndian(h[(s * 4)..]);
                spots.Add(target);
            }
        }
        return (spots, NpcsIn(fbn));
    }

    private const float TwinCm = 300f;

    /// <summary>The field's own spot an event hit re-places (<see cref="LoadFieldEvent"/>): same name by either table, within
    /// <see cref="TwinCm"/>, with a prompt to press — a copy of it at the event hit's place, with the event hit's own conditions.</summary>
    private static FieldTarget? Twin(ReadOnlySpan<byte> h, ReadOnlySpan<byte> t, IReadOnlyList<FieldTarget> field)
    {
        if (h[0x19] != 2) return null;
        int textId = BinaryPrimitives.ReadInt16LittleEndian(h[0x1A..]);
        if (textId <= 0) return null;
        float x = BinaryPrimitives.ReadSingleBigEndian(t[0x08..]), y = BinaryPrimitives.ReadSingleBigEndian(t[0x0C..]),
              z = BinaryPrimitives.ReadSingleBigEndian(t[0x10..]);
        string[] check = Names("FLDCHECKNAME.FTD"), place = Names("FLDPLACENAME.FTD");
        var named = new[] { textId < check.Length ? check[textId] : "", textId < place.Length ? place[textId] : "" };
        var b = field.FirstOrDefault(f => f.Name.Length > 0 && named.Contains(f.Name)
                                          && (f.X - x) * (f.X - x) + (f.Z - z) * (f.Z - z) < TwinCm * TwinCm);
        if (b is null) return null;
        var twin = new FieldTarget
        {
            Name = b.Name, TextId = b.TextId, PromptType = h[0x19], IsExit = b.IsExit, IsPlace = b.IsPlace, IsAction = b.IsAction,
            IsDoor = b.IsDoor, IsTalk = b.IsTalk, IsThrough = b.IsThrough, PushX = b.PushX, PushZ = b.PushZ, FaceX = b.FaceX, FaceZ = b.FaceZ,
            DoorNX = b.DoorNX, DoorNZ = b.DoorNZ, PairX = b.PairX, PairY = b.PairY, PairZ = b.PairZ, AnchorY = b.AnchorY, LandFloorY = b.LandFloorY, X = x, Y = y, Z = z,
        };
        for (int s = 0; s < 6; s++) twin.Flags[s] = BinaryPrimitives.ReadUInt32LittleEndian(h[(s * 4)..]);
        return twin;
    }

    private static List<(int FbnId, float X, float Y, float Z)> NpcsIn(string fbn)
    {
        var result = new List<(int, float, float, float)>();
        if (!File.Exists(fbn)) return result;
        byte[] file = File.ReadAllBytes(fbn);
        int o = 0;
        while (o + 16 <= file.Length)
        {
            int type = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o));
            int size = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 8));
            if (size < 16 || o + size > file.Length) break;
            if (type == 14 && BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 12)) != 0)
            {
                int count = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 16)), e = o + 32;
                for (int i = 0; i < count && e + 0x30 <= o + size; i++)
                {
                    int id = BinaryPrimitives.ReadInt16BigEndian(file.AsSpan(e + 0x1C));
                    int nodes = BinaryPrimitives.ReadInt16BigEndian(file.AsSpan(e + 0x2C));
                    if (nodes < 0 || e + 0x30 + nodes * 12 > o + size) break;
                    if (nodes > 0)
                        result.Add((id, BinaryPrimitives.ReadSingleBigEndian(file.AsSpan(e + 0x30)),
                                        BinaryPrimitives.ReadSingleBigEndian(file.AsSpan(e + 0x34)),
                                        BinaryPrimitives.ReadSingleBigEndian(file.AsSpan(e + 0x38))));
                    e += 0x30 + nodes * 12;
                }
                break;
            }
            o += size;
        }
        return result;
    }

    internal static string NpcName(int nameId)
    {
        string[] names = Names("FLDNPCNAME.FTD");
        return nameId > 0 && nameId < names.Length ? names[nameId] : "";
    }

    /// <summary>The fixed-size entries of the first block of this type. Block = {type, version,
    /// size, listOffset} big-endian; the list has a 16-byte header starting with its count.</summary>
    internal static List<byte[]> List(byte[] file, int blockType, int entrySize)
    {
        var entries = new List<byte[]>();
        int o = 0;
        while (o + 16 <= file.Length)
        {
            int type = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o));
            int size = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 8));
            int listOffset = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 12));
            if (size < 16 || o + size > file.Length) break;
            if (type == blockType && listOffset != 0)
            {
                int count = BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(o + 16));
                int first = o + 32;
                for (int i = 0; i < count && first + (i + 1) * entrySize <= o + size; i++)
                    entries.Add(file.AsSpan(first + i * entrySize, entrySize).ToArray());
                break;
            }
            o += size;
        }
        return entries;
    }

    /// <summary>A prompt's own word, from the table its sub-type names (as <see cref="Load"/> names a hit): 11 the place table, 9 the action table, 10 the NPC
    /// table, any other the check table (the Palace's in the Metaverse). Null for none.</summary>
    internal static string? PromptName(int sub, int textId, bool metaverse)
    {
        string[] names = Names(sub switch
        {
            SubTypePlace => "FLDPLACENAME.FTD",
            SubTypeAction => "FLDACTIONNAME.FTD",
            SubTypeTalk => "FLDNPCNAME.FTD",
            _ => metaverse ? "FLDDNGCHECKNAME.FTD" : "FLDCHECKNAME.FTD",
        });
        return textId > 0 && textId < names.Length && names[textId] is { Length: > 0 } name ? name : null;
    }

    /// <summary>FTD name table: count u16 @+0x0E, u32 offsets from +0x10, entry = {u8 length,
    /// u8, u16, text}.</summary>
    internal static string[] Names(string file)
    {
        // asked from the Flow worker, the SpotSounds thread and the key thread: one lock (a plain Dictionary written from two
        // threads can corrupt — full review, 2026-10-26)
        lock (_nameTables)
        {
            if (_nameTables.TryGetValue(file, out var cached)) return cached;

            // the game's language's table (Utils.GameTablePath: the extracted GameData\<language>, then BASE)
            string path = GameTablePath(file);
            var names = ReadNames(path);
            // FLDNPCNAME's row 0 is the table's placeholder in every language - "TEMP", "人物名(仮)", "인물명(임시)", "人物名（暂定）": never a
            // person's name (all the game's languages, 2026-12-10; CleanNpcName's "TEMP" was English only)
            if (file == "FLDNPCNAME.FTD" && names.Length > 0) names[0] = "";   // lang: mod text
            return _nameTables[file] = names;
        }
    }

    internal static string[] ReadNames(string path)
    {
        var names = Array.Empty<string>();
        try
        {
            byte[] d = File.ReadAllBytes(path);
            names = new string[BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(0x0E))];
            for (int i = 0; i < names.Length; i++)
            {
                int off = BinaryPrimitives.ReadInt32BigEndian(d.AsSpan(0x10 + i * 4));
                names[i] = "";
                if (off <= 0 || off + 4 > d.Length) continue;
                int len = Math.Min(d[off], d.Length - off - 4);
                names[i] = GameText.Decode(d.AsSpan(off + 4, len)).Trim();   // the game's encoding, not ASCII: "Café Leblanc"
            }
        }
        catch (Exception ex) { LogError($"[Targets] name table {path}: {ex.Message}"); }
        return names;
    }
}
