using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The BATTLE as the game holds it (BATTLE_PLAN §3c, §7; BATTLE_STAGE1_PLAN "Facts") — read-only, every hop guarded.
///
/// "In battle" = the registry task <c>battle</c> exists AND its work is the <c>btl::Package</c> (vtable
/// 0x1419872A8 at + 0), checked on every read, so a pointer left over from a finished battle can never pass
/// (P4G's "16024's turn"). p5rpc.lib's Sequencer BATTLE state is unusable (RE_FINDINGS §3d).
///   Package + 0x110 allies / + 0x130 enemies: head → entry (+ 0 next, + 0x28 Participate); Participate + 0x30 →
///   btl::Unit; Unit + 0x10 → datUnit: + 4 u16 type (1 party, 2 enemy), + 8 id, + 0xC HP, + 0x10 SP,
///   + 0x14 ailments (0x00100000 down, 0x00080000 dead; burn 0x1 … brainwash 0x800, BattleText), + 0x20 u16 affinity id,
///   + 0x24 … + 0x3F the STATES (buffs, walls, breaks, Charge, karns: UnitStates), + 0x28 acting (0x01000000 with a skill,
///   0x00800000 with a plain attack — any unit), + 0x294 a party member's bullets (Joker 8 → 7 → 6 with each shot, Mona 5 → 4 → 3,
///   as the aim's AMMO drew them, 2026-10-20). Package + 0x330 → btl::Gui; Gui + 0x10 → CommandPanel (null unless a member is
///   choosing); CommandPanel + 0x28 → its Participate, + 0x58 → AuthenticCommand, whose + 0x7D8 list
///   {+ 0x7E0 head, + 0x7F0 count; node + 0 next, + 0x28 Participate} is the current target (rebuilt every frame).
/// </summary>
internal static unsafe class BattleState
{
    private const long PackageVtable = 0x1419872A8, GuiVtable = 0x14198B7C0, CommandPanelVtable = 0x14198BA68;
    internal const uint DownBit = 0x00100000, DeadBit = 0x00080000;
    // datUnit + 0x28 while a unit ACTS, for party and enemies alike (measured: Joker's Agi, Mona's Garu, Leafy Old
    // Man's Bufu → 0x01000000; every plain Attack → 0x00800000); it rises 50–90 ms BEFORE the action's banner.
    private const uint ActingSkill = 0x01000000, ActingAttack = 0x00800000;

    private static readonly nint UnitTable = unchecked((nint)0x1423537E0L);       // UNIT.TBL seg 0: 0x44 per enemy, + 8 max HP
    private static readonly nint EnemyAffinities = unchecked((nint)0x14233E090L); // UNIT.TBL seg 1: 20 u16 per affinity id
    private static readonly nint EnemyPersona = unchecked((nint)0x1423607E0L);    // UNIT.TBL seg 4: u16 Persona id per enemy, 6 bytes
    private static readonly nint Compendium = unchecked((nint)0x142855E40L);      // + id * 0x30, bit 0 = registered
    private static readonly nint PersonaTable = unchecked((nint)0x142361AB0L);    // PERSONA.TBL base records, + id * 0xE
    private static readonly nint Discovered = unchecked((nint)0x14285B540L);      // bit (id * 11 + element)
    private static readonly nint SkillElements = unchecked((nint)0x14234AB90L);   // byte per 8-byte record
    private static readonly nint SkillRecords = unchecked((nint)0x142310C04L);    // + id * 0x30: flags, + 2 kind, + 4 cost
    private const uint ShadowNamesOnly = 0x3000011C;
    private const int SectionEnemy = 3;

    internal readonly record struct Unit(nint Participate, nint UnitPtr, nint Dat, int Id, bool IsEnemy, int Hp, int Sp, uint Ailments, uint Acting,
        Components.Battle.UnitStates States, uint Flags, int Ammo, uint PartFlags, bool IsDisaster = false)
    {
        internal bool IsDown => (Ailments & DownBit) != 0;
        /// <summary>datUnit + 0 bit 0x8000: a COMBATANT — set on every party member and on a normal enemy (0xA001 on the Analyze
        /// panel). A boss fight's PROPS stand in the enemy list without it until the game makes them targets (Kamoshida's fight,
        /// 2026-10-20: the Trophy 0xC9 → 0x80C9, the Cognitive Suzui 0x2041 → 0xA041 as A / D began to stop on them; the Cognitive
        /// Mishima never): the mod counted "1 of 3" where the game stepped between two, and named both props "New enemies".</summary>
        internal bool IsCombatant => (Flags & 0x8000) != 0;
        /// <summary>Participate + 8 bit 0x08000000: SENT on a boss's special order — Mona away stealing Kamoshida's crown, the party
        /// panel drawing "Sent" (and its record + 0xC0 0x01000000); up exactly while away, 2026-10-20.</summary>
        internal bool IsSent => !IsEnemy && (PartFlags & 0x08000000) != 0;
        /// <summary>datUnit + 0 bit 0x4000: set for every member when a round begins, cleared once it has acted (recorder,
        /// 2026-09-27). The Baton Pass crosses out a member without it and refuses ("I can't move... You want someone else...").</summary>
        internal bool StillToAct => (Flags & 0x4000) != 0;
        /// <summary>datUnit + 0 bit 0x200: GUARDING — rose when Joker chose Guard and fell as his next turn began (party snapshot
        /// diffs, 2026-10-20; nothing else in his unit, Participate or btl::Unit rose and fell with it). PARTY ONLY: an enemy's
        /// + 0 word (0xA001 …) was never seen guarding — silence beats a wrong "guarding" (session review).</summary>
        internal bool IsGuarding => !IsEnemy && (Flags & 0x200) != 0;
        internal bool IsDead => (Ailments & DeadBit) != 0 || Hp <= 0;
        internal bool IsActing => (Acting & (ActingSkill | ActingAttack)) != 0;
    }

    private static long _checkedAt;
    private static bool _inBattle;
    private static nint _battle;
    // Participates seen as a Disaster Shadow in THIS battle: its bit is gone by the time its killing blow is worded ("Bicorn took
    // 1048 damage, defeated." — the aura'd one, 2026-10-21). Keyed with its unit and id: a later wave's Shadow on the same
    // Participate is not the Disaster one.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(nint, nint, int), byte> _disasters = new();

    /// <summary>True while a battle is on — re-checked at most every 100 ms (several threads ask it).</summary>
    internal static bool InBattle
    {
        get
        {
            long now = Environment.TickCount64;
            if (now - Volatile.Read(ref _checkedAt) >= 100)
            {
                nint package = Package;
                if (package != _battle) { _disasters.Clear(); _battle = package; }   // a new battle: no Disaster Shadow known
                Volatile.Write(ref _inBattle, package != 0);
                Volatile.Write(ref _checkedAt, now);
            }
            return Volatile.Read(ref _inBattle);
        }
    }

    internal static nint Package
    {
        get
        {
            nint package = TaskRegistry.WorkOf(TaskRegistry.FindNode("battle"));
            return Is(package, PackageVtable) ? package : 0;
        }
    }

    /// <summary>The battle's ENCOUNTER (ENCOUNT.TBL row; Package + 0x278, RE §55 - BattleHoldUp reads it for the special finishers): its
    /// event script and cutscenes are EN\BATTLE\EVENT\SCRIPT\&lt;enc hex&gt;.BF, BATTLE\EVENT\BCD\&lt;enc hex&gt; (RE §146). 0 outside a battle.</summary>
    internal static int Encounter => EncounterOf(Package);

    /// <summary><see cref="Encounter"/> of a Package already found (one registry lookup a poll: TutorialPrompts).</summary>
    internal static int EncounterOf(nint package)
    {
        int encounter = 0;
        return package != 0 && TryReadRaw(package + 0x278, &encounter, 4) && encounter is > 0 and < 0x10000 ? encounter : 0;
    }

    /// <summary>The battle's EVENT SCRIPT, whose cutscenes and lines it plays (EN\BATTLE\EVENT\SCRIPT\&lt;id hex&gt;.BF, BCD\&lt;id hex&gt;):
    /// Royal's bosses play the OLD one - FUN_1409E62F0 maps 0x347 → 0x301 (Kamoshida, Haru's own fight is 839 = 0x347), 0x348 → 0x302 …
    /// (btl_script_bank_load.out, RE §55c); a Challenge Battle (flag 0x3000011C) plays challenge_btl.bf: 0. 0 outside a battle.</summary>
    internal static int EventScript
    {
        get
        {
            int encounter = Encounter;
            if (encounter == 0 || GameFlags.IsSet(0x3000011C) != false) return 0;
            return encounter switch
            {
                0x347 => 0x301, 0x348 => 0x302, 0x349 => 0x304, 0x34A => 0x305, 0x34B => 0x306,
                0x34D => 0x308, 0x34F => 0x30A, 0x351 => 0x30E, 0x352 => 0x30F, _ => encounter,
            };
        }
    }

    /// <summary>The battle's TUTORIAL STEP, Package + 0x7CC: 0 until a tutorial battle's lesson is done - the command screen refuses every
    /// command but the taught one while it is 0 (FUN_140A8BD50's checks on 0x284 / 0x2E9 / 0x2FD; FUN_140AED370 on 0x289); live 2026-12-06 it
    /// went 0 → 1 → 2 in the Gun Attacks battle (after its second window), 0 → 1 after Changing Personas' skill, after Bullet Hail's shot.
    /// -1 when unreadable.</summary>
    internal static int TutorialStep(nint package)
    {
        int step = -1;
        return package != 0 && TryReadRaw(package + 0x7CC, &step, 4) ? step : -1;
    }

    internal static nint Gui(nint package)
    {
        nint gui = 0;
        return package != 0 && TryReadRaw(package + 0x330, &gui, 8) && Is(gui, GuiVtable) ? gui : 0;
    }

    private const long RushVtable = 0x14198BCF8;

    /// <summary>RUSH (Tab / pad …) is on: a <c>guiRush@btl</c> element is in one of the Gui's element lists (+ 0x28 / + 0x30 /
    /// + 0x38 / + 0x40 → nodes: + 0x10 the element, + 0x30 the next) from the press until C stops it (Trial battle 2026-09-28).</summary>
    internal static bool RushOn(nint gui) => GuiElement(gui, RushVtable) != 0;

    /// <summary>The Gui element of this class on one of its element lists (+ 0x28 … + 0x40 → nodes: + 0x10 the element, + 0x30
    /// the next — the walk the game's own FUN_140A44BE0 makes), or 0: a HUD piece or screen that exists only while it is up.</summary>
    internal static nint GuiElement(nint gui, long vtable)
    {
        if (gui == 0) return 0;
        for (int list = 0x28; list <= 0x40; list += 8)
        {
            nint head = 0, node = 0;
            if (!TryReadRaw(gui + list, &head, 8) || head < 0x10000 || !TryReadRaw(head, &node, 8)) continue;
            for (int n = 0; node >= 0x10000 && n < 64; n++)
            {
                nint element = 0;
                if (TryReadRaw(node + 0x10, &element, 8) && Is(element, vtable)) return element;
                if (!TryReadRaw(node + 0x30, &node, 8)) break;
            }
        }
        return 0;
    }

    private static bool Is(nint obj, long vtable)
    {
        long v = 0;
        return obj >= 0x10000 && TryReadRaw(obj, &v, 8) && v == vtable;
    }

    /// <summary>The datUnit of the FIRST target of the action a unit takes, or 0: Participate + 0xD58, the targets' records 0x5A0
    /// apart (+ 0x12F8, + 0x1898, + 0x1E38 …), written when the action starts — measured 2026-10-25 (Mocking Snowmen, battle 148:
    /// an attack on Panther → Panther's datUnit; Mabufu → Mona, Skull, Panther, Joker in the order the hits came; the next attack →
    /// Skull; `frida\enemy_target_hunt.py`). A MISS popup carries no target, so a miss is named from here.</summary>
    internal static nint FirstTarget(nint participate)
    {
        nint dat = 0;
        return participate >= 0x10000 && TryReadRaw(participate + 0xD58, &dat, 8) && dat >= 0x10000 ? dat : 0;
    }

    internal static Unit? UnitOf(nint participate)
    {
        nint unit = 0, dat = 0;
        if (participate < 0x10000 || !TryReadRaw(participate + 0x30, &unit, 8) || unit < 0x10000
            || !TryReadRaw(unit + 0x10, &dat, 8) || dat < 0x10000) return null;
        byte* d = stackalloc byte[0x40];
        if (!TryReadRaw(dat, d, 0x40)) return null;
        ushort type = *(ushort*)(d + 4), ammo = 0;
        if (type is not (1 or 2)) return null;
        int bullets = -1;                                           // -1 = not known (an enemy, or the read failed): never "0 ammo"
        if (type == 1 && TryReadRaw(dat + 0x294, &ammo, 2)) bullets = ammo;
        uint partFlags = 0;
        TryReadRaw(participate + 8, &partFlags, 4);
        // A DISASTER SHADOW (the game's "unstable"): btl::Unit + 0x158 bit 0 — the test of AI_CHK_MYUNSTABLE (FUN_140773B30) and
        // AI_CHK_UNSTABLE (FUN_140774F50, over the Package + 0x130 enemy list); set on the aura'd Shadow only (BTL_0341's two
        // waves, 2026-10-21; RE_FINDINGS §88b). The screen shows it as a swirling purple aura.
        byte unstable = 0;
        bool disaster = type == 2 && TryReadRaw(unit + 0x158, &unstable, 1) && (unstable & 1) != 0;
        var disasterKey = (participate, unit, *(int*)(d + 8));
        if (disaster) _disasters.TryAdd(disasterKey, 0);
        else if (type == 2 && _disasters.ContainsKey(disasterKey)) disaster = true;
        return new Unit(participate, unit, dat, *(int*)(d + 8), type == 2, *(int*)(d + 0xC), *(int*)(d + 0x10),
            *(uint*)(d + 0x14), *(uint*)(d + 0x28), Components.Battle.UnitStates.FromBytes(new ReadOnlySpan<byte>(d, 0x40)), *(uint*)d, bullets,
            partFlags, disaster);
    }

    /// <summary>The enemies standing in the FIGHT — living combatants (<see cref="Unit.IsCombatant"/>), in the package's order:
    /// what is counted, listed and named as an enemy; a boss fight's props are not.</summary>
    internal static List<Unit> Foes(nint package) => Units(package, enemies: true).Where(e => !e.IsDead && e.IsCombatant).ToList();

    /// <summary>Allies or enemies in the package's order — the order A / D steps through.</summary>
    internal static List<Unit> Units(nint package, bool enemies)
    {
        var list = new List<Unit>();
        nint entry = 0;
        if (package == 0 || !TryReadRaw(package + (enemies ? 0x130 : 0x110), &entry, 8)) return list;
        for (int n = 0; entry >= 0x10000 && n < 16; n++)
        {
            nint part = 0;
            if (!TryReadRaw(entry + 0x28, &part, 8)) break;
            if (UnitOf(part) is { } u) list.Add(u);
            if (!TryReadRaw(entry, &entry, 8)) break;
        }
        return list;
    }

    private const long BattleMouseWorkVtable = 0x14198BED0;

    /// <summary>
    /// Which battle menu the PC port's mouse layer is serving — BattleMouseWork (the <c>battle</c> node + 0x50) + 0x70:
    /// 5 = the SKILL list, 2 = the item list, 6 = the command screen (and Analyze), measured over five switches
    /// (BATTLE_STAGE1 live session). The skill, item and Order lists all share MouseWork slot 0x40 — the Order menu's 3
    /// rows were once read as Joker's 3 skills — so a list reader must check this first. -1 when unreadable.
    /// </summary>
    internal static int MenuMode()
    {
        nint node = TaskRegistry.FindNode("battle"), mouse = 0;
        int mode = -1;
        return node != 0 && TryReadRaw(node + 0x50, &mouse, 8) && Is(mouse, BattleMouseWorkVtable)
            && TryReadRaw(mouse + 0x70, &mode, 4) ? mode : -1;
    }
    internal const int SkillMenu = 5;

    private const long GfwCameraVtable = 0x14198B740;

    /// <summary>
    /// The units in the order the TARGET cursor steps through them (A / D), left to right — for "N of M".
    /// ENEMIES as the acting member's camera shows them: each position (btl::Unit + 0xB0 / + 0xB4 / + 0xB8) through the battle
    /// camera's VIEW matrix — gfw::Camera (Package + 0x40) + 0x120 → + 0x20, 4 × 4 floats, row vectors: x' = x·m0 + y·m4 +
    /// z·m8 + m12, z' = x·m2 + y·m6 + z·m10 + m14, screen x = x' / −z'. From Panther's side (far left) the right key stepped
    /// Horse → Snowman → Pyromaniac, not the world order Snowman, Horse, Pyromaniac ("2 of 3 → 1 of 3"); the projection matched
    /// every member's path (Trial battle 2026-09-28), also on Mona's turn, where the camera's direction alone put a far enemy
    /// on the wrong side of a near one. Without the matrix (or with an enemy behind it): world X.
    /// ALLIES: the reverse of world X — the ally cursor's path is Panther → Mona → Joker → Skull (Panther −398, Mona 340,
    /// Joker 66, Skull −168); the camera stands at the caster, so a projection has the caster behind it.
    /// </summary>
    internal static List<Unit> InScreenOrder(IEnumerable<Unit> units)
    {
        var list = units.ToList();
        var x = new Dictionary<nint, float>();
        float* m = stackalloc float[16];
        float* p = stackalloc float[3];
        nint cam = 0, view = 0;
        bool projected = TryReadRaw(Package + 0x40, &cam, 8) && Is(cam, GfwCameraVtable) && TryReadRaw(cam + 0x120, &view, 8)
            && view >= 0x10000 && TryReadRaw(view + 0x20, m, 64);
        foreach (var u in list)
        {
            if (!TryReadRaw(u.UnitPtr + 0xB0, p, 12) || !float.IsFinite(p[0])) { x[u.Participate] = 0; projected = false; continue; }
            if (!u.IsEnemy) { x[u.Participate] = -p[0]; continue; }
            float vx = p[0] * m[0] + p[1] * m[4] + p[2] * m[8] + m[12], vz = p[0] * m[2] + p[1] * m[6] + p[2] * m[10] + m[14];
            if (projected && vz < -1 && float.IsFinite(vx)) x[u.Participate] = vx / -vz;
            else { projected = false; x[u.Participate] = p[0]; }
        }
        if (!projected)                                                   // one scale for all: world X
            foreach (var u in list.Where(u => u.IsEnemy))
                x[u.Participate] = TryReadRaw(u.UnitPtr + 0xB0, p, 4) && float.IsFinite(p[0]) ? p[0] : 0;
        return list.OrderBy(u => x[u.Participate]).ToList();
    }

    /// <summary>The member whose command screen is up, or null.</summary>
    internal static Unit? Actor(nint gui)
    {
        nint panel = 0, part = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable)
            || !TryReadRaw(panel + 0x28, &part, 8)) return null;
        return UnitOf(part);
    }

    /// <summary>The command screen's target(s). The list is rebuilt every frame: take a value when two polls agree.</summary>
    internal static List<Unit>? Targets(nint gui)
    {
        nint panel = 0, auth = 0, node = 0;
        int count = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable)) return null;
        if (!TryReadRaw(panel + 0x58, &auth, 8) || auth < 0x10000 || !TryReadRaw(auth + 0x7F0, &count, 4)
            || count is < 1 or > 8 || !TryReadRaw(auth + 0x7E0, &node, 8)) return null;
        return TargetList(node, count);
    }

    /// <summary>One of the battle's target lists: nodes + 0 next, + 0x28 Participate; null unless all
    /// <paramref name="count"/> read back.</summary>
    private static List<Unit>? TargetList(nint node, int count)
    {
        var list = new List<Unit>();
        for (int n = 0; node >= 0x10000 && n < count; n++)
        {
            nint part = 0;
            if (!TryReadRaw(node + 0x28, &part, 8) || UnitOf(part) is not { } u) return null;
            list.Add(u);
            if (!TryReadRaw(node, &node, 8)) return null;
        }
        return list.Count == count ? list : null;
    }

    private const long FightPhaseVtable = 0x141987790;

    /// <summary>True once the battle's phase (Package + 0x60 → phase object) is <c>Fight@phase</c> — the first command screen or
    /// the enemies' first move; before it, <c>Load</c> plays the intro (Joker's leap and "AMBUSH!", or "DANGER!").</summary>
    internal static bool Fighting(nint package)
    {
        nint phase = 0;
        return package != 0 && TryReadRaw(package + 0x60, &phase, 8) && Is(phase, FightPhaseVtable);
    }

    private const long ChallengeEndVtable = 0x141987540;

    /// <summary>A Challenge Battle's RESULT page is up: the battle's phase is <c>ChallengeEnd@phase</c> (Package + 0x60) — the
    /// score, the high score and the rewards (RE_FINDINGS §85; the battle task stays up under it).</summary>
    internal static bool ChallengeEnded(nint package)
    {
        nint phase = 0;
        return package != 0 && TryReadRaw(package + 0x60, &phase, 8) && Is(phase, ChallengeEndVtable);
    }

    /// <summary>The Hold Up's talk running now is the TUTORIAL talk (the Pixie, encounter 0x285): the talk context (task
    /// <c>enemytalk</c>'s work + 0x20) + 0x9C is set — the game's own pick of BATTLE\TALK\TUTORIALTALK.BF over the Shadow's voice
    /// file (FUN_140B3D520: cmp byte [context + 0x9C], 0 at 0x140B3DF8D; RE_FINDINGS §55c). A boss's talk (TALK0302.BF, by the
    /// encounter) and a negotiation's never set it.</summary>
    internal static bool TutorialTalkUp
    {
        get
        {
            nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("enemytalk")), context = 0;
            byte tutorial = 0;
            return work != 0 && TryReadRaw(work + 0x20, &context, 8) && context > 0x10000
                   && TryReadRaw(context + 0x9C, &tutorial, 1) && tutorial != 0;
        }
    }

    private const long GunSelectVtable = 0x14198BBC8;

    /// <summary>
    /// The GUN AIM's target(s) while aiming (d-pad up), else null. Measured 2026-09-27: the element guiGunSelect sits one link
    /// off Gui + 0x30 (node + 0x8 → + 0x10; + 0x0 holds guiAmmo), its byte + 0x48 is 1 only while aiming, its target list
    /// + 0x58 head / + 0x68 count (Leafy Old Man → Mocking Snowman as the banner drew them). Gun aim has the item list's
    /// menu mode (2), so this flag is the only way to tell them apart.
    /// </summary>
    /// <param name="afterShot">The shot scored a 1 More (the caller knows it from the feed): the aim stays up with the byte at
    /// 0 and the list still holds the aimed unit — it follows A / D (Bicorn's max HP read back after D, RE_FINDINGS §73b).</param>
    internal static List<Unit>? GunTargets(nint gui, bool afterShot = false)
    {
        nint root = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x30, &root, 8) || root < 0x10000) return null;
        for (int link = 0; link <= 8; link += 8)
        {
            nint node = 0, el = 0, head = 0;
            byte aiming = 0;
            int count = 0;
            if (!TryReadRaw(root + link, &node, 8) || node < 0x10000 || !TryReadRaw(node + 0x10, &el, 8) || !Is(el, GunSelectVtable)) continue;
            if (!TryReadRaw(el + 0x48, &aiming, 1) || !(aiming == 1 || afterShot && aiming == 0)) return null;
            if (!TryReadRaw(el + 0x68, &count, 4) || count is < 1 or > 8 || !TryReadRaw(el + 0x58, &head, 8)) return null;
            return TargetList(head, count);
        }
        return null;
    }

    /// <summary>
    /// The gun aim's SPECIAL row — "Special, Fire Down Shot" (Shinya's Down Shot, Joker only): drawn while guiGunSelect + 0x8B1 is
    /// set and Down Shots are left (the draw FUN_140AD1930). Left = 3 with Cheap Shot (ability 166), else 1 with Down Shot (161),
    /// minus COUNT[0x13B], the ones used this infiltration (FUN_1408F62A0; Tab fired one and the count went 0 → 1, 2026-10-24).
    /// </summary>
    internal static bool GunSpecial(nint gui)
    {
        nint root = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x30, &root, 8) || root < 0x10000) return false;
        for (int link = 0; link <= 8; link += 8)
        {
            nint node = 0, el = 0;
            byte special = 0;
            if (!TryReadRaw(root + link, &node, 8) || node < 0x10000 || !TryReadRaw(node + 0x10, &el, 8) || !Is(el, GunSelectVtable)) continue;
            if (!TryReadRaw(el + 0x8B1, &special, 1) || special == 0) return false;
            int max = ConfidantAbility.Active(166) == true ? 3 : ConfidantAbility.Active(161) == true ? 1 : 0;
            return GameCounters.Get(0x13B) is int used && max - used > 0;
        }
        return false;
    }

    /// <summary>
    /// Which step of a command the member is in — the CommandPanel's AuthenticCommand (+ 0x58) + 0x848, measured by stepping
    /// in a Palace battle (2026-09-27): 10 the command screen, 11 the "Guard?" box, 3 the skill list, 6 the item list, 4 a
    /// TARGET step, 17 the Persona status page over the skill list (Persona Stats X and Change Persona LB / RB alike); + 0x858 is
    /// the step a target step came from (3 a skill, 6 an item). The skill list and its target step share menu mode 5 — and so
    /// does an item's target step — so this is the only way to tell them apart. (-1, -1) when no command is being chosen.
    /// </summary>
    internal static (int Phase, int From) CommandPhase(nint gui)
    {
        nint panel = 0, auth = 0;
        int phase = -1, from = -1;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable)
            || !TryReadRaw(panel + 0x58, &auth, 8) || auth < 0x10000
            || !TryReadRaw(auth + 0x848, &phase, 4) || !TryReadRaw(auth + 0x858, &from, 4)) return (-1, -1);
        return (phase, from);
    }
    internal const int PhaseCommand = 10, PhaseGuard = 11, PhaseSkillList = 3, PhaseItemList = 6, PhaseTarget = 4, PhaseStatusPage = 17;
    /// <summary>The COMMAND SCREEN again after the enemy panel (Analysis, from the Order menu or its quick key) closes: step 16 (from 0),
    /// kept until the next step — the screen drawn is the plain command screen (live, Haru's Madarame fight 2026-11-06, screenshot 2813:
    /// step 16, one target; Order → Analysis at 18:32:57, step 16 at 18:32:59). Taken for an unknown target step, it read the target
    /// once and then no move left or right (Haru: "while I move right and left the targeting isn't reading anymore").</summary>
    internal const int PhaseCommandAgain = 16;
    internal static bool IsCommandScreen(int phase) => phase is PhaseCommand or PhaseCommandAgain;
    /// <summary>The GUN's aim (W / d-pad up): its own step, 2 (logged "first seen" on a Down Shot test, 2026-10-24) — the aim's line
    /// is BattleCommand's gun path, so the step itself reads nothing (it said the target twice).</summary>
    internal const int PhaseGunAim = 2;
    /// <summary>BATON PASS (RT after a 1 More; Trial battle 2026-09-27): step 22 for a moment as it opens, then 8 — its target
    /// list switches from the enemy to an ally a few frames after the step does; the cursor visits the OTHER members only.</summary>
    internal const int PhaseBatonOpening = 22, PhaseBaton = 8;
    /// <summary>Seen for a moment and not target steps: 20 between a skill list and its target step, 15 as the member who got
    /// the baton begins (Trial battle 2026-09-27).</summary>
    internal const int PhaseListToTarget = 20, PhaseBatonReceived = 15;
    /// <summary>The ORDER menu (T / LT): a list in MouseWork slot 0x40 of sprite rows (a Challenge Battle: Analysis, Escape).</summary>
    internal const int PhaseOrder = 5;
    /// <summary>TACTICS (Order → Tactics, Palace battle): its member list and each member's options (BattleOrder).</summary>
    internal const int PhaseTactics = 18;
    /// <summary>The ENEMY PANEL (Analyze, Q / LB; BattlePanels reads it): not a target step — it said the command's target over
    /// the panel's first row (Trial battle 2026-09-28).</summary>
    internal const int PhaseAnalyze = 7;
    /// <summary>BATTLE INTEL (S / the pad's Intel button): its own cursor over every unit (BattleState.IntelSelection).</summary>
    internal const int PhaseIntel = 24;
    /// <summary>SHOWTIME (Royal): step 28 as a member's turn opens with the SHOWTIME banner sweeping in (its prompt "SHOWTIME! Z"
    /// stays on the command screen after it), 29 its target step once the Showtime key is pressed — both seen only on the
    /// Showtime turns of BTL_0342 (twice, 2026-10-21; no other battle in the logs ever logged them). Key action 75.</summary>
    internal const int PhaseShowtimeOffer = 28, PhaseShowtimeTarget = 29, ActionShowtime = 75;
    /// <summary>The PARTY SWAP (Order → Party: Hifumi's Koma Sabaki on Joker's turn, Togo System on anyone's; RE_FINDINGS §102):
    /// 21 for a moment (the camera moving), 14 who goes OUT — the line-up without Joker, top to bottom, the command's target list
    /// holding the one under the cursor; 12 who comes IN (<see cref="SwapIn"/>); 13 the "Switch out?" Yes / No box; 23 for a
    /// moment after Yes (each step's handlers: AuthenticCommand + 0x30 + step × 0x40, set up by FUN_140A6A800).</summary>
    internal const int PhaseSwapOpening = 21, PhaseSwapOut = 14, PhaseSwapIn = 12, PhaseSwapConfirm = 13, PhaseSwapDone = 23;

    /// <summary>
    /// The SWITCH-IN list (step 12; setup FUN_140A90210, update FUN_140A908C0): the BACKUPS in party-id order — every member who
    /// has joined, not in the line-up, not Futaba (8), and without bit 0x20 in the member's unit + 0x14 (the drawn PARTY rows are
    /// not in it). AuthenticCommand + 0xC20 = the id under the cursor (u16, written every frame), + 0x1604 the first row drawn
    /// and + 0x1608 the cursor's row among those drawn, + 0x15E4 how many rows (Yusuke, 5, the one backup: 2026-10-24).
    /// (id, index, count) or null.
    /// </summary>
    internal static (int Id, int Index, int Count)? SwapIn(nint gui)
    {
        nint panel = 0, auth = 0;
        ushort id = 0;
        int count = 0, top = 0, row = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable) || !TryReadRaw(panel + 0x58, &auth, 8)
            || auth < 0x10000 || !TryReadRaw(auth + 0xC20, &id, 2) || !TryReadRaw(auth + 0x15E4, &count, 4)
            || !TryReadRaw(auth + 0x1604, &top, 4) || !TryReadRaw(auth + 0x1608, &row, 4)) return null;
        int index = top + row;
        return id is >= 2 and <= 10 && count is >= 1 and <= 9 && index >= 0 && index < count ? (id, index, count) : null;
    }

    /// <summary>
    /// The unit BATTLE INTEL shows (Trial battle 2026-09-28): AuthenticCommand + 0x1788 its Participate, + 0x1680 its index,
    /// 0-based, in the Intel's own order — the living allies left to right (world X: Panther, Skull, Joker, Mona), then the
    /// enemies (Horse, Pyromaniac). Its banner draws given names ("Ann"); the mod says codenames, as everywhere in battle.
    /// (unit, index, count) or null.
    /// </summary>
    internal static (Unit Unit, int Index, int Count)? IntelSelection(nint gui)
    {
        nint panel = 0, auth = 0, part = 0;
        int index = -1;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable) || !TryReadRaw(panel + 0x58, &auth, 8)
            || auth < 0x10000 || !TryReadRaw(auth + 0x1788, &part, 8) || !TryReadRaw(auth + 0x1680, &index, 4)
            || UnitOf(part) is not { } u) return null;
        // (every living enemy, props too: whether the Intel's own order skips a boss fight's props is not seen yet — a count too
        // small would silence its last stops)
        int count = Units(Package, enemies: false).Count(x => !x.IsDead) + Units(Package, enemies: true).Count(x => !x.IsDead);
        return index >= 0 && index < count ? (u, index, count) : null;
    }

    /// <summary>The battle ITEM LIST's items in row order: u16 ids at *(CommandPanel + 0x20) + 0x4D0 (Soul Drop 0x300B, Snuff Soul
    /// 0x300C, … — found by their ids with the list open; the one after the last row is 0). Null unless exactly
    /// <paramref name="rows"/> ids are there.</summary>
    internal static List<int>? ItemListIds(nint gui, int rows)
    {
        nint panel = 0, bag = 0;
        if (rows is < 1 or > 200 || gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable)
            || !TryReadRaw(panel + 0x20, &bag, 8) || bag < 0x10000) return null;
        var ids = new List<int>(rows);
        for (int i = 0; i <= rows; i++)
        {
            ushort id = 0;
            if (!TryReadRaw(bag + 0x4D0 + i * 2, &id, 2)) return null;
            if (i < rows) { if (id == 0) return null; ids.Add(id); }
            else if (id != 0) return null;                         // more ids than rows: not this list
        }
        return ids;
    }

    /// <summary>The skill under the skill list's cursor (also the chosen skill during its target step, where the list keeps
    /// its cursor), or 0 when the list is not up or its rows cannot be named.</summary>
    internal static int ListSkill(Unit member)
    {
        if (MenuMode() != SkillMenu || PersonaSlot(member) is not { } persona) return 0;
        // The list itself or ITS target step — an item's target step has menu mode 5 too, with the item list in the slot.
        if (CommandPhase(Gui(Package)) is not ((PhaseSkillList, _) or (PhaseTarget, PhaseSkillList))) return 0;
        if (VelvetData.MouseList(TaskRegistry.FindNode("battle"), 0x40) is not { } list || list.Count != persona.Skills.Count) return 0;
        return persona.Skills[list.Cursor];
    }

    /// <summary>Party members by their CODENAME (Haru: "like the game — Joker, Mona"), enemies as the game draws them — a Disaster
    /// Shadow "Disaster Bicorn" (what its aura shows: three Bicorns, one wrapped in it).</summary>
    internal static string? Name(Unit u)
    {
        if (!u.IsEnemy) return Party.BattleName(u.Id);
        string? name = EnemyName(u.Id);
        return name != null && u.IsDisaster ? "Disaster " + name : name;
    }

    /// <summary>The enemy's name as the game DRAWS it (FUN_140D5BB00 + the name plate's flag test): the Persona's
    /// name once that Persona is registered in the compendium, else the Shadow's name.</summary>
    internal static string? EnemyName(int id)
    {
        if (id <= 0 || id >= 0x400) return null;
        byte registered = 0, flags = 0;
        ushort persona = 0;
        if (GameFlags.IsSet(ShadowNamesOnly) != true && (id < 0xA1 || id > 0x1A7) && id < 0x1D0
            && TryReadRaw(Compendium + (nint)id * 0x30, &registered, 1) && (registered & 1) != 0
            && TryReadRaw(PersonaTable + (nint)id * 0xE, &flags, 1) && (flags & 0x28) == 0
            && TryReadRaw(EnemyPersona + (nint)id * 6, &persona, 2)
            && ItemText.Name(ItemText.SectionPersona, persona) is { } personaName)
            return personaName;
        return ItemText.Name(SectionEnemy, id);
    }

    /// <summary>The skill aims at ONE unit: SKILL.TBL's active-skill record + 0x0C (in memory at 0x142310C00 + id × 0x30 + 0x0C, read
    /// live 2026-11-05 and in the extracted table alike): 0 one target — Agi, Bufu, Zio, Kouha, Taunt —, 1 all — Maragi, Mabufu,
    /// Mazio, Makouha. False when unreadable or past the active table.</summary>
    internal static bool SingleTarget(int skill)
    {
        byte area = 0xFF;
        return skill is > 0 and < 800 && TryReadRaw(SkillRecords - 4 + (nint)skill * 0x30 + 0x0C, &area, 1) && area == 0;
    }

    /// <summary>The most hits a skill can make — SKILL.TBL's active-skill record + 22, MaxHits (this table's + 0x12; checked on the
    /// extracted table: Agi 1, Rampage 1–3, Swift Strike 2–4, Kamoshida's Volleyball Assault 1–3), else 1.</summary>
    internal static int MaxHits(int skill)
    {
        byte hits = 0;
        return skill is > 0 and < 800 && TryReadRaw(SkillRecords + (nint)skill * 0x30 + 0x12, &hits, 1) && hits > 1 ? hits : 1;
    }

    /// <summary>
    /// The game HIDES this enemy's level, max HP and max SP on the Analyze panel: FUN_140B520B0 sets the panel's hide bit for an
    /// enemy whose UNIT.TBL flags (+ 0) have bit 2 or bit 14 — every boss (Kamoshida 0x187, his Trophy 0x30F, the Cognitive props
    /// 0x104; normal Shadows 0) — and for every enemy while game flag 0x3000011C is on. Kamoshida's panel then draws his name and
    /// ten "?" affinities only (screenshot, 2026-10-20). Haru: "the game hides the hp sp and level for the bosses"; the battle's
    /// HP percent stays ("the HP % is shown, why did you remove it").
    /// </summary>
    internal static bool StatsHidden(Unit u)
    {
        if (!u.IsEnemy) return false;
        uint flags = 0;
        if (u.Id is > 0 and < 0x400 && TryReadRaw(UnitTable + (nint)u.Id * 0x44, &flags, 4) && (flags & 0x4004) != 0) return true;
        return GameFlags.IsSet(ShadowNamesOnly) == true;
    }

    /// <summary>An enemy's HP as a percent of its UNIT.TBL max HP (the game draws a bar, never numbers).</summary>
    internal static int? HpPercent(Unit u)
    {
        uint max = 0;
        if (!u.IsEnemy || !TryReadRaw(UnitTable + (nint)u.Id * 0x44 + 8, &max, 4) || max is 0 or > 10_000_000) return null;
        if (u.Hp <= 0) return 0;
        return Math.Clamp((int)Math.Round(100.0 * u.Hp / max), 1, 100);
    }

    /// <summary>(HP, max HP, SP, max SP) of a party member as the party panel holds them — task
    /// <c>btlPartyPanel</c>, records of 0x310: + 0xA0 → datUnit, + 0xE0 HP, + 0xE4 max HP, + 0xE8 SP, + 0xEC max SP.</summary>
    internal static (int Hp, int MaxHp, int Sp, int MaxSp)? Gauge(nint dat)
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("btlPartyPanel"));
        if (work == 0) return null;
        for (int r = 0; r < 4; r++)
        {
            nint rec = work + (nint)r * 0x310, who = 0;
            long hp = 0, sp = 0;
            if (!TryReadRaw(rec + 0xA0, &who, 8) || who != dat) continue;
            if (!TryReadRaw(rec + 0xE0, &hp, 8) || !TryReadRaw(rec + 0xE8, &sp, 8)) return null;
            int h = (int)hp, mh = (int)(hp >> 32), s = (int)sp, ms = (int)(sp >> 32);
            return mh is > 0 and < 100_000 ? (h, mh, s, ms) : null;
        }
        return null;
    }

    /// <summary>The skill's element (0 Phys … 10 Almighty, 20 heal …), or -1.</summary>
    internal static int Element(int skill)
    {
        byte e = 0;
        return skill is > 0 and < 1100 && TryReadRaw(SkillElements + (nint)skill * 8, &e, 1) ? e : -1;
    }

    /// <summary>(true = a % of HP, amount) or null for a skill with no cost.</summary>
    internal static (bool Hp, int Amount)? SkillCost(int skill)
    {
        if (skill is <= 0 or >= 800) return null;
        byte kind = 0;
        ushort cost = 0;
        if (!TryReadRaw(SkillRecords + (nint)skill * 0x30 + 2, &kind, 1)
            || !TryReadRaw(SkillRecords + (nint)skill * 0x30 + 4, &cost, 2) || cost == 0) return null;
        return kind switch { 2 => (false, cost), 1 => (true, cost), _ => null };
    }

    private static bool IsActiveSkill(int skill)
    {
        byte flags = 0;
        return skill is > 0 and < 800 && TryReadRaw(SkillRecords + (nint)skill * 0x30, &flags, 1) && (flags & 2) != 0;
    }

    /// <summary>True when one of the member's battle skills (PersonaSlot, with the accessory's) hits a DISCOVERED weakness of a
    /// living enemy — what the skill list marks WEAK!!, and what the Baton Pass marks on the member it would pass to (Morgana
    /// with Garu while a Pyromaniac weak to Wind stood).</summary>
    internal static bool CanHitWeakness(nint package, Unit member)
    {
        if (PersonaSlot(member) is not { } persona) return false;
        var enemies = Foes(package);
        return persona.Skills.Any(s => Element(s) is var e and >= 0 and <= 10 && enemies.Any(en => KnownWeak(en, e)));
    }

    /// <summary>The game's own WEAK test (FUN_140AF05C0): DISCOVERED for this enemy AND weak in its table.</summary>
    internal static bool KnownWeak(Unit enemy, int element) => EnemyAffinity(enemy, element) is { } f && (f & 0x08) != 0;

    private static readonly nint TechnicalCount = unchecked((nint)0x1428DF380L);  // u32
    private static readonly nint TechnicalTable = unchecked((nint)0x14231A200L);  // entries of 0x28 (UnitStates.TechnicalEntry)

    /// <summary>
    /// The game's TECHNICAL mark for <paramref name="skill"/> (or the gun) on this enemy, as the skill list's mark is drawn
    /// (FUN_140AB3FD0, RE_FINDINGS §84): the element's affinity DISCOVERED for it, then the game's own check FUN_140D6F3C0 over
    /// its technical table (UnitStates.Technical). A gun shot deals HP damage (Mona's shot on a sleeping Gallows-Flower:
    /// "Technical. Knocked down.", 2026-10-20).
    /// </summary>
    /// <param name="melee">The plain ATTACK (the command screen's Space): Physical, and it deals HP damage — the game marks it
    /// on the command screen's target (Haru, 2026-10-20: "when the normal attack shows technical the mod doesn't read it").</param>
    internal static bool KnownTechnical(Unit enemy, int skill, bool gun = false, bool melee = false)
    {
        int element = gun ? 1 : melee ? 0 : Element(skill);
        if (!enemy.IsEnemy || element is < 0 or > 10 || (enemy.Ailments & 0xFFF) == 0 || EnemyAffinity(enemy, element) is null) return false;
        byte kind = 0;
        bool damages = gun || melee || TryReadRaw(SkillRecords + (nint)skill * 0x30 + 0x13, &kind, 1) && Components.Battle.UnitStates.DamagingKind(kind);
        return TechnicalTableNow() is { } table
            && Components.Battle.UnitStates.Technical(enemy.Ailments, element, damages, table, f => GameFlags.IsSet(f) == true);
    }

    private static volatile List<Components.Battle.UnitStates.TechnicalEntry>? _technical;   // the table is static game data

    /// <summary>The game's technical table — read once, again only if its count changes (it is polled every 250 ms).</summary>
    private static List<Components.Battle.UnitStates.TechnicalEntry>? TechnicalTableNow()
    {
        uint count = 0;
        if (!TryReadRaw(TechnicalCount, &count, 4) || count is 0 or > 64) return null;
        if (_technical is { } cached && cached.Count == count) return cached;
        var table = new List<Components.Battle.UnitStates.TechnicalEntry>((int)count);
        int* e = stackalloc int[10];
        for (int i = 0; i < count; i++)
        {
            if (!TryReadRaw(TechnicalTable + (nint)i * 0x28, e, 0x28)) return null;
            table.Add(new((uint)e[0], e[1], new[] { e[2], e[3], e[4], e[5], e[6] }, (uint)e[9]));
        }
        return _technical = table;
    }

    /// <summary>The party as the party panel draws it, left to right (task <c>btlPartyPanel</c>, records of 0x310, + 0xA0 → datUnit):
    /// the order ; and ' step through.</summary>
    internal static List<Unit> PartyInPanelOrder(nint package)
    {
        var allies = Units(package, enemies: false);
        var order = new List<Unit>();
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("btlPartyPanel"));
        for (int r = 0; work != 0 && r < 4; r++)
        {
            nint who = 0;
            if (!TryReadRaw(work + (nint)r * 0x310 + 0xA0, &who, 8)) continue;
            nint dat = who;                                         // (a lambda cannot capture a local whose address was taken)
            if (allies.FirstOrDefault(u => u.Dat == dat) is { Dat: not 0 } u && !order.Contains(u)) order.Add(u);
        }
        // a member the panel did not show still has a place: after the ones it did (session review — none skipped silently)
        order.AddRange(allies.Where(a => !order.Any(o => o.Participate == a.Participate)));
        return order;
    }

    /// <summary>
    /// The ENEMY PANEL (Analyze, LB / Q): task <c>BTL_ENEMY_ANALYZE</c> (update FUN_140B51270) — work + 0x02 u16 state
    /// (1 loading its layout, 2 waiting for the camera, 3 sliding in, 4 taking input, 5 / 6 closing), + 0x04 int the enemy
    /// shown, + 0x08 int how many, + 0x10 + i × 8 the enemies (the getter FUN_140B52CA0) — all three set when the task is made
    /// (FUN_140B51E90). (enemy, index, count) from state 1 to 4, else null: waiting for the input state made the first row
    /// come late (Haru: "the text lags a little before reading").
    /// </summary>
    internal static (Unit Enemy, int Index, int Count)? EnemyPanel()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("BTL_ENEMY_ANALYZE")), p = 0;
        ushort state = 0;
        int index = 0, count = 0;
        if (work == 0 || !TryReadRaw(work + 2, &state, 2) || state is < 1 or > 4) return null;
        if (!TryReadRaw(work + 4, &index, 4) || !TryReadRaw(work + 8, &count, 4) || count is < 1 or > 8 || (uint)index >= (uint)count) return null;
        // The entries are the enemies' datUnits (first qword 0x0000A001, type 2 — measured): the roster entry with that datUnit.
        if (!TryReadRaw(work + 0x10 + (nint)index * 8, &p, 8) || p < 0x10000) return null;
        foreach (var u in Units(Package, enemies: true)) if (u.Dat == p) return (u, index, count);
        return null;
    }

    /// <summary>An enemy's UNIT.TBL record as its panel draws it: arcana (NAME section 0), level, max HP / SP, its SKILLS (8 u16
    /// at + 0x16 — the Mocking Snowman's Mabufu 23 and Freeze Boost 941, as Shadow Calculus drew them) and the item drops
    /// (4 × {u16 item, u16 rate} at + 0x2A — Gallows-Flower: Silk Yarn, as drawn).</summary>
    internal static (int Arcana, int Level, int MaxHp, int MaxSp, List<int> Skills, List<int> Drops)? EnemyRecord(int id)
    {
        if (id <= 0 || id >= 0x400) return null;
        byte* e = stackalloc byte[0x44];
        if (!TryReadRaw(UnitTable + (nint)id * 0x44, e, 0x44)) return null;
        var skills = new List<int>();
        for (int i = 0; i < 8; i++)
            if (*(ushort*)(e + 0x16 + i * 2) is var skill and > 0) skills.Add(skill);
        var drops = new List<int>();
        for (int i = 0; i < 4; i++)
            if (*(ushort*)(e + 0x2A + i * 4) is var item and > 0) drops.Add(item);
        return (e[4], *(ushort*)(e + 6), *(int*)(e + 8), *(int*)(e + 0xC), skills, drops);
    }

    /// <summary>
    /// What the Analyze panel HIDES for the enemy it shows, as the game decided it (FUN_140B520B0, run as the panel opens and on LB /
    /// RB): BTL_ENEMY_ANALYZE work + 0x60 → + 0x48 → + 0x18 flags — bit 0x1 the level, max HP and SP (a boss: <see cref="StatsHidden"/>),
    /// 0x2 the SKILLS (set unless Makoto's Shadow Calculus, ability 21, is active), 0x4 the ITEM DROP (set unless Shadow Calculus is
    /// active or the enemy's bit in 0x14285B978 is on). Read 0 with Shadow Calculus on, 0x6 without it — no skills box drawn,
    /// the drop box "???" (2026-10-24). Null when unreadable.
    /// </summary>
    internal static uint? PanelHides()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("BTL_ENEMY_ANALYZE")), page = 0, draw = 0;
        uint flags = 0;
        if (work == 0 || !TryReadRaw(work + 0x60, &page, 8) || page < 0x10000 || !TryReadRaw(page + 0x48, &draw, 8) || draw < 0x10000
            || !TryReadRaw(draw + 0x18, &flags, 4)) return null;
        return flags;
    }
    internal const uint PanelHidesStats = 0x1, PanelHidesSkills = 0x2, PanelHidesDrop = 0x4;

    /// <summary>One affinity as the enemy panel draws it: null = not discovered yet ("?"), else the flags byte (0 normal,
    /// 0x08 weak, 0x10 strong, 0x01 null, 0x02 repel, 0x04 drain).</summary>
    internal static int? EnemyAffinity(Unit enemy, int element)
    {
        if (!enemy.IsEnemy || element is < 0 or > 10) return null;
        ushort affinityId = 0, affinity = 0;
        if (!TryReadRaw(enemy.Dat + 0x20, &affinityId, 2)) return null;
        int who = enemy.Id == 0x1D0 ? affinityId : enemy.Id;
        int bit = who * 11 + element;
        uint word = 0;
        if (!TryReadRaw(Discovered + (nint)(bit >> 5) * 4, &word, 4) || ((word >> (bit & 31)) & 1) == 0) return null;
        if (!TryReadRaw(EnemyAffinities + ((nint)affinityId * 20 + element) * 2, &affinity, 2)) return null;
        return (affinity >> 8) & 0x1F;
    }

    /// <summary>A Challenge Battle (the twins'): its enemy panel draws only the name and the affinities.</summary>
    internal static bool IsChallenge => TaskRegistry.FindNode("FCL_CMB_CLG_BTL_SEL_RES_PROC") != 0;

    private static readonly nint AccessoryTable = unchecked((nint)0x1428DF2B0L);   // → records of 0x40, skills u16 at + 0x14

    /// <summary>The member's Persona in use and its battle skills in list order — the game's own list (FUN_140983C00): the
    /// Persona's active skills (slot = u16 datUnit + 0x40, entry = datUnit + 0x44 + slot * 0x30, + 0xC eight skills), then ONE
    /// skill from the ACCESSORY: datUnit + 0x288 (u16, type nibble 2), its record *(0x1428DF2B0) + index * 0x40, + 0x14 three
    /// skills — the first in 1..799 not already listed (FUN_140D66AE0; the Breeze Ring gives Garu, Team Glasses' +15% EXP is
    /// 879 and is left out). Not when Participate + 0xF8 has 0x4000000.</summary>
    internal static (int PersonaId, List<int> Skills)? PersonaSlot(Unit member)
    {
        if (member.IsEnemy) return null;
        ushort slot = 0, persona = 0;
        if (!TryReadRaw(member.Dat + 0x40, &slot, 2) || slot >= 12) return null;
        nint entry = member.Dat + 0x44 + (nint)slot * 0x30;
        if (!TryReadRaw(entry + 2, &persona, 2) || persona == 0) return null;
        var skills = new List<int>();
        for (int i = 0; i < 8; i++)
        {
            ushort s = 0;
            if (TryReadRaw(entry + 0x0C + i * 2, &s, 2) && IsActiveSkill(s)) skills.Add(s);
        }
        ushort accessory = 0;
        uint flags = 0;
        nint table = 0;
        if (TryReadRaw(member.Dat + 0x288, &accessory, 2) && accessory >> 12 == 2
            && TryReadRaw(member.Participate + 0xF8, &flags, 4) && (flags & 0x4000000) == 0
            && TryReadRaw(AccessoryTable, &table, 8) && table >= 0x10000)
            for (int i = 0; i < 3; i++)
            {
                ushort s = 0;
                if (!TryReadRaw(table + 0x14 + ((nint)(accessory & 0xFFF) * 0x20 + i) * 2, &s, 2) || s is < 1 or > 799) continue;
                if (!skills.Contains(s)) { skills.Add(s); break; }
            }
        return (persona, skills);
    }
}
