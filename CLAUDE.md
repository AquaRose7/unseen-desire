# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Persona 5 Royal Access. This file keeps the rules, the commands and the traps that cost a game, a save or an hour; the
longer details live in the notes named under "Read first" — read the one for the work at hand. ⚠ Keep this file SHORT
(Haru, 2026-10-17: it is loaded on every turn, so every line here costs tokens all session): a new detail goes into its
note, and only a new RULE or command comes here. But USEFUL comes before short (Haru, 2026-10-21: "let's do the thing
that will do good for us, not only shortening the text"): a trap that cost a game, a save or an hour stays here — as the
rule and its cost in a few words; the story goes in the note. (Trimmed 2026-12-05 on Haru's word; the full earlier text:
`database\history\CLAUDE_2026-12-05_before_trim.md`.)

## What this is

**Persona 5 Royal Access** — a screen-reader accessibility mod for Persona 5 Royal (PC/Steam), in active development,
successor to the finished **Persona 4 Golden Access** mod (v2.0.0, the user finished the whole game with it). Same
author, same goals: make the game blind-playable with NVDA — menus, dialogue, battle, shops, Velvet Room, cutscenes,
and field navigation. RELEASED as **Unseen Desire** on 2026-10-30 (heavenay.com/unseenDesire/): players have it now; which version is where: `NEXT_SESSION.md`.
The internal id stays `p5r.accessibility` (the folder, the DLL, Reloaded's id) — never renamed.

**The user (Haru) is blind and is the test harness.** Every feature is verified by them playing with NVDA. Collaboration
rules (the shared note: `C:\Program Files (x86)\Steam\steamapps\common\moddingStage\03-how-we-work-together.md`):

- Design talk happens in plain chat. Propose + get a go-ahead BEFORE building/deploying.
- Say what Haru will HEAR: how to trigger a change and what it sounds like when it works. Never give sighted GUI
  instructions; carry GUI-heavy RE via static analysis or scripts.
- No continuous ambient audio cues unless Haru asks for one — and then it gets an on / off row in the mod menu.
  Otherwise: on-demand probes and toggleable beacons.
- Outcome over technique: replacing a whole system is fine if the outcome is better.
- A bug is fixed at its CAUSE: no rescue key, warning or detector around it (Haru, 2026-11-01: "this a bug we need to fix not
  solotion we made"). A list that is a scanner category gets no key or chord of its own unless Haru asks.
- Haru often hands over a whole list and leaves Claude working for hours: take the whole list, record every decision
  made alone in the plan's ledger (Workflow below), and report what was decided. A night session runs UNTIL the hour
  Haru names — a finished list is not the end.
- ⚠ **Who drives when (Haru, 2026-09-30):** while Haru is USING the PC, Claude drives the game ONLY through the
  background control server (`D:\Downloads\game-remote-server`, its README) — the game stays behind Haru's windows,
  nothing takes the front, no real keystrokes; Haru watches and listens (the game's and the mod's SOUNDS stay on, NVDA
  speech stays out; Haru mutes the game by hand — never unmute what the tool did not mute). Taking the PC directly (the
  front window: `reach_camp.ps1`, PadDriver `front`, `sendkey.ps1`, `drive.ps1`) is for when Haru has said they are
  ASLEEP or away. Not sure which? The server. Haru playing ANOTHER game: fine, whatever the game — tell Haru when a
  launch / close flashes Steam Big Picture over it, or when the PC or the work struggles.

**Isolation rule:** the P4G project lives at
`C:\Program Files (x86)\Steam\steamapps\common\Persona 4 Golden\Persona 4 golden\` with its own CLAUDE.md and its own
Claude memory. NEVER write files or memory from a P5R session into the P4G tree (or any other project's), and vice
versa. Consult P4G docs read-only as reference — its `database/*.md` docs and mod source are the reference
implementation.

## Read first

- **What to work on: `NEXT_SESSION.md`** — only its top sections are current; earlier boards are in `database\history\`.
- `database\CODE_MAP.md` — **what is read** (the index: every screen reader, its component and its RE_FINDINGS section),
  **world navigation** (the scanner keys, what is spoken, the sounds, the navigation rules, "Changing the walk maps — the
  checklist"), dialogue and game text (the scene files' format: its CUTSCENE DESCRIPTIONS row), the offline walk-map tests
  and the shipped data, the **mod's architecture** (navigation layer, battle layer, reader styles, adding a component),
  platform facts, the workspace layout. Update its entry with the feature.
- `database\RESEARCH_METHODS.md` — reading a menu (the repeatable recipe and the rules each paid for with a silent
  screen), the full hook rules, the Ghidra headless recipe, the P4G methodology.
- `database\TOOLS.md` — every outside-the-game tool, recording scenes, the test player and its traps, the save slots, the
  release steps, and build / deploy / verify / drive in full.
- `database\RE_FINDINGS.md` — every RE result, by section (§1 on), with its traps and "Open:" items. Read the section for an area
  before touching it (it also carries the spoiler rule and the pointers-look-like-floats trap).
- Descriptions (scenes, movies, looks): `database\plans\2026-11-27-audio-description-rules.md` (rule 22: what is said, what
  is not) before writing one.
- Per area: `database\BATTLE_PLAN.md` (battle), `database\NAVIGATION_PREP.md` + `database\COLLISION_RESEARCH.md`
  (navigation), `database\MOD_MENU_PLAN.md`, `database\ASSETS.md` + `database\cpk_listings\` (extracted game files,
  `D:\P5R_Extracted\`), `database\ECOSYSTEM.md` (community tools), `database\SNAPSHOT_METHOD.md`.

## Architecture in brief (the full picture: `CODE_MAP.md` "Mod architecture")

A Reloaded II mod (`p5r.accessibility\`, net9.0-windows) that runs INSIDE P5R.exe (image base 0x140000000, ASLR off).
- `Mod.cs` is the composition root: settings first (`ModSettings`, `SoundSettings`), the 3D head (`NavAudio.LoadHrtf`)
  before any sound voice, the speech output (Prism), then every component — each ROOTED in a field so the GC never collects a hook or thread.
- Two ways to read the game: four HOOKS on the text path (`DialogueReader`: they only publish state, and background
  threads speak; one more in `FieldMap` records the City card's people) and read-only POLLS of the game's task registry (`Native\TaskRegistry` → a screen's work struct: every
  menu reader in `Components\`). Components never call each other; they share state through static fields.
- `Native\Flow.cs` is the ONE worker for flowscript builtins (camera turn, positions by builtin, teleport); everything
  polled is a free `TryReadRaw` (`Native\Field.cs`: field ids, positions, camera view, Joker-can-move).
- Speech: everything ends at `Components\Speech.cs` (a background worker over Prism, `Components\Voice\PrismOutput`; Tolk until 2026-10-29). Sound: ONE NAudio output
  (`Audio\NavAudio`); every sound from a place is a `BeaconVoice` placed by azimuth / elevation against the camera
  (`Camera.Direction` / `Native\Bearing`), through the measured head (`Audio\Spatializer`) when 3D sound is on.
- Navigation (`Components\Navigation\`): `FieldNavigator` owns the scanner on the Flow worker; `WalkMap` = walk maps from
  `navmesh\*.tri` (A*, street graph) + a Palace's MOVING collision in the pose the game plays now (`navmesh\movable.bin`,
  `MovingCollision`; RE §82); `RouteGuide`, `WallTones`, `SpotSounds`, `ZoneTracker`, `WallBump`, `Native\Camera`
  each poll on their own thread; `MapCursor` (G) is MODAL — its own worker, the game's input blocked, only its keys fire
  (pure steps in `WalkMap.Cursor`), NORTH UP; while it is open `Ear` makes the cursor the listener (WallTones, OpeningWinds,
  SpotSounds place from it, north ahead), the scanner runs inside it (FieldNavigator's `CursorKey`s, KeyMode.Map) and P routes
  the CURSOR (`RouteGuide.ForCursor`). ROOMS vs STREETS is one test, `ZoneTracker.UsesRooms`: a Palace or an indoor real-world
  space up to 400 m² = rooms (`RoomGuide`, `CorridorGuide`); outdoors and big buildings = streets (`ZoneTracker`'s labels,
  `StreetWords`). Backspace = the STICK WALK (`StickWalker`): the mod holds the stick (`Input\StickFeed`; a player with no pad is answered
  one by `Input\VirtualPad`) and the game walks Joker, its own collision; in Mementos' car `AutoDrive`, the same way. Battle (`Components\Battle\`): `Native\BattleState` reads, one component per screen.
- Input: the mod only READS keys (`Input\Hotkeys`, GetAsyncKeyState) and the pad (`InputBlock`'s XInputGetState hook keeps
  the real state and the moment of a new press, `PadPressedAt`: the speech floor in a pad-driven menu; `PadKeys` turns Haru's chords into `Hotkeys.Press`, the same bindings). The Steam release reads XInput alone: a PlayStation or other DirectInput pad reaches the game through `Input\PadBridge` (RE §113). Lines that name a game key follow
  the device in the player's hands (`KeyBindings.PadInUse`: the last pad input against the last key the game read, both in
  `InputBlock`'s hooks; the game's own flag, input manager + 0x20, still said keyboard on a field load after pad play).
  In BATTLE both triggers are the mod's layers (LT the party keys, RT speech): the game sees a trigger only as a 100 ms tap on a
  release with no chord (`PadKeys.BattleTrigger`, on EVERY XInput read, the blocked path too - skipped there, a stray Order came).
- The mod goes online in ONE place: `UpdateCheck` (the mod menu's Check for updates; `UpdateNotice` once a launch at the title, the
  setting "Check for updates at start"): a range GET of heavenay.com's `manifest.json` / `testing/manifest.json`, nothing sent.
  `build_release.py` must keep `"version"` in those lists.
- Descriptions (Haru's "looks"): a menu's through `Looks` (ONE setting, "Menu and animation descriptions": `Looks.After(line, id,
  look)`); places, rooms, streets and the person talking through `Components\Describe\` (`PlaceDescriptions` on Y and on arrival,
  `SpeakerDescriptions` on Ctrl + Y and before a portrait's first line, each with its own setting: `DescribeMode`); a cutscene's
  cues through `CutsceneDescriptions` + `SceneCues` (`database\scenes\*.txt`). The texts are `database\gamedata\*_looks.txt`,
  shipped as content and parsed by the pure `Describe\LookText.cs`.
- Battle moments: `database\battle_moments\B<script>.txt`, keyed on the battle's event SCRIPT (`BattleState.EventScript`, not the
  encounter), played by `Describe\FieldMoments` like the field moments; `gamedata\skill_looks.txt` (`id` or `defeat:<unit>`) said by
  `Battle\BattleFeed` after a skill's banner or a boss's death; a Showtime's words in `Battle\Showtimes.cs` match its theater movie
  (MOV090 – MOV097) word for word. Tools, checks and the phase test: TOOLS.md "Battle moments".
- Adding a description, a sound, a setting, a key or pad chord, a menu reader's F2 keys or its I J K L rows: the contract is CODE_MAP's
  "Adding a component" — read it first. Its traps: a setting whose MEANING changes takes a NEW key (a saved "1" of a three-way choice
  read as "Always" in the two-way one); rows are withdrawn on EVERY way their screen ends (two stale panels); a screen with rows over
  the Persona page makes `StatusPagePanel` stand down, or I J K L read the Persona; a new `gamedata\*.txt` needs its own `<Content>`
  line in `p5r.accessibility.csproj`, or it never reaches the mod folder and the feature stays silent.

## Hard rules (each cost a real bug, a crash or a session; the stories are in the notes)

**Crash safety** (all four P4G crash signatures came from violating these):
- `Utils.TryReadRaw` (ReadProcessMemory) is the ONLY way the mod reads game memory — on EVERY pointer hop, including
  the FINAL deref. `AccessViolationException` is uncatchable in .NET 9: it kills the game silently.
- A P/Invoke that takes a `char[]` or a string names its `CharSet` (ToUnicodeEx without `CharSet.Unicode` overran its buffer: the game
  died 2 s into every start). A hidden test switch that swaps a code path out: the live test runs once WITHOUT it too (that crash hid
  behind `test_keyboard` for an hour).
- Never `stackalloc` inside a poll loop (freed only when the method returns; the stack grows until the game dies).
- A poll that decodes game TEXT (`DialogueReader.ReadText`, up to 2 KB a text) on every 40 ms tick makes the game stutter:
  key the work on a few plain reads (station, cursor, flags) and decode only when they change (`FieldMap`'s `_railKey`).
- Never VirtualQuery on a per-frame / per-poll path; no in-process bulk scans or Frida deep scans (hunting tools stay
  OUTSIDE the mod: `database\frida\*.py`).
- Read far fields from the GAME, not from a short local copy (a 0x200-byte copy gave a silent shop). A poll that copies a
  work into its own buffer covers every offset it reads (darts' `Read` 0x1D00 missed the LB guide's + 0x1DD4: every poll threw).
- **Nothing writes game memory.** The only things the mod changes go through the game's own builtins (`Native\Flow.cs`:
  the camera turn, the fallback teleport); the one exception is `InputBlock` blanking the input the game READS: all of it
  while the mod menu, the map cursor, the setup wizard or the auto walk / drive is on (`Block` / `Release` by owner — take it only after everything that can
  throw, release it on every path), I J K L while Shift is held (Shift + I J K L are the mod's camera keys), and a pad
  chord's buttons while its trigger is held (`PadKeys.Take`; LT also the right stick). The same hook answers XInput as user 0
  for a pad that is not XInput (`Input\PadBridge`, RE §113), and the auto drive's push goes in there while the drive blocks:
  the pad's left stick, or the movement keys when no pad is read (`Input\StickFeed`).
  Game DATA the mod adds goes in through the mod loader, never a game file patched in place: `p5r.accessibility\GameFiles`
  (P5REssentials, the PAK emulator's FEmulator) — the mod's own tutorials, built by `database\tutorial\build_tutorial.py` and opened
  with the game's CALL_TUTORIAL (`ModTutorial`, RE §81), and our pages after the game's own in 34 of ITS tutorials
  (`database\tutorial\game_pages.txt`, the same builder; their pad words generated into `GameTutorialPages.cs`); the Reaper's doubled
  limit (`tools\reaper_time.py`, RE §101g). ⚠ CriFs IGNORES the folder name under P5REssentials\CPK (EN.CPK\ files reached EVERY
  language) and a PAK route merges into every language's file: a LANGUAGE's file goes in `GameFiles\Tutorials\<CODE>\`, handed over
  for the game's language by `TutorialBinds` (RE §151).
- ALL NINE LANGUAGES (RE §151): a language-tied thing asks `Native\GameLanguage` (the data folder, the font table, the tutorials); a check
  on the game's TEXT uses its id (row, kind, message name#page) - a comparison with an English literal carries `// lang: mod text | id |
  English` (`tools\lang\english_checks.py` must report 0 unsettled; English-only ones are listed in the plan's ledger). A LIST of
  English words tested on a game name (`Words.Any(name.Contains)`) is such a check too, and `english_checks.py` does not see it:
  "outdoors" was English-only from 12-10 to 12-15 (no weather lines, corridor words, no opening winds in eight languages; RE §154).
  A line the MOD speaks goes through `ModWords.Get / Fill / Plural / List / Of` (the key and the English plain literals), its eight
  languages in `database\gamedata\mod_words.txt` by `tools\lang\mod_words_check.py --add`; `mod_words_check.py` must report 0 errors
  and its `--todo` interpolated scan 0. A table of such words is a `PerLanguage` (a static readonly one freezes English).
  A DESCRIPTION the code says goes through `DescWords.Say / Fill` or `Looks.After / FirstBefore` - never `Looks.Take` and then the
  constant, never a sentence built from parts - and `tools\lang\desc_lines.py --raw` reports 0 (the boot, title and Den looks stayed
  English in all eight after the merge, 2026-12-14).
  A test on the LETTERS of a game name (A-Z, `StartsWith("???")`) is checked against all nine tables: an A-Z test dropped every
  Japanese, Korean and Chinese action and exit, and "???" missed Spanish "¿¿??" and Chinese "？？？" - Maruki's real name was
  spoken there (`HiddenNames`, RE §144).
  A word the game DRAWS goes through `ScreenWords.Get` (`database\gamedata\screen_words.txt`, its block names the picture); a word an
  Asian game draws in ENGLISH letters (NEXT ABILITY, GUN, the camp's SKILL ...) stays English - no line for that language (Haru,
  2026-12-13: "keep it like the real game so a sighted player and a blind read the same"); text a
  DESCRIPTION quotes from the picture (a sign, a poster) is written as drawn in every table - a Palace's or a movie's art is one
  picture in all nine (BASE): seven tables had translated Maruki's English posters and the Fox's Beef Bowl neon (2026-12-15); HP / SP,
  level, EXP, yen, the stats, Rank, Arcana through the shared `ScreenWords.Hp` / `Sp` / `Level` / `Exp` / `Yen` / `StatNames` / … - a
  literal `"HP {n}"` or `"level {n}"` is an English regression (RE §153). The test language switch loads INIT tables (the config
  names, the request names) in English: the screen shows English there, so the mod is right.
- Game FILES the mod reads at runtime come only through `Config.ExtractedDataRoot`, never a path of a reader's own. A player's
  copy is extracted from their own CPKs into the mod's GameData folder by the list in `Native\GameDataFiles.cs` (shared with
  the installer, which extracts it; a manual install extracts it on its first start, `GameDataSetup`); ready = its stamp
  matches. Haru's GameData is a LINK to `D:\P5R_Extracted`: never extracted into. A new file a reader needs = a new rule there
  (and its RulesVersion raised).
- To CHANGE a game value, find the DATA it comes from before touching code: a constant compared in code may be another
  feature's (the Reaper's limit was the table FLDATDNGCAT.FTD, not the 180 s timer patched in code). The field's FTD tables
  load in list order into the pointers at 0x142900870 + index × 8 (RE §101g). Code changes need Haru's yes.
- Builtins go through ONE worker (`Native\Flow.cs`) and each costs a game frame: never one per item inside a key press;
  anything polled is a free memory read — a story flag too: `Native\GameFlags.IsSet` (a script's flag number through
  `MementosGates.FullId`), where BIT_CHK costs a frame each (a list's re-ask kept a line 1 - 2 s late). Before using one,
  decompile it and check its return paths for a waiting 0 (p5rpc.lib retries such a call every frame forever and the worker
  never comes back); an obfuscated return (`DAT_x ^ k`) is decoded from the DISK exe (read DAT_x, XOR k) — MDL_ANIM returns 1;
  FLD_UNIT_SET_RUN / _WAIT return 0, never called; CMM_RANKUP waits outside an event: a Confidant card is reached by playing
  its event with F8 (RE §147). A TIME argument may be FRAMES of 30 a second (the decompile multiplies by DAT_14199d9d8 = 1/30):
  FLD_SET_ENEMY_IGNORE(…, 10) lasted a third of a second, the test switch's "30 s" was one (RE §138) - read it before picking a number. A BACKGROUND job posts with `Flow.TryPostIfIdle` / `TryPostQuiet`; the worker DROPS any job
  while the game's scripts are not ready, so its poster must not wait on it forever (a tutorial stayed "showing" and held the room lines).
  Nor does a job SLEEP on the worker waiting for the game (a landing): every other job waits with it - a thread of its own waits, then
  posts (`FieldNavigator.Landed`).
- ⚠ With BGME Framework installed, a builtin in the first seconds after an area loads crashes the game: FLD_GET_MAJOR answers into a
  NULL flow context (6 of 6 at once, 2 of 3 after Joker had been free 1.5 s, none with the first builtin held 15 s). OPEN, parked on
  Haru's word: RE §150; branch `flow-crash`, its round-2 probe `frida\flowctx_crash_probe.py` (the run with BGME on changes
  Haru's mod list - Haru's yes first).
- A window the mod opens by builtin while Joker is free (CALL_TUTORIAL) holds him itself: `FLD_SET_MOVE_LOCK(1)`, `(0)` in
  `finally` — the game's own opens from field scripts hold the player; ours did not, and Haru walked under the text (RE §109).

**Hooks:**
1. Take a hooked function's arity / return from the CALLEE's own decompilation, never a call site (a 3-arg delegate on
   the 4-arg `SetText` silently suppressed the voice acting).
2. Never call the speech output (Prism) from a hook or per-frame path — `Speech.SayAsync`. **Speak FIRST, log after** (Reloaded's logger
   blocks up to ~190 ms).
3. Never ship a "try formulas until one looks right" search: pin the one confirmed rule; return nothing on failure.
4. Record layouts differ per path (selection and dialogue disagree on the same struct).
5. **Rip out anything unneeded, not working or not worth it — immediately** (Haru, 2026-08-08). Diagnostics are
   temporary: delete a probe in the same change that uses its answer; dead ends worth remembering go to
   `Components\legacy\` (excluded from compilation).
6. Prefer read-only polling over hooking engine internals; root every hook / delegate in `Mod.cs` so the GC can't
   collect it.

**Reading screens** (full list: `RESEARCH_METHODS.md` "Reading a menu"):
- A file a language folder lacks may be in `D:\P5R_Extracted\BASE` (language-neutral: the same picture in all nine) — look there
  before calling it "not found" (the challenge's ROUND banner, 2026-12-12).
- Reach a field the way the game does — through its pointer. A large direct offset is a neighbouring heap object. When
  the game keeps SEVERAL of a thing, read the one its task points at (five movie players side by side: the first one read
  gave the awakening 1 of 22 descriptions, RE §106b).
- Look task nodes up FRESH every poll (`TaskRegistry.FindNode`), never cache one. A task existing = OPEN, not READY:
  gate speech on the handler's INPUT state. A new task can land at a freed address: a break in the input state is a
  new opening.
- Get identity from the game's OWN data (its tables, message files, its own accessor) — never a hand-built mapping.
  **Silence beats a wrong name.** Check every table-sourced label against a screenshot; baked art is authored from
  screenshots; locked entries mirror the game (`????`). When the game keeps its own copy of what it SHOWS, read that copy,
  not the table it comes from (the anime subtitles: three English blocks; the movie player's copy carries the game's choice,
  RE §106). A copy the game rewrites every frame can read cut short: then the line it points at (§106c). A choice made ON a
  screen stays in that screen's own work until it closes (the camp's party picks: bytes per row at block + 0x20B8; the line-up
  at 0x142853770 is written only on leaving, §43h).
- A list can SCROLL: its cursor field may be the row among those DRAWN — find the first-drawn-row field too (the "What should
  I do?" list is work + 0x18 + 0x1C, nine drawn; the inheritance list read the wrong skills past the sixth).
- A cursor field taken from a decompile is checked by ONE move with the screen drawn before it ships (two snapshots around
  one key press: the camp's "Go to Thieves Den?" cursor was + 0x510, not the decompile's + 0x4F0).
- A flag from a snapshot DIFF is a candidate until the screen's own update code (who sets and clears it) or a second pair
  agrees (darts' Score Guide is + 0xF53, set each frame by the update; the diff's + 0x2D8 / + 0x1C54 were not it).
- A field pinned in ONE game state is checked in another before it ships (Untouchable's Customize rows, pinned at Iwai's
  rank 10, were silent at ranks 1 - 9: byte + 6 is how many you could buy, RE §45).
- A `first seen` line in a play log (`[BattleCommand] command step N … first seen`) is a screen the mod does not know: identify it
  at once (step 16 sat in the logs for weeks while its target moves went silent).
- A screen with NO task of its own may be a command of its parent's state machine: the camp's sub-screens run from
  CAMP_MAIN's command table (0x142401CD0 + n × 0x30, work = CAMP_MAIN work + its offset) — read the parent's update before
  a memory hunt (an hour and four 4 GB snapshots lost).
- WHO WRITES a value (a spawn, a state change): a hardware write watchpoint from outside (`frida\reaper_watch_hw.py`, its
  call stack → the deciding function; one run, after hours of snapshot diffs). ⚠ Never with the host's `trace` part on: it
  took the single-step and the game died; `--parts query,wndproc,keyboard,pad,keys,tolk` works. A field written every
  frame: `/close` before the watcher detaches, or the game dies.
- A game SYSTEM is found by the exe's own strings first (its task name), then that task's work (`frida\task_list.py`). An
  outside memory scan also sees the MOD's own memory (it runs inside P5R): map a find's pointers to their module before taking
  it for the game's (the crowd was the task "field crowd CTRL(NEW)", found by its string in minutes after an hour of scans, RE §132).
- A THING a picture shows that no model render explains (a decoration, a banner) is found by the TEXTURE names inside the models
  first (`tools\place_render\tex_index.tsv`: `f..._halloween...`), then rendered. The city's seasonal sets are STATIC layout models shown by date,
  no 0x40 (`PieceFlags.Shown` = not hidden; RE §148b).
- A SETTING or toggle the game keeps across screens lives in the exe's own static data: snapshot only the image's writable
  memory first (`frida\snap_static.py`, ~430 MB, its `toggle` diff), not the 4.4 GB heap (the dialogue's Auto flag in one
  round, RE §109). A work diff that shows NOTHING may not have reached the field: the camp's command blocks run past their
  table offset (the party picks at CAMP_MAIN work + 0x4F988) — diff the image's static range, or decompile the key's handler
  (the toggle FUN_140CCB8F0 settled it).
- A thing only the PICTURE shows (the Third Eye's colours): capture it while Haru plays — a read-only watcher triggered by the
  game's own state (`frida\thirdeye_watch.py`: a picture + the live values at each hold) — not solo nights of aimed
  screenshots (three nights gave no rule, one hour with Haru settled it, RE §58a).
- Writing a DESCRIPTION (a scene's cue anchors, a scene that plays on any day, a scene with several pictures, a movie, a
  Persona's or a Shadow's look): first the rules in `database\plans\2026-11-27-audio-description-rules.md` "Rules the mod
  learned" - each cost a shipped bug. The scene file's format: CODE_MAP's CUTSCENE DESCRIPTIONS row; a movie's frames:
  `tools\movie_sheets.py --range`; its spoken lines: `tools\movie_subs.py` (the game's own subtitle table; TOOLS.md).
- Never gate on p5rpc.lib's Sequencer (its enum names are wrong for P5R); IN BATTLE = `Native\BattleState`.
- P5R pauses when unfocused: a run under ~80% focus is void; a Shadow that "does not move" is being watched from behind.
- Speak at the moment the game SHOWS it: a field can be written seconds earlier (the Hold Up's item, set at the choice,
  2 s before its banner) — check a new line's place against the dialogue around it in the log. A screen's end and the state
  that explains it can be frames apart either way (Rush and the All-Out): decide within a short window, not at one poll.
- A WORD MISSING from a line ("You should work on your .") is a message code the decoder skips: token byte 0 = 0xF0 | its
  length / 2, byte 1 = group << 5 | entry; the handler is that entry of the directory at 0x142386FB0 (16-byte rows: table,
  count) — decompile it, never guess (func_4_30 = a social stat's name or rank title, RE §48a). A `[var n]` (F2 44,
  func_2_4) is DRAWN from the global array 0x142952BF0 + n × 8, not the context's copy: a chat's bubbles use the chat
  draw's own copy, which holds none (`DialogueReader.DrawnVariable`, RE §47d).
- An HTB flag the tools print in DECIMAL goes to hex before an F9 `bit`: 536871889 is 0x200003D1, not 0x200007D1.

**Speech and UX:**
- Every announcement goes through `Components\Speech.cs`. Anything caused by MOVEMENT never interrupts
  (`Speech.SayEventAsync` queues); only a key press and the game's own text interrupt.
- Don't filter repeats: if the game displays a line, read it. Bound UI state by EVENTS, not stopwatches.
- A line that WAITS for its moment is said at the latest as its screen goes (a 3 s hold outlasted a results page closed by
  Next: one won battle in five went unread, RE §135).
- A battle line that must be heard whole (a skill's or the All-Out's description) passes its own hold to `Speech.SayFeedAsync`;
  a line queued behind it EXTENDS the hold (capped at 20 s), never shortens it.
- Every field sound, the camera hold and the street labels stand down on `Field.JokerCanMove()`; a new sound or
  movement-caused line gates on it too. Background jobs never speak.
- **Spoiler rule (everywhere):** never speak a name or stat the player hasn't legitimately seen; a screen's own "?????"
  is part of the gate. A place's name is the label the game SETS (a script hides a Palace's, RE §144). A name read from a
  TABLE passes the screen's own hide test first — find it in the drawer (Itemize named a gun its card drew as "?????": the
  game hides gear nobody who has joined can wield; RE §51i). (In chat and docs there is no spoiler gating: Haru knows the
  game.) A party member's name in a spoken line comes from `Party.BattleName` (the real name until that member's codename
  scene), never a written-in codename. Whether a member has JOINED: the game's flag 0x4000002E + id (`Party.Joined`) - the
  unit's + 4 reads 1 for all ten (it would have named Futaba in May). A dungeon HAZARD is never explained by the mod (help, change notes) nor named before
  the game's own lesson (its flag, `Beams.Shown`; Haru, 2026-11-03: "the game explane every dungeon hazerd we don't want to
  spoil anything"). A scene description names a character as that scene's own game text (its BMD) does; a scene the game
  plays on both sides of a reveal (E840_221) writes `{kasumi}`.
- Say the player's KEYS (`KeyBindings.Keys(action)`: the pad's buttons while the game shows a pad, `PadInUse`; a tutorial's
  button glyph: `KeyBindings.GlyphKeys`, which also names what a stick picture stands for: "I, J, K, L", "W, S"), never the
  picture's own name. A line written with a pad's names goes through `Input\PadWords.Say` (a PlayStation pad: each language's own
  symbol names, Croix or バツ, and L2).
  A new LOOK line goes AFTER the chosen item: `Looks.After(line, "<id>", look)` (Haru: "read item then descriptions").
- Normalize U+3000 → space only in the speech layer.
- A TUTORIAL page we write never says "the mod": "you'll hear ..." - it sits in the game's own window (Haru, 2026-11-26); every
  page with a key has its controller words (ModTutorial.PadPages / game_pages.txt "pad:").
- KEYS BY PLACE (Haru, 2026-12-10): a mod key is a US virtual key read at its PLACE on the player's keyboard (`Input\KeyLayout.Vk`; the
  game reads its own by place too), and a line NAMES keys as tokens (`<minus>`, `<P>`, `<brackets>`) said through `KeyLayout.Say` -
  never a key's name written out in a line (help_content.json and our tutorial pages hold tokens too; RE §152).
- KEYS: Shift is RUN — a key the player needs while running registers without a Shift condition; Ctrl is the game's THIRD
  EYE (a Ctrl key opens it in the field). Taken: Ctrl + P [ ] (speech history), Shift + / (dialogue reader), Shift + .
  (walls), Shift + I J K L (camera), Shift + Backspace (teleport); Shift + [ ] (the scanner's first / last entry); the pad's
  layers (LT / RT chords, `help_content.json` "controller"); plain: - = [ ] \ P G , . / U, O (the nearest Shadow; whose turn
  in battle), ; ' (party members in the field; in battle the detail 1 - 5 say), 1 - 9 and 0 (the field: the scanner's
  categories, `FieldNavigator.DigitJump`; battle: 1 - 5 the party; the game's only in the arcade minigames), the pad's LT / RT layers in battle, Page Up / Down, Home / End (the scanner, as [ ] and - =), F8 (the hidden
  scene player), F9 (the hidden battle tester), F2 (the screen's keys, `KeyHelp`; in battle the battle keys). Before taking a
  key: grep `Hotkeys.Register`, and read the game's own bindings (`KeyBindings`' table: R, T, Z, G, V are the game's; Y is free).
  A key that reports where you are answers only while `Field.JokerCanMove()` or `DialogueReader.DialogueOnScreen` (comma,
  slash, period: silent in menus and the title); a key change also updates `database\help_content.json` (the mod menu's help:
  the key and what it does in "help" / "controller", how it works in "tips") — edited as data with
  `database\tools\help_json.py`, which keeps its layout byte for byte.
- A menu the mod drives itself (ModMenu, SetupWizard) reads the keyboard and the pad APART (`Input\ButtonEdges`): read as one
  button, a key Windows kept "down" (Escape, its key-up lost) hid the pad's B for good (2026-12-05).
- VOICE MODE: every reader of the game's VOICED text obeys `DialogueReader.ReaderOn` (off = `Speech.Record`, not spoken; only
  a line the game voices goes quiet — `MessageVoice`: popups and thoughts are still read), not only DialogueReader (the
  opening contract read "This story is a work of fiction"). The one exception: the anime movies' subtitles have their own
  switch (`AnimeSubtitles`; Haru, 2026-10-26). Voiced is judged PER PAGE by the page's own vp (`MessageVoice.PageVoice`), the
  page found by the text address the SetText hook was given — never the context's live page index, which a fast press moves
  on first (637 pages in the game are unvoiced after a voiced first line). ⚠ A FIELD line's voice plays from whichever event
  bank is loaded: its message name does not tell which. A rule that forces lines to be READ keys on the game's own pick for
  that text (the tutorial talk: its context + 0x9C), never on a task being up ("any Shadow talk" read Madarame's voiced
  Hold Up over his voice).

**Navigation** (full rules: `CODE_MAP.md` "World navigation"):
- The player WALKS THEMSELVES, guided; auto-walk is not counted on, teleport is a fallback. List only what is in the map
  NOW. Nothing is authored: positions, names and collision come from the game's files.
- A PUZZLE gets the whole picture, not its solution: every part listed with its live state, every change said; a route may
  plan through switches only to the puzzle's own tools (levers) - toward the goal it names what blocks it (Haru, 2026-12-06:
  "I don't like the sound for soulving a puzle for the player"; the switch puzzles, CODE_MAP).
- ⚠ Before changing `WalkMap`, the walk-map data, the moving collision (`navmesh\movable.bin`), the door data, the rooms'
  fixed models or a Palace `.tri`: CODE_MAP's "Changing the walk maps — the checklist" — old-vs-new sweeps in
  `database\tools\walktest` (no field may get worse), ONE moving model at a time, the unchanged-rebuild `cmp`, the doors
  sweep, layout nodes placed through every node above them, and the Palace list's regeneration (nothing warns when it goes
  stale). A live walk-map bug is reproduced offline with the field's moving collision as it was (`WT_POSES` from the log).
- What needs the LOCKED DOORS (routes, the scanner's lists) gets its walk map through `FieldNavigator.MapFor` (Flow worker
  only); a mesh-only read (`ClearDistance`) on another thread may use `WalkMap.For` — the same shared map (WallTones,
  WallBump, MapCursor, RoomGuide, ZoneTracker do). A street map: through `ZoneTracker.StreetsAt` in the real world outdoors,
  `Streets(…, no landmarks)` elsewhere — two cache keys on one island rebuild each other's map every poll.
- ⚠ A laid-out thing the game MOVES at run time is read live, never guessed from its file: a door from the live door list
  (`FieldNavigator.PlaceDoorsLive`, the door id in palace_actions.txt), a model that only turns from its node's live facing
  (`navmesh\moving_spin.txt`, `tools\movable_spin.py`); animations past an unreadable block are not read (`PARTIAL_OK` keeps
  0 - 1) (Kaneshiro's vault rings were open ground, the doors riding them 20 m off, RE §125). A part a script moves WHOLE
  (FLD_MODEL_SET / ADD_TRANSLATE, not an animation: 156_11's elevator car) follows its nodes' common offset from their
  pose's places (`MovingPose.Shift`): it needs those places in `navmesh\moving_nodes.txt`, or it stays where its file lays it.
- ⚠ A door's SHUT pose stays out of the walk map, its OPEN poses go in (Haru, 2026-11-13); how (movable.bin, `navmesh\door_leaves.bin`,
  `DoorMatch`) and the palace_actions.txt columns: the checklist.
- ⚠ `Field.JokerCanMove()` stays TRUE while Joker is hidden in cover: what moves him, or takes a push for a wall, also checks
  `Cover.TryGet(...).Hidden` (the rail dragged him 14 m in the hiding state). It stays TRUE through an ACTION's animation
  too — a Climb, a Jump, the Grappling Hook's 6 s swing (his position parked at (-6400, 0, -6400)): what reacts to his
  movement checks `Field.InAction()` (field work + 0x2C50 = 2, 3, 4, 11).
- ⚠ Never keep a `WalkMap` across keys or polls: a moving part's new pose builds a new map (`WalkMap.BuildAside` serves the
  old one meantime) — take `WalkMap.For` anew each time (the map cursor was blocked by vault rings that had turned). Lasers
  are walls in the map only once `FieldNavigator.MapFor` ran after they lit: a reader on its own thread reads `Native.Beams`
  live (the cursor walked past a Slide laser).
- One frame of reference: the camera turns every sound and "forward", so a compass point is HELD. "Ahead" / "facing" is
  the CAMERA's, never Joker's body. ⚠ Compass NORTH is −z (`Compass.Toward` = Atan2(dx, −dz)): read a direction from
  coordinates by it (a misreading cost a fix built and reverted, RE §79).
- ⚠ A prompt comes from the game's TRIGGER, often not where the thing stands (Shelf 1's is 76 cm off it, a door's a meter
  before it), and many want a FACING that is not "toward it" (RE §112): a walk or route to a thing goes through
  `FieldNavigator.ZoneOf` (`PromptZone`, `Native\HitRecords`), never to the thing's own position.
- ⚠ A spot leaves the lists (`navmesh\dead_triggers.txt`) only after a check IN THE GAME: the walk-map rule's box test is
  stricter than the game's prompt, and where the collision has NO floor the game keeps Joker at his height, so "no floor"
  proves nothing, walls decide. A check's verdict goes into `dead_triggers.py`'s CHECKED_DEAD / KEEP_LISTED (RE §132).
- ⚠ A route goes through anything the walk map leaves open, shut doors too: a walk ends at a shut door on its way
  (`Native\DoorModels` the game's own state, `DoorLine`). A door that loads another field is closed in the walk map
  (`navmesh\link_doors.txt`): the side he stands on comes from the game's spawns, the door model's facing is wrong for 3 in
  5. A BARRIER the static walk map leaves out (a placed object 5 m+, a moving part) is walked through too: a script that
  takes its collision away with a flag makes it a wall until then (`navmesh\fences.txt`, `tools\fences.py`; the vault's
  electric fence trapped Joker inside it, RE §122). A Grappling Hook's prompt needs its anchor ON SCREEN: on going into its
  zone the mod says where it is and the player moves the camera (`GrappleGuide`, `Native\HookZones`; Haru; RE §112).
- ⚠ A MOVING part the mod has not found live yet (`[Moving] … live none found`: its room's layout loads only near Joker) is
  LEFT OUT of the walk map — open: a walk ends a meter before any pose of it that would stand in his way (`MovingLine`, in
  `WalkToShutDoor`; a tester was trapped behind 153_7's closed shutters, RE §82).
- ⚠ A wall sound is SILENT where the way is free — the walls are measured straight out at the four sides. Playing slanted
  walls by quarters ("walls in 360") hid the free way and was removed (Haru, 2026-10-17; RE_FINDINGS §67).
- ⚠ Never move Joker by a builtin that has NO collision: the old rail (`FLD_MODEL_RUN_TRANSLATE`, kept in
  `Components\legacy\AutoWalker.cs`) put him THROUGH the Central Tower's wall into a gap with no way out — Haru lost their
  play since the last save (RE §110). The auto walk is the stick walk: the game walks him, its collision. It still plans to
  where his body FITS (`WalkMap.FindStandingPath`, wide; pressed against a wall his centre stays 40 – 45 cm off it) and hides
  the game's input while it runs (`StickWalker.Keep`; the player's own move takes over at once); a teleport keeps off walls
  with `SafeStop` / `SafeNear`. `walktest --stops` measures the stops.
- ⚠ Never replace a motion the game WAITS on: a halt (a rail to where he stands) or a stand over a laser's hit (field work +
  0x2C50 = 8, `Beams.JokerHit`, read as the Flow job runs) froze Joker for good, keys dead — everything since the last save
  lost (RE §115). A Flow job that turns, halts or stands Joker checks `Field.InAction()` AS IT RUNS, not when it is posted:
  a fast press starts the climb or jump between the two.

**The saves and Haru's game:**
- ⚠ **SLOT 1 IS NEVER TOUCHED. Every other slot may be LOADED; Claude saves ONLY into 12, 13 and 14** (Haru, 2026-10-28 and
  11-02; what each holds: TOOLS.md "Save slots"). The game's own save prompt opens on a USED slot: read its number before
  confirming, and never overwrite any other. The load list opens on the slot saved last (Haru's); `launch.py` still reaches
  its slot. Say in the report what was saved where. Haru saves into 12 - 14 too: before saving over one, read the list
  (`launch.py 99 keys` reads all 16, loads none) and ask when it holds Haru's.
- The Thieves Den's PC-wide data (P Medals, purchases, records, challenges) is written late: a server `/close` undid every
  test purchase and earning. Still ask Haru before spending.
- ⚠ Before pressing anything, make sure Haru isn't playing: if `P5R.exe` started after your last deploy and the newest
  log shows fresh `[Say]` lines, it is Haru's game — ask before closing or driving it.
- Read the `[Say]` before every confirm press (the scanner lists NEAREST first). Never press confirm where it is
  irreversible. Test far spots by TELEPORT (scanner + Shift+Backspace), not long auto-walks through Shadows — the teleport
  is HIDDEN from players: `python database\tools\test_settings.py on` before a test session (it also sets `event_test`:
  without it F8 and F9 stay silent); after it, mod_settings.json goes back from the backup (game closed) — never `off` while
  Haru keeps `teleport_key` on: it took it out.
- F9 (`battle_test.txt`, the battle tester), F8 (`event_test.txt`, the scene player) and the tools that drive the game by them:
  every line, example and trap is in TOOLS.md's battle tester rows — read them before a test. The traps that crashed a game
  or lost a test: ONE battle and ONE `event` a launch (after an F9 battle or F8's last scene the field never loads back); a
  test that starts a story scene leaves F9 refusing until `/close` and a new launch; a game over hangs on black (`/close`;
  pick a `battle E` the party can win: `database\tools\encounters.py`); a line after `field` runs only IN that field, and a
  `field` jump into a story moment crashed the game; `field`'s ENTRANCE is the entrance's ID, never its place in the list;
  `date` jumps FORWARD only, and past 12/24 only after F9 `confidant 35 10|bit 3186|bit 164` (Maruki; else the vanilla ending); a tool presses only by the
  F9 `state` line, never blind; `"shadows_ignore": true` only on Haru's word, out of mod_settings.json afterwards; stopping a
  queue (TaskStop) leaves its bash loop and its scene_capture running — kill the whole tree by PID; a test replaces ONLY one
  boss unit's AI (a boss's HP phases go through the phase test); queued test jobs run in ONE row.
- A recorded scene dresses people BY THE DATE and shows the date's sky and trees (RE §147, §148c): record on a QUIET day of
  the same kind as the scene's (a jump runs that day's own events). A scene started by F8 draws no portraits and its card
  says "New ability: Unknown" - the jump's, not the mod's.
- Haru's play sessions are the scarce resource: a probe MEASURES its own error and logs the answer so one session
  settles it.
- In MEMENTOS the Reaper comes after 3 minutes IN THE CAR on one floor — 6 with the mod's data (5 from path 5), RE §101g;
  standing still counts, battles and time on foot do not. Finish a test in the car inside that, then `/close`.
- Haru may point at a silent screen in their OWN running game: read it without pressing anything (`frida\screenshot.py`,
  `frida\task_dump.py`, memory reads); the deploy waits until Haru saves and closes it. A screenshot (PrintWindow) needs
  P5R UNCOVERED by a fullscreen game (windowed is fine); a MINIMIZED P5R gives none, and Haru allows restoring it.
- ⚠ `mod_settings.json` is Haru's. A test that changes a setting — or HEARS a look, which marks it heard in `looks_seen`,
  or reaches a battle (the first one marks the battle keys heard) — restores the whole file from a backup afterwards
  (restoring the one setting would leave new looks "heard"). Back it up BEFORE the launch: loading a save already says the
  area's look and marks it heard. When HARU plays with the test settings on (their own test), afterwards take `event_test`
  out of THEIR current file instead: a restore would undo the looks their play marked heard. The file writes `+` as
  `\u002B`: search a heard mark `place:001_003+100_001` as `place:001_003\u002B100_001`. A backup from an EARLIER test run is
  stale: set it aside and take a fresh one at each launch, or the restore undoes the looks Haru heard since.
- A SAVE flag the mod needs (a tutorial's "seen") = a DEAD game tutorial's own (0xF8–0xFB, RE §81) — ⚠ ALL FOUR ARE USED
  (no other tutorial is dead); an arbitrary "free" flag cannot be proven — ~3,900 script calls compute theirs.

## Build / deploy / verify (full reference: the end of `database\TOOLS.md`)

```powershell
# Build = deploy: OutputPath is $(RELOADEDIIMODS), so this writes straight into
# D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\
& "C:\Program Files\dotnet\dotnet.exe" build `
  "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\p5r.accessibility\p5r.accessibility.csproj" `
  -c Debug --nologo -v minimal
# COMPILE-CHECK while the game runs (it locks the deployed DLL): the same with `-o <scratch dir>` — nothing deployed
# (it still rewrites obj\Debug: rebuild before a DEPLOY MATCH).
```

- Chain the commit after the compile-check in the same command — a build that fails in another call is easily missed (two
  commits that did not build, 2026-12-12).
- Don't also redirect `BaseIntermediateOutputPath` (duplicate-assembly-attribute errors). From the Bash tool `dotnet` is
  not on PATH: use the PowerShell tool or `"/c/Program Files/dotnet/dotnet.exe"`. The mod is C# 10 (`LangVersion` 10.0): no
  collection expressions (`[a, .. b]`).
- **A locked-DLL / MSB3027 error means the game is running.** Never work around it for a deploy. Claude may close and
  relaunch the game — ASKING first when it is Haru's game; say what unsaved progress was lost. **Batch work so the game
  restarts once:** investigate and compile-check with the game open, then one close, build, verify, relaunch.
- A launch stuck on Reloaded's "Unknown Error" (its ProcessExitHook: "IP relative memory operand is too far away") is NOT the
  mod — about half of launches on a bad day, the same DLL fine before and after: close that window, `kill_guarded.py <pid>`
  the hung P5R, `front_back.py`, launch again (TOOLS.md "Learned 2026-10-17"). The same hang can show NO window (P5R stuck
  at ~42 MB): the host started for it quits ("no game window") — kill, start the host again, then launch. It quits on a merely
  SLOW start too (P5R at 400 MB+): `launch.py` goes on, and the game it started runs with NO host and can take Haru's front
  window — `tasklist`, then `kill_guarded.py` that PID (2026-12-06). A P5R whose CLOSE
  hung keeps running, its log stopped, holding the DLL: `tasklist` shows the older PID — kill that one, never the game being played.
- ⚠ **Putting Haru's build back after a branch test:** a `git checkout` that FAILS (an uncommitted file) leaves the branch
  checked out, and the build after it deploys the BRANCH into Haru's mod folder. Commit first; before saying "your game is
  back", check the branch name AND that the deployed hash is main's known one.
- **DEPLOY MATCH:** SHA256 of `$(RELOADEDIIMODS)\p5r.accessibility\p5r.accessibility.dll` = `p5r.accessibility\obj\Debug\
  p5r.accessibility.dll` before telling Haru to relaunch; the report names the hash AND the git commit it was built from.
  The DLL carries its commit (`1.0.0+<sha>`): every commit, a merge too, builds a new hash with the same code — rebuild
  after a merge so the reported hash is main's.
- Haru's PC starts Reloaded FROM THE GAME (the ASI loader as `wininet.dll` + the bootstrapper `.asi` in the game folder,
  `DontInject` on, Reloaded's console off): a launch logs "Loaded via: …asi". ⚠ Never the loader as `winmm.dll`: Steam's
  overlay carried it into the game's crash reporter, which opened a console and held the game (TOOLS.md, 2026-12-06).
- **The log:** newest file in `%APPDATA%\Reloaded-Mod-Loader-II\Logs\`, NAMED IN UTC ("03.38" = 06:38 here) (readable while the game runs; Haru may paste one
  into `database\log.txt`). Find the startup banner first: lines from removed code mean a stale DLL. `Config.DebugEnabled`
  defaults to true (`LogDebug` lands). Read it as UTF-8 (`tail` in bash; `Get-Content` needs `-Encoding UTF8`). A tool that
  reads the game's lines from the log reads the `[Say]` lines: the `[Dialogue]` debug lines (text and speaker together) stop
  after 300 a session. Queued lines (`SayEventAsync`) log as `[Say+]`: grep `\[Say`. Checking a play log, grep `[Bump]` too:
  `no wall on the map` = the game blocks him where the walk map says free (RE §112).
- **A crash:** time it by Windows' Application log (`.NET Runtime` 1026, `Application Error` 1000), not the host's seconds
  (they were 10 s off and a wrong culprit cost an evening); a stack of `at p5rpc.lib…FlowCaller.MainLoop()` only means
  "inside the game's frame" (p5rpc.lib's hook wraps the whole main loop); the host's `trace` line gives the address.
- **While Haru uses the PC — the background control server** (`D:\Downloads\game-remote-server`; the whole loop, its tokens,
  what reaches what, and its traps: TOOLS.md "Claude's verify loop WHILE HARU USES THE PC"): `remote_host.py --exe P5R.exe --auto`
  (a background command) → `games\p5r\launch.py <slot> keys` (it launches Haru's Reloaded, `D:\H I O\persona 5 royal mods\Reloaded-II.exe`:
  launching through another install, the old `D:\Downloads\Release`, made it the REGISTERED loader for Haru's game too) → `curl "http://127.0.0.1:8765/do?t=<tokens>&settle=<ms>"`
  ("said" = the [Say] lines). ⚠ NEVER kill an attached host (the game dies with it). `launch.py` waits for ENGLISH
  lines: with the game in another language it stops at the network question - drive the rest by `/do`, reading the `[Say]` lines.
  ⚠ `/close` CLOSES THE GAME (a `/close`
  meant as a hand-back lost Haru's won Kamoshida fight); in Haru's running game hand it back with `/quit` (hooks removed, the
  game keeps running) — but a game the host's `launch.py` started CLOSES on `/quit`: to change a test game's host, `/close`
  and launch again. `/off` leaves the host attached, under the limit below. After 100 minutes the host hands the game back
  and the game CLOSES with it: `/close` and start a new host before. ⚠ `dik:` keys reach the GAME only, `vk:` keys only the
  MOD, and the server's pad and keys never reach the mod's own pad or DirectInput hooks: a test sent the wrong way tests
  nothing. A screen that reads WINDOW MESSAGES (the name screen's Enter / H, its text box) gets nothing from `dik:`: post the
  message (`frida\name_probe.py`). An auto walk or drive test runs the host WITHOUT its pad part (`--parts query,wndproc,keyboard,keys,tolk`): the
  pad part answers the game's pad read past the mod, and the walk's stick never arrives. Between live runs: the WHEA
  hardware-error count (TOOLS.md) — a rise means stop and tell Haru.
- **With the PC to itself (Haru asleep or away):** `powershell -ExecutionPolicy Bypass -File
  database\tools\reach_camp.ps1 [-NoDeploy] [-NoCamp] [-Slot N]` (close → build + DEPLOY MATCH → launch → load → camp);
  `database\tools\drive.ps1 "down wait:600 a"`; `sendkey.ps1 <vk> <scancode>` for keys PadDriver lacks. Quit PadDriver
  only after the game is closed. ⚠ PadDriver's `front` can focus the game's CONSOLE window: the game then pauses.
- Game window: WINDOWED 1600x900 (`%APPDATA%\SEGA\P5R\Steam\<id>\ScreenSetting.xml`, original `.bak`).
- Walk-map tests offline: `& "C:\Program Files\dotnet\dotnet.exe" run --project database\tools\walktest -c Release -- <staging> --cells 151 11 x z radius`
  (what follows `--` goes to the tool, not to dotnet; every switch and the staging: `CODE_MAP.md`). Its sweeps cover the PALACE fields
  only. A SHAPE question (rooms, corridors, regions) is settled by DRAWING it (`--rooms` + `WT_DUMP`, `tools\render_rooms.py`),
  not by tuning numbers blind (RE_FINDINGS §69). ⚠ The REAL WORLD is F001 – F022 only: F050 – F095 are Palace ROOM TILES
  (`WalkMap.Floor`), never fields — `WT_GLOB=F0*.tri` sweeps ~480 of them. ⚠ walktest and modtests compile the mod's files
  directly: build walktest after changing a file it compiles (it stayed broken after RoomRules began calling ModWords). Its input is
  a staging folder with `navmesh\entrances.txt` (`tools\write_entrances.py <dir>`).
- Unit tests of the mod's pure parts (the files listed in `modtests.csproj`): `& "C:\Program Files\dotnet\dotnet.exe"
  test database\tools\modtests -c Release` (xunit; it compiles the mod's own files — add a new pure file there with its test);
  one class or test: add `--filter BumpRulesTests` (or `--filter "FullyQualifiedName~Spatializer"`). Release, not Debug:
  the cost tests time the audio path — and can fail once while the PC is busy: run again before chasing it.
- ⚠ AUDIO THREAD (`ISampleProvider.Read`, RE_FINDINGS §67): no allocation, logging or speech; a fade to silence must END at
  exact 0 and a dying tail must be flushed (denormals cost ~100x — a playing voice at gain 0 cost +11 % of a core); hot
  paths `[AggressiveOptimization]`.

## Release and updates (players have it since 2026-10-30; every step and trap: `database\TOOLS.md` "Release", read it before any send)

- ⚠ NOTHING goes to heavenay.com or the mirror without Haru's yes, and every send gets its dry run first. That yes is the guard:
  no settings rule names the site or the upload tools, so never count on a block. Scripts in `database\tools\release\`.
- A new version goes up as TESTING first (`publish_update.py --testing`), Stable only by `--promote`, each with Haru's yes (Haru, 2026-11-03: "who want to test
  and who want to go with the Guaranteed"; `plans\2026-11-03-two-versions.md`). A FIX release may go straight to Stable on Haru's word
  (`--stable`): it takes an older Testing down by itself, with its zip - no `--withdraw` (its dry run is refused as destructive).
- A SPOILER fix goes out quietly (Haru, 2026-11-12): Testing re-sent under the SAME version and changelog, nothing about it in
  any public text; players Reinstall (the installer offers only a higher number). Copy the notes from the live list before
  `build_release.py` wipes `release\site`.
- Public text (changelog, page, installer note) names no puzzle or Palace mechanic. How far the mod goes is said by the game's
  CALENDAR ("into late October"), never by Palaces or bosses: no count of them (Haru, 2026-12-06). Haru edits the changelog
  for minor spoilers: hand it over as a file in `D:\Downloads`, in the earlier changelogs' layout. A release never needs players to download the installer again: it reads the site's lists each time it opens (the test kits in
  `D:\Downloads` carry FROZEN lists — not what players see).
- Each release rewrites by hand BOTH the page's "How far it goes today" (`site\page.html`) and `installer\WHAT-TO-EXPECT.txt`
  (it ships in the zip and is the site's what-to-expect page), then `build_release.py`.
- The installer (`installer\P5RAccessInstaller`) uses stock WinForms controls only, so NVDA reads them. Its compile-check, its run
  without a window in a test folder and the upload tested offline (`publish_test.py`, nothing leaves the PC): TOOLS.md "Release".
- The server also holds the other projects' pages (fe3h, mimic-access, clannad-access, blindDev, osu) and the shared home page: a
  site-wide change (the Discord invite, 2026-12-05) goes to each LIVE page with an `index.html.bak-<what>-<date>` first; their own
  projects keep the old copy - tell Haru.
- A player's crash: their Windows event log through `database\tools\release\crash_info_command.txt` (one PowerShell line, the Desktop
  found through OneDrive too). A coreclr c0000602 right at a close is the exit-time fail-fast, not their crash; no entry at the crash
  time = the game ended itself.

## Git (Haru, 2026-10-17: "so if we mess something up")

- The project is a LOCAL git repository (`main`). **Never push it, never add a remote to it, never open PRs.** Its PUBLIC copy on
  GitHub (`unseen-desire`, Haru 2026-12-15) is a repository of its own, `D:\GitHub\unseen-desire`: one snapshot a release written by
  `database\tools\release\github_export.py` (the private parts left out: the board, plans, history, Saul's sounds, `private.json`,
  the real sound key; a scan stops it on any private string), pushed only on Haru's word.
- Each piece of work gets its own branch; commit after every step that builds and works; merge into `main` locally with
  `--no-ff` once Haru has approved it (or, for unattended work, once it is verified and the report says so). Several
  fixes waiting for one ear test: stack their branches (each from the last) so the deployed build has all of them, merge
  them in order. Once merged, DELETE the branch (`git branch -d`, which refuses unmerged work) - `git branch` then lists
  only main and the work still open.
- To undo a mess: `git diff` / `git log` first, then go back to the last good commit and rebuild + DEPLOY MATCH. Never
  `git reset --hard` or delete a branch with unmerged work without Haru's okay.
- ⚠ LINE ENDINGS ARE MIXED, kept byte for byte (`core.autocrlf=false`; why and how: TOOLS.md "Line endings"). After any
  scripted or rewritten edit (Git Bash's `sed -i` included) run `python database\tools\eol_fix.py main` and check
  `git diff --stat` stays small (with an older base it re-styles files added since then as "new"). It also prints
  `LOST BACKSLASH?` for a control character a shell left in a changed file — fix the path it names.
- An edit with backslashes or many lines from a shell goes in a script file written by the Write tool (the Bash tool halves
  double backslashes: RESEARCH_METHODS.md rule 19) — Python heredocs too (`plans\\2026` arrives as `plans\2026`, an octal
  escape). NON-ASCII text (▶, §) reaches a heredoc mangled too: such an edit by the Edit tool or a Write-tool script. Keep an
  edit's script until its change is committed. A scripted edit list never separates its fields with `|`: the player token
  `[{player}|the boy]` holds one - use a tab, or the Edit tool.
  The repo's own Python tools that import their neighbours (`palace_objects`, `build_*navmesh`, `layout_models` …) run
  WITHOUT `-I` (it hides the script's folder); `-I` also ignores PYTHONIOENCODING — a script printing the game's names runs
  with `-X utf8` (the console's code page threw on "Crêpe").
- ⚠ The Edit tool DROPS a trailing space at the end of `new_string` (its `old_string` keeps its own): never end either on
  whitespace — two spoken lines lost the space after their comma.
- `git merge -F -` cannot read the message from stdin (`git commit -F -` can): write it to a scratch file. From the PowerShell
  tool, `git commit -m @'…'@` with quotes inside splits the message into pathspecs (PS 5.1): commit with `-F <file>` there
  too, the file written by the Write tool — PS 5.1's `Set-Content -Encoding utf8` adds a BOM that lands in the subject.
- Chain `git checkout -b <name>` with `&&` up to the commit: a name already taken fails the checkout, and a commit after a `;`
  lands on main. Write the commit message file BEFORE that chain, under a new name: a chain that stopped before its
  `printf > msg` left an OLD file, and the next commit took a stale message.
- Stage EXACT paths (`git add database/scenes …`), never a folder like `git add database` (it swept 94 untracked RE
  snapshots into a commit and blocked the merge).
- Ignored (`.gitignore`): build output (`bin\`, `obj\`), `database\screenshots\` (gigabytes — and the only copy of the
  recorded scenes not yet written, `screenshots\scenes\`: never clean it), Python caches, `.claude\settings.local.json`, the RE
  snapshots (`database\frida\snaps\`) and the player-run tools' outputs (`database\tools\player_run\` logs, `live\`, `night\`; its
  scripts are tracked). Large regenerated data (the walk maps) IS tracked — a bad rebuild can be undone.
- Commit messages say what changed and why, end with the attribution line the harness gives.

## Workflow (Haru, 2026-10-17 — the cheaper way of working, from the FE3H project)

- **The cheapest model that fits** (Haru: "always you see what's more fit to save time money and tokens"): an agent that
  only LOCATES code or text (Explore) runs on Haiku (`model: "haiku"`); a review on Sonnet; Opus only for a big, risky
  subsystem's review. Research, RE and design stay in the main chat. Ghidra headless runs only from the main session
  (`dangerouslyDisableSandbox: true`; subagents can't reach `C:\p5r_re`).
- **One review per session**, at its end, after Haru's play-test approved the work: a fresh Sonnet reviewer over
  everything merged in the session, then ONE fix pass (Critical and Important); minors go to the ledger. A big merge may split that one
  review between two readers at once, by area — the risky core on Opus, the rest on Sonnet (Haru's yes, 2026-11-15).
- **Big features:** a short design agreed in chat → a plan in `database\plans\<date>-<name>.md` → built inline by Claude,
  with a ledger beside the plan (`<date>-<name>-ledger.md`: Haru's rulings, Claude's own decisions with their cost if
  wrong, what was verified, deferred minors). Haru waived reviews of the design and the plan. Small fixes go straight
  in, on a branch.
- **Tests where they fit:** the mod runs inside the game, so most readers are verified live (the `[Say]` log, the
  background server, Haru's ears). Pure logic gets offline tests when it is touched: the walk maps, routes, corridor
  regions (walktest), and later the text decoder and line builders. Test a choice the way Haru plays it — pressed at
  once, and again and again — not after a wait (overnight All-Outs chosen 5 s in passed; Haru's instant Tab was missed twice).
- **Offline research can go to a background agent** while the work goes on. An agent can't write a report file: ask it
  to return the report and save it yourself AT ONCE (scratchpad or `plans\`) — after a compaction seven reports had to be
  dug out of the session's .jsonl.
- When work ends: update `NEXT_SESSION.md` (top), the area's RE_FINDINGS section, `CODE_MAP.md`'s entry; a discovery
  that changes how code works also gets a memory file and, if it is a RULE, a line here.

## Ghidra (full recipe: `RESEARCH_METHODS.md`)

Disk exe copy + project at `C:\p5r_re\` (project **P5R**, fully analysed; image base `0x140000000`, ASLR off, Denuvo does
not obstruct static analysis). Target VA → `C:\p5r_re\scripts\decompile_target.txt`, then
`& "C:\ghidra\ghidra_12.0.4_PUBLIC_20260303\ghidra_12.0.4_PUBLIC\support\analyzeHeadless.bat" "C:\p5r_re\project" P5R
-process P5R.exe -noanalysis -scriptPath "C:\p5r_re\scripts" -postScript DecompileFunction.py` (~1–2 min, exit 255 is
fine). **Grep `C:\p5r_re\scripts\*.out` first** — every past decompilation is kept there; keep yours: `DecompileFunction.py`
only PRINTS (send it into `scripts\<name>.out`) and `BatchDecompile.py` overwrites `batch_decompile.out` each run (copy it
to a named `.out`). `ListRange.py` names whole subsystems by the developers' own labels. ⚠ `BatchDecompile.py` and
`DecompileFunction.py` want `0x`-prefixed addresses; `(&DAT_x)[n * 8]` on an 8-byte array is a stride of 0x40.
⚠ `C:\p5r_re\P5R_dumped.exe` is laid out DIFFERENTLY from the disk exe Ghidra analysed (0xA00 – 0x1200 apart): an address
found in the dump decompiles the wrong function — find xrefs in Ghidra's numbering by scanning the DISK exe's code sections,
`.xcode` included (pefile; RE_FINDINGS §88c). Another mod's code (p5rpc.lib, BGME …): `ilspycmd -p -o <scratch dir> <its dll>`
(a dotnet global tool, installed).

## Memory

Claude's memory for this folder is separate from P4G's. A discovery goes in its `database\*.md` note; a memory file only
for what the notes don't hold (Haru's preferences and rulings, where things stand); a RULE also goes here. Keep the
memory INDEX short — one line per memory, and prune memories the notes already cover.
