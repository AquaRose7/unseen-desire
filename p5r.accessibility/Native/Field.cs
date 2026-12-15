using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The current field and the player's position, read straight from memory — no flowscript call,
/// so it costs nothing and answers at once (a builtin costs a whole game frame EACH; seven of
/// them per key press was the lag Haru felt in the first scanner).
///
/// Everything here is lifted from the decompiled builtins (RE_FINDINGS.md §19, §23):
///   field task   node @ 0x142900BF8, id @ 0x142900BF0, valid while node+0xB8 == id; work @ node+0x48
///   FLD_GET_MAJOR / MINOR / DIV_INDEX = u16 work+0x1F0 / +0x1F2 / +0x1FA
///   FLD_CHECK_DUNGEON = major 100..199 — the Metaverse (Palaces, Mementos)
///   player model = one of work+0x2A8 / +0x2B8 / +0x4C0 / +0x4C8 (the game picks by mode flags)
///   model: handle int @+0x08, kind = top 6 bits of the first qword, transform node pointer at a
///          kind-dependent slot, position vec3 @ node+0xA0
///
/// Major / minor were confirmed live against the builtins across three field changes. ⚠ The
/// player-model read is NOT trusted on its own: the game's choice between the four slots
/// depends on a call we do not replicate, so <see cref="TryGetPlayerPosition"/> only accepts a
/// model whose handle equals the one FLD_PC_GET_RESHND gave us — identity from the game itself.
/// </summary>
internal static unsafe class Field
{
    private const int StaticNode = 0x2900BF8, StaticId = 0x2900BF0;   // image-relative
    private const int OffNodeId = 0xB8, OffMajor = 0x1F0, OffMinor = 0x1F2, OffDiv = 0x1FA;
    private static readonly int[] PlayerSlots = { 0x2A8, 0x2B8, 0x4C0, 0x4C8 };
    private const int OffHandle = 0x08, OffNodePosition = 0xA0;
    private const int OffDungeonPosition = 0x2A30, OffFacing = 0x2A40;

    internal static nint Work()
    {
        nint node = 0, id = 0, nodeId = 0;
        if (!TryReadRaw(BaseAddress + StaticNode, &node, 8) || node == 0) return 0;
        if (!TryReadRaw(BaseAddress + StaticId, &id, 8) || id == 0) return 0;
        if (!TryReadRaw(node + OffNodeId, &nodeId, 8) || nodeId != id) return 0;
        return TaskRegistry.WorkOf(node);
    }

    private const int OffPlayerState = 0x2C50;

    /// <summary>
    /// Joker's ACTION state: field work + 0x2C50 (short), the player's state machine (table 0x141999340 × 8; Cover and Beams read
    /// the same field). Measured live on 2026-11-06 (153_9, polled at 20 Hz through each action): 0 free (walking and running too),
    /// 1 hidden in cover, 2 Climb (1.1 s), 3 Jump Down (0.5 s), 4 Jump (0.4 s), 8 hit by a beam (RE §115), 11 the Grappling Hook
    /// (6.2 s, from the press to the landing, while his position reads (-6400, 0, -6400)). -1 when unreadable. Free read.
    /// </summary>
    internal static int PlayerState()
    {
        nint w = Work();
        short state = 0;
        return w != 0 && TryReadRaw(w + OffPlayerState, &state, 2) ? state : -1;
    }

    /// <summary>An action's animation plays: a Climb, a Jump Down, a Jump or the Grappling Hook's swing — only the states measured;
    /// another (Mementos' car, a crawl, a slide) is not assumed to be one. Joker "can move" all the while (<see cref="JokerCanMove"/>
    /// stays true through a 6 s swing).</summary>
    internal static bool InAction() => PlayerState() is 2 or 3 or 4 or 11;

    /// <summary>The player's position in a Metaverse field as the dungeon code keeps it — fieldWork + 0x2A30 (FLD_GET_DNG_PARTS_ROT
    /// finds the part under it): Joker on foot, the CAR once he is in it (Mementos, 2026-10-23: the platform's (8003, 2220, 15605),
    /// then the car along the track). Free read.</summary>
    internal static bool TryGetDungeonPosition(out float x, out float y, out float z)
    {
        x = y = z = 0;
        nint work = Work();
        float px = 0, py = 0, pz = 0;
        if (work == 0 || !TryReadRaw(work + OffDungeonPosition, &px, 4) || !TryReadRaw(work + OffDungeonPosition + 4, &py, 4)
            || !TryReadRaw(work + OffDungeonPosition + 8, &pz, 4) || !float.IsFinite(px) || !float.IsFinite(py) || !float.IsFinite(pz)) return false;
        (x, y, z) = (px, py, pz);
        return true;
    }

    /// <summary>The way Joker faces as the game's prompt test reads it (FUN_141137D50): (0, 0, 1) turned by the quaternion at fieldWork + 0x2A40,
    /// flattened. A unit vector. Free read. Live 2026-11-01: (0, 0.985, 0, 0.174) = yaw 160.</summary>
    internal static bool TryGetPlayerFacing(out float fx, out float fz)
    {
        fx = fz = 0;
        nint work = Work();
        float qx = 0, qy = 0, qz = 0, qw = 0;
        if (work == 0 || !TryReadRaw(work + OffFacing, &qx, 4) || !TryReadRaw(work + OffFacing + 4, &qy, 4)
            || !TryReadRaw(work + OffFacing + 8, &qz, 4) || !TryReadRaw(work + OffFacing + 12, &qw, 4)) return false;
        float x = 2f * (qx * qz + qw * qy), z = 1f - 2f * (qx * qx + qy * qy), len = MathF.Sqrt(x * x + z * z);
        if (!float.IsFinite(len) || len < 1e-3f) return false;
        (fx, fz) = (x / len, z / len);
        return true;
    }

    internal static bool TryGetCurrent(out int major, out int minor, out int div)
    {
        major = minor = div = -1;
        nint work = Work();
        ushort maj = 0, min = 0, dv = 0;
        if (work == 0 || !TryReadRaw(work + OffMajor, &maj, 2) || !TryReadRaw(work + OffMinor, &min, 2)
            || !TryReadRaw(work + OffDiv, &dv, 2)) return false;
        (major, minor, div) = (maj, min, dv);
        return true;
    }

    private const int OffPlaceLabel = 0x630, OffLabelWork = 0x48, OffLabelArea = 0x248, OffLabelPlace = 0x24A;

    /// <summary>
    /// The PLACE NAME the game shows now: two FLDPLACENAME ids in the field's label work (fieldWork + 0x630 -> + 0x48: u16 + 0x248 the area,
    /// + 0x24A the place). FUN_1410C6310 writes them from FLDPLACENO / FLDDNGPLACENO as a field loads; a field script's FLD_PLACE_NAME_SET_NO
    /// (builtin 0x1111, FUN_141169C90) overwrites them: Maruki's Palace on its October visit shows "??? Entryway" (439, 439) until flag 10579,
    /// Kamoshida's castle on the first visit "???" (250, 250), a safe room its fast-travel name (RE §144). False when unreadable or unset. Free read.
    /// </summary>
    internal static bool TryGetPlaceLabel(out int area, out int place)
    {
        area = place = 0;
        nint work = Work(), panel = 0, label = 0;
        ushort a = 0, p = 0;
        if (work == 0 || !TryReadRaw(work + OffPlaceLabel, &panel, 8) || panel == 0 || !TryReadRaw(panel + OffLabelWork, &label, 8) || label == 0
            || !TryReadRaw(label + OffLabelArea, &a, 2) || !TryReadRaw(label + OffLabelPlace, &p, 2) || a == 0 && p == 0) return false;
        (area, place) = (a, p);
        return true;
    }

    /// <summary>
    /// The FIELD EVENT this field was loaded for ("key free event", CALL_KF_EVENT: the May 5 buffet is 181_101), 0 / 0 for a
    /// plain field. The event's boot (FUN_1410AF080, kfevt_state.out) copies its id into the field request at + 0x1A / + 0x1C,
    /// and the field keeps that request at work + 0x1F0: u16 work + 0x20A / + 0x20C — live in the buffet, 181 and 101.
    /// ⚠ Not the globals KFEVT_GET_MAJOR reads (0x142900B08 / B0C): those are written by the boot only and never cleared.
    /// </summary>
    internal static bool TryGetFieldEvent(out int major, out int minor)
    {
        major = minor = 0;
        nint work = Work();
        ushort maj = 0, min = 0;
        if (work == 0 || !TryReadRaw(work + OffMajor + 0x1A, &maj, 2) || !TryReadRaw(work + OffMajor + 0x1C, &min, 2)) return false;
        (major, minor) = (maj, min);
        return true;
    }

    /// <summary>
    /// The field camera's state (decompiled camera builtins, nav_camera*.out): camera task node
    /// at fieldWork+0x100, its work at +0x48; MODE int @+0x10 — 5 = a FIXED camera placed by the
    /// map (FLD_CAMERA_SET_FIXED writes 5 there), and FLD_ROT_WORLD_CAMERA only acts in modes
    /// 0 and 6..10; script LOCK COUNT int @+0x268.
    /// </summary>
    internal static bool TryGetCameraView(out float tiltDeg, out float yawDeg, out bool playerTurning, out int mode)
    {
        // RE_FINDINGS §66 (live, 2026-10-17): camWork + 0x300 = the TILT in degrees (-35 looking down .. +45 looking up, 0 the
        // normal view), + 0x304 = the yaw (the GET_YAW convention, north 180), + 0x30C = 1.0 only while the PLAYER turns the
        // camera (0 during the game's own follow swing and the mod's FLD_ROT_WORLD_CAMERA). Free reads.
        tiltDeg = yawDeg = 0; playerTurning = false; mode = -1;
        nint work = Work(), node = 0, cam = 0;
        if (work == 0 || !TryReadRaw(work + 0x100, &node, 8) || node == 0) return false;
        if (!TryReadRaw(node + 0x48, &cam, 8) || cam == 0) return false;
        int m = 0; float tilt = 0, yaw = 0, turning = 0, speed = 0;
        if (!TryReadRaw(cam + 0x10, &m, 4) || !TryReadRaw(cam + 0x300, &tilt, 4) || !TryReadRaw(cam + 0x304, &yaw, 4)
            || !TryReadRaw(cam + 0x30C, &turning, 4) || !TryReadRaw(cam + 0x23C, &speed, 4)) return false;
        if (!float.IsFinite(tilt) || !float.IsFinite(yaw)) return false;
        // ⚠ Either way round: the flag read 1.0 turning RIGHT; a LEFT turn (J) went unspoken with "> 0.5" (Haru's ear test).
        // The turn speed (+ 0x23C, -7.5 holding L) is the second witness.
        (tiltDeg, yawDeg, playerTurning, mode) = (tilt, yaw, MathF.Abs(turning) > 0.5f || MathF.Abs(speed) > 0.01f, m);
        return true;
    }

    internal static bool TryGetCamera(out int mode, out int lockCount)
    {
        mode = lockCount = -1;
        nint work = Work(), node = 0, cam = 0;
        if (work == 0 || !TryReadRaw(work + 0x100, &node, 8) || node == 0) return false;
        if (!TryReadRaw(node + 0x48, &cam, 8) || cam == 0) return false;
        int m = 0, l = 0;
        if (!TryReadRaw(cam + 0x10, &m, 4) || !TryReadRaw(cam + 0x268, &l, 4)) return false;
        (mode, lockCount) = (m, l);
        return true;
    }

    /// <summary>
    /// The NPCs alive right now, as FBN id -> name id — the same walk FLD_NPC_GET_NAMEID does
    /// (`FUN_1410f7070`, nav_npc.out), but as a FREE memory read of the whole set at once:
    ///   manager  = *(fieldWork+0x2A0), kind (top 6 bits of its first qword) must be 0xB
    ///   npc task = manager[0xEE8] (+0x7740), its work at +0x48
    ///   two arrays of 0x290-byte entries: count int @+0x80 -> array ptr @+0x228 (FBN id = u16
    ///   behind the pointer at entry+0x10); count @+0x84 -> array @+0x220 (pointer at entry+0x08)
    ///   alive    = entry+0x20 != 0, flags(qword @+0) has 0x20000000010 and not 0x400000000000000,
    ///              and (flags has 0x20000000000 or entry+0x28 != 0)
    ///   name id  = int @ entry+0x280
    /// ⚠ Read-only and guarded hop by hop. UNVERIFIED LIVE until it has been seen to agree with
    /// the builtin — FieldNavigator logs the comparison.
    /// </summary>
    /// <param name="Shown">flags bit 45 (0x200000000000): the one a Mementos rest area offers — its four party NPCs (Ryuji twice,
    /// Morgana, Ann) are all "alive" by the second object (+ 0x28); only the Ryuji Haru met carries the bit (2026-10-23; Ann and
    /// Morgana sit in the waiting booth as scenery, the second Ryuji is not drawn).</param>
    /// <param name="Type">The person's row in the field's (or field event's) NPC table — the FBN id pointer points AT it
    /// (FIELD\NPC\FNTmmm_nnn_dd.BIN, KF_EVENT\NPC\ENTmmm_nnn_dd.BIN: 0x74-byte rows, u16 FBN id first): + 0x58 its TYPE —
    /// <see cref="ListenType"/> = a pair to overhear (the game's prompt "Listen", no name; RE_FINDINGS §57g).</param>
    /// <param name="Group">The row's + 0x50: the pair it belongs to (both people of one conversation carry the same).</param>
    /// <param name="Prompts">The game can offer a prompt at this person (FUN_1410E71B0's own gate: a talk script in the row, not -1; the
    /// entry's bit 0x40; none of 0x4400020000000000). Yongen-Jaya's chatting pair, with no prompt anywhere around it, has no script
    /// (FNT006_001: FBN 37 / 38, script -1). It was the entry's bit 1 until 2026-11-04: that missed Leblanc's customers.</param>
    /// <param name="HeardFlag">The row's + 0x5C: the story flag its conversation sets once heard (MAIN_ANNE's BIT_ON 1257; the
    /// investigation's 3F pairs 1272 and 1273, both members alike; -1 on a person with none — ENT137_101_02, RE §57g).</param>
    /// <param name="Listen">The game's prompt at this person is "Listen", not "Talk": the type word's 0x100 (RE_FINDINGS §57h).</param>
    /// <param name="ResId">The row's + 0x02 (u16): the id the field's scripts find the person by (FLD_NPCID_SEARCH_RESHND2(8687) = the
    /// bandit of 155_13).</param>
    /// <param name="PathNode">The path node the person is on (entry + 0xF0, FLD_NPC_GET_CURRENT_PATHNODE = FUN_15029B6F0), -1 unread.</param>
    /// <param name="StopNode">The node the game runs the person to (entry + 0xF4, written by FLD_NPC_STOP_PATHNODE = FUN_141166AF0).</param>
    /// <param name="Hidden">The model (entry + 0x28) is hidden: its + 0x18 bit 3 (MDL_VISIBLE and FLD_MODEL_SET_VISIBLE both end in
    /// FUN_14118AEC0). Used for the bandit only (<c>FieldNavigator.GivenName</c>): Haru never met a hidden person the list named.</param>
    /// <param name="Model">The place of the model the game's own lookup returns (entry + 0x28, <see cref="TryModelPosition"/>), null
    /// unread. Used for the bandit only: the towns' people keep X / Y / Z (Haru, 2026-11-14: "so far everything about the NPCs was great").</param>
    internal readonly record struct LiveNpc(int NameId, bool HasPosition, float X, float Y, float Z, bool Shown = true, int Type = 0, int Group = -1,
                                            bool Prompts = true, int HeardFlag = -1, float TalkRadius = 0f, bool Listen = false,
                                            float ViewDegrees = 360f, float InnerRadius = 0f, System.Numerics.Vector2? Forward = null,
                                            int ResId = -1, int PathNode = -1, int StopNode = -1, bool Hidden = false,
                                            (float X, float Y, float Z)? Model = null, int Character = -1, int Outfit = -1);

    /// <summary>A person's TYPE (+ 0x58) for a chatting PAIR: its two people are one entry (a named pair too). Whether the prompt is
    /// "Listen" is <see cref="LiveNpc.Listen"/>, not this: Leblanc's listening customers are type 0 (RE_FINDINGS §57h).</summary>
    internal const int ListenType = 9;

    /// <summary>A coordinate a field can have (cm): finite and within 10 km of the origin.</summary>
    private static bool Plausible(float v) => float.IsFinite(v) && MathF.Abs(v) < 1e6f;

    /// <summary>A friend walking with Joker whom the game can talk to now (<see cref="PartyTalk"/>): the party slot, the character and outfit their
    /// model is drawn as, the name id their prompt carries (CheckPrompt kind 5), where the game's own talk test has them.</summary>
    internal readonly record struct PartyWalker(int Slot, int Character, int Outfit, int NameId, float X, float Y, float Z);

    /// <summary>The friends walking with Joker the game offers its party talk at (<see cref="PartyTalk"/>: Hawaii's Ryuji and Yusuke, 2026-12-15) -
    /// free reads of the field work's four party slots; none in the Metaverse. False when the field cannot be read.</summary>
    internal static bool TryGetPartyWalkers(List<PartyWalker> into)
    {
        into.Clear();
        nint work = Work();
        ushort major = 0; uint fieldFlags = 0; ulong global = 0;
        if (work == 0 || !TryReadRaw(work + OffMajor, &major, 2) || !TryReadRaw(work + PartyTalk.OffFieldFlags, &fieldFlags, 4)
            || !TryReadRaw(BaseAddress + PartyTalk.GlobalSwitch, &global, 8)) return false;
        if (!PartyTalk.FieldOffers(major, fieldFlags, global)) return true;
        List<(short, short, int, int)>? rows = null;
        float* p = stackalloc float[3];   // once, outside the loop
        for (int i = 0; i < PartyTalk.Slots; i++)
        {
            nint slot = work + i * PartyTalk.SlotSize, model = 0;
            ulong flags = 0, head = 0, modelFlags = 0;
            short state = 0;
            if (!TryReadRaw(slot + PartyTalk.OffModel, &model, 8) || !TryReadRaw(slot + PartyTalk.OffFlags, &flags, 8)
                || !TryReadRaw(slot + PartyTalk.OffState, &state, 2)) continue;
            bool hidden = model != 0 && TryReadRaw(model + 0x18, &modelFlags, 8) && (modelFlags & 0x8UL) != 0;
            if (!PartyTalk.SlotOffers(model != 0, flags, state, hidden)) continue;
            if (!TryReadRaw(model, &head, 8) || !TryReadRaw(slot + PartyTalk.OffPlace, p, 12) || !Plausible(p[0]) || !Plausible(p[1]) || !Plausible(p[2])) continue;
            rows ??= PartyNameRows();
            int nameId = PartyTalk.NameIdOf(rows, head);
            if (nameId > 0) into.Add(new PartyWalker(i, CharacterOf(model), OutfitOf(model), nameId, p[0], p[1], p[2]));
        }
        return true;
    }

    /// <summary>The party talk's name table (<see cref="PartyTalk.NameTable"/>): (major, minor, condition, name id) rows; empty when unread. Read once
    /// for the table where the game keeps it (a list refresh read it whole each time - the review, 2026-12-15); again when it moves.</summary>
    private static List<(short, short, int, int)> PartyNameRows()
    {
        var rows = new List<(short, short, int, int)>();
        nint table = 0; uint inner = 0; int count = 0;
        if (!TryReadRaw(BaseAddress + PartyTalk.NameTable, &table, 8) || table == 0) return rows;
        if (_partyNames is { } known && known.Table == table) return known.Rows;
        if (!TryReadRaw(table + 0x10, &inner, 4)) return rows;
        nint at = table + (nint)inner;
        if (!TryReadRaw(at + 8, &count, 4) || count <= 0 || count > 64) return rows;
        for (int r = 0; r < count; r++)
        {
            nint row = at + 0x10 + r * 12;
            short rowMajor = 0, rowMinor = 0; int condition = 0; ushort name = 0;
            if (!TryReadRaw(row, &rowMajor, 2) || !TryReadRaw(row + 2, &rowMinor, 2) || !TryReadRaw(row + 4, &condition, 4) || !TryReadRaw(row + 8, &name, 2)) break;
            rows.Add((rowMajor, rowMinor, condition, name));
        }
        if (rows.Count > 0) _partyNames = new PartyNames(table, rows);
        return rows;
    }
    private sealed record PartyNames(nint Table, List<(short, short, int, int)> Rows);
    private static volatile PartyNames? _partyNames;

    internal static bool TryGetLiveNpcs(Dictionary<int, LiveNpc> into)
    {
        into.Clear();
        nint work = Work(), manager = 0, task = 0, npcWork = 0;
        ulong head = 0;
        if (work == 0 || !TryReadRaw(work + 0x2A0, &manager, 8) || manager == 0) return false;
        if (!TryReadRaw(manager, &head, 8) || (head >> 0x3A) != 0xB) return false;
        if (!TryReadRaw(manager + 0x7740, &task, 8) || task == 0) return false;
        if (!TryReadRaw(task + 0x48, &npcWork, 8) || npcWork == 0) return false;

        ReadNpcArray(npcWork, 0x80, 0x228, 0x10, into);
        ReadNpcArray(npcWork, 0x84, 0x220, 0x08, into);
        return true;
    }

    /// <summary>The character number of a CHARACTER model (head kind 2 or 5: its major), -1 for any other object or a failed read.</summary>
    private static int CharacterOf(nint model)
    {
        ulong head = 0;
        if (model == 0 || !TryReadRaw(model, &head, 8)) return -1;
        return (head >> 58) is 2 or 5 ? (int)((head >> 20) & 0xFFF) : -1;
    }

    /// <summary>The model NUMBER of a character model (head & 0xFFFF): the outfit it is drawn in. The party's everyday models 001 - 006
    /// are their portraits' outfits 01 - 06 (summer uniform, winter uniform, summer clothes, winter clothes, midwinter uniform, midwinter
    /// clothes) - Ryuji's textures: 001 the red "No Mo' Rules" T-shirt, 002 the blazer over the yellow T-shirt, 003 the yellow tank top,
    /// 004 the purple hoodie (2026-12-01). -1 for any other object or a failed read.</summary>
    internal static int OutfitOf(nint model)
    {
        ulong head = 0;
        if (model == 0 || !TryReadRaw(model, &head, 8)) return -1;
        return (head >> 58) is 2 or 5 ? (int)(head & 0xFFFF) : -1;
    }

    private static void ReadNpcArray(nint npcWork, int countAt, int arrayAt, int idPointerAt, Dictionary<int, LiveNpc> into)
    {
        int count = 0; nint array = 0;
        if (!TryReadRaw(npcWork + countAt, &count, 4) || count <= 0 || count > 512) return;
        if (!TryReadRaw(npcWork + arrayAt, &array, 8) || array == 0) return;
        float* p = stackalloc float[3];
        for (int i = 0; i < count; i++)
        {
            nint entry = array + i * 0x290, first = 0, model = 0, idPointer = 0;
            ulong flags = 0; ushort fbnId = 0, resId = 0; int nameId = 0;
            if (!TryReadRaw(entry, &flags, 8) || !TryReadRaw(entry + 0x20, &first, 8) || !TryReadRaw(entry + 0x28, &model, 8)) return;
            bool alive = first != 0 && (flags & 0x20000000010UL) != 0 && (flags & 0x400000000000000UL) == 0
                         && ((flags & 0x20000000000UL) != 0 || model != 0);
            if (!alive) continue;
            if (!TryReadRaw(entry + idPointerAt, &idPointer, 8) || idPointer == 0 || !TryReadRaw(idPointer, &fbnId, 2)) continue;
            if (!TryReadRaw(entry + 0x280, &nameId, 4)) continue;
            int type = 0, group = -1, heard = -1, pathNode = -1, stopNode = -1;
            if (!TryReadRaw(idPointer + 0x58, &type, 4)) type = 0;
            if (!TryReadRaw(idPointer + 0x50, &group, 4)) group = -1;
            if (!TryReadRaw(idPointer + 0x5C, &heard, 4)) heard = -1;
            if (!TryReadRaw(idPointer + 0x02, &resId, 2)) resId = 0xFFFF;
            if (!TryReadRaw(entry + 0xF0, &pathNode, 4) || !TryReadRaw(entry + 0xF4, &stopNode, 4)) pathNode = stopNode = -1;

            // WHERE the NPC actually IS: entry+0x20 is its model — the same object FLD_MODEL_GET_
            // X_TRANSLATE reads (kind-dependent transform node slot, position vec3 @ node+0xA0).
            // An NPC that walks a path, or stands on a later node, is not where the file put it:
            // Haru walked to the Old Man's placement and found nobody (RE_FINDINGS §39).
            bool hasPos = TryModelPosition(first, p, kind5: false);
            float px = hasPos ? p[0] : 0, py = hasPos ? p[1] : 0, pz = hasPos ? p[2] : 0;
            // The model the game's OWN lookup returns is entry + 0x28 (FUN_1410E8340, behind FLD_NPCID_SEARCH_RESHND2;
            // FLD_NPC_GET_CURRENT_PATHNODE finds the person by its handle too): Futaba's bandit (155_13, a kind 5 model) has no model
            // at + 0x20 — the list would have sent Haru to his path's first node (RE_FINDINGS §128). Read for him only (LiveNpc.Model).
            (float, float, float)? own = TryModelPosition(model, p) ? (p[0], p[1], p[2]) : null;
            ulong modelFlags = 0;
            bool hidden = model != 0 && TryReadRaw(model + 0x18, &modelFlags, 8) && (modelFlags & 0x8UL) != 0;
            // WHO they are drawn as: a CHARACTER model's head qword (kind 2 or 5) packs its major = the character number (bits 20 - 31;
            // the party's 1 - 10, RE §57f / ModelTable; a Confidant's model folder 1001 - 1013, RE §142) - Y's look of a selected person.
            // The game's own model (+ 0x28) first: Sojiro's + 0x20 is a kind 15 object with no character, his + 0x28 kind 5 major 1003
            // (read live at Leblanc, 2026-11-27)
            int character = CharacterOf(model), outfit = OutfitOf(model);
            if (character < 0) { character = CharacterOf(first); outfit = OutfitOf(first); }
            // how near the game's talk test wants Joker (FUN_1410F76F0, by the row's own kind): 120 - 170 cm live
            float talk = 0f;
            nint talkRow = 0;
            int talkAt = (flags & 1UL) != 0 ? 0x80 : (flags >> 0x1A & 1UL) != 0 ? 0x74 : 0x18;
            if (TryReadRaw(entry + ((flags & 1UL) != 0 ? 0x10 : (flags >> 0x1A & 1UL) != 0 ? 0x18 : 0x08), &talkRow, 8) && talkRow != 0 && !TryReadRaw(talkRow + talkAt, &talk, 4)) talk = 0f;
            // WHETHER THEY MUST FACE HIM (FUN_1410E71B0, RE §143): their view angle (entry + 0x128, degrees; 360 = any side) and the radius inside which any
            // side does (FUN_1410F7640: the same row + 0xA0 / none / + 0x44); their facing = the game's own model's (+ 0x28) rotation, the quaternion at its
            // transform node + 0xB0 (Iwai: (0, 0.492, 0, 0.870) -> (0.857, 0.515), the game's cosine 0.545 to Joker matched as 0.542)
            float view = 360f, inner = 0f;
            if (!TryReadRaw(entry + 0x128, &view, 4) || !Plausible(view)) view = 360f;
            if ((flags >> 0x1A & 1UL) == 0 && talkRow != 0 && (!TryReadRaw(talkRow + ((flags & 1UL) != 0 ? 0xA0 : 0x44), &inner, 4) || !Plausible(inner))) inner = 0f;
            System.Numerics.Vector2? forward = view < 360f ? FacingOf(model != 0 ? model : first) : null;
            // LISTEN or TALK, as the game decides it (RE_FINDINGS §57h): the row's type word (FUN_14F9F98A0: + 0x9C / + 0x88 / + 0x2C by the same
            // variant) — FUN_141138C10 makes the prompt kind (word & 0x100 | 0x280) >> 7: 7 "Listen" with 0x100, else 5 "Talk"; a prompt at all needs
            // the row's talk script (FUN_1410E71B0: + 0x74 / + 0x68 / + 0x0C, not -1), the entry's bit 0x40 and none of 0x4400020000000000.
            // Leblanc's customers are type 0 with the Listen bit: + 0x58 == 9 missed them (Haru, 2026-11-04: "check here is a listen").
            uint word = 0; int script = -1;
            bool rowOk = talkRow != 0
                && TryReadRaw(talkRow + ((flags & 1UL) != 0 ? 0x9C : (flags >> 0x1A & 1UL) != 0 ? 0x88 : 0x2C), &word, 4)
                && TryReadRaw(talkRow + ((flags & 1UL) != 0 ? 0x74 : (flags >> 0x1A & 1UL) != 0 ? 0x68 : 0x0C), &script, 4);
            bool prompts = rowOk && script != -1 && (flags & 0x40UL) != 0 && (flags & 0x4400020000000000UL) == 0;
            into[fbnId] = new LiveNpc(nameId, hasPos, px, py, pz, (flags & 0x200000000000UL) != 0, type, group, prompts, heard, Plausible(talk) ? talk : 0f,
                                      Listen: rowOk && (word & 0x100) != 0, ViewDegrees: view, InnerRadius: inner, Forward: forward, ResId: resId == 0xFFFF ? -1 : resId, PathNode: pathNode, StopNode: stopNode,
                                      Hidden: hidden, Model: own, Character: character, Outfit: outfit);
        }
    }

    /// <summary>The way a model FACES on the ground (x, z): its transform node's rotation quaternion (+ 0xB0: x, y, z, w) turning +z; null when it reads
    /// as no rotation at all.</summary>
    private static System.Numerics.Vector2? FacingOf(nint model)
    {
        nint node = TransformNode(model);
        float* r = stackalloc float[4];
        if (node == 0 || !TryReadRaw(node + 0xB0, r, 16)) return null;
        float qx = r[0], qy = r[1], qz = r[2], qw = r[3];
        float norm = qx * qx + qy * qy + qz * qz + qw * qw;
        if (!(norm > 0.9f && norm < 1.1f)) return null;
        var f = new System.Numerics.Vector2(2f * (qx * qz + qw * qy), 1f - 2f * (qx * qx + qy * qy));
        return f.LengthSquared() > 0.25f ? System.Numerics.Vector2.Normalize(f) : null;
    }

    /// <summary>A model's place (x, y, z) into <paramref name="p"/>: its transform node (<see cref="TransformNode"/>) + 0xA0. A model not
    /// placed yet sits at the origin: the twins read (0, 0) right after a Velvet Room load, and the scanner sent Joker 7.7 m north to
    /// nobody (2026-09-28) — the file's placement serves until it moves. Nor a position no field has: the clinic's Languid Doctor read
    /// (2.5e27, 6.2e26) — finite garbage — and every scanner key's job then failed ("OverflowException", "Busy." for seconds; Haru
    /// restarted the game, 2026-10-28).</summary>
    /// <param name="kind5">Take kind 5's hop (<see cref="TransformNode"/>); without it a kind 5 model has no place, as the towns' read always had.</param>
    private static bool TryModelPosition(nint model, float* p, bool kind5 = true)
    {
        nint node = TransformNode(model, kind5);
        return node != 0 && TryReadRaw(node + OffNodePosition, p, 12)
            && Plausible(p[0]) && Plausible(p[1]) && Plausible(p[2]) && MathF.Abs(p[0]) + MathF.Abs(p[2]) > 1f;
    }

    /// <summary>A model's transform node as FUN_141550900 finds it: <see cref="TransformSlot"/> by its kind; kind 5 (a person the
    /// game runs along a path: the bandit of 155_13) through + 0x320 → + 0x20 when + 0x320 is set, else + 0x5D × 8. 0 = none.</summary>
    internal static nint TransformNode(nint model, bool kind5 = true)
    {
        ulong head = 0; nint node = 0, hop = 0;
        if (model == 0 || !TryReadRaw(model, &head, 8)) return 0;
        int kind = (int)(head >> 0x3A);
        if (kind == 5 && kind5)
        {
            if (!TryReadRaw(model + 0x320, &hop, 8)) return 0;
            if (hop != 0) return TryReadRaw(hop + 0x20, &node, 8) ? node : 0;
            return TryReadRaw(model + 0x5D * 8, &node, 8) ? node : 0;
        }
        int slot = TransformSlot(kind);
        return slot != 0 && TryReadRaw(model + slot, &node, 8) ? node : 0;
    }

    /// <summary>
    /// Is THIRD EYE held? Measured live 2026-09-23 (`frida\thirdeye_watch.py`, Haru holding and
    /// releasing Ctrl): the u32 at fieldWork+0x2C54 toggles bit 0x4000 with every press and
    /// release. First build read it as "cleared while held" and Haru found it reversed: the
    /// bit is SET while Third Eye is held (the watcher had caught his first release, not press). (FLD_CHECK_SUBJECT_MODE reads
    /// bit 5 of the same word; that bit never moved — "subject mode" is something else.)
    /// Free read; false outside a field.
    /// </summary>
    internal static bool ThirdEyeHeld()
    {
        nint work = Work(); uint flags = 0;
        return work != 0 && TryReadRaw(work + 0x2C54, &flags, 4) && (flags & 0x4000) != 0;
    }

    /// <summary>
    /// Does the PLAYER have control — can Joker move? Bit 0 of the field's flag word (u64 @ fieldWork+0x1E0, the word
    /// FLD_SET_PAD_LOCK / FLD_SET_MOVE_LOCK set bits 34 / 35 in). Measured live 2026-09-28 (RE_FINDINGS §63): cleared
    /// while the camp menu, the map, the phone, Assist, a conversation, a field scene (the rooftop meeting), the safe
    /// room's exit question, an encounter or an area load has the player; kept while walking, auto-walking, holding the
    /// Third Eye, in cover, and through chatter Joker walks on under ("Next!"). A full cutscene unloads the field.
    /// Free read; false outside a field.
    /// </summary>
    internal static bool PlayerHasControl()
    {
        nint work = Work(); ulong flags = 0;
        return work != 0 && TryReadRaw(work + 0x1E0, &flags, 8) && (flags & 1) != 0;
    }

    /// <summary>The scripts' MOVE LOCK is on (bit 35 of the same word, FLD_SET_MOVE_LOCK: FUN_14115DDF0, RE_FINDINGS §63);
    /// null when it cannot be read.</summary>
    internal static bool? MoveLocked()
    {
        nint work = Work(); ulong flags = 0;
        return work != 0 && TryReadRaw(work + 0x1E0, &flags, 8) ? (flags & (1UL << 35)) != 0 : null;
    }

    private static int _couldMove = -1;

    /// <summary>
    /// THE test every field sound, the camera hold and the street labels stand down on (Haru, 2026-09-28: "in menus,
    /// dialog, cutscenes stop the wall, door, beacon and the other mod sounds; the normal dialog that comes in the
    /// <summary>The last <see cref="JokerCanMove"/> answer, without reading anything (Camera's poll asks every 40 ms in a field)
    /// — for the game's own input thread, which must not read memory every frame (InputBlock's Shift + I J K L).</summary>
    internal static bool CouldMove => Volatile.Read(ref _couldMove) == 1;

    /// <summary>
    /// THE test every field sound, the camera hold and the street labels stand down on (Haru, 2026-09-28: "in menus,
    /// dialog, cutscenes stop the wall, door, beacon and the other mod sounds; the normal dialog that comes in the
    /// middle is okay"): the game in front, no battle, Joker free to move. Logs each change once.
    /// </summary>
    internal static bool JokerCanMove()
    {
        bool battle = BattleState.InBattle;
        bool can = GameHasFocus() && !battle && PlayerHasControl();
        int now = can ? 1 : 0;
        if (battle) _heldBattle = true;
        if (Interlocked.Exchange(ref _couldMove, now) != now)
        {
            LogDebug(can ? "[Field] Joker can move: sounds on" : "[Field] Joker held (menu, talk, scene, battle or load): sounds off");
            NoteHold(can);
        }
        return can;
    }

    /// <summary>Where the game moved Joker while it held him, the last time it did: a scene that sets him down elsewhere on the same map (Morgana's "See anything that could help us
    /// zip by here?" puts him back 3 m). A battle's return does not count. Null until one has.</summary>
    internal sealed record HeldMove(int Major, int Minor, System.Numerics.Vector3 From, System.Numerics.Vector3 To);
    internal static HeldMove? LastHeldMove => Volatile.Read(ref _heldMove);
    private static HeldMove? _heldMove, _heldFrom;
    private static volatile bool _heldBattle;
    private const float HeldMoveCm = 100f;

    private static void NoteHold(bool can)
    {
        if (!TryGetDungeonPosition(out float x, out float y, out float z) || !TryGetCurrent(out int major, out int minor, out _)) { Volatile.Write(ref _heldFrom, null); return; }
        var at = new System.Numerics.Vector3(x, y, z);
        if (!can)
        {
            _heldBattle = BattleState.InBattle;   // the hold can begin on the very poll that first sees the battle
            Volatile.Write(ref _heldFrom, new HeldMove(major, minor, at, at));
            return;
        }
        if (Volatile.Read(ref _heldFrom) is { } f && !_heldBattle && (f.Major, f.Minor) == (major, minor) && System.Numerics.Vector3.Distance(f.From, at) >= HeldMoveCm)
            Volatile.Write(ref _heldMove, f with { To = at });
        Volatile.Write(ref _heldFrom, null);
    }

    /// <summary>Can FLD_ROT_WORLD_CAMERA turn the camera right now? (The builtin's own test.)</summary>
    internal static bool CameraIsFree(int mode) => mode == 0 || (mode >= 6 && mode <= 10);

    /// <summary>The game's own rule (FLD_CHECK_DUNGEON): Palaces and Mementos are 100..199.</summary>
    internal static bool IsMetaverse(int major) => major is >= 100 and < 200;

    /// <summary>Position of the player model whose handle is <paramref name="handle"/>; false when
    /// no slot holds that handle (field changed, models reloaded) — ask the builtins again.</summary>
    internal static bool TryGetPlayerPosition(int handle, out float x, out float y, out float z)
    {
        x = y = z = 0;
        nint work = Work();
        if (work == 0 || handle < 0) return false;

        foreach (int slot in PlayerSlots)
        {
            nint model = 0; int h = -1; ulong head = 0; nint node = 0;
            if (!TryReadRaw(work + slot, &model, 8) || model == 0) continue;
            if (!TryReadRaw(model + OffHandle, &h, 4) || h != handle) continue;
            if (!TryReadRaw(model, &head, 8)) return false;

            int nodeSlot = TransformSlot((int)(head >> 0x3A));
            if (nodeSlot == 0 || !TryReadRaw(model + nodeSlot, &node, 8) || node == 0) return false;

            float* p = stackalloc float[3];
            if (!TryReadRaw(node + OffNodePosition, p, 12)) return false;
            (x, y, z) = (p[0], p[1], p[2]);
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) return false;
            // MEMENTOS: the car and Joker are both player models, and after "Get Out of the Car" the handle held may be the
            // PARKED CAR's (the scanner teleported the car to the escalator, 2026-10-23). The dungeon code's own player position
            // (fieldWork + 0x2A30) is whoever the player is now: a handle whose model stands elsewhere is stale — false, so the
            // caller asks the game for the handle again.
            ushort major = 0;
            if (TryReadRaw(work + OffMajor, &major, 2) && major is >= 190 and < 200
                && TryReadRaw(work + OffDungeonPosition, p, 12) && float.IsFinite(p[0]) && float.IsFinite(p[2])
                && (p[0] - x) * (p[0] - x) + (p[2] - z) * (p[2] - z) > StaleHandleCm * StaleHandleCm) return false;
            return true;
        }
        return false;
    }
    private const float StaleHandleCm = 150f;

    /// <summary>THE PLAYER'S MODEL HANDLE NOW, from memory alone: the player slot whose model stands nearest where the field work keeps the player
    /// (+ 0x2A30: Joker on foot, the car in Mementos), within <see cref="SameModelCm"/>. In the RAIN the game swaps Joker's model as he closes or
    /// opens his umbrella under a roof, and the new model brings a new handle (live, the night of 2026-11-15: 3321 -> 4181 -> 4196 in Yongen-Jaya,
    /// + 0x2A30 steady through it) - a handle kept from before finds no model. False when no slot's model stands there.</summary>
    internal static bool TryGetPlayerHandle(out int handle)
    {
        handle = -1;
        nint work = Work();
        if (work == 0 || !TryGetDungeonPosition(out float dx, out _, out float dz)) return false;
        float best = SameModelCm * SameModelCm;
        foreach (int slot in PlayerSlots)
        {
            nint model = 0; int h = -1;
            if (!TryReadRaw(work + slot, &model, 8) || model == 0 || !TryReadRaw(model + OffHandle, &h, 4) || h < 0) continue;
            if (!TryGetPlayerPosition(h, out float x, out _, out float z)) continue;
            float d = (x - dx) * (x - dx) + (z - dz) * (z - dz);
            if (d <= best) (best, handle) = (d, h);
        }
        return handle >= 0;
    }
    private const float SameModelCm = 60f;

    /// <summary>The way the PLAYER faces (unit x, z on the ground), from his model's transform (<see cref="TryGetModelForward"/>)
    /// — the map cursor's "ahead" (Haru, 2026-10-18). Free reads; false when no slot holds that handle.</summary>
    internal static bool TryGetPlayerForward(int handle, out float fx, out float fz)
    {
        fx = fz = 0;
        nint work = Work();
        if (work == 0 || handle < 0) return false;
        foreach (int slot in PlayerSlots)
        {
            nint model = 0; int h = -1;
            if (!TryReadRaw(work + slot, &model, 8) || model == 0) continue;
            if (!TryReadRaw(model + OffHandle, &h, 4) || h != handle) continue;
            return TryGetModelForward(model, out fx, out fz);
        }
        return false;
    }

    /// <summary>A model's FORWARD on the ground (unit x, z), from its transform node: (-[+0x28], [+0x20]) — matched a
    /// walking Shadow's heading within 0.2 degrees over 247 moves (RE_FINDINGS §68). Free reads.</summary>
    internal static bool TryGetModelForward(nint model, out float fx, out float fz)
    {
        fx = fz = 0;
        ulong head = 0; nint node = 0; float m00 = 0, m02 = 0;
        if (model == 0 || !TryReadRaw(model, &head, 8)) return false;
        int nodeSlot = TransformSlot((int)(head >> 0x3A));
        if (nodeSlot == 0 || !TryReadRaw(model + nodeSlot, &node, 8) || node == 0) return false;
        if (!TryReadRaw(node + 0x20, &m00, 4) || !TryReadRaw(node + 0x28, &m02, 4)) return false;
        float len = MathF.Sqrt(m00 * m00 + m02 * m02);
        if (!float.IsFinite(len) || len < 0.1f) return false;
        (fx, fz) = (-m02 / len, m00 / len);
        return true;
    }

    /// <summary>Which model field holds the transform node, by model kind (FUN_141550900).
    /// Kind 5 takes an extra hop: <see cref="TransformNode"/>.</summary>
    internal static int TransformSlot(int kind) => kind switch
    {
        3 or 4 or 7 or 0xF or 0x10 or 0x13 or 0x17 or 0x18 or 0x1D or 0x1F => 0x5C * 8,
        1 or 2 or 6 or 0x1E => 0x5D * 8,
        8 or 9 or 10 => 0x61 * 8,
        0xC => 0x80 * 8,
        0xD => 0x60 * 8,
        0x1C => 0x5E * 8,
        _ => 0,
    };
}
