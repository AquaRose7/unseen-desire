# BATTLE accessibility — plan and prep (prepared 2026-09-27)

Haru (2026-09-27): "the next session will be the big thing, battle accessibility, we avoided that all
this time to prepare for it, now is the time". Nothing is built. This file is the prep: what a battle
looks like and what the mod says today (a live run), what P4G Access did, the game's internals as far as
they are mapped, a DRAFT feature list and the questions for Haru. Sources: two Challenge Battles on slot 3
(Claude driving, nothing saved), the P4G project (read-only), public P5R mods / cheat tables, the exe.

## 1. What a P5R battle is — seen live (Trial level 10, slot 3; screenshots 918–929 + `screenshots\battle1\`)

| screen | what is drawn | what the mod says TODAY |
|---|---|---|
| command screen | NO cursor: every command is its own key — Space Attack, C Guard, R Item, E Persona (skills), W Gun, T Order, Q Analyze, A / D Target, S Intel, Tab Rush, F Assist; Baton Pass (pad RT) appears after a "1 More"; the current target's NAME in a banner top left; party HP / SP bottom right (Joker 171/82 …) | nothing |
| skill list (E) | the Persona's name (Cait Sith, LB / RB change Persona), rows "Agi 4 SP / Cleave 11 HP / Tarukaja 8 SP", a **WEAK!! tag on a skill the current target is KNOWN to be weak to**, the row's description at the bottom | nothing |
| target select | name banner, a WEAK!! bubble on the enemy when known; D-pad / A-D change target, LB Analyze | nothing |
| Analyze (Q) | enemy name, 3D model, the affinity row — only DISCOVERED ones marked ("Wk" Fire, "Nul" Ice), the rest blank | nothing |
| item list (R) | "Physical Ointment ×1 …", description at the bottom | nothing |
| Baton Pass | receiver's name banner, the bonus ("Damage up") | nothing |
| Guard (pad B on the command screen!) | "Guard?" Yes / No box | nothing |
| an action | skill name banner at the top ("Tarukaja"), a status line ("Inflicted with fear..."), damage numbers, WEAK / knock-down / 1 More sprites | only the teammates' barks ("Whoooaaa! Looking cool, Joker!", "Panther's off her feet!") — the dialogue reader already speaks them |
| Rush (Tab) | auto-battle until stopped (C) | barks only |
| Challenge result | score, NEW RECORD, rewards | nothing |
| tutorial pages | text | read (TutorialText); ⚠ the button glyph is missing: "press  and select Escape" (F2 2A, §48a) |

Not seen yet (Challenge Battles have none of them): a NORMAL battle's result (EXP, money, items, level up,
new skill, Persona get), All-Out Attack, Hold Up + negotiation, ambush / advantage starts, Shuffle-like
events, the navigator's Intel page, Order / tactics, Gun, a Persona switch mid-battle.

## 2. What P4G Access did (reference: `<P4G>\database\BATTLE_SYSTEM.md`, `Components\Battle\*`)

Haru's verdict there: "battle is now perfect for us". Carry over the DESIGN, not the numbers:
- **Spoken automatically:** command cursor (P4G had one), "Yosuke's turn." (party only), skill rows "Name:
  Fire skill that costs 8 SP." (+ description when the help box is open), item rows "Name, qty.", enemy
  target "name, HP %, down, ailment, affinity to the chosen skill's element (only if discovered), buffs,
  X of N" (ordinal LAST — Haru asked), ally target "name, HP a of b, SP a of b, ailment", all-target confirm
  "All enemies, 2 weak, 1 repel" (discovered only), a combat feed from HP / SP DELTAS ("X took N damage,
  defeated", "recovered", "knocked down", "<Enemy> attacks. Yosuke took 22 damage"), the game's info-window
  banners as written, the top bubble's skill names (enemy ones too), Persona change, tactics, results
  ("Gained N EXP, M yen, items"), Shuffle Time.
- **Not done on purpose:** level-up (the game voices it), battle start (the game's sound is enough).
- **On-demand keys:** O party HP / SP · Shift+O the acting member in full · ; and ' one ally at a time ·
  U every living enemy (name, HP %, down, ailment, buffs) · Q the game's own analyze panel, read.
- **Data:** the game's OWN getters (unit name, affinity, affinity-known) called through wrappers; menu
  cursors from HOOKED ROW-DRAW functions' `isSelected` argument; banner / bubble text from hooked text
  functions; results from the spoils function; HP / SP by polling deltas. Stable: renderer hooks, game
  getters, delta polling. Unstable: heap pointer chains, heap sweeps (lag on the result screen).
- **Traps that cost bugs:** spoiler leaks (affinities only when discovered; level / arcana / max HP only
  when analysed; HP as a PERCENT, not numbers; an all-target summary leaked what the cast was about to
  reveal); two readers interrupting each other made speech vanish ("nothing is getting read") → one voice
  at a time + a GRACE window: a damage line can't be cut by the next "X's turn" (Haru: "perficto"); the
  anti-spam guard only in battle, 300 ms; a stale battle pointer after the battle spoke "16024's turn" →
  gate EVERY battle reader on "in battle" at the getter; own SP cost misread as a drain; Weak / Crit /
  1 More / All-Out were SPRITES and were never read in P4G (the down bit was the proxy).
- **Wished-for, never done:** the sprite cues (Weak, Crit, 1 More, All-Out prompt), the ambush attacker.

## 3. The game's internals — what is mapped

### 3a. Found this session (the exe + a live run)
- **"In battle" = the task `battle`** (update FUN_1407C8390; one node for the whole battle, created at the
  start, destroyed at the end). This replaces the Sequencer's unusable BATTLE state (RE_FINDINGS §3d).
  Beside it: `btlPartyPanel` (FUN_140B0CBE0) and `btlPartyGauge` (FUN_140B02E20) — the HP / SP panel.
- **Script events per action:** the battle runs flowscript procedures `BTL_CHALLENGE_BTL_AISTART`,
  `…_ACTSTART`, `…_ACTEND` (task fn 0x1415831A0 = the script VM) — challenge-specific names; normal battles
  may have their own. A candidate "turn begins / action ends" signal.
- **The battle is a C++ class tree with RTTI names** (`btl::`). `database\tools\rtti_vtables.py` resolves
  a name to its vtable offline. The UI classes and vtables (slot 0 = destructor; the next slots are
  update / draw candidates, decompile to confirm):

  | class | vtable | | class | vtable |
  |---|---|---|---|---|
  | `Gui` | 0x14198B7C0 | | `TargetSelect` | 0x14198BE70 |
  | `CommandPanel` | 0x14198BA68 | | `TargetCursor` | 0x14198BE58 |
  | `CommandLayer` | 0x14198BA28 | | `SkillName` (the action banner?) | 0x14198BD28 |
  | `MessageUI` | 0x14198BD88 | | `BalloonMessage` | 0x14198BD58 |
  | `CharaGauge` / `CharaGaugeManager` | 0x14198B9E8 / 0x14198B9C8 | | `guiHPGauge` | 0x14198BBF8 |
  | `guiOrder` | 0x14198BC68 | | `guiGeneralAttack` (All-Out) | 0x14198BB88 |
  | `guiTalk` (Hold Up) | 0x14198BE28 | | `guiRush` | 0x14198BCF8 |
  | `guiGunSelect` | 0x14198BBC8 | | `guiCooperate` | 0x14198BA88 |
  | `guiWarning` | 0x14198BEA0 | | `guiSystem` | 0x14198BDE8 |
  | `guiChallenge` | 0x14198B938 | | `guiPreemptiveAttack` | 0x14198BC98 |
  | `Damage` | 0x14198BB58 | | `JyokyoHelp@GUI` | 0x14198BC58 |
  | `InfoSupport` (navigator) | 0x14198C630 | | `BattleMouseWork` / `BattleTalkMouseWork` | 0x14198BED0 / 0x14198BF00 |
  | `Unit` | 0x141987A78 | | `Order` / `Phase` / `Skill` / `Action` | 0x141987358 / …438 / …A48 / 0x141973338 |

  The GUI code sits in 0x140A48000–0x140B02000 (no developer labels there — listing in
  `C:\p5r_re\scripts\btl_ranges_raw.out`); phases: `Beginning`, `Fight`, `Victory`, `Annihilation`,
  `HoldUpTransition`, `PinchTransition`, `AllyEscape`, `AdvantageousEscape`, `Reinforcement`, … (`@phase`).
- **Text:** enemy names are NOT copied for the banner — only NAME.TBL's loaded table holds "Mocking
  Snowman", so the target's identity must come from the unit → id → NAME.TBL. The status banner text
  ("Inflicted with fear...") lives in a loaded MESSAGE file, entries named `jyokyohelp_SET_BAD_KYOUH…`
  (`BATTLE\MESSAGE\DATJYOKYOHELP.BMD`) — but it does NOT pass the dialogue hook's SetText (no `[Dialogue]`
  line): the battle draws it by another path (find the reader of that BMD). Teammate barks DO pass SetText.

### 3b. From public sources (research 2026-09-27) — ⚠ verify each live before building on it
**The local exe is Steam 1.04:** the cheat table's 1.04 statics and CBT's signatures resolve to the same
addresses here (`ENEMY_ANALYSIS_DATA_PTR` → 0x14285B540 = the table's "Enemy Data"; `set_titleBGMFunc` =
our TITLE_DRAW 0x14138E3C0).
- **Party `datUnit` array** (FearlessRevolution P5R 1.04 table, t=21800): unit 1 Joker at 0x142851D30, stride
  0x2A0 (Skull, Mona, Panther, Fox, Queen, Noir, Oracle, Crow, Violet). HP u32 +0xC, SP u32 +0x10, ailments
  bits +0x14 (dead = bit 19, CBT), level +0x18, EXP +0x1C, buff flags +0x24 / direction +0x2C / durations
  ~+0x36, 12 Persona slots of 0x30 from +0x44 (id +2, level +4, skills u16[8] +0xC), equipment +0x284..,
  bullets +0x294. Line-up u16 at 0x142853770 / 6E / 6C / 6A. (CBT's `get_btlunit_from_player_id` sig
  `0F B7 C1 48 8D 0D ?? ?? ?? ?? 48 69 C0 A0 02 00 00 48 01 C8` → base 0x142851A90 + id×0x2A0.)
- **Battle package** (`Package_combat`, DeathChaos25/p5r.enhance.cbt.reloaded, GPL-3.0): 19 lists of 0x20
  from +0x08 — order +0x68, allyUnits +0x108, enemyUnits +0x128, allUnits +0x148; entry->next +0x0,
  participant = entry+0x28, participant+0x30 → Unit, Unit+0x10 → datUnit (unitType 1 player / 2 enemy /
  3 persona; enemy unitID = UNIT.TBL id). encounterID +0x278, field major / minor +0x280 / +0x282,
  advantage +0x28C (BGME reads the same).
- **Functions** (sig → local address): unit_turn_start `4C 8B DC 4D 89 43 ?? 49 89 53 ?? 55 41 55` →
  0x140746FE0 (a1+0x30 → +0x10 datUnit = who acts); Rearrange Battle Order (takes the package) →
  0x14091B6A0; areBattleUnitsDead → 0x1408E6E30; PlayerEscape → 0x140936F00; BGME's encounter BGM hook
  `8B 83 ?? ?? ?? ?? 3D 81 02 00 00` → 0x14090CD3B (rbx = the package); BGME "Set Post-Damage HP"
  `89 5F ?? 41 F7 85 ?? ?? ?? ?? 00 80 00 00` → 0x140D71036 (`mov [rdi+0xC],ebx` — the HP write after damage).
  Encounter table pointer 0x1428DF290 (already used by ChallengeBattle); UNIT.TBL segment 0 → 0x1423537E0.
- **What the player has DISCOVERED (spoiler gate):** the save-block bitfield at 0x14285B540 — enemy id N
  owns 11 bits from bit N×11, lowest bit first: Phys, Gun, Fire, Ice, Elec, Wind, Psy, Nuke, Bless, Curse,
  Almighty (cheat table + CBT's `UNIT_CLEAR_ANALYSIS` agree). UNIT.TBL flag bits 2 / 14 = the analysis
  screen hides the stats; boss names on the panel are artwork (`BATTLE\ANALYZE\BOSS_NAME_<id>.DDS`).
- **Tables** (tge-was-taken/010-Editor-Templates `p5r_tbl.bt` — P5R, not `p5_tbl.bt`): `BATTLE\TABLE.PAC` =
  AICALC, ELSAI, ENCOUNT, EXIST, ITEM, NAME, PERSONA, PLAYER, SKILL, TALKINFO, UNIT, VISUAL. UNIT seg 0 enemy
  stats 0x44 each (flags, arcana, level, HP, SP, stats, skills[8], EXP, money, drops); seg 1 enemy
  affinities / seg 2 Persona affinities: 20 × {flags byte, multiplier} (11 elements + 9 ailments; flag bits
  Block, Repel, Drain, Weak, Resist… — bit order to verify on a known enemy); SKILL seg 0 element per skill
  (0–10 elements, 11–19 ailments, 20 heal, 21 support, 255 passive), seg 1 cost type / amount, targets,
  single / multi, hits, power; ENCOUNT = flags (No Escape, No Hold Up…), 5 unit ids.
- **p5rpc.lib builtins:** GET_HP 55 / GET_MAXHP 56 / GET_SP 58 / GET_MAXSP 59 / GET_PARTY 67,
  FLD_GET_ENCOUNTID 4124, BTL_GET_CURRENT_CHARAID 8622, BTL_TALK_GET_SELECTNO 8565 (negotiation). AI_*
  (AI_CHK_ANALYZE, AI_GET_AFFINITY…) probably work only inside an AI script — untested.
- Negotiation is scripts (`BATTLE\TALK\*.BF`, BTL_TALK_* / AI_SET_TALKMESS_*): its text may already reach
  the dialogue reader — test on a Hold Up.

### 3c. VERIFIED LIVE (2026-09-27, session 2: Trial level 10 on slot 3, Claude driving, nothing saved)
Every line below was read from memory AND checked against the screen (screenshots 939–965). Tools:
`frida\btl_map.py` (maps the object graph from the `battle` task by RTTI vtable; `--from=ADDR`),
`btl_units.py` (roster), `btl_target.py` (current target), `btl_watch.py` (catches banner / damage
elements with dumps), `btl_peek.py` (one object's qwords with class names); `btl_vtables.json` = the cache
of all 812 RTTI vtables (one numpy pass over the exe, <1 s).
- **The `battle` task's work IS the `btl::Package`** (vtable 0x1419872A8 at +0). A reader can check that
  vtable on every poll — the stale-pointer guard P4G needed. Package +0x60 → the phase object
  (`Fight@phase`), +0x80 `Order`, +0xA0 `Formation`, **+0x330 → `btl::Gui`**, +0x438 `JyokyoHelp@GUI`.
  +0x278 encounter id (940), +0x280 field (200, 10), +0x28C advantage (0).
- **Unit lists** (package + 0x110 allies / + 0x130 enemies / + 0x150 all: head pointer; entry +0x0 next,
  +0x28 → `Participate`; Participate +0x30 → `Unit`; Unit +0x10 → datUnit): datUnit **+0x8 u32 id**
  (party 1 Joker, 2 Skull, 3 Mona, 4 Panther; enemy = UNIT id → NAME.TBL section 3), **+0xC HP, +0x10 SP,
  +0x14 ailment bits** (Mocking Snowman 0 → 4 after a Zio "TECHNICAL!" — shock, to confirm). Party datUnits
  are the static array 0x142851D30 + slot × 0x2A0 (HP / SP matched the panel for all four).
  ⚠ **A defeated enemy LEAVES the enemy list** (the Pyromaniac vanished after Garu) — the feed must keep
  its own roster and say "defeated" for a unit that disappears.
- **Whose turn: Gui + 0x10 = the `CommandPanel`** (null when no party member is choosing), CommandPanel
  + 0x28 → the acting `Participate` (Joker, then Mona, then — after Mona's weakness hit — Mona AGAIN: the
  "1 More" is the same actor coming back; then Skull, Panther). + 0x58 → `AuthenticCommand`.
- **The current target = AuthenticCommand + 0x7D8, a list {+0x7E0 head, +0x7E8 tail, +0x7F0 count}**;
  node + 0x28 → the target's Participate. Stepped Mocking Snowman → Leafy Old Man → Mad Marsh Horse →
  Crypt-dwelling Pyromaniac, each matching the drawn banner; the same list holds the skill's target after
  choosing a skill. ⚠ The node is rebuilt every frame (new address each read): take a value only when two
  polls agree. P5R has NO separate target step for Attack: the target is chosen ON the command screen
  (A / D) and Attack fires at once.
- **The skill list = the battle task's MouseWork slot 0x40** (the PC-port list element: +0x20 rows, +0x5C
  cursor — `VelvetData.MouseList`): Cait Sith 3 rows cursor 1 → 2 (Cleave → Tarukaja), Zorro 4 rows,
  Captain Kidd 4 rows. Row identity (skill ids) still to read: the acting Persona (`Persona@btl` at
  Participate + 0xA0) or FUN_140983C00(persona, u16 out[], 0), which the target-select draw uses.
- **Action banners and hits are ELEMENTS in the Gui's list: Gui + 0x28 → list → +0x0 first node; node
  + 0x30 next, + 0x10 → element; element + 0x08 = kind (2 = the top banner slot, 1 = a damage number).**
  - `SkillName` (ctor FUN_140A46AB0(gui, kind, id, …), 20 callers): **+0x28 kind, +0x2C skill id** (40 =
    Zio, seen live). A new banner deletes the old one (kind 2).
  - `MessageUI` (ctor FUN_140A46DA0(gui, text, duration), 8 callers): **+0x20 → its own COPY of the text**
    (char*) — the status / system lines the battle shows in the banner slot; plain string, no hook needed.
  - `Damage` (one per hit): **+0x24 amount, +0x78 → the TARGET's Unit, +0x98 → the ATTACKER's Unit**
    (Zio: 42 on Mocking Snowman from Skull — HP 115 → 73). Flags (weak / critical / miss / resist /
    technical) are among the bytes +0x10C..+0x135 — compare a WEAK hit with a plain one next.
  These give per-hit amounts AND the attacker (enemy attacks included) — better than P4G's HP deltas.
- **Discovered affinities: confirmed from the game's own code** — the target-select draw FUN_140AF05C0
  tests bit (enemyId × 11 + element) of 0x14285B540 before marking a skill WEAK (element = byte
  0x14234AB90 + skill × 8, SKILL.TBL). Haru's save knows all 11 for the four Trial enemies, and the
  Analyze panel agrees: a KNOWN neutral is drawn blank, an unknown one "?". The gate still needs one
  enemy with a "?" (a Palace battle).
- **Keys:** the player's live bindings (input manager + 0x1A0) — battle actions Space, C, E, R, Q, T, F,
  W, A / D (+ arrows), S, Tab, B, Z, G; **I / K / J / L are bound only to Turn Camera (actions 28–31) and
  one J / L field action (45)**, and pressing all four on the battle command screen changed nothing
  (target, screen). Unbound anywhere: O, U, Y, P, `;`, `'`.
- **A Palace battle (Haru's save, 2 Gallows-Flowers, Claude driving from Haru's first command screen;
  recorder `frida\btl_record.py` → `screenshots\battle2\record.txt` + JPEGs):**
  - ⚠ **The mod's field CAMERA announcer talks all through a battle** ("Camera south. Camera south west.
    …", 14 lines in 16 s while the victory camera circles Joker, more during the fight). First job of the
    build: every field announcer / key (and the compass hold's builtin calls) quiet while `battle` exists.
  - The Palace target banner draws the enemy LEVEL ("Lv 3 Gallows-Flower"); the ally target banner the
    FULL name ("Morgana", not "Mona"). The Palace Analyze panel: personality type (Upbeat), arcana, name,
    level, max HP / SP, affinities (Wk / Str), item drop.
  - Greyed skill row = not enough SP (Tarunda 8 SP with 7). SkillName ids: Attack 0, Agi 10, Zio 40, Dia 300.
  - Dead = ailment bit 0x00080000; a unit with HP 0 + that bit, then it leaves the list. A weakness KILL
    still gives the 1 More (Panther came back).
  - Damage elements, first reading of the fields (+0x20 display type, +0x24 amount, +0x28 / +0x2C):
    Zio neutral (Challenge) 0 / 42 / 2 / 0 · Agi WEAK kill 0 / 211 / 3 / 1 · Dia HEAL 7 / 57 / 2 · Zio on
    the flower 0 / 54 / 2. A second, amount-0 element comes with some hits (+0x20 = 2 with the weak Agi,
    5 with the Zio; +0x28 = 5) — the popup text (WEAK / …?), to confirm with screenshots. A heal's amount
    is the number drawn (57) while HP only rose to the max (+17): "recovered" should use the HP change.
  - **Victory = phase `Victory@phase`, then task `btlResult task` (fn 0x140B0FDE0): work +0x00 EXP (9),
    +0x08 money (290), +0x10 item id (0x306D Silk Yarn → ItemText), +0x18 count (1)**; one page, A = Next,
    then `after_battle` (script) and the team's line ("Man, that was easy!" — already read). No level up
    this time. EXP landed at datUnit +0x4C (members) / +0x1C (Joker).
  - The enemies never acted (advantage start: "The first move is ours!"), so no enemy-turn sample yet.
- **Battle 2 — an AMBUSH by three Beguiling Girls (Pixie), Claude driving from the start:**
  - Enemy turns: each plain enemy attack makes a SkillName element with skill 0 "Attack" and a Damage
    element naming attacker + victim (2 to Panther 154 → 152, 2 to Joker, 3 to Mona). **The acting unit
    has a flag in its datUnit + 0x28: 0x00800000 while an enemy acts, 0x01000000 while a party member
    acts** — whose turn for enemies too. part + 0x23C = 1 until the unit has acted this round.
  - **Knocked down = ailment bit 0x00100000** (bit 20); dead = 0x00080000 (bit 19). Gun on a Gun-weak
    Pixie: 13 / 14 / 14 damage, each DOWN, each a 1 More that stays in GUN AIM (ammo 5 → 3).
  - The weak popup: the zero-amount companion Damage element has **+0x20 = 2 on a WEAK hit** (Agi, Gun),
    5 on the flower's Zio (to confirm: resist?). The number's own element: +0x20 0 damage / 7 heal.
  - **Gun aim has no CommandPanel (Gui + 0x10 = 0)** — its target needs its own reader (guiGunSelect).
  - **The drawn enemy NAME differs by state:** "Beguiling Girl" (NAME.TBL section 3 by unit id) before,
    "Lv 2 Pixie" on the gun-aim banner and the Analyze panel. The reader must copy the game's rule
    (FUN_1408E7810(participate) true → the id at datUnit + 0x20, seen in the target-select draw).
  - **Hold Up**: phase `HoldUpTransition`, then task `enemytalk` (fn 0x140B40170): the target banner with
    the personality type, three button choices (Y All-Out Attack, B Break Formation, A Talk — no list),
    the Shadow's line through SetText (already spoken, but WITHOUT the name "Pixie" the bubble draws).
  - **Negotiation** (script `BTL_TALK_0000`): every line and every answer list is already read by
    `DialogueReader` / `SelectionCursor` ("Lend me your power." / "Show me the money." / "I want an
    item."; the cursor can start on the 2nd answer and the mod follows it). Only the speaker name is missing.
  - **Persona stock full** → task `BTL_PERSONA_STOCK_FULL` (fn 0x140B53170; + `BTL_PDS_LOAD`,
    `shdPersonaDispCtlDraw` = the 3D model only, `shdPersonaStatusDraw`, `MSG_PNL_PROC`): work + 0x02
    state (**10 list, 13 details page**), **+ 0x08 cursor** (wraps; 7 rows; MouseWork slot 0x20 agrees),
    **+ 0x0C u16 row map [-1, 0, 1, 2, 3, 4, 5]: -1 = the NEW Persona, record at work + 0x3CC** (stock
    layout: id +2, level +4, skills +0xC), else Joker's stock slot (datUnit 0x142851D30 + 0x44 + k × 0x30).
    Drawn: "GET!!", rows "Lovers, LV 2, Pixie", the equipped one (Cait Sith) in cyan; X / N Persona Stats
    = the status page (name, arcana, level, next level EXP, affinities, "+15% EXP" box, skills, next
    skill, stats; LB / RB change Persona) — `PersonaSkillCursor` fired on it by itself ("Zio, 1 of 2…").
    A = Delete → the red box "Do you wish to release Pixie?" (message `system_camp_card_drop`): the mod
    says "Do you wish to release ? No" — **the name is message variable F2 44 → ctx + 0x1D8 (= "Pixie")**;
    `MessagePanel` must pass the context. Nothing on the list itself is spoken today.
  - Victory after a negotiation: btlResult work + 0x00 EXP 2, + 0x08 money 0, no item ("None" drawn).
  - The camera announcer spoke through all of it (fight, Hold Up, results).
- Not seen yet (need a Palace battle): a WEAK / critical / miss hit's Damage flags, the down state,
  All-Out Attack, Hold Up + negotiation, results (EXP, money, items, level up), an ambush, an enemy with
  an undiscovered affinity, an enemy's own turn (no CommandPanel then — the feed names the attacker from
  the Damage / SkillName elements instead).

## 4. DRAFT feature list for P5R (for Haru to cut, reorder and word)

Automatic:
1. **Battle start:** "Battle." + the enemies by name (+ "Ambush!" / "Advantage" from package +0x28C).
2. **Whose turn:** "Joker's turn." at each party turn (unit_turn_start or the ACTSTART event).
3. **Target:** as it changes — name, HP %, down / ailment, the game's own WEAK mark for the chosen skill
   (only what the game shows), "N of M" last. Allies (heal / Baton Pass): name, HP, SP, + the pass bonus.
4. **Skill list:** the Persona's name on opening; rows "Agi, fire, 4 SP, weak" + the description; LB / RB
   Persona change.
5. **Item list:** "Physical Ointment, 1. Barrier that reflects physical attacks…".
6. **What happened:** each action's banner (skill name, status line from DATJYOKYOHELP), damage / healing
   from HP deltas, "weak", "critical", "missed", "knocked down", "1 More", "defeated" — the sprite cues P4G
   never read; enemy actions named. Barks: already read.
7. **Prompts:** Guard? / Escape? Yes-No, the All-Out Attack prompt, Hold Up and the negotiation.
8. **End:** results (EXP, money, items, level up, new skills), Persona got, Challenge score.
On demand (keys to pick — O / U were P4G's; the field's O is wall sounds, free in battle):
9. Party HP / SP / status · the enemies (name, HP %, down, ailment) · the current target in full · the
   Analyze panel read (discovered affinities only) · the command keys (Haru's own bindings,
   `KeyBindings`) · the turn order if the game keeps one (package order list +0x68).

## 5. Haru's answers (2026-09-27) — the brief for the build

1. **Order:** as suggested — whose turn (2), the target (3), the skill list (4), what happened (6) first;
   then prompts (7), the end (8), the item list (5), the on-demand keys (9).
2. **After an action: BOTH** — the damage, then the status ("Mocking Snowman took 52 damage. Weak.
   Knocked down."). (Party HP / SP are drawn as numbers; enemy HP is a bar — HP percent for enemies, as
   P4G, unless Haru asks otherwise.)
3. **The command keys: only WHEN ASKED** (a key). Later, when a real game starts, the FIRST battle will say
   them by itself — "for now don't put it".
4. **Battle keys: yes**, and the field keys go quiet in battle. **Bring back P4G's IJKL cursor** for big
   panels: I / K move between rows, J / L step through a row's values (P4G help: "too dense to read in one
   breath … explore any panel at your own pace"). First in battle, later everywhere. The panels wanted in
   FULL:
   - the ENEMY panel (Analyze): name, arcana, level and the other details, the elements (discovered only),
     and the skills — which appear LATE, as in P4G (only once the game reveals them);
   - the PERSONA panel (the player's Persona): name, arcana, level, stats, elements, skills.
   ⚠ Check first: P5R has keyboard actions "Turn Camera (Up / Down / Left / Right)" (Key Configuration
   actions 28–31) — read Haru's live bindings (`KeyBindings`) for I / J / K / L before taking them.
5. **Words only** — "the game already is rich with sounds".
6. **The spoiler rule: yes — and EVERYWHERE, not only in battles** (only what the game itself shows).

## 6. First steps (next session)
1. Build order = §5.1; the IJKL panels come with the Analyze / Persona work.
2. Verify the statics live with a read-only peek (party datUnit HP / SP vs the screen; the discovered-
   affinity bits for Mocking Snowman: Fire weak, Ice null — both seen on the Analyze panel).
3. Decompile the `battle` task's update (FUN_1407C8390) to reach the package from the task (no hardcoded
   heap chain), and unit_turn_start (0x140746FE0) for "whose turn".
4. Decompile the draw slots of `TargetSelect`, `SkillName`, `MessageUI`, `CommandLayer` (vtables above) —
   the "Reading a menu" recipe: the draw function names the cursor and the row data.
5. Test bed: Challenge Battles from the twins (Velvet Room, slot 3) — repeatable, no save; a normal battle
   for results / All-Out / Hold Up needs a Palace (slot 3 = Kamoshida's, Castle Gate spawn nearby).

## 7. THE SPEC — the approved design (Haru, 2026-09-27: part 1 "everything is right", part 2 approved)

Built in Haru's order (§5.1), one deploy per stage, each stage verified before the next:
**Stage 1** whose turn · the target · the skill list · what happened. **Stage 2** prompts (Guard? /
Escape?, gun aim, All-Out, the Hold Up screen, the negotiation's speaker name). **Stage 3** the end
(victory screens, level up, new skill, Persona got — the stock-full screen is already done, RE_FINDINGS
§53). **Stage 4** the item list, the on-demand keys and the IJKL panels (enemy panel, Persona panel).

### 7a. Architecture (part 1)
- **`Native\BattleState`** — the ONE shared snapshot. `InBattle` exists (task `battle` + the Package
  vtable, checked on every read). Grows a `Snapshot()` for the readers: Package → the unit lists (+ 0x110
  allies / + 0x130 enemies; entry + 0x28 Participate → + 0x30 Unit → + 0x10 datUnit: + 8 id, + 0xC HP,
  + 0x10 SP, + 0x14 ailments: 0x00100000 down, 0x00080000 dead), the Gui (+ 0x330; class-checked), the
  actor (Gui + 0x10 CommandPanel → + 0x28; enemies: datUnit + 0x28 bit 0x00800000), the target list
  (CommandPanel + 0x58 → + 0x7D8, two polls agree). Read-only polls; no hooks.
- **Readers in `Components\Battle\`, one job each, none calling another** (they share BattleState only):
  `BattleTurn` (whose turn), `BattleTarget`, `BattleSkills` (MouseWork slot 0x40 of the `battle` node),
  `BattleFeed` (the Gui element list + 0x28: SkillName + 0x2C skill id, MessageUI + 0x20 text, Damage
  + 0x24 amount / + 0x78 target / + 0x98 attacker / companion popup + 0x20 kind; HP changes for heals;
  its own roster so a unit that LEAVES the list is "defeated"). Stages 2–4 add `BattlePrompts`,
  `BattleResults` (btlResult work + 0 EXP, + 8 money, + 0x10 item, + 0x18 count), `BattleItems`,
  `BattleKeys`, `BattlePanels`.
- **Speech:** what happened is QUEUED (`SayEventAsync`) and never cut by the next turn line: a turn line
  that comes within the grace window of a feed line queues too (P4G: 400 ms + 55 ms per character,
  clamped 1.2–3.5 s — "perficto"). Cursor moves and key presses interrupt. `Speech.InBattle` is wired to
  `BattleState.InBattle`, so the 300 ms same-line guard works in battle only.
- **The field goes quiet in battle:** the camera announcer and hold (done, §53c), and the same gate for
  wall tones, the beacon, the street / area labels, the check prompt and every field key.
- **Words only** — no new sounds. **Spoilers:** "weak" only where the game draws WEAK (the discovered
  bit, 0x14285B540 + id × 11 + element, is the game's own check); the enemy NAME exactly as the game draws
  it (its rule decompiled before it ships — "Beguiling Girl" vs "Pixie"); enemy HP as a PERCENT (a bar
  is drawn), party HP / SP as numbers.

### 7b. The wording (part 2)
- Whose turn: "Joker's turn. Mocking Snowman, 80 percent." — the current target in the same line (Attack
  fires at it). A 1 More (the same actor again): "Mona, 1 More. Mocking Snowman, down, 60 percent."
- Target (A / D, the target step of a skill or item): "Leafy Old Man, 75 percent, down, shocked, weak,
  2 of 3." — down / the ailment / weak only when true; the position LAST. Ally: "Skull, HP 150 of 177,
  SP 62 of 66, 2 of 4." (the drawn name: "Morgana").
- Skill list: opening "Cait Sith. Cleave, 11 HP, 2 of 3. Light Phys damage to one foe."; moving "Agi,
  4 SP, weak, 1 of 3. Light Fire damage to one foe." — "weak" when the game draws WEAK!!, "not enough SP"
  on a greyed row; no element word (the description says it); "dmg" spoken "damage".
- What happened: "Garu. Crypt-dwelling Pyromaniac took 60 damage. Weak. Knocked down. Defeated." ·
  several targets in one line ("Garula. Mocking Snowman took 50 damage, weak, knocked down. Leafy Old
  Man took 30 damage.") · enemies "Mocking Snowman: Bufu. Joker took 30 damage." / "Pixie attacks. Joker
  took 2 damage." · heals "Dia. Mona recovered 17 HP." (the HP change, not the drawn number) · "Missed.",
  "Resisted, 10 damage.", "Null.", "Repelled, Joker took 20 damage.", "Drained." · the game's own status
  lines as written · the barks stay.

### 7c. To MEASURE while building (each settled by a probe that logs its own answer, then removed)
- The Damage flags for critical / miss / resist / null / repel / drain / technical (recorder
  `frida\btl_record.py` + screenshots; +0x20 of the popup element = 2 on WEAK seen twice).
- The drawn enemy name rule (FUN_1408E7810 + datUnit + 0x20) and the enemy max HP for the percent
  (UNIT.TBL segment 0 by id — verify against the Palace Analyze panel: Gallows-Flower 163, Pixie 174).
- The skill list's row ids (the acting Persona: Participate + 0xA0 → `Persona@btl`, or FUN_140983C00).
- The gun aim's target (no CommandPanel there: `guiGunSelect`).
- Enemy turn order / who acts when no CommandPanel exists (datUnit + 0x28 flag, verified once).

### 7d. Testing
Claude alone: Trial Challenge Battles from the twins on slot 3 (repeatable, nothing saved) — every
`[Say]` line against a screenshot, `say_latency.py` for lag. With Haru: a Palace battle Haru starts and
hands over at the first command screen (ambush / advantage / Hold Up / negotiation / victory), the
recorder running; then Haru plays a real fight and reports what they HEARD.

### 7e. Status (2026-09-27, evening)
**Stage 1 is BUILT and verified live by Claude** (three Trial battles, slot 3, nothing saved; RE_FINDINGS §54; plan
`database\BATTLE_STAGE1_PLAN.md`). Changes from §7b, each a ledgered ruling: party members by CODENAME (Haru:
"like the game — Joker, Mona"); "N of M" in SCREEN order (the cursor's own order, btl::Unit + 0xB0); ailment words
and "weak" on the target step moved to stage 2; critical / miss / null / repel / drain wait for their popup kinds to
be seen. Next: Haru plays a Palace battle and reports what they HEARD; then stage 2 (prompts: Guard / Escape / the
Order menu, gun aim, All-Out, the Hold Up screen, Baton Pass, the negotiation's speaker name).
**Stage 2, part 1 (2026-09-27 night) — built, compile-checked, not yet deployed (RE_FINDINGS §55):** the target said on
entering a skill's / item's target step (Haru: "auto read the target in skills"); the banner the moment it shows, the
result when it lands (Haru: "the skill the first time it is used, then the damage when it appears"); the Hold Up
buttons with the player's keys; the negotiation's speaker from the script's name override; the result page. Next: the
deploy + Haru's test; Baton Pass / popup kinds 3, 4, 6 are logged when first seen; then All-Out, buffs, ailments, the
Order / Tactics menu, the item list, the level-up pages.
