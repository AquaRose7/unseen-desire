# Battle stage 1 — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** In a P5R battle the mod says whose turn it is (with the current target), each target change, the skill list
(Persona, rows, cost, WEAK, "not enough SP", description) and what happened after every action — and the field's
own announcements and keys go quiet while a battle is on.

**Architecture:** One read-only snapshot class (`Native\BattleState`) reads everything from the `battle` task's
`btl::Package` with every pointer class-checked; three pollers in `Components\Battle\` (`BattleCommand`,
`BattleSkills`, `BattleFeed`) each own one job and share only `BattleState` and a few static fields in
`BattleText`. No hooks. Feed lines are queued and protected by a grace window in `Speech`.

**Tech Stack:** C# / .NET 9 Reloaded-II mod (`p5r.accessibility`), read-only `Utils.TryReadRaw`, Tolk via
`Speech`. Outside tools: `database\frida\*.py` (read-only RPM), `database\tools\PadDriver`, `reach_camp.ps1`,
`drive.ps1`.

**Spec:** `database\BATTLE_PLAN.md` §7 (the approved design) — §3c holds every measured offset; this plan adds the
ones measured on 2026-09-27 after the spec (listed under "Facts this plan relies on").

## Global Constraints

- Read game memory ONLY with `Utils.TryReadRaw`; guard every hop, including the last. Nothing writes to game memory.
- Speak ONLY through `Speech.SayAsync` / `Speech.SayEventAsync` / the new `Speech.SayFeedAsync`; never Tolk directly.
- Never `stackalloc` inside a poll loop body (only inside helper methods that return).
- Look task nodes up FRESH every poll (`TaskRegistry.FindNode`), never cache a node.
- Silence beats a wrong name: when a row / name cannot be matched to the game's own data, say nothing and log once.
- Spoiler rule: only what the game draws — WEAK only with the discovered bit, enemy names by the game's own rule,
  enemy HP as a percent.
- Words only, no new sounds.
- Names = what the game draws: party = NAME.TBL section 15 (`Party.Name`, the player's own name for the
  protagonist: "Haru"); NAME.TBL has no codenames.
- Build = deploy: `& "C:\Program Files\dotnet\dotnet.exe" build "<repo>\p5r.accessibility\p5r.accessibility.csproj" -c Debug --nologo -v minimal`
  — the game must be CLOSED; compile-check with the game open: add `-o <scratchpad>\buildcheck`.
  After a deploy: DEPLOY MATCH (SHA256 of `$env:RELOADEDIIMODS\p5r.accessibility\p5r.accessibility.dll` ==
  `p5r.accessibility\obj\Debug\p5r.accessibility.dll`).
- There is no git repository and no automated test project: every "test" below is a LIVE check — Claude drives a
  Trial Challenge Battle on slot 3 (never saved) and reads the mod's `[Say]` lines; Haru's play is the final test.
- Before driving the game: make sure Haru is not playing (CLAUDE.md "verify loop").

## Facts this plan relies on (measured 2026-09-27, beyond BATTLE_PLAN §3c)

| fact | where / value | how it was checked |
|---|---|---|
| unit type | datUnit + 4 u16: 1 party, 2 enemy | FUN_140983C00 / FUN_1408E7810 |
| enemy max HP / level | UNIT.TBL seg 0 in memory at 0x1423537E0 + id × 0x44: + 8 u32 HP, + 6 u16 level | file + live: Snowman 214, Gallows-Flower 163, Pixie 174 |
| enemy affinities | 0x14233E090 + (affinity id × 20 + element) × 2, u16, high byte flags 0x08 weak / 0x10 strong / 0x01 null; affinity id = datUnit + 0x20 u16 | FUN_140D7F330; the Pyromaniac's Ice / Wind = the two WEAK!! rows |
| skill-list WEAK!! | ANY living enemy with the element DISCOVERED and table-weak (the draw loops package + 0x130) | Bufu / Garu WEAK with Snowman targeted |
| skill element | byte at 0x14234AB90 + skill × 8 (Agi 2, Bufu 3, Zio 4, Garu 5, Hama 8, Dia 20) | SKILL.TBL file |
| active skill / cost | record 0x142310C04 + skill × 0x30: byte + 0 bit 2 = usable active; byte + 2 kind (2 SP, 1 % HP); u16 + 4 cost | FUN_140983C00; PersonaSkillCursor |
| skill-list rows | the Persona in slot (u16 datUnit + 0x40) of the member's entries at datUnit + 0x44 + slot × 0x30: skills u16[8] at + 0xC, active ones only, in order | Cait Sith 3 rows, Koropokguru 3 after a Persona change, slot 0 → 1 |
| HP cost drawn | ceil(max HP × % / 100) | Cleave 6% of 171 = 11, Lunge 5% of 177 = 9, Headbutt 9% = 16 |
| max HP / SP (party) | task `btlPartyPanel` work, records of 0x310: + 0xA0 → datUnit, + 0xE0 HP, + 0xE4 max HP, + 0xE8 SP, + 0xEC max SP | Skull 154 / 177, Mona 144 / 144 |
| drawn enemy name | FUN_140D5BB00: id < 0xA1 or 0x1A8..0x1CF, compendium byte 0x142855E40 + id × 0x30 bit 0, PERSONA.TBL byte 0x142361AB0 + id × 0xE & 0x28 == 0 → Persona name (NAME section 4, id = u16 at 0x1423607E0 + id × 6); else NAME section 3; flag 0x3000011C forces section 3 | decompiled; explains "Beguiling Girl" vs "Pixie" |
| Change Persona | LB / RB in the skill list opens the status page (`shdPersonaStatusDraw`), A changes | live |
| popup kinds | the companion Damage element + 0x20: 2 = WEAK, 5 = resist (Gallows-Flower is Strong vs Elec) | two battles |

## Review Focus

1. **The battle ends / the result screens** — a pointer from the finished battle must never speak ("16024's
   turn"). Every read goes through `BattleState.Package` (vtable-checked). Test in Task 5.
2. **A / D pressed fast** — the target list is rebuilt every frame; only a value two polls agree on is spoken, and
   the LAST target is always said. Test in Task 3.
3. **A kill followed at once by a 1 More / the next turn** — the feed line must finish and come FIRST. Test in Task 5.
4. **A defeated enemy leaves the list** — "Defeated" must still be said, with its name. Test in Task 5.
5. **A list that is not the skill list (items) or rows the plan cannot name (accessory skills)** — silence, not
   wrong names. Test in Task 4.

---

### Task 1: `BattleState` — the shared snapshot

**Files:**
- Modify (replace): `p5r.accessibility\Native\BattleState.cs`

**Interfaces:**
- Produces:
  - `BattleState.InBattle` (bool, cached ≤ 100 ms)
  - `BattleState.Package` (nint, 0 unless the `battle` task's work has the Package vtable)
  - `BattleState.Gui(nint package)` → nint
  - `record struct BattleState.Unit(nint Participate, nint UnitPtr, nint Dat, int Id, bool IsEnemy, int Hp, int Sp, uint Ailments, uint Acting)`
    with `IsDown`, `IsDead`, `IsActing`
  - `BattleState.Units(nint package, bool enemies)` → `List<Unit>` (package order = the A / D order)
  - `BattleState.Actor(nint gui)` → `Unit?` (the command screen's member)
  - `BattleState.Targets(nint gui)` → `List<Unit>?` (the command screen's target list; caller takes it when two polls agree)
  - `BattleState.Name(Unit)`, `BattleState.EnemyName(int id)` → `string?`
  - `BattleState.HpPercent(Unit)` → `int?`
  - `BattleState.Gauge(nint dat)` → `(int Hp, int MaxHp, int Sp, int MaxSp)?`
  - `BattleState.Element(int skill)` → int (−1 unknown)
  - `BattleState.SkillCost(int skill)` → `(bool Hp, int Amount)?`
  - `BattleState.KnownWeak(Unit enemy, int element)` → bool
  - `BattleState.PersonaSlot(Unit member)` → `(int PersonaId, List<int> Skills)?`

- [ ] **Step 1: Replace the file with the snapshot**

```csharp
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
///   + 0x14 ailments (0x00100000 down, 0x00080000 dead), + 0x20 u16 affinity id, + 0x28 acting (0x01000000 party,
///   0x00800000 enemy). Package + 0x330 → btl::Gui; Gui + 0x10 → CommandPanel (null unless a member is
///   choosing); CommandPanel + 0x28 → its Participate, + 0x58 → AuthenticCommand, whose + 0x7D8 list
///   {+ 0x7E0 head, + 0x7F0 count; node + 0 next, + 0x28 Participate} is the current target (rebuilt every frame).
/// </summary>
internal static unsafe class BattleState
{
    private const long PackageVtable = 0x1419872A8, GuiVtable = 0x14198B7C0, CommandPanelVtable = 0x14198BA68;
    internal const uint DownBit = 0x00100000, DeadBit = 0x00080000;
    private const uint PartyActing = 0x01000000, EnemyActing = 0x00800000;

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

    internal readonly record struct Unit(nint Participate, nint UnitPtr, nint Dat, int Id, bool IsEnemy, int Hp, int Sp, uint Ailments, uint Acting)
    {
        internal bool IsDown => (Ailments & DownBit) != 0;
        internal bool IsDead => (Ailments & DeadBit) != 0 || Hp <= 0;
        internal bool IsActing => (Acting & (IsEnemy ? EnemyActing : PartyActing)) != 0;
    }

    private static long _checkedAt;
    private static bool _inBattle;

    /// <summary>True while a battle is on — re-checked at most every 100 ms (six threads ask it).</summary>
    internal static bool InBattle
    {
        get
        {
            long now = Environment.TickCount64;
            if (now - Volatile.Read(ref _checkedAt) >= 100)
            {
                Volatile.Write(ref _inBattle, Package != 0);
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

    internal static nint Gui(nint package)
    {
        nint gui = 0;
        return package != 0 && TryReadRaw(package + 0x330, &gui, 8) && Is(gui, GuiVtable) ? gui : 0;
    }

    private static bool Is(nint obj, long vtable)
    {
        long v = 0;
        return obj >= 0x10000 && TryReadRaw(obj, &v, 8) && v == vtable;
    }

    internal static Unit? UnitOf(nint participate)
    {
        nint unit = 0, dat = 0;
        if (participate < 0x10000 || !TryReadRaw(participate + 0x30, &unit, 8) || unit < 0x10000
            || !TryReadRaw(unit + 0x10, &dat, 8) || dat < 0x10000) return null;
        byte* d = stackalloc byte[0x2C];
        if (!TryReadRaw(dat, d, 0x2C)) return null;
        ushort type = *(ushort*)(d + 4);
        if (type is not (1 or 2)) return null;
        return new Unit(participate, unit, dat, *(int*)(d + 8), type == 2, *(int*)(d + 0xC), *(int*)(d + 0x10),
            *(uint*)(d + 0x14), *(uint*)(d + 0x28));
    }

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

    internal static Unit? Actor(nint gui)
    {
        nint panel = 0, part = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable)
            || !TryReadRaw(panel + 0x28, &part, 8)) return null;
        return UnitOf(part);
    }

    internal static List<Unit>? Targets(nint gui)
    {
        nint panel = 0, auth = 0, node = 0;
        int count = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x10, &panel, 8) || !Is(panel, CommandPanelVtable)) return null;
        if (!TryReadRaw(panel + 0x58, &auth, 8) || auth < 0x10000 || !TryReadRaw(auth + 0x7F0, &count, 4)
            || count is < 1 or > 8 || !TryReadRaw(auth + 0x7E0, &node, 8)) return null;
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

    internal static string? Name(Unit u) => u.IsEnemy ? EnemyName(u.Id) : Party.Name(u.Id);

    /// <summary>The enemy's name as the game DRAWS it (FUN_140D5BB00 + the name plate's flag test).</summary>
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

    internal static int? HpPercent(Unit u)
    {
        uint max = 0;
        if (!u.IsEnemy || !TryReadRaw(UnitTable + (nint)u.Id * 0x44 + 8, &max, 4) || max is 0 or > 10_000_000) return null;
        if (u.Hp <= 0) return 0;
        return Math.Clamp((int)Math.Round(100.0 * u.Hp / max), 1, 100);
    }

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

    internal static int Element(int skill)
    {
        byte e = 0;
        return skill is > 0 and < 1100 && TryReadRaw(SkillElements + (nint)skill * 8, &e, 1) ? e : -1;
    }

    internal static (bool Hp, int Amount)? SkillCost(int skill)
    {
        if (skill is <= 0 or >= 800) return null;
        byte kind = 0;
        ushort cost = 0;
        if (!TryReadRaw(SkillRecords + (nint)skill * 0x30 + 2, &kind, 1) || !TryReadRaw(SkillRecords + (nint)skill * 0x30 + 4, &cost, 2) || cost == 0) return null;
        return kind switch { 2 => (false, cost), 1 => (true, cost), _ => null };
    }

    private static bool IsActiveSkill(int skill)
    {
        byte flags = 0;
        return skill is > 0 and < 800 && TryReadRaw(SkillRecords + (nint)skill * 0x30, &flags, 1) && (flags & 2) != 0;
    }

    /// <summary>The game's own WEAK test (FUN_140AF05C0): DISCOVERED for this enemy AND weak in its table.</summary>
    internal static bool KnownWeak(Unit enemy, int element)
    {
        if (!enemy.IsEnemy || element is < 0 or > 10) return false;
        ushort affinityId = 0, affinity = 0;
        if (!TryReadRaw(enemy.Dat + 0x20, &affinityId, 2)) return false;
        int who = enemy.Id == 0x1D0 ? affinityId : enemy.Id;       // FUN_1408E7810's one special enemy
        int bit = who * 11 + element;
        uint word = 0;
        if (!TryReadRaw(Discovered + (nint)(bit >> 5) * 4, &word, 4) || ((word >> (bit & 31)) & 1) == 0) return false;
        if (!TryReadRaw(EnemyAffinities + ((nint)affinityId * 20 + element) * 2, &affinity, 2)) return false;
        return ((affinity >> 8) & 0x08) != 0;
    }

    /// <summary>The member's Persona now in use and its battle skills in list order (FUN_140983C00 without
    /// the accessory-granted extras): slot = u16 datUnit + 0x40, entry = datUnit + 0x44 + slot * 0x30.</summary>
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
        return (persona, skills);
    }
}
```

- [ ] **Step 2: Compile-check**

Run (game may be open): `& "C:\Program Files\dotnet\dotnet.exe" build "<repo>\p5r.accessibility\p5r.accessibility.csproj" -c Debug --nologo -v minimal -o "<scratchpad>\buildcheck"`
Expected: `Build succeeded. 0 Error(s)` (Camera.cs already calls `BattleState.InBattle`; it keeps compiling).

- [ ] **Step 3: No separate probe.** Every function above is spoken by Task 3's live check (names, percent, the
  gauge's "HP 144 of 144") and Task 4's (skills, costs, WEAK); a wrong value shows up there against a screenshot.

### Task 2: the field goes quiet in battle; feed lines get a grace window

**Files:**
- Modify: `p5r.accessibility\Components\Speech.cs` (add `SayFeedAsync`, downgrade interrupts during grace)
- Modify: `p5r.accessibility\Mod.cs` (wire `Speech.InBattle`)
- Modify: `p5r.accessibility\Input\Hotkeys.cs` (no field key fires in battle)
- Modify: `p5r.accessibility\Components\Navigation\WallTones.cs`, `RouteGuide.cs`, `ZoneTracker.cs`, `p5r.accessibility\Components\CheckPrompt.cs`

**Interfaces:**
- Consumes: `BattleState.InBattle`
- Produces: `Speech.SayFeedAsync(string text)`

- [ ] **Step 1: `Speech` — the grace window.** Add below `SayEventAsync`:

```csharp
    private static long _protectedUntil;

    /// <summary>
    /// A battle FEED line ("Agi. Mocking Snowman took 70 damage. Weak.") — queued behind what is being said, and
    /// for a grace time after it no line interrupts (it queues instead), so the next "X's turn" cannot cut it
    /// off. P4G's rule and timing (Haru: "perficto"): 400 ms + 55 ms per character, clamped to 1.2–3.5 s.
    /// </summary>
    internal static void SayFeedAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        long grace = Math.Clamp(400L + text.Length * 55L, 1200L, 3500L);
        Volatile.Write(ref _protectedUntil, Environment.TickCount64 + grace);
        SayAsync(text, interrupt: false);
    }
```

and make the first lines of `SayAsync`:

```csharp
    internal static void SayAsync(string text, bool interrupt = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (interrupt && Environment.TickCount64 < Volatile.Read(ref _protectedUntil)) interrupt = false;   // grace
        EnsureWorker();
        _queue.Add((text, interrupt));
    }
```

- [ ] **Step 2: `Mod.cs` — the battle-only spam guard.** After the last component is constructed, add:

```csharp
        // The 300 ms same-line guard works in battles only (P4G lesson) — "in battle" = Native\BattleState.
        Speech.InBattle = () => Native.BattleState.InBattle;
```

- [ ] **Step 3: `Hotkeys` — field keys do nothing in battle.** In `Poll`, replace
`if (!pressed || Suspended) continue;` with:

```csharp
                        if (!pressed || Suspended) continue;
                        // Every key registered here is a FIELD key (scanner, beacon, camera, walls, today…):
                        // none of them means anything in a fight (BATTLE_PLAN §7a).
                        if (Native.BattleState.InBattle) continue;
```

- [ ] **Step 4: the field pollers stand down** (each file already has `using p5r.accessibility.Native;` except
  `CheckPrompt.cs` — add it there if missing). Exact replacements:
  - `WallTones.Tick`:
    ```csharp
            if (!_enabled || !GameHasFocus() || BattleState.InBattle || !Field.TryGetCurrent(out int major, out int minor, out int div))
            { Silence(); if (!_enabled) LastReading = "off"; return; }
    ```
  - `RouteGuide.Tick` — the no-route branch and the focus line (the route is NOT stopped; it resumes after the battle):
    ```csharp
                bool held = GameHasFocus() && !BattleState.InBattle && Field.ThirdEyeHeld();
    ```
    ```csharp
        if (!GameHasFocus() || BattleState.InBattle) { _beacon.Playing = _beaconMetaverse.Playing = _eye.Playing = false; return; }
    ```
  - `ZoneTracker.Tick`:
    ```csharp
        if (!GameHasFocus() || BattleState.InBattle || !Field.TryGetCurrent(out int major, out int minor, out int div)) return;
    ```
  - `CheckPrompt.Poll`:
    ```csharp
                if (!GameHasFocus() || BattleState.InBattle) continue;
    ```

- [ ] **Step 5: Compile-check** (as Task 1 Step 2). Expected: `Build succeeded.`

- [ ] **Step 6: Live check (with Task 5's deploy, or alone).** In the Velvet Room turn wall sounds ON (key O),
  start a Trial battle, fight three turns, press O, Numpad 5, `]` during a command screen.
  Expected: no "Camera …", no area / street / check lines, O / Numpad 5 / `]` say nothing, no wall tone plays.
  After the battle (back in the Velvet Room): Numpad 5 speaks the room again; O toggles again.

### Task 3: `BattleCommand` — whose turn, and the target

**Files:**
- Create: `p5r.accessibility\Components\Battle\BattleText.cs`
- Create: `p5r.accessibility\Components\Battle\BattleCommand.cs`
- Modify: `p5r.accessibility\Mod.cs` (field + construction)

**Interfaces:**
- Consumes: `BattleState.*` (Task 1)
- Produces: `BattleText.Describe(Unit)`, `BattleText.Spoken(string)`, `BattleText.Actions` (int, bumped by the
  feed per action), `BattleText.ActionInFlight` (bool, set by the feed)

- [ ] **Step 1: `BattleText.cs`**

```csharp
using System.Text.RegularExpressions;
using p5r.accessibility.Native;

namespace p5r.accessibility.Components.Battle;

/// <summary>Shared wording of the battle readers, and the few facts they pass each other (they never call
/// each other — BATTLE_PLAN §7a).</summary>
internal static class BattleText
{
    /// <summary>Bumped by <see cref="BattleFeed"/> for every action it sees (a banner) — a member whose command
    /// screen comes back after an action has a 1 More.</summary>
    internal static int Actions;

    /// <summary>True from an action's first element until its line was queued — a turn line waits for it.</summary>
    internal static volatile bool ActionInFlight;

    /// <summary>The Participate that started the last action (0 = unknown) — a 1 More is the SAME member coming
    /// back after its OWN action (a lone member's next round, after the enemies acted, is a new turn).</summary>
    internal static long LastUser;

    /// <summary>"Leafy Old Man, 75 percent, down" · "Morgana, HP 144 of 144, SP 84 of 84".</summary>
    internal static string Describe(BattleState.Unit u)
    {
        var parts = new List<string> { BattleState.Name(u) ?? "Unknown" };
        if (u.IsEnemy)
        {
            if (BattleState.HpPercent(u) is { } p) parts.Add($"{p} percent");
        }
        else if (BattleState.Gauge(u.Dat) is { } g)
        {
            parts.Add($"HP {g.Hp} of {g.MaxHp}");
            parts.Add($"SP {g.Sp} of {g.MaxSp}");
        }
        else
        {
            parts.Add($"HP {u.Hp}");
            parts.Add($"SP {u.Sp}");
        }
        if (u.IsDown) parts.Add("down");
        return string.Join(", ", parts);
    }

    /// <summary>The game's abbreviations, spoken ("Light Phys dmg" → "Light Phys damage").</summary>
    internal static string Spoken(string text) => Regex.Replace(text, @"\bdmg\b", "damage");
}
```

- [ ] **Step 2: `BattleCommand.cs`**

```csharp
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The COMMAND SCREEN (BATTLE_PLAN §7b): "Haru's turn. Mocking Snowman, 80 percent." when a member's command
/// screen comes up; "Morgana, 1 More. …" when the same member comes back after an action; and each change of the
/// target — "Leafy Old Man, 75 percent, down, 2 of 4." (enemies), "Morgana, HP 144 of 144, SP 84 of 84, 2 of 4."
/// (allies), "All enemies." The target list is rebuilt every frame: a value is taken when two polls agree.
/// A turn line waits (≤ 1.5 s) while the feed is still putting the last action into words.
/// </summary>
internal unsafe class BattleCommand
{
    private readonly Thread _thread;

    internal BattleCommand()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleCommand" };
        _thread.Start();
    }

    private void Poll()
    {
        nint actor = 0;              // the member whose turn was last announced
        int actionsAtTurn = -1;      // BattleText.Actions when it was announced
        string? turnPrefix = null;   // a turn line waiting for its target
        long pendingSince = 0;
        string? candidate = null, spokenTarget = null;
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.Package;
                if (package == 0) { actor = 0; actionsAtTurn = -1; turnPrefix = null; candidate = spokenTarget = null; continue; }
                nint gui = BattleState.Gui(package);
                if (BattleState.Actor(gui) is not { } member) { candidate = null; continue; }

                int actions = Volatile.Read(ref BattleText.Actions);
                if (member.Participate != actor || actions != actionsAtTurn)
                {
                    string name = BattleState.Name(member) ?? "Unknown";
                    bool oneMore = member.Participate == actor && Volatile.Read(ref BattleText.LastUser) == (long)member.Participate;
                    turnPrefix = oneMore ? $"{name}, 1 More." : $"{name}'s turn.";
                    pendingSince = Environment.TickCount64;
                    actor = member.Participate;
                    actionsAtTurn = actions;
                    spokenTarget = null;
                }

                var targets = BattleState.Targets(gui);
                string? key = targets is null ? null : string.Join("|", targets.Select(t => t.Participate));
                bool stable = key != null && key == candidate;
                candidate = key;

                if (turnPrefix != null)
                {
                    long waited = Environment.TickCount64 - pendingSince;
                    if (BattleText.ActionInFlight && waited < 1500) continue;      // the feed speaks first
                    if (!stable && waited < 400) continue;                         // wait for the target
                    string line = stable ? $"{turnPrefix} {TargetLine(package, targets!, withPosition: false)}" : turnPrefix;
                    Speech.SayAsync(line);
                    turnPrefix = null;
                    spokenTarget = stable ? key : null;
                    continue;
                }
                if (stable && key != spokenTarget)
                {
                    spokenTarget = key;
                    Speech.SayAsync(TargetLine(package, targets!, withPosition: true));
                }
            }
            catch (Exception ex)
            {
                LogError($"[BattleCommand] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string TargetLine(nint package, List<BattleState.Unit> targets, bool withPosition)
    {
        if (targets.Count > 1) return targets.All(t => t.IsEnemy) ? "All enemies." : "All allies.";
        var t = targets[0];
        string line = BattleText.Describe(t);
        if (withPosition)
        {
            var side = BattleState.Units(package, t.IsEnemy).Where(u => !u.IsDead).ToList();
            int i = side.FindIndex(u => u.Participate == t.Participate);
            if (i >= 0) line += $", {i + 1} of {side.Count}";
        }
        return line + ".";
    }
}
```

- [ ] **Step 3: `Mod.cs`** — add `private Components.Battle.BattleCommand? _battleCommand;       // rooted (poll thread)`
  beside `_personaStockFull`, and after the `PersonaStockFull` construction:

```csharp
        // BATTLE stage 1 (BATTLE_STAGE1_PLAN): the command screen, the skill list, what happened.
        try { _battleCommand = new Components.Battle.BattleCommand(); }
        catch (Exception ex) { LogError($"[BattleCommand] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
```

- [ ] **Step 4: Compile-check.** Expected: `Build succeeded.`

- [ ] **Step 5: Live check (deploy with Tasks 4–5 or alone).** Trial battle, first command screen.
  Expected `[Say]`: `Haru's turn. Mocking Snowman, 100 percent.` · pad `right` ×1 → `Leafy Old Man, 100 percent, 2 of 4.`
  · `right` ×5 fast → exactly one line per stable target, the last one = the target drawn in the banner
  (screenshot) — Review Focus 2 · Attack (`a`) → the next member: `Ryuji's turn. …` (or whoever acts next).

### Task 4: `BattleSkills` — the skill list and Change Persona

**Files:**
- Create: `p5r.accessibility\Components\Battle\BattleSkills.cs`
- Modify: `p5r.accessibility\Mod.cs`

**Interfaces:**
- Consumes: `BattleState.Actor/PersonaSlot/SkillCost/Element/KnownWeak/Units/Gauge/Package/Gui`, `BattleText.Spoken`,
  `VelvetData.MouseList`, `PersonaStatusPage.Work/ShownFlags/Read`, `MessagePanel.ReadMessage(8, skill)`

- [ ] **Step 1: Measure first — is slot 0x40 the skill list ONLY?** Trial battle, a member's command screen:
  open Item (pad `x`), run `python database\frida\mouse_lists.py battle`, close it (`b`), open Persona (`y`), run it again.
  Expected: the item list is NOT MouseWork slot 0x40 (the skill list is). **If the item list is also slot 0x40:
  STOP — do not build Step 2; report and revise this task** (the reader would name item rows as skills).

- [ ] **Step 2: `BattleSkills.cs`**

```csharp
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle SKILL LIST (BATTLE_PLAN §7b): opening "Cait Sith. Cleave, 11 HP, 2 of 3. Light Phys damage to one
/// foe."; moving "Agi, 4 SP, weak, 1 of 3. Light Fire damage to one foe." The list element = MouseWork slot 0x40
/// of the `battle` node; its rows = the acting member's Persona's active skills (BattleState.PersonaSlot). "weak"
/// = the game's WEAK!!: any living enemy with that element discovered and weak. "not enough SP / HP" = the greyed
/// row. HP costs as drawn: ceil(max HP × % / 100). When the rows cannot be matched (accessory-granted skills),
/// the list stays silent and one log line says so. LB / RB = Change Persona: the shared status page, read whole.
/// </summary>
internal unsafe class BattleSkills
{
    private readonly Thread _thread;

    internal BattleSkills()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleSkills" };
        _thread.Start();
    }

    private void Poll()
    {
        string spoken = "";
        int spokenPersona = -1;
        string mismatchLogged = "";
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;
                nint package = BattleState.Package;
                if (package == 0) { spoken = ""; spokenPersona = -1; continue; }

                // Change Persona (LB / RB in the list): the status page of the Persona under the cursor. The
                // Persona-stock-full screen after a victory shows the same page while `battle` still exists —
                // PersonaStockFull reads it there.
                nint status = PersonaStatusPage.Work;
                if (TaskRegistry.FindNode("BTL_PERSONA_STOCK_FULL") == 0
                    && PersonaStatusPage.ShownFlags(status) is { } flags && PersonaStatusPage.Read(status, flags, accessory: true) is { } page)
                {
                    string pageKey = "page|" + page.Key;
                    if (pageKey != spoken)
                    {
                        Speech.SayAsync((spoken.StartsWith("page|") ? "" : "Change Persona. ") + page.Line);
                        spoken = pageKey;
                    }
                    continue;
                }

                nint node = TaskRegistry.FindNode("battle");
                if (VelvetData.MouseList(node, 0x40) is not { } list || BattleState.Actor(BattleState.Gui(package)) is not { } member
                    || BattleState.PersonaSlot(member) is not { } persona)
                { spoken = ""; spokenPersona = -1; continue; }

                if (persona.Skills.Count != list.Count)
                {
                    string m = $"{persona.PersonaId}|{persona.Skills.Count}|{list.Count}";
                    if (m != mismatchLogged) { mismatchLogged = m; Log($"[BattleSkills] rows do not match: Persona {persona.PersonaId} has {persona.Skills.Count} battle skills, the list {list.Count} — silent"); }
                    continue;
                }
                int skill = persona.Skills[list.Cursor];
                string key = $"{member.Participate}|{persona.PersonaId}|{list.Cursor}";
                if (key == spoken) continue;

                string line = Row(package, member, skill, list.Cursor, list.Count);
                if (persona.PersonaId != spokenPersona && ItemText.Name(ItemText.SectionPersona, persona.PersonaId) is { } pname)
                    line = $"{pname}. {line}";
                spoken = key;
                spokenPersona = persona.PersonaId;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[BattleSkills] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string Row(nint package, BattleState.Unit member, int skill, int cursor, int count)
    {
        var parts = new List<string> { ItemText.Name(ItemText.SectionSkill, skill) ?? $"Skill {skill}" };
        if (BattleState.SkillCost(skill) is { } cost)
        {
            if (!cost.Hp)
            {
                parts.Add($"{cost.Amount} SP");
                if (member.Sp < cost.Amount) parts.Add("not enough SP");
            }
            else if (BattleState.Gauge(member.Dat) is { } g)
            {
                int hp = (int)Math.Ceiling(g.MaxHp * cost.Amount / 100.0);
                parts.Add($"{hp} HP");
                if (member.Hp <= hp) parts.Add("not enough HP");
            }
            else parts.Add($"{cost.Amount} percent HP");
        }
        int element = BattleState.Element(skill);
        if (element is >= 0 and <= 10 && BattleState.Units(package, enemies: true).Any(e => !e.IsDead && BattleState.KnownWeak(e, element)))
            parts.Add("weak");
        string line = $"{string.Join(", ", parts)}, {cursor + 1} of {count}.";
        if (MessagePanel.ReadMessage(8, skill) is { } help) line += " " + BattleText.Spoken(help);
        return line;
    }
}
```

- [ ] **Step 3: `Mod.cs`** — field `private Components.Battle.BattleSkills? _battleSkills;       // rooted (poll thread)` and,
  after `_battleCommand`:

```csharp
        try { _battleSkills = new Components.Battle.BattleSkills(); }
        catch (Exception ex) { LogError($"[BattleSkills] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
```

- [ ] **Step 4: Compile-check.** Expected: `Build succeeded.`

- [ ] **Step 5: Live check.** Trial battle, Haru's command screen, `y`:
  Expected `Cait Sith. Cleave, 11 HP, 2 of 3. Light Phys damage to one foe.` (the list opens on its remembered row —
  compare with a screenshot) · `up` → `Agi, 4 SP, weak, 1 of 3. Light Fire damage to one foe.` · `down` ×2 →
  `Tarukaja, 8 SP, 3 of 3. …` · `rb` → `Change Persona. Koropokguru, Hermit, level 9. Next level in 811 EXP. …`
  · `b` back to the list → the row again. Item list (`b`, `x`): NOTHING from BattleSkills (Review Focus 5).
  Ryuji's turn, `y`: `Captain Kidd. Zio, 4 SP, weak, 1 of 4. …` (Mad Marsh Horse is weak to Elec).

### Task 5: `BattleFeed` — what happened

**Files:**
- Create: `p5r.accessibility\Components\Battle\BattleFeed.cs`
- Modify: `p5r.accessibility\Mod.cs`

**Interfaces:**
- Consumes: `BattleState.Package/Gui/Units/Name`, `BattleText.Actions/ActionInFlight`, `Speech.SayFeedAsync`
- Produces: bumps `BattleText.Actions`, sets `BattleText.ActionInFlight`

- [ ] **Step 1: `BattleFeed.cs`**

```csharp
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// WHAT HAPPENED (BATTLE_PLAN §7b), from the elements the battle adds to its Gui list (Gui + 0x28 → list → + 0
/// first node; node + 0x30 next, + 0x10 element): SkillName (+ 0x28 kind, + 0x2C skill id) = an action starts —
/// its user is the unit whose datUnit + 0x28 acting flag is up; Damage (+ 0x20 display kind: 0 a damage number,
/// 7 a heal number, 2 / 5 the WEAK / resist popup that follows a number; + 0x24 amount; + 0x78 target Unit);
/// MessageUI (+ 0x20 its own copy of the text). An action is put into words 600 ms after its last element:
///   "Agi. Mocking Snowman took 70 damage. Weak. Knocked down." · several targets: "Garula. Mocking Snowman took
///   50 damage, weak, knocked down. Leafy Old Man took 30 damage." · "Pixie attacks. Haru took 2 damage." ·
///   "Mocking Snowman: Bufu. Haru took 30 damage." · "Dia. Morgana recovered 17 HP." (the HP change).
/// "Knocked down" / "defeated" = the down / dead bits (or leaving the list) against the state before the action.
/// Unknown popup / banner kinds are logged, not spoken (to be added once measured).
/// </summary>
internal unsafe class BattleFeed
{
    private const long SkillNameVtable = 0x14198BD28, MessageUiVtable = 0x14198BD88, DamageVtable = 0x14198BB58;
    private const int NumberDamage = 0, NumberHeal = 7;
    private static readonly Dictionary<int, string> PopupWords = new() { [2] = "weak", [5] = "resisted" };

    private sealed class Hit
    {
        public nint Unit;
        public int Damage;
        public bool Heal;
        public readonly List<string> Words = new();
    }

    private sealed class Pending
    {
        public string Prefix = "";
        public readonly List<Hit> Hits = new();
        public readonly List<string> Messages = new();
        public long LastAt;
    }

    private readonly Thread _thread;
    private readonly HashSet<(nint, long)> _elements = new();
    private readonly Dictionary<nint, (int Hp, uint Ail, string Name)> _before = new();   // by Unit pointer
    private Pending? _action;

    internal BattleFeed()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleFeed" };
        _thread.Start();
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                nint package = BattleState.Package;
                if (package == 0)
                {
                    // The battle object is gone: an action still pending cannot be worded right (every unit would
                    // read as "defeated") — drop it; silence beats a wrong line.
                    _action = null;
                    BattleText.ActionInFlight = false;
                    _elements.Clear(); _before.Clear();
                    continue;
                }
                var roster = BattleState.Units(package, enemies: false).Concat(BattleState.Units(package, enemies: true))
                    .ToDictionary(u => u.UnitPtr);
                Scan(BattleState.Gui(package), roster);

                long now = Environment.TickCount64;
                if (_action != null && now - _action.LastAt > 600) Flush(roster);
                if (_action == null)                                    // the state an action starts from
                    foreach (var u in roster.Values)
                        _before[u.UnitPtr] = (u.Hp, u.Ailments, BattleState.Name(u) ?? "Unknown");
            }
            catch (Exception ex)
            {
                LogError($"[BattleFeed] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private void Scan(nint gui, Dictionary<nint, BattleState.Unit> roster)
    {
        nint list = 0, node = 0;
        if (gui == 0 || !TryReadRaw(gui + 0x28, &list, 8) || list < 0x10000 || !TryReadRaw(list, &node, 8)) return;
        var now = new HashSet<(nint, long)>();
        for (int n = 0; node >= 0x10000 && n < 64; n++)
        {
            nint el = 0, next = 0;
            long vtable = 0;
            if (!TryReadRaw(node + 0x10, &el, 8) || !TryReadRaw(node + 0x30, &next, 8)) break;
            node = next;
            if (el < 0x10000 || !TryReadRaw(el, &vtable, 8)) continue;
            if (vtable != SkillNameVtable && vtable != MessageUiVtable && vtable != DamageVtable) continue;
            now.Add((el, vtable));
            if (_elements.Contains((el, vtable))) continue;
            OnNew(el, vtable, roster);
        }
        _elements.Clear();
        _elements.UnionWith(now);
    }

    private void OnNew(nint el, long vtable, Dictionary<nint, BattleState.Unit> roster)
    {
        long now = Environment.TickCount64;
        if (vtable == SkillNameVtable)
        {
            int kind = 0, id = 0;
            if (!TryReadRaw(el + 0x28, &kind, 4) || !TryReadRaw(el + 0x2C, &id, 4)) return;
            if (_action != null) Flush(roster);
            string? skill = kind == 1 && id > 0 ? ItemText.Name(ItemText.SectionSkill, id) : null;
            if (kind != 1) Log($"[BattleFeed] banner kind {kind} id {id} — not worded yet");
            var user = roster.Values.FirstOrDefault(u => u.IsActing);
            string prefix;
            if (user.Participate != 0 && user.IsEnemy)
            {
                string who = BattleState.Name(user) ?? "The enemy";
                prefix = skill is null ? $"{who} attacks." : $"{who}: {skill}.";
            }
            else prefix = skill is null ? "" : $"{skill}.";
            _action = new Pending { Prefix = prefix, LastAt = now };
            Volatile.Write(ref BattleText.LastUser, (long)user.Participate);
            Interlocked.Increment(ref BattleText.Actions);
            BattleText.ActionInFlight = true;
            return;
        }

        _action ??= new Pending();                                  // a hit with no banner (a counter, …)
        _action.LastAt = now;
        BattleText.ActionInFlight = true;
        if (vtable == MessageUiVtable)
        {
            nint text = 0;
            if (TryReadRaw(el + 0x20, &text, 8) && text >= 0x10000 && ItemText.Decode(text, 0x100) is { Length: > 0 } s)
                _action.Messages.Add(s);
            return;
        }

        int display = 0, amount = 0;
        nint target = 0;
        if (!TryReadRaw(el + 0x20, &display, 4) || !TryReadRaw(el + 0x24, &amount, 4) || !TryReadRaw(el + 0x78, &target, 8)) return;
        if (display is NumberDamage or NumberHeal && target >= 0x10000)
        {
            var hit = _action.Hits.FirstOrDefault(h => h.Unit == target);
            if (hit == null) { hit = new Hit { Unit = target }; _action.Hits.Add(hit); }
            if (display == NumberHeal) hit.Heal = true; else hit.Damage += amount;
        }
        else if (PopupWords.TryGetValue(display, out var word))
        {
            var last = _action.Hits.LastOrDefault();
            if (last != null && !last.Words.Contains(word)) last.Words.Add(word);
        }
        else Log($"[BattleFeed] display kind {display} amount {amount} — not worded yet");
    }

    private void Flush(Dictionary<nint, BattleState.Unit> roster)
    {
        var action = _action!;
        _action = null;
        var sentences = new List<string>();
        foreach (var hit in action.Hits)
        {
            _before.TryGetValue(hit.Unit, out var was);
            bool present = roster.TryGetValue(hit.Unit, out var now);
            string name = present ? BattleState.Name(now) ?? was.Name ?? "Unknown" : was.Name ?? "Unknown";
            var words = new List<string>();
            if (hit.Heal)
            {
                int gained = present ? now.Hp - was.Hp : 0;
                if (gained <= 0) continue;
                words.Add($"{name} recovered {gained} HP");
            }
            else
            {
                words.Add($"{name} took {hit.Damage} damage");
                words.AddRange(hit.Words);
                if (present && now.IsDown && (was.Ail & BattleState.DownBit) == 0) words.Add("knocked down");
                if (!present || now.IsDead) words.Add("defeated");
            }
            sentences.Add(action.Hits.Count == 1
                ? string.Join(". ", words.Select(Capital))
                : string.Join(", ", words));
        }
        string line = string.Join(" ", new[] { action.Prefix, sentences.Count > 0 ? string.Join(". ", sentences) + "." : "" }
            .Where(s => s.Length > 0));
        if (line.Length > 0) Speech.SayFeedAsync(line);
        foreach (var m in action.Messages) Speech.SayFeedAsync(m);
        BattleText.ActionInFlight = false;
    }

    private static string Capital(string s) => s.Length > 0 ? char.ToUpperInvariant(s[0]) + s[1..] : s;
}
```

- [ ] **Step 2: `Mod.cs`** — field `private Components.Battle.BattleFeed? _battleFeed;       // rooted (poll thread)` and, after `_battleSkills`:

```csharp
        try { _battleFeed = new Components.Battle.BattleFeed(); }
        catch (Exception ex) { LogError($"[BattleFeed] start FAILED: {ex.GetType().Name}: {ex.Message}"); }
```

- [ ] **Step 3: Compile-check.** Expected: `Build succeeded.`

- [ ] **Step 4: Deploy (the game closed) + DEPLOY MATCH.** Expected: `DEPLOY MATCH <hash>`.

- [ ] **Step 5: Live check — the driving recipe.** `reach_camp.ps1 -NoDeploy -NoCamp -Slot 3`; scanner `=` → NPCs,
  `]` ×2 (Justine), Backspace; `a` (Talk) ×3 + `a` ×3 through the unlock notices; `a` (Trial, level 10), `right` ×2,
  `a`, `a`, `a` (Yes); wait 15 s; `right` ×2, `a` (tutorial). Start `database\frida\btl_record.py` in the
  background first. Then, and compare every `[Say]` with the recorder + screenshots:
  - Haru: `y`, `up` (Agi), `a`, `a` on Mocking Snowman → `Agi. Mocking Snowman took N damage. Weak. Knocked down.`
    then `Haru, 1 More. Mocking Snowman, P percent, down.` — both whole, in that order (Review Focus 3).
  - Haru: `a` (Attack) → `Mocking Snowman took N damage.` (no prefix) · an enemy's turn → `<Enemy> attacks. <Member> took N damage.` or `<Enemy>: <Skill>. …`
  - Ryuji: `y`, Zio on Mad Marsh Horse → `Zio. Mad Marsh Horse took N damage. Weak. Knocked down.`
  - Ann: `y`, Dia on someone hurt → `Dia. <Name> recovered N HP.` (N = the HP change on the panel)
  - Keep attacking one enemy until it dies → `… Defeated.` with its name (Review Focus 4).
  - Win → the result screens: no battle line after `Victory`; back in the Velvet Room Numpad 5 speaks (Review Focus 1).
  - Any `[BattleFeed] display kind …` / `banner kind …` log line: note the kind + what the screenshot shows (critical,
    miss, technical…) and add the word to `PopupWords` in a follow-up (one line each), then re-deploy.

### Task 6: Docs, and hand-off to Haru

**Files:**
- Modify: `CLAUDE.md` ("What is read": a row `battle stage 1: whose turn + target, skill list + Change Persona, what happened | BattleCommand, BattleSkills, BattleFeed, Native\BattleState | §54`)
- Modify: `database\RE_FINDINGS.md` (new `## 54. BATTLE stage 1` — the Facts table above, what each reader says, the kinds measured in Task 5)
- Modify: `database\BATTLE_PLAN.md` (§7: stage 1 done / what stayed open), `NEXT_SESSION.md`, memory `battle-prep.md`
- Delete: the TEMPORARY `[SkillCursor] spoke via` LogDebug in `PersonaSkillCursor.cs` only if the stock-full page has been heard by then

- [ ] **Step 1: Write the docs** (the text of what each reader says, copied from the live `[Say]` lines of Task 5).
- [ ] **Step 2: Ask Haru to play a Palace battle** and report what they heard — especially: are the feed lines the
  right length, is the grace window too long / short, do the names sound right ("Haru's turn" — the game has no
  codenames in its tables).

## Out of scope for stage 1 (stage 2+, BATTLE_PLAN §7)

- "weak" on the TARGET line during a skill's target step (needs a reliable "target step" signal — measure a
  `TargetSelect` object there), the gun-aim target (no CommandPanel), ailment words other than "down", "All enemies,
  2 weak", Baton Pass, All-Out, Hold Up, results, items, the on-demand keys and IJKL panels.
- Accessory-granted skills in the list (the list stays silent when they make the rows disagree; logged).
