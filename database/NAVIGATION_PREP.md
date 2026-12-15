# Navigation prep — Palaces (dungeons) and the overworld (2026-09-28)

Haru, 2026-09-28: "the next session won't be for battles, we'll return to the navigation in dungeons, and overworld …
I'll get links to check and we'll start after seeing them, so please prepare." This is that preparation. It was all done
OFFLINE (disk data, the disk exe, the mod's own pathfinder in a scratch harness): nothing was deployed and the game was
not launched (Haru was up and using it). RE details: `RE_FINDINGS.md` §57. Tools: §6 below.

## 0. Where navigation stands

- **Overworld: built, heard, parked** — Haru, 2026-09-23: "this is really beautiful, I'm navigating so clearly".
  Scanner (`-` `=` `[` `]` `\`), beacon on `P`, Third Eye guidance, auto-walk, wall / door sounds, camera hold, area /
  street / room labels, check prompts, live NPCs (`CLAUDE.md` → World navigation; RE §19–§41).
- **Palaces: half there.** What works in a Palace today: the area name ("Kamoshida's Palace, Central Tower"), the
  scanner's lists (from the field's FBN / HTB), the check prompt (actions like "Hide", "Open Door" are named). What
  does NOT: there is **no walk map** for any Metaverse field, so no routes, no beacon path, no wall sounds, no auto-walk,
  no street / zone labels (`[WalkMap] no collision file for field 151_7`). Some scanner names are wrong (§2).
- **Mementos:** nothing yet; its floors are generated per visit (§1, last point).

## 1. FOUND — how a Palace field is built (the missing "151_x → model" mapping)

The collision research (`COLLISION_RESEARCH.md` §4) had the room models' collision but not how the game assembles them.
- The game's resource-path builder (FUN_14155A630; the case at 0x14155A825) loads **`field/map/d%03d_%03d.MAP`
  instead of `model/field_tex/f%03d_%03d_%d.GFS` when the field's major is 100–199.** 188 such files ship
  (`BASE\FIELD\MAP\D150_002.MAP` … `D195_021.MAP`, 28–320 bytes).
- **A `.MAP` = a list of ROOM models on a grid.** u32 count (big-endian in the older files, little-endian in the
  Royal-era ones), 12 more header bytes — **byte 5 = tile size (1: 6400 × 6400 rooms, grid step 800 world units; 0:
  3200 rooms, step 400 — 45 files, mostly Mementos)** — then per room: u16 model major, u16 model minor, u8 grid x, u8 grid
  y, u8 quarter turns (counter-clockwise from above), …, +11 room index. Grid (60, 60) = world (0, 0); x → X, y → Z.
  `D151_001` (Castle Gate) = one room `F051_010` at (60, 60) — exactly what the research had guessed from Haru's
  positions. `D151_005` = four rooms `F051_050`–`053` meeting edge to edge.
- **Checked against the game's own positions:** assembling every Palace field and testing every FBN entrance / trigger
  centre for a floor under it: **5,721 of 5,967 (95.9 %) stand on floor.** The rest are triggers on ramps / walls /
  bridges (D162_011 climbs to 7,500 units on sloped floors; D159_035 misses along one room border).
- **Nine room models' shipped collision lies on its side** (`F057_001 / 051 / 053 / 081 / 082 / 120 / 121 / 122 / 150`,
  all one Palace): authored Z-up with the −90° X turn on an ancestor node that `gfs_collision.py` does not read. Turned,
  each goes from ~0 to all of its field's positions on floor (`room_orient.py`). Where the parent is the collision
  root's direct parent it is findable (F057_150 / 051 / 081 under "ALL"; also the overworld's `F005_001` — Kichijoji by
  its node names (drug store, jazz club) — under `f005_001_0`: one of the two old survey exceptions, so the overworld
  has the same small bug there).
- **The mod's own pathfinder on the assembled maps** (offline harness, `WalkMap*.cs` unchanged): all **147 Palace fields
  load** (the slowest builds seen: 162_7, 601 × 646 cells, 189 ms); **1,340 of 1,421 entrances stand on open ground**; routes from each
  field's first entrance reach 665 of 1,278 others; **444 walkable ISLANDS in 147 fields** — typically one big area plus
  a few ledges / rooms joined by ACTIONS (jump, climb, vents, grapple, elevators, doors), see §3.
- **Staged, not shipped:** `build_dungeon_navmesh.py <dir>` writes `F151_001.tri` … (the name `WalkMap.For` already asks
  for) — 147 files, 8.7 MB. Putting them in `p5r.accessibility\navmesh` turns walls, routes, beacon and auto-walk ON in
  every Palace: a behaviour change → Haru's go-ahead first.
- **Mementos** (D190–D195, small tiles): the `.MAP`s exist, but Mementos floors are generated per visit (`FLDATDNG*`
  tables: PACK, LAYOUTCOMB, PARTSSEL, PLACENO…) — the layout must come from the live game. Not started.

## 2. Palace SPOTS — what the hit data says (all 151 Palace div files)

Each FBN trigger pairs with an HTB hit: +0x19 prompt, +0x1A text id, +0x1E sub-type. Counts over every Palace:

| prompt / sub-type | spots | what they are (names) |
|---|---|---|
| 2 / 0 | 771 | named checks — Vault Wall ×68, Stairway ×63, Airlock ×58, Distorted Painting ×33, Button ×27, Small Duct ×22 … (`FLDDNGCHECKNAME`) |
| 2 / 9 | 305 | **ACTIONS — the id is an `FLDACTIONNAME` id, not a check name:** Emerge ×107, Crawl ×88, Pull Lever ×29, Call Elevator ×19, Open Door ×16, Consult ×15, Jump Down ×6, Jump into / out of Painting ×5, Climb ×4, Kick Down, Pull Jaw, Slide Down, Grappling Hook … |
| 2 / 10 | 59 | special: Treasure Location ×9, Hydraulic Press, Rank Authentication Door, the Velvet Room door, the twins |
| 2 / 11 | 93 | exits to other areas (place-name table): Entrance Hall, Central Hall, Front Deck … |
| 2 / 6, 2 / 8 | 7, 35 | Present Box; Button / Distorted Painting / Pamphlet |
| 0 / 14 | 1,672 | **nameless**, byte +0x1C 2..14 varies — most likely COVER spots (to confirm live) |
| 0 / 0, 1 / 0 | 722, 99 | nameless (event / story triggers?) |
| 3 / 0 | 4 | Elevator, Lift Switch |

- **Bug found:** the scanner names sub-type-9 spots from the dungeon CHECK table — the "Fare Adjustment Machine" in
  Kamoshida's Central Tower is really a **Pull Lever**. Fix: ship `FLDACTIONNAME.FTD` (70 names) in `gamedata` and read
  sub-type 9 through it. The live CHECK PROMPT already gets actions right (kind 4: "Hide" ×71, "Open Door" in the logs).
- **Unknown live:** check-prompt **kind 12, id 0** (27 times in Kamoshida's Palace, spoken as "Check") — its verb comes
  from somewhere else; and what sub-type 14 really is.
- In the Metaverse the scanner has no Places (by design: `IsPlace` is off there), so e.g. field 151_14 lists "18 spots
  → 0 places". Palace categories need their own sorting (§4).

## 3. The design question: islands joined by actions

A Palace is not one walkable floor: the pathfinder sees one big area and a few islands per field, and the game joins them
with ACTION spots (sub-type 9: Jump, Climb, Crawl → Emerge through vents, Grappling Hook, elevators, doors that open, the
Third Eye's paths). A route to a target on another island has to go "walk to the vent — Crawl — walk on". Ideas to discuss:
- action spots as graph EDGES between islands (their positions are known; the pair Crawl ↔ Emerge is a vent's two ends);
- the route guide saying the action at each such edge ("Jump here", "Crawl");
- what must stay the player's own play (stealth, jumping at the right moment).

## 4. Shadows and Palace awareness (Haru: "there you need better awareness")

- Shadow placement per field: `FIELD\ENEMY\F15x_yyy.FEL` (115 files, an FTD0 container of "FEL0"). Live positions: not
  hunted yet; the builtin `FLD_SEARCH_CLOSEST_ENEMY` exists (fn 0x141174EC0, no arguments — decompile before use).
- The things a sighted player watches in a Palace, to decide with Haru: Shadows near you and whether they see you, cover
  spots and ambush chances, the security level (%), safe rooms, treasure / Will Seeds, locked doors and keys, the
  Infiltration route / Treasure Location.

## 5. The overworld — parked items to revisit

- Hand-made street names over the automatic ones; street DESCRIPTIONS (memory `street-descriptions-deferred`).
- Haru's bump (wall contact) and Third Eye sounds (Haru was making them).
- Shift+Backspace teleport — remove or hide.
- The twins' scripted camera sweep speaks every step ("Camera south, south west, west, north west") with the north hold on.
- Fixed 2026-09-28 (deployed): NPCs whose live model sits at the origin after a load (the twins read "7.7 meters north")
  now use the file's placement.
- The overworld's `F005_001` walk map has the same lying-on-its-side flaw as the nine Palace rooms (§1).

## 6. Tools made for this (all read-only / offline)

| tool | does |
|---|---|
| `tools\dungeon_map.py [D151_005 …]` | reads a `.MAP`, assembles the rooms, tests the field's FBN positions for floor; `--rot cw` flips the quarter-turn sense |
| `tools\room_orient.py` | per room model: FBN positions on floor as shipped vs turned −90° X → the TURNED list |
| `tools\build_dungeon_navmesh.py <dir>` | writes assembled `F1mm_nnn.tri` per Palace field + `entrances.txt` (STAGING) |
| `frida\field_pos.py [--check] [--watch s]` | live field id + player positions (the mod's own pointers); `--check` = on the assembled floor? |
| scratch harness `walktest` (see CLAUDE.md "Offline test harness") | the mod's `WalkMap` over every staged map: loads, open ground, routes, islands |

## 7. Proposed first steps

**Haru's plan for the session (2026-09-28): "start by reading our code, then these 3 mods, to check what we miss or what
we can do, before we start brainstorming"** — "one picture is better than a thousand words". Mods with good navigation
(not fully 3D like P5R, but a lot to learn from):
- https://github.com/rashadnaqeeb/WhirlingInWords
- https://github.com/bradjrenshaw/wotr-access (already a source of our speech rule "movement never interrupts")
- https://github.com/ahicks92/grimdark/tree/main/.claude/workflows

   First look (READMEs only, 2026-09-28 — the real reading is the session's first job):
   - **WhirlingInWords** = "NonVisualCalculus", Disco Elysium: a CURSOR moved with WASD (wall tones, Enter clicks what it
     is on, auto-pathfinding, hops small obstacles), a scanner that is a separate attention point (Page Up / Down items,
     Ctrl+Page categories, quick keys for people / containers / exits; I = walk there and interact, J = cursor to it, P =
     say the walking direction), a sonar SWEEP with typed sounds (pop, clink, rattle, ding), BOOKMARKS with presets.
   - **wotr-access**, Pathfinder: WotR: the same cursor (continuous or 5-ft steps), scanner, sonar overlay (enemy / ally /
     interactable pings), wall tones in the four directions, Z = area / room + exploration status, X = an authored
     description of the scanner target, K = coordinates.
   - **grimdark**, Grim Dawn: panned sonar pings (enemies, loot, exits; rate by distance), wall tones, ROOMS and EXITS
     (V cycles exits, L goes into that room), "GPS" announcements with authored room descriptions, review keys per kind
     with distance, bearing and REACHABILITY, pathfinding, enemy attack telegraphs. Its `.claude/workflows/rooms-author.js`
     is a Claude workflow: region data + floor-plan PNGs + per-room screenshots → sub-regions (5–15 named clusters) → one
     agent per room writes a 2–4 word title and a 1–2 sentence description under strict rules ("plain nouns and verbs,
     the ground plus the one or two fixtures you would recognise the place by. NO exits, NO neighbours …") → a reviewer
     samples every 10th. **Directly relevant:** a Palace field is literally a list of ROOMS (§1), and our parked street
     descriptions need exactly this pipeline.
1. Read our navigation code (`Components\Navigation\*`, `Native\Field|Camera|Flow`, `Audio\`), then the three mods; list
   what they do that we don't, and what fits a 3D game. Only then brainstorm with Haru.
2. One live check in a Palace (Haru's slot 4 or slot 16, load only): `field_pos.py --check` at a few spots — Joker on
   the assembled floor — plus standing at a sub-type-14 spot and a kind-12 prompt to name them.
3. With Haru's go-ahead: ship the assembled Palace walk maps (+ the TURNED fix, and `F005_001`), fix the sub-type-9 names.
4. Design with Haru: action edges between islands, Shadows, Palace categories for the scanner.
5. Overworld: whichever parked items Haru picks.

## 8. Questions for Haru

1. In a Palace, what do you want first — getting from A to B (routes, walls), knowing where Shadows are, or finding the
   things to do (treasure, safe rooms, doors, levers)?
2. Should routes go through actions ("walk to the vent, then Crawl"), or stop at each one and let you do it?
3. Shadows: a scanner category with distance and direction? A warning sound when one comes close or turns towards you?
4. Which overworld items matter most now (hand-made street names, descriptions, bump sounds, the teleport key)?

## 9. The three mods, READ (2026-09-28) — what they do that we don't

Full study reports (every feature with file / line, sounds, wording, keys, rationale): `database\reference_mods\`
(`disco-elysium_NonVisualCalculus.md`, `wotr-access.md`, `grim-dawn_grimdark.md`). P4G's dungeon layer (shadow radar with
seen / not-seen sounds, chest + stairs beacons, H mapping cursor, hand-authored zone descriptions) is the fourth reference.

**The basic difference:** all three are top-down games with a pinned camera and click-to-move. Their core is a CURSOR — a
listening point moved with WASD while the character stands still — and the game's own pathfinder walks. We are the
opposite: Haru walks Joker, guided by OUR route. Their cursor ideas need adapting; their AWARENESS layers carry over.

| # | idea | who | us today | fit for P5R |
|---|---|---|---|---|
| 1 | **Sonar**: a sound per kind (enemy, chest, door, exit, NPC) placed at each thing, louder near. Sweep = one at a time, west→east, gap clamp(0.75 s / n, 0.1–0.2 s), 0.4 s rest (WotR, Disco); pulse = a metronome per thing, 0.14 s near → 0.8 s far on a log scale, hash-offset phases, enemy pitch +4 / +8 semitones in range (Grim Dawn). Modes off / while moving / continuous | all 3 | nothing: awareness only by stepping the scanner | high — toggleable (project rule: no ambient audio unless switched on) |
| 2 | **Enemy awareness**: none of the three has stealth. P4G's radar: steady = unseen, growl = looking at you, rising cue = close behind it (ambush), falling sweep = charging. Grim Dawn: 200 ms attack words from the enemy's position | P4G, GD | nothing; live Shadow positions not hunted (placement `FIELD\ENEMY\*.FEL`, builtin `FLD_SEARCH_CLOSEST_ENEMY`) | the heart of "awareness in Palaces" |
| 3 | **Route ping** on every scanner landing: straight / around something / unreachable / wall between, placed at the target; re-played when it changes (not for exits: "noise") | WotR, GD | `\` speaks the legs; no sound | high, cheap: `WalkMap.FindPath` + `ClearWalk` exist; in a Palace "needs an action" is a real 5th answer |
| 4 | **Above / below** in speech past ~1.5 m of height | Disco, WotR | flat distance only | high, trivial; Palaces have ledges and floors |
| 5 | **Rooms**: clearance watershed at doorways (dip ≥ 0.7), < 12 m² merged, stairs rooms, classes (passage / corridor / small / hall); entering announced, only what changed; 400 ms / 1 s hysteresis | WotR, GD | street graph (overworld) + small-room names | Palaces: the `.MAP` room models may BE the rooms |
| 6 | **Exits of this room** (V): "Door, west, 10 ft, leads to …, 2 of 3", from the pathfinder, placed where the path ENTERS the next room, "blocked" by a cross probe | WotR, GD | Exits category (field-wide) | medium-high |
| 7 | **Exploration**: frontier = unexplored openings next to explored ground, read from the game's fog ("Unexplored space, northwest, 40 ft"); rooms "40 % unexplored"; "unsure where to go? press L" | WotR | nothing | high in Palaces IF the minimap's explored mask is found |
| 8 | **Sighted parity**: offer only what the party sees / has seen (vision radius + line of sight) | WotR, GD | the scanner lists every spot of the field | a spoiler / fairness decision for Haru |
| 9 | **Descriptions pipeline**: screenshots with the room outline / exits / character drawn in → agent writes a 2–4 word title + ONE sentence → mechanical checker (no exits, no enemies, no filler adjectives, ≤ 40 words) → retry → reviewer every 10th → per-area consistency pass. 28,000 rooms (Gemini Flash bulk, Opus ~400) | GD (+ WotR, Disco plans) | none (street descriptions parked) | high: P4G's hand-made version was "a big step"; we can screenshot + drive |
| 10 | Walk verb that always speaks its outcome (moving / arrived / stopped short / can't reach), stall retries, gate detours | Disco | mostly (auto-walk speaks start, stuck) | polish |
| 11 | Control lost / gained chimes around cutscenes | WotR | nothing | small, useful |
| 12 | Batched puzzle-object changes ("slot 1: yellow rune glows") | WotR | nothing | Palace puzzles |
| 13 | Sound glossary: every cue played with its meaning | all 3 | mod menu previews volume only | small |
| 14 | Spatializer: rear high-shelf darkening, far-ear shadow, ILD cap 12 dB, pan exponent 0.82; live-tracked one-shots re-panned while playing | WotR, GD | ITD + low-pass behind; one-shots static | needed for sonar on MOVING Shadows |
| 15 | Look-around CURSOR (walls / things heard from a point you move, then walk or auto-walk there) | all 3, P4G H | nothing | maybe: scouting from cover |
| 16 | One shared "reachable" rule so features never disagree; three states reachable / severed / unproven; "stale data is worse than no data" | Disco | each feature decides | a principle |
| 17 | Compass ping on turning, north cue | WotR | camera held north + spoken | have the equivalent |

**What no mod has and P5R needs:** routes THROUGH actions (vent Crawl → Emerge, jump, grapple, elevators — §3); cover
spots and ambush from cover; security level; safe rooms; treasure / locked chests / Will Seeds; the Treasure Location;
locked doors and keys; Mementos (floors generated per visit).

## 10. The split Haru approved (2026-09-28: "you can start") and where each part stands

| part | what | status |
|---|---|---|
| A | Palace foundation: walk maps, action names, Palace categories, above / below | **DONE** 2026-09-28 (RE §57c) — plus the Palace map, safe rooms, "Ambush", the doorway fix; Haru to play it |
| C | Shadow awareness: live Shadows + whether they noticed you, a radar, a scanner category | NEXT — design with Haru first |
| B | routes through actions (vents, jumps, grapples, elevators) + the route ping | after C |
| D | rooms (the `.MAP` room models?), this room's exits, the unexplored openings | |
| E | descriptions: the screenshot → title + one sentence pipeline (Palaces first, then streets) | |
| F | overworld parked items (§5) | |
