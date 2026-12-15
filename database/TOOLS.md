# TOOLS — the outside-the-game tool kit

Moved out of CLAUDE.md on 2026-09-26 (evening) so the rules stay short; CLAUDE.md points here.
Everything below runs OUTSIDE the mod (read-only RPM, screenshots, a virtual pad) — no probe ships
and no rebuild is needed to investigate. The method that ties them together is CLAUDE.md →
"Reading a menu".

## Seeing and pressing

| Path | What |
|---|---|
| `database\frida\screenshot.py` | **CLAUDE CAN SEE THE GAME.** `python screenshot.py [label]` → `database\screenshots\NNN_label.png`, then Read it. `PrintWindow(PW_RENDERFULLCONTENT)` captures the game while it is behind the chat window (dodging the pause-when-unfocused). Use it instead of asking Haru, and to VERIFY every reader against what is drawn. |
| `database\tools\PadDriver` | **CLAUDE CAN PRESS BUTTONS.** Virtual Xbox pad via ViGEmBus (+ scancode keyboard). Start `PadDriver.exe serve` once (hidden, keeps the pad plugged), then `PadDriver.exe front a wait:1500 down` etc.; `quit` unplugs. Tokens: `front` (take focus), `focus` (wait for it), `wait:ms`, `sound` (beaconReach), pad `a b x y start back lb rb ls rs up down left right lt rt`, keys `k:<key>` — names: `up down left right enter esc space w a s d n m h tab c b e q f r x z minus equals lbracket rbracket backslash backspace p o num2 num4 num5 num6 num7 num8 num9` — so Claude drives the mod's own scanner and auto-walk (`k:equals`, `k:rbracket`, `k:backspace`) to reach any spot (⚠ an unknown name aborts the whole run; to add one, extend `Keys` in `Program.cs` and rebuild — restarting `serve` unplugs the pad; `k:w` / `k:a` move Joker CAMERA-relative). Haru's keyboard N / M / H / Tab = pad X / RB / Start / Y. A = Confirm, B = Cancel, Y = Menu, Start = skip a movie (press twice) / open Save in the field. Build: `dotnet build … -c Release`. RE_FINDINGS §11, §42. |
| `database\frida\screenshot_small.py <label> [x0,y0,x1,y1]` | `screenshot.py` plus a ~1100 px copy (optionally cropped first) — read THAT one; a full frame costs far more to look at. |
| `database\frida\burst.py <label> <seconds> [--key "<server tokens>"] [--full T1,T2] [--width 640]` | **CHECKING A MENU'S OR AN ANIMATION'S LOOK** (2026-12-06 night): the window ~10 frames a second for N seconds (PrintWindow, behind other windows too), timed contact sheets `screenshots\bursts\<label>_sN.png` + full frames `<label>_t<sec>.png`; `--key` sends the opening press through the background server at t = 0. A look is checked against the opening AND the settled screen (the night's recheck: `plans\2026-12-06-night-looks-recheck-ledger.md`). A moment that comes after several lines (a Confidant card): press through them first and start the burst with the press after the last line (F8 `722 42`, after "I can sense a strong trust"). |
| New Game's DIFFICULTY list and NAME screen without a new game (2026-12-06) | F9 `bitoff 12051` + `bitoff 12052` (CALL_DIFFICULT_SET / CALL_NAME_ENTRY return at once while 0x40000113 / 0x40000114 is set), then F8 `101 1` (E101_001, the interrogation): the difficulty list comes first, the name after it. **F skips the scene to the menu** (Haru) - no pressing through two minutes of lines. The name box takes window messages only: `frida\name_probe.py cr` opens it, `char <text>` types, `cr` lights OK, a second `cr` confirms. New Game itself from the title: `launch.py 99 keys` (no slot 99: it stops on the load list), Escape, Left to New Game. |
| `database\tools\Ds4Driver` (`dotnet build -c Release`; `serve [productIdHex]`, `l2+triangle:300`, `ls=128,0:800`, `dpad=up:200`, `quit`) | A virtual PLAYSTATION pad via ViGEmBus, for `Input\PadBridge` (RE §113): `serve 0CE6` claims to be a DualSense, its reports are a DualShock 4's. Plug it BEFORE the launch, with no Xbox pad connected. It works through the background server with the game behind Haru's windows: the bridge reads in the background. |
| `database\tools\sendkey.ps1 <vk> <scan>` | One key by virtual-key + scancode for keys PadDriver has no token for (Numpad 1 = `0x61 0x4F`, Numpad 5 = `0x65 0x4C`, F1 = the mod menu `0x70 0x3B`) — no pad-server restart. |
| `database\tools\keyhold.py down:1D wait:1200 down:20 wait:3000 up:20 up:1D` | Keyboard keys HELD TOGETHER by scancode (SendInput) — the Third Eye (Ctrl 0x1D) while walking (W 0x11, A 0x1E, S 0x1F, D 0x20). The pad's LT plus keyboard keys do NOT combine (Joker did not move). Bring the game to the front first. |
| `database\tools\write_entrances.py <dir>` | Writes walktest's `navmesh\entrances.txt` (every Palace FBN entrance, 1,421 rows) — the mod does not ship it; stage `<dir>\navmesh` with the `.tri` files + `palace_actions.txt` too. |
| `database\tools\rc.py "<tokens>" [settle] [repeat]` | One `/do` on the BACKGROUND host at port 8766 with readable names (`cat+` `cat-` `next` `prev` `where` `tp` `ok` `sp` `back` `tab` `q` `e` `wkey` …; anything else passes through) — prints what the mod said. |
| `database\tools\walktest_base.py <ref> <out dir>` | A copy of walktest compiled against ANOTHER commit's mod files (`git show <ref>:…`, its csproj rewritten): the OLD side of an old-vs-new sweep of a rule in the mod's navigation code (CorridorRules, RoomRules, WalkMap*), with the working tree's newest dumps (`--rooms-stats` WT_LINES=1, `--regions-stats` WT_SPOTS=1). |
| `database\frida\snap_static.py snap <file>` / `toggle <s0> <s1> <s2> …` / `heap <file>` | Snapshots of P5R.exe's OWN writable memory (~430 MB, not the 4.4 GB heap) and a diff for bytes that alternate with a key — a setting or toggle the game keeps across screens (the dialogue's Auto flag, RE §109). Follow the hits live over more presses: the input-state bytes flip on every read. |
| THE GAME'S LANGUAGES (2026-12-10, RE §151): `D:\P5R_Languages\<CODE>.CPK` (the eight other languages, from Steam's console: `download_depot 1687950 1687953` ... `1753980` - Steam's own window, `steam://open/console`; Big Picture must be closed first), extracted to `D:\P5R_Extracted\<CODE>`, copied into the game's CPK folder for tests (6.3 GB; the game reads only its language's). `test_settings.py on FR` sets the hidden `test_language` (Steam answers that language to the game: a hook in `Native\SteamLanguageTest`); `off` takes it out. ⚠ launch.py / to_title.py wait for ENGLISH words: in French the load question is "Oui" (confirm with `dik:1C`); in Japanese, Korean and Chinese a notice comes first (a save from another language: names fixed) and the list opens on slot 1 - walk it one Down at a time reading each slot (never load slot 1). Tools: `tools\lang\glyph_coverage.py` (every message of all nine against its font table), `kr_table.py` (writes P5R_Korean.tsv), `game_terms.py <CODE> [words]` (the game's tutorial titles / pages side by side), `scene_keys.py [--check]` (the cues' message keys), `english_checks.py` (checks on English words; 0 unsettled), `database\tutorial\build_tutorial.py [--lang CODE] [--check-lang]`, BfCompiler / BfDecompiler `--encoding <table>`. |
| KEYS BY PLACE and THE NAME BOX (2026-12-10, RE §152): `test_settings.py on [LANG] kb=FR` (or DE / US) sets the hidden `test_keyboard` - the mod reads and names its keys as on that keyboard (a written layout, nothing loaded into Windows): the server's `vk:` then sends the FRENCH key's virtual key (the scanner's minus is `vk:DB`, where-am-I `vk:BE`; the US ones answer nothing). ⚠ The switch skips the real layout's code: a live test runs once WITHOUT it too (a crash in that code hid behind it for an hour). F9's `type TEXT` (first line of battle_test.txt, answered on the key thread) types into the open name box as the picker does; `database\frida\ime_probe.py watch | give <text> [only]` logs imm32's calls and hands the game an input method's word. The name screen: F9 `bitoff 12051` + `bitoff 12052`, F8 `101 1`, Enter to "Sign your name" (scratchpad `name_test.py` did it: ~94 presses). |
| `database\tools\to_title.py [slot] [keys] [port]` | `launch.py` cut to stop AT THE TITLE — for a New Game (the overnight list, 2026-10-18). |
| `database\tools\movie_frames.py <out> <burst_dir> <watch_txt> …` | Labels `frida\burst.py` frames with the MOVIE time from `frida\movie_watch.py`'s trace (env `BURST_OFFSET_MS`, 900 measured) → 4 × 4 sheets by m:ss.s — authoring cutscene descriptions (RE_FINDINGS §73g). |
| `database\tools\sheet.py <dir> <out.png> [cols] [width] [first] [last]` | A contact sheet of a burst folder's frames, labelled by name. |
| `database\tools\typekeys.ps1 "<text>"` | Brings the game to the FRONT and types real keys (`<` Backspace, `>` Enter): the name entry's keyboard box takes no background-host keys. ⚠ Only when Haru is away. |
| `database\tools\drive.ps1 "<tokens>"` | Presses PadDriver tokens, then prints only the `[Say]` / error lines the mod logged meanwhile — Claude's ears. |
| `database\tools\reach_camp.ps1 [-NoDeploy] [-NoCamp] [-Slot N]` | Close → build + DEPLOY MATCH → launch → Thieves Guild "No" → movie → Load Game → slot N → Yes → (camp). Each step waits for the mod's own `[Say]` line. ⚠ Takes the front window: only when Haru is asleep or away. |
| `D:\Downloads\game-remote-server\` (OUTSIDE the repo, shared with Haru's other projects) | **THE BACKGROUND CONTROL SERVER — how Claude drives the game while Haru uses the PC (Haru's rule, 2026-09-30).** `remote_host.py --exe P5R.exe --auto` (a background command; Frida agent `agent.js`) makes the game believe it is in front, feeds it the server's keys / pad, and keeps the mod's speech out of NVDA; API on `http://127.0.0.1:8765`: `/do?t=<tokens>` (press + return what the mod said), `/said`, `/stats`, `/events`, `/on`, `/off`, `/close`, `/quit`. `games\p5r\launch.py [slot] [pad\|keys]` = the background `reach_camp`; `games\p5r\play.py [minutes] [pad]` = a soak test. Its `README.md` has the tokens, the traps and the check list for another game; RE_FINDINGS §65 has the story. |

## The menu-hunting kit (`database\frida\`)

| Tools | What |
|---|---|
| `task_dump.py`, `watch_menu.py`, `slot_diff.py`, `verify_paths.py`, `widget_scan.py`, `open_watch.py` | Live tasks; watch every task matching a pattern (⚠ focus % prints at the BOTTOM — under ~80% the run is void); two-point diff around ONE move; replay the mod's own cursor path hop by hop ("why is this screen silent?"); widget map (`+0x40` count, `+0x5C` cursor); a screen's READY state (~7,000 samples/s after its task appears). |
| `btl_map.py [depth] [block] [--all] [--from=ADDR]`, `btl_units.py`, `btl_target.py`, `btl_watch.py <s>`, `btl_peek.py <addr> [size]` | **The BATTLE kit** (BATTLE_PLAN §3c), run in a battle. `btl_map` walks pointers from the `battle` task (= the `btl::Package`) and prints the path to every RTTI object by its vtable (cache `btl_vtables.json`: all 812 classes, one numpy pass over the exe); `btl_units` the unit lists with names / HP / SP / ailments / discovered affinities; `btl_target` the command screen's current target; `btl_watch` catches banner / damage elements in the Gui list and dumps them; `btl_peek` one object's qwords with class names. |
| `btl_snap.py save <label>` / `btl_snap.py diff <a> <b>`, `btl_phase.py [label]`, `holdup_watch.py [s]` | Battle SCREEN tellers (RE_FINDINGS §55): `btl_snap` saves BattleMouseWork, every MouseWork list, the Gui, CommandPanel and AuthenticCommand and diffs two saves (found the command step + 0x848 in one diff); `btl_phase` prints the step candidates in one line; `holdup_watch` logs the Hold Up / negotiation state function and choice as they change. |
| `mouse_lists.py <task>` | Every PC-port list element of a task (vtable 0x14199D560): which MouseWork slot holds it, rows, highlighted row — run, move once, run again to pick the screen's list (RE_FINDINGS §51b). |
| `value_capture.py`, `field_capture.py`, `slot_info.py`, `ui_text.py`, `msg_panel.py`, `keycfg_read.py`, `ok_watch.py`, `find_ptrs_to.py`, `scan_text.py`, `peek.py` … | Screenshot on every value change (sprite captions in ONE round — ⚠ read the data first, sleep only before the screenshot); outside-the-process decoders (**prototype a reader here first** — `msg_panel.py` printed the dialog sentence before any mod code existed; `slot_info.py` holds the shared RPM helpers `pid_of` / `rd` / `find_work`); text / pointer search (⚠ `find_ptrs_to.py` needs `0x` args and flags `IMAGE/STATIC` hits — a static hit is a chain root). Older P4G-era snapshot tools (`cursor_hunt.py`, `bss_snap.py`, `diff_snapshots.py` …) live alongside. |
| `dump_module.py`, `dump_strings_at.py`, `hunt_pos.py` | Dump the loaded module (proved Denuvo isn't encrypting anything); show a hit's neighbours so a string table's layout is obvious; coordinate hunter (`snap`/`changed`/`same`/`moving`/`still`/`straight`/`reversal`/`isolate`/`analyze`/`show` — `straight` and `reversal` are the powerful passes). |
| `step_diff.py`, `block_find.py`, `find_value.py`, `find_rows.py`, `byte_diff.py` | **The camp-menu kit** (§43). `step_diff.py <start> <len> "<pad tokens>" [rounds]` presses the pad itself and keeps the u16 cells that changed in EVERY round; `byte_diff.py` the same for single BYTES; `block_find.py <base> <size> <value> [width]` finds a number read off the screen inside a work block; `find_value.py` does the same across statics; `find_rows.py` looks for fixed-stride tables. |
| `static_tables.py`, `ftd_dump.py`, `raw_bmd.py`, `name_tbl.py`, `slot_msg.py`, `daily_log.py`, `coop_profile.py`, `flag_check.py` | Loaded-table readers: which file each static in a range points at (`static_tables.py 0x1428C4100 0x380`), any .ctd table, any BMD behind a static by message NAME / text, NAME.TBL sections, message N of the file in message-window slot S, the Calendar's Daily Log, the Confidant profile rows, a BIT flag. **Text first:** `scan_text.py "<words off the screen>"` → which of these tables holds it. |
| `ctx_watch.py`, `lmap_timeline.py`, `task_step_diff.py`, `ptr_step_diff.py`, `find_seq_stride.py`, `work_strings.py` | **The field-screen kit** (§44). Every message-context record change (how chat bubbles were found); a field timeline while pressing; diff every task work / every object a block points to around presses (seq `-1,0,1` = "any start, +1 per press"); a table by a known run of values; text pointers in a work. |
| `panel_watch.py [token] [s]`, `view_order.py [allies]`, `cp_diff.py [token]`, `intel_walk.py [stops] [token]`, `reach_diff.py [token] [depth]` | Battle cleanups (RE_FINDINGS §56): `panel_watch` presses a token and times the enemy panel's states (1 at 119 ms, input at 847 ms); `view_order` projects the enemies through the battle camera's view matrix and prints the A / D order the game uses; `cp_diff` diffs CommandPanel + AuthenticCommand (0x2000 bytes) across one press, naming unit pointers (found Battle Intel's + 0x1788 / + 0x1680 in one run); `intel_walk` walks the Intel cursor printing index + unit per stop; `reach_diff` diffs every object the battle package reaches (depth 3) — noisy (mouse colliders), the fallback when the known objects show nothing. |
| `frida\shadow_table.py [--watch s] [--raw i]` | The field's SHADOWS (RE_FINDINGS §58): the 20-slot symbol table at fieldWork + 0x69C0 — active, state (8 = gone), position, distance, encounter / type / kind / symbol model; `--watch` prints each change (bring the game to the FRONT first, it pauses otherwise). Hold the Third Eye from outside with `PadDriver.exe --hold 3000 lt` (the log then says `[ShadowSounds] Third Eye: N Shadow sounds`). |
| `frida\field_pos.py [--check] [--watch s]`, `tools\dungeon_map.py [Dmmm_nnn …]`, `tools\room_orient.py`, `tools\build_dungeon_navmesh.py <dir> [filter]` | PALACE walk maps (RE_FINDINGS §57, `NAVIGATION_PREP.md`): `field_pos` = live field id + player positions (the mod's own pointers), `--check` says whether Joker stands on the ASSEMBLED Palace floor; `dungeon_map` reads a `.MAP`, assembles the rooms and tests the field's FBN positions for floor (all Palaces: 95.9 %); `room_orient` finds room models whose collision lies on its side (shipped vs turned −90° X); `build_dungeon_navmesh` writes the assembled `F1mm_nnn.tri` per Palace field + `entrances.txt` (write to a staging dir, test, then copy the `.tri` files into `p5r.accessibility\navmesh` — shipped 2026-09-28). |
| `frida\door_list.py [x z radius]` | The field's LIVE DOOR LIST, read-only, by the mod's own path (`Native\DoorModels.cs`): each door model's id, position and state (0 / 10 shut, 2 open, -1 none). Rooms load near Joker: jump in at the nearest entrance first. Settled the doors audit's 15 rows (2026-11-28). |
| `tools\action_hits.py` (`F051_010` / `--palace D151_002` / `--stats` / `--write <file>`) | Palace CLIMBS, JUMPS, grapple TARGETS and DOORS from the ROOM MODELS (RE_FINDINGS §57d): `fldActionHitObject` nodes (paired ends, under group nodes like `hit_root`) + door layout nodes (`*door*`, hidden ones skipped); `--write` makes the mod's `navmesh\palace_actions.txt` (rerun it when the extractor changes). |
| `tools\evt_timeline.py E299_002 [--from= --to=] [--moments|--at]`, `tools\evt_gaps.py [--list]`, `tools\evt_worklist.py`, `tools\evt_sheet.py E090_002 5 19 out.jpg`, `tools\evt_timing.py [--early]`, `frida\scene_capture.py 299_2 --at=evt|A-B/S|F1,F2` | THE SCENE'S OWN SCRIPT (plan `plans\2026-12-02-evt-timeline.md`): an in-engine scene's EVT read to the frame - cast, cuts, fades, motions, face animations, lines (by message number and variant; a script procedure's lines via Scr_); the stretches where the picture changes with nothing said (the worklist, the settled and aim lists in plans\); a stretch's pictures + changes on one sheet; cues said late; AIMED full-size pictures at chosen frames (kept in memory, saved after; a camera animation cuts inside itself - use a range). A scene's own FRAME JUMPS (EVT command FrJ_) skip whole parts - a short version, a choice's other answer, a block per Confidant at rank 10 - so a recording shows only what its save and choices played: `tools\evt_jumps.py [--why]` lists the parts never seen (not the window grab: a front-window grab showed the same gaps, 2026-12-03); `scene_capture.py --choice=... --name=b2` records another answer beside the main recording. `tools\evt_passed.py [ids]` replays each recording's clock through the mod's timed-cue rule (a FrJ_ of more than 2 s = a first look; a cue more than 1 s late then passes unsaid) and lists the timed lines no recording says: an opening placed before a jump is never heard (E762_001, E766_001; 2026-12-03). |
| `frida\scene_capture.py 100_2 104_1 … [--attach] [--choice="first option:N;…"] [--name=<suffix>] [--max=<s>]` (`--max`: the wall time a scene may take, 900 s by default - a long scene with many lines needs more, E511_563 2700), `tools\scene_sheets.py E104_001 [--every=2]` | IN-ENGINE SCENES (RE_FINDINGS §80; `--name=c4_m1` records into `E760_401_c4_m1`, one variant of a scene beside the others, its F9 lines setting the flags: `"760_401=count 65 4\|bit 66"`, 2026-11-15): plays each scene with the mod's hidden scene player (F8, `event_test.txt`; `test_settings.py on`) through the background server and records it by the scene's OWN clock — a picture every 15 frames and at every line, `lines.txt` (frame, speaker, text), Enter only after a line waited 2.5 s; `--attach` records a scene already playing. `--choice` takes another answer: when the line waiting holds the fragment (a choice's FIRST option, spoken as it opens), it goes down N options before the Enter; chain them for a question that leads to another (`"I want to become stronger.:1;I want us to date.:1"`, RE §94b). FLAGS a scene reads (2026-10-24, first live use pending): `"754_10=count 352 10|bitoff 3792"` runs those F9 tester lines (`battle_test.txt`, put back as it was) before that scene's F8, `--f9="…"` before every scene; a scene whose lines the log does not confirm (`[BattleTest] done: …`) within 20 s is NOT recorded. ⚠ Flags set this way STAY on for the rest of the launch: order a batch so a later scene is not read with an earlier one's flags. `tools\scene_scripts.py E754 …` lists what each scene's own script checks (RE §94c). ⚠ A re-recording renames the scene's old folder to `<id>_prev<time>`: after another answer, move the branch to `<id>_love` (…) and put the main recording back under `<id>` (the anchor replay reads it). `scene_sheets.py` draws the pictures labelled with the scene's time and prints its lines. |
| ⚠ `battle_test.txt` lines after `field`: since 2026-11-26 they run only IN that field ("Field left. Test stopped." otherwise): the batting cages' dialogue held Joker, he went home, and `batting` ran at Leblanc 10 minutes later - the test game died (P5R.exe + 0x4CFDA4F). A `field` jump from a Palace afternoon into Leblanc's attic (3 2 3 1) crashed the game at the Work Desk (P5R.exe + 0x123940E2): reach a menu from a save that stands there. `calendar` is the DAY-CHANGE animation (it moved the date on and started May 5's buffet), not the camp's calendar; `crossword 76` on May 4 opened nothing and the tester waited for good. | |
| ⚠ `field 192 62 …` (a Mementos field) | CRASHES the game (P5R.exe + 0x1137A01F, read 0x0) from a Palace save and from the real world alike (2026-11-28, the special hooks 1004 / 1005): Mementos' floors are not reached by `field`. | |
| `tools\field_moments\scene_live.py <field> <script> <proc> --flow <root>`, `pick_scenes.py <moments> <flow> "F153_*"` | A FIELD SCENE REPLAYED LIVE (RE §145c): F9 `scene` runs the procedure, Enter goes through its lines, a picture every 0.85 s and a key sheet into `screenshots\scenes_live`. Set `dialogue_reader` true first (voiced lines never reach the log otherwise); a battle or 45 s of nothing ends the run (`/close`, launch again); some scenes stall or crash out of story order (RE §145c). | |
| `tools\field_moments\hook_live.py setup|fire|sheet <id>` | THE SPECIAL GRAPPLING HOOKS LIVE (RE §145b): the jump to a hook's zone, the camera at its anchor; then V (the game's Grapple key, not Enter) through the background server and a picture every 0.85 s into `screenshots\hooks_live\<id>`. Look up (I) before V: the mod's "Grapple: V" can come while the V mark is still above the screen. | |
| `battle_test.txt` + F9 (the mod folder; `test_settings.py on`) | CLAUDE'S BATTLE TESTER (`Components\BattleTest`, RE_FINDINGS §87b): F9 runs each line through the game's builtins — `eventbattle M m B` (a boss; the game's TEST.BF numbers are in BattleTest.cs), `battle E` (an ENCOUNT.TBL id; a battle's event script is its encounter in hex, so BTL_0342 = `battle 834` - the tutorial battles 644 Gun Attacks, 649 Bullet Hail, 765 Changing Personas, 834 Showtime), `hp` / `sp MEMBER V`, `personalv MEMBER PERSONA LEVEL`, `tutorial A B`, `bit FLAG` (BIT_ON; 10228 or 0x40000077), `confidant ARCANA RANK` (CMM_OPEN + CMM_SET_LV; Strength 12 rank 3 = Lockdown, RE §88). ⚠ After a `battle E` the field never loads back ("Take your time"); another F9 battle starts from there, but the THIRD chained one crashed the game, and on 2026-10-28 the SECOND (RE §88b): ONE battle a launch, restart between them. The tutorial battles: 836 Baton Pass, 656 Technicals, 833 Disaster Shadows, 834 Showtime. For a throwaway save (slot 15). ⚠ A game over in such a battle hangs on black: `/close`; a boss fight with a low party cannot be left otherwise. Pick test enemies near the party's level (the level gap). Also `partyin ID` / `partyout ID` (FLD_PARTY_IN / OUT: a member who has not joined yet fights once their joined flag 11822 + ID is set with `bit`). THE ACTIVITIES (RE §89): `field MAJOR MINOR ENTRANCE DIVISION` (CALL_FIELD; waits for the field, and for Joker when more lines follow — a failed wait stops the file; pond 10 13 0 0, cages 9 3 0 0, darts bar 5 2 0 0, Leblanc 3 2 3 1), `event M m` (CALL_EVENT: darts 767 1, billiards 767 101), `count N V`, `bitoff F`, `crossword N` (0–37), `tv`, `mementosshop` (Jose), `jobs`, `calendar` (the day moves on), `dartslist`, `fishing`, `batting`, `stampshop` (an unused screen). `bookread FLAGS` (CALL_BOOK_READ: 0x20000 the DVD player, 0x40000 the game console; RE §94). `item ID COUNT` (SET_ITEM_NUM: the DVD player 0x3046, the console 0x31E5, the discs and games in RE §95), `event 760 721 … 791` (a console game's play scene with its challenge; ONE per F9 press — the field comes back only sometimes), `friend 147` (the jazz club's friend list; rows blank from F9), `moneypanel` / `moneypaneloff`. ⚠ At the pond, the cages and the bar use the field's OWN menu after `field`: an F9 `fishing` raced the attendant's flow. `field`'s ENTRANCE is the entrance's ID, the u16 at + 0x20 of its 36-byte entry in FBN block 4 (153_9's seventh is ID 15), never its place in the list (index 6 put Joker at (0, 0, 0), 2026-11-15); from a Palace save a `field` jump reaches that Palace's later fields without walking there (2026-10-28), but a jump into a story moment (a Palace afternoon into Leblanc's attic) crashed the game at the Work Desk: reach a menu from a save that stands there. `calendar` is the day-change animation, not a menu (it moved the date on). `state` ALONE in the file (answered on the key thread, no builtin): one `[BattleTest] state:` log line - screen (KeyHelp.Screen: field.town / dialogue / tutorial / publicshop ...), free, talk, prompt KIND:ID, field, choice and its options - what the capture tools (`place_light_capture.py`, `place_object_capture.py`) read before every press: Enter only on a dialogue / tutorial page, a choice left by stepping until the mod SAYS its leave option, Escape on another screen, a wait through scenes (they pressed Enter into the batting cages, the fishing pond and the burger shop before it, 2026-12-02). `date MONTH DAY SLOT` (SET_NEXT_DAY + the day change, RE §148: slot 3 afternoon, 4 after school = dusk, 5 evening = night) jumps to any date - FORWARD only (a backward jump left the calendar sliding for good), press through the slot's own chatter scene before the next line; the weather of each date: `tools\weather_dates.py [--code N] [--free]`; a weather on any day: `bit 0x40000011` rain / `12` cloudy / `13` snow (+ `bitoff` the last) then a `field` reload. Kaneshiro's encounter 275 downed half a level-20 party (2026-11-15). |
| F8 / F9 / the capture tools: THE TRAPS (moved from CLAUDE.md 2026-12-05, word for word; CLAUDE.md keeps the short list) | - F9 (`battle_test.txt`, the battle tester) and F8 (`event_test.txt`, the scene player; ONE press plays EVERY `MAJOR MINOR [name]` line in order, the name said before its scene, `#` skips a line - Haru's Hawaii afternoons, 2026-12-09; `scene_capture.py` writes one line): every line and example is TOOLS.md's battle tester row. Their traps: ONE battle a launch (after any F9 battle, and F8's last scene, the field never loads back; the second battle chained from there crashed the game, 2026-10-28); ONE `event` a launch (a second is lost and F9 stays "Busy.", 2026-10-22); a test that starts a story scene leaves F9 refusing ("Field: only where Joker can move") until it ends: `/close` and launch again (2026-11-28); a game over hangs on black: `/close` — pick a `battle E` the party can win (`database\tools\encounters.py <shadow name>`); a line after `field` runs only IN that field (a `batting` ran at Leblanc later and killed the game, 2026-11-26); a `field` jump into a story moment crashed the game: reach a menu from a save that stands there. In `field MAJOR MINOR ENTRANCE DIV`, ENTRANCE is the entrance's ID — the u16 at + 0x20 of its 36-byte entry in FBN block 4 (153_9's seventh is ID 15) — never its place in the list (index 6 put Joker at (0, 0, 0), 2026-11-15). `"shadows_ignore": true` (`ShadowsIgnore`) stands a Palace's Shadows still: on Haru's word (standing for Claude's own Palace tests, 2026-11-15), out of mod_settings.json (game closed) afterwards. - A tool that drives the game presses only by the F9 `state` line (screen, talk, prompt, an open choice and its options), never blind: a capture walked into the batting cages and stood in the burger shop's order (2026-12-01). F9 `date M D SLOT` jumps FORWARD only (a backward jump froze the calendar: closed); `weather_dates.py --free` still lists exam days (12/21); a jump past 12/24 plays the vanilla ending unless F9 first sets `confidant 35 10\|bit 3186\|bit 164` (Maruki; 12/24's own test; the third semester) - then January works (2026-12-03, SCHEDULER_12 `sdl12_24_PM_D`). People in a scene dress BY THE DATE: a scene recorded on a save of another season shows other clothes (Akechi's spring jacket for a January coat), and a city scene the date's sky and trees (Christmas Eve's evening is night, June has no blossoms; RE §147, §148c) - record on a QUIET day of the same kind: a jump runs that day's own events (8/21's deadline, a game over). A scene started by F8 draws no portraits and its card says "New ability: Unknown" - the jump's, not the mod's (Haru noticed, 2026-12-02). Stopping a queue (TaskStop) leaves its bash loop AND its scene_capture running: one pressed F8 into the next launch's load and crashed the game, one into another queue's recording - kill the whole tree by PID (Stop-Process on the bash and every python under it) and list what is left before a new launch (2026-12-03). - A test that replaces a boss's AI replaces ONLY that unit's: a second unit's AI feeds the battle's script, and the game ended every time (2026-11-30); a boss's HP phases go through the phase test, never damage. Queued test jobs go to ONE runner in a row: twice a "wait for X, then run" check matched nothing and started a second test beside a running one, which closed its game (2026-11-30). |
| `tools\encounters.py [shadow name ...]` / `--id 136 275` | THE ENCOUNTER TABLE for F9's `battle E`: each encounter's id, flags and Shadows (ENCOUNT.TBL + NAME.TBL section 3, RE_FINDINGS §55c). Pick one the loaded party can win: a game over in an F9 battle hangs (2026-11-15: 275 downed half a level-20 party; 47, one Jack-o'-Lantern, falls to one hit). Ids from about 600 up are story battles. |
| `frida\showtime_cycle.py LABEL "F9 lines" [SECONDS]`, `frida\showtime_hunt.py`, `frida\battle_capture.py NAME [s] [interval]`, `frida\capture_sheet.py FOLDER 0 34 1` | SHOWTIME RECORDER (RE_FINDINGS §88c): one load of slot 15 per pair (offers came only in the FIRST battle after a load) — close, host, load, F9 (`bit 11827|…` the members' joined flags, the pair's unlock flag from `Showtimes.Pairs`, `partyout` / `partyin`, `battle 47` a Jack-o'-Lantern), the hunt guards until "<member>'s turn. Showtime: Z.", records the animation to `screenshots\showtime\<LABEL>_<member>_<n>\` and presses Z; it answers an enemy's opening line; the cycle clears Reloaded's "Unknown Error" hang and retries once. Boss-type encounters (Shadow Naguri 744, Kamoshida 769) offered nothing in ten turns. |
| `frida\daychange_watch.py [seconds]`, `frida\ring_watch.py [seconds]` | READ-ONLY WATCHERS on Haru's running game, nothing pressed: the first waits for the day change (cldDayChange) and records 12 s of pictures + the panel's fields (+ 0x9963 mode, + 0x9980 card), the draw ALERT and date draw works and the new task names into database\screenshots\daychange_cap (it caught the calling card's day, RE §48c); the second prints a laid-out model's node-0 yaw and COUNT[163] on every change (the vault switch boxes, RE §125). Start them before Haru presses. |
| `tools\voice_cues.py` | VOICE MODE's list of the scene lines the game has no voice for (RE_FINDINGS §83): reads every English scene message's voice-play tokens and the scenes' voice banks (CRI ACB `@UTF` CueTable, English + Japanese + BASE, not the `_SE` ones) and writes `database\gamedata\event_unvoiced.txt` ("E108_001 *" = no voice bank; "E450_101 38 39" = those cues missing), playable scenes only (an `.EVT` exists). Its `utf()` / `cue_ids()` read any ACB (cue ids, names, lengths). Re-run after a game update. |
| `tools\scene_order.py [--until MM_DD] [--missing]`, `--logs`, `--check E107_001` | THE STORY'S SCENES IN ORDER (RE_FINDINGS §83): the calendar (`BASE\SCHEDULER\SCHEDULER_MM.BF`, per day and slot) and its field events, then the scenes other field / battle scripts reach; each one written / checked (nothing to show) / MISSING, "if" = inside a condition (may never play). Decompiled once into %TEMP%\p5r_scene_order. `--logs`: scenes the logs show played with no description. ⚠ It sees only calls BY NUMBER (not the Confidant ranks' CMM table, not variable calls): the full inventory is the shipped EVT list (`plans\2026-10-22-scene-gap.tsv`, RE §94). `--check`: a scene file's `^` / `@` lines replayed against its recording's lines.txt by the mod's own rule (and the timed ones in their place). Record a CHOICE's other branch with `scene_capture.py … --wait=6` and a helper pressing Down after the first option is spoken (the recorder's Enter after 2.5 s picks the first option). |
| `tools\scene_worklist.py [--write]` | THE SCENES STILL UNDESCRIBED as a work list (plan 2026-10-23-scenes-gap): the game's shipped EVT list (`plans\2026-10-22-scene-gap.tsv`) minus the scenes with a file, in recording order — Confidant ranks by arcana and rank (E7NN = arcana NN; _100 / _101 the two rank-10 versions), then spots, holidays, hangouts, daily life, story, third semester, test / system; marks JP (Japanese text only) and AKECHI-3RD (hangs out of order). `--write` saves `plans\2026-10-23-scenes-gap-worklist.tsv`. |
| `tools\through_exits.py [--write] [filter]` | THROUGH-EXITS (RE_FINDINGS §107d): real-world hits whose procedure (or one it calls) takes the player's handle and FLD_MODEL_SET_TRANSLATEs it, with no CALL_FIELD — Shibuya's ticket gates; `--write` → `navmesh\through_exits.txt` (27 rows; the mod keeps only the exits among them that join two islands). Uses `walkin_exits`' decompile cache. |
| `tools\movie_subs.py [BLOCK] [MOV064 ...]` | THE ANIME MOVIES' SPOKEN LINES from the game's own subtitle table in the DISK exe (RE_FINDINGS §106; block 6 = English, with "[car honks, tires screech]"; 42 movies, MOV001 - MOV067): what is said and when - read them before describing a movie (MOV064's talk was missed: its file has no stream). |
| `tools\walkin_exits.py [--write] [filter]`, `tools\movie_sheets.py --shots / --subs / --range MOV040 72 92 1.0` | NAMELESS WAYS OUT (RE_FINDINGS §78): every nameless hit whose hit-script procedure (HTB + 0x1C, decompiled from `FIELD\HIT\FHIT_*.BF`, cached in %TEMP%\p5r_fhit) holds one CALL_FIELD (major, minor, DIVISION); `--write` keeps the real world's …GOTO… procedures into `navmesh\walkin_exits.txt`. THE MOVIES (§77): `movie_sheets.py` demuxes a USM to IVF and DECRYPTS the video with the game's key (numpy), then ffmpeg draws contact sheets — every shot, or `--range` one frame every N s between two movie times (the movie's frame clock = the cue clock). |
| `tools\sheet_fit.py` (`fit 2 5 002_5_0 [row_x row_y]` / `survey`) | WHERE A WALK MAP LIES ON ITS MINIMAP DRAWING (RE_FINDINGS §108c): the walk map rasterised at 15.627 cm and correlated (FFT) against the drawing — the best origin and the share of ground on drawn pixels, against the row's; `survey` = every real-world row (flags bit 0 rows fit their own origin; 0x2 rows carry stand-ins). |
| `tools\roadmap.py` (`field 151 14 [div]` / `sheet 151 2` / `stats` / `chests` / `chest-icons`) | THE MINIMAP, decoded (RE_FINDINGS §64): a field's sheet, origin pixel and scale (px = row.x + X / 15.627), its FLOORS (height bands + the minimap's own titles, "Old Castle 1F"), its FOG AREAS (one flag = one explorable area, revealed by the sub-type-14 hit spots) and ICONS (chests, rare chests, safe rooms, locks, sealed doors, stairs, Will Seeds … named from the sprite comments) in WORLD units; `chests` = every Palace chest from FBN block 9 with its opened flag (FLDDNGPACK -> FLDOBJFLAG). Import it (`rows`, `groups`, `sheet_records`, `to_world`, `fbn_chests`, `chest_flags`) for offline work. |
| `tools\palace_objects.py` (`F151_014 [-v]` / `--stats` / `--write <file>`) | Palace NAMED OBJECTS (RE_FINDINGS §64f): the room models' props by their developer node names (sofa, chair, desk, pillar, statue, stairs …) + the field's placed furniture (FBN block 18, named by the object model's nodes), split / merged into single objects, kept at body height beside walk-map floor; `--write` makes the mod's `navmesh\palace_objects.txt` (rerun after changing NAMES / EXCLUDE or the walk maps). |
| `tools\modtests\` (`dotnet test database\tools\modtests -c Release`) | xunit tests of the mod's PURE files, compiled in by `Compile Include` (3D sound: `Hrtf`, `Spatializer`, `BeaconVoice`; `Bearing`, `WallSectors`, `CompassWords`), with a `Utils` stand-in (RE_FINDINGS §67). |
| `tools\hrtf_prep.py <D1.sofa> <out.p5rh>` | Builds the 3D-sound head file `p5r.accessibility\hrtf\ku100.p5rh` from SADIE II D1 (KU100, Apache 2.0): 44.1 kHz, minimum-phase 128 taps, ITD by cross-correlation, 5-degree grid, symmetric, loudness = the centre pan (needs numpy, scipy, h5py; RE_FINDINGS §67). |
| `frida\camera_watch.py keys / snap / diff / watch` | The field camera from outside (RE_FINDINGS §66): the camera keys' bindings, camWork snapshots and their float diff, live fields (tilt + 0x300, yaw + 0x304, the player-turning flag + 0x30C). |
| `tools\front_back.py [chrome.exe]`, `tools\kill_guarded.py <pid>` | Hand the front window back from Steam's Big Picture after a close, or from the game when a launch left it in front; kill a stalled game while guarding the front window (TOOLS "Learned 2026-10-17"). |
| `tools\layout_models.py F003_002`, `tools\placed_objects.py`, `tools\test_settings.py on\|off` | The real world's placed models ("layout of model" nodes: name, object model, position, the hours / weathers they show in); the shared placed-object collision for both walk-map builders (`build_navmesh.py --out <staging> [--objects]`); Claude's hidden test settings (the teleport) in the deployed mod_settings.json (§72). |
| `frida\cover_now.py [token]`, `cover_watch.py`, `cover_diff.py`, `cover_target.py`, `cover_table.py [table]` (the runtime cover tables: runtime id -> position, to match an id to the FBN entry), `keys_dump.py [key]` (every game action's live keyboard keys, or only those on one key: G = 38 Activity Log, 76 battle) | COVER (RE_FINDINGS §70): whether Joker hides, which cover and the selected jump target (ids resolved through the runtime cover table), optionally after pressing a server token; the cover words' changes; fieldWork changes around one key press. Read-only. walktest `--covers 151 14` lists a field's covers and whether open floor lies within 60 cm. |
| `tools\walktest\` (`dotnet run -c Release -- <dir> …`), `tools\field_spots.py F151` | The OFFLINE harness over the mod's own `WalkMap` source (RE_FINDINGS §57c): sweep every field (open ground / routes from the first entrance / islands; the overworld: ⚠ `WT_GLOB=F00?_*.tri,F01?_*.tri,F02?_*.tri` where a mode takes several patterns (`--openings` does) — `F0*.tri` also sweeps F050 – F095, about 480 Palace ROOM TILES that WalkMap.Floor assembles into Palace floors, never fields: the night of 2026-11-06's first town figures counted them), `--probe` one spot (its island, the target's, where they come closest and what is between), `--streets` (the street graph's names), `--reach 151 2 x y z` (every Palace action / door walkable from there), `--grid <sheet_floor> [x y]` (the map grid over one RMAP drawing, one character a square — the words checked against the drawing offline; `WT_GRIDWORDS=1` each square's words, RE §108a), `--act-reach [filter]` (each action's distance to its own ground, then the scanner's action walk rule old vs new from every action spot: what drops, on which island — RE_FINDINGS §79; `WT_ACTREACH=150` tries another reach), `--plan [filter]` (routes THROUGH climbs / jumps with the mod's `RoutePlanner`: per Palace field walk / via actions / none; the `<dir>` needs `navmesh\palace_actions.txt` next to the `.tri` files) and `--plan 151 1 x y z tx ty tz` (one plan leg by leg), `--regions 151 3 x y z [radius]` (the street-graph regions around a spot: kind, size, height span, neighbours by compass + rise, the line the mod's own `CorridorRules` says there, the stairs spots) and `--regions-stats` (junctions / dead ends, old rules → new, stairs spots, per Palace field), `--rooms 151 3 x y z [radius]` (the ROOMS of the island, WalkMap.Rooms.cs: peak clearance, levels, size, fill, radius spread, each opening, the line RoomRules says; `WT_DUMP=<file>` writes every cell with its room, and `tools\render_rooms.py <dump> <png>` draws it — rooms coloured, passage grey, doors red, stairs spots blue, north up), `--rooms-stats [filter]` (rooms, corridors, shapes, doors the cut separates, slowest island; `WT_ROOMCORE` / `WT_HOLE` override the cut's settings), `--cursor [filter]` (the MAP CURSOR, §71: each key held down every corridor of every Palace field — STUCK, zig-zag, sideways counts — and Shift through every room's way out; `WT_NAIVE=1` the compass-only cursor, `WT_TRACE="x z N"` one run step by step), `--corridor-sim 151 3 x y z tx ty tz [--walls]` (CorridorGuide's poll loop over a walk there and back, shuffling at every border: each line it would say), `--path 151 3 x y z tx ty tz` (a route's corners — waypoints for steering Joker live with `field_pos.py`) and `--walls 151 3 x y z yaw` (the four wall-sound quarters there: nearest wall + angle, straight-out distance), `--openings [filter]` (the OPENING WINDS on every floor: the routes P guides walked through `OpeningRules` — winds per 100 m and bursts of 3+ in 10 m; `WT_OPENV=1` each wind, `WT_MISSED=1` each real way passed in silence with its route and reason, `WT_ALONG` / `WT_QUIET` / `WT_WIDTH` / `WT_PAST` / `WT_WAY` / `WT_REALALONG` other numbers; in the real world the yardstick's real ways are the street graph's, and the RULES ask what the mod asks only with `WT_OUTDOORS=<file: one outdoor field id a line, from tools\outdoor_fields.py>` (outdoors the street graph, a room up to 400 m² the room cut, a big indoor space nothing — `WT_BIGINDOOR=streets` tries the street graph there); each field's line ends with its real ways told; plan 2026-11-05-opening-winds), `--openwalk 153 9 1017 x0 z0 x1 z1 …` (one walk along straight lines, 40 cm a poll or `WT_STEP`: every poll's eight readings, the armed ones, the winds and the "not told" reasons; `WT_STATE=1` each direction's line / farthest / ramp), `--scan [filter]` (the SCANNER's number against the real route from every entrance to every spot: the old walk number, the new `RouteDistance`, FindPath's route, gross errors and the flood's cost per field; 2026-10-27) and `--drawing [filter] [root]` (the MAP SCREEN's drawings, `MapDrawing`: rooms, doors, how many doors lead into another room, per sheet floor; `WT_ROOMDUMP=<file>` lists each room). ⚠ Before changing WalkMap, sweep with the old and the new code and compare field by field. `field_spots` lists a field's spots by kind with the right name table (sub-type 9 actions, 11 exits, 14 = minimap-reveal triggers; HTB +0x1C = the hit's procedure in `FIELD\HIT\FHIT_*.BF`). Palace DOOR destinations: `action_hits.py --write` decompiles `FIELD\DOOR\FDOOR*.BF` itself (cached in `%TEMP%\p5r_fdoor`). |
| `cursor_latency.py`, `say_latency.py` | Split a delay into the game's share (its cursor field changes) and the mod's (the `[Say]` line) — ⚠ the log file is written in batches, so for exact numbers add a temporary QPC stamp (`[SayT]`) and pass `--probe`; ms from each press to every `[Say]` line — time anything animated before shipping it (the City card was 1.1 s late). |
| `database\tools\rtti_vtables.py "<regex>" [slots]` | OFFLINE: MSVC RTTI class name → its vtable(s) in the disk exe (+ the first slots). The battle is a `btl::` class tree (`TargetSelect`, `SkillName`, `guiTalk`…): `python rtti_vtables.py "^(Gui\|TargetSelect)@btl@@$" 4`. Xrefs to a vtable = its constructor. |
| `boot_capture.py`, `state_capture.py` | `boot_capture.py <s> <dir>` = a TIMELINE of every task created / destroyed + a frame whenever the picture changes (start it BEFORE launching: it waits for P5R.exe) — found the boot, Confidant, library, reading, stats-star and day-change tasks; `state_capture.py <s> <dir> "TASK:off:type" …` = a screenshot on every state change of chosen fields (mapped LOGO_DRAW's states to screens in one boot). |
| `gsel_read.py`, `mission_read.py` | Prototypes: the generic select (§47d), the mission banner (§49). |
| `compass_capture.py` | Screenshots on every `[Nav] where:` log line — how the compass was calibrated against the minimap. The pattern (log line triggers a capture) suits any "what did the screen show when X" question. |

⚠ When three blind diffs miss a cursor, stop and decompile the screen's task (the skill cursor took one decompile).

## Game data and assets

| Path | What |
|---|---|
| `database\tools\fbn_dump.py`, `ftd_names.py`, `flow_builtin_addr.py` | Dump a field's triggers / entrances / NPC placements / hit definitions; read an FTD name table by id; **find any flowscript builtin's code address** (feed it to `BatchDecompile.py` with a `0x` prefix). |
| `database\tools\build_navmesh.py`, `gfs_collision.py`, `walkgrid.py` | Collision extractor, the batch that writes `p5r.accessibility\navmesh\*.tri`, a Python walk-grid drawer. |
| `database\tools\disasm.py <va> <len>` | Disassemble stubs Ghidra shows only as jump targets (jump tables, thunks). |
| `database\tools\CpkExtractor`, `BfDecompiler`, `BmdDecompiler` | CriWare CPK extraction (P5R decryption wired in); AtlusScriptCompiler wrappers with the `Persona5Royal` library (FlowScript / message decompile). Commands in CLAUDE.md → Build. |
| `database\tools\BfCompiler` (`BfCompiler.exe <in.flow> <out.bf>`), `database\tutorial\build_tutorial.py` | BfDecompiler's twin: a `.flow` + its `.msg` → a P5R BF (Version 3 big-endian; the libraries copied from the BF emulator). ⚠ A message page starts `[f 0 5 65278][s]` (the decompiler hides the F2 05 FF FF in `[s]`; with it written out SCRIPTTUTORIAL_SYSTEM_014 recompiles byte for byte). `build_tutorial.py` = the MOD'S TUTORIALS → `p5r.accessibility\GameFiles`: SYSTEM entry 15 + its three INIT\TTRTABLE.BIN chunks for the PAK emulator and its BF for P5REssentials (seen flag 0xF8 = dead DAILY tutorial 75's; spares 0xF9–0xFB). RE_FINDINGS §81. |
| `database\tools\flag_usage.py`, `database\tools\movable_collision.py` | `flag_usage` = every flag the game's scripts name in BIT_CHK / BIT_ON / BIT_OFF (constants folded through ADD and locals); its raw "any file holds this value" pass is too noisy to prove a flag free (§81). `movable_collision` (`--model M151_002`, `--field D151_001`, `--write p5r.accessibility\navmesh\movable.bin`) = the Palaces' MOVING collision: each animated collision layout model in each pose (only confirmed animation key types), placed by the rule measured live (§82); walktest `WT_POSES="151 1 82:0"` builds a field with those poses offline. ⚠ Since the drawbridge fixes (2026-10-27, §107c) `--write` yields 132 models, but movable.bin ships 80 (the old 77 + the bridge's 3): write to a scratch file and add a model only after its fields are swept old-vs-new (`WT_POSES`, every pose) — an unverified model can wall off a way. |
| `database\tools\ArcExtractor.py`, `ArcSurvey.py` | ARC container tools (verify P5R's arc variant before trusting output). |
| Baked art (DDS / SPD) | Pillow opens P5R's DDS directly; an SPD holds DDS blobs — find `b"DDS "` and open from there. Render and READ baked text before authoring it (poems, titles, §47c / §49). |
| `database\tools\persona_render\` (Persona looks, 2026-11-05) | `model_ids.py` = which model the game draws for each Persona and enemy id (UNIT.TBL section 4; RE_FINDINGS §118) → `database\gamedata\look_models.txt`, `--worklist` = each model with its names. `render_all.py --models PS0201,EM0006 | --all-personas | --all-enemies [--force]` = one 1024² SHEET per model (front, three-quarter, back, head close-up; posed with its battle idle) in `database\screenshots\looks\`, Blender in the background, no window (`render_model.py` is its Blender side). Blender 4.2.23 LTS and the add-on BlenderToolsForGFS v0.3.1 live in `D:\Downloads\persona_render\` (the add-on is loaded by sys.path; nothing installed into Blender or AppData). ⚠ The sheets show base colours only (no glows, no shader effects); ENEMY models render with texture alpha ignored (their alpha is not transparency). |
| `database\cpk_listings\*.txt` | Full file listings of all 5 CPKs (path + size per line) — grep before touching the 74 GB tree at `D:\P5R_Extracted\`. |


# Build, deploy, verify and drive — the full reference

Moved here word for word from CLAUDE.md on 2026-10-17, when CLAUDE.md was trimmed to its rules and commands.
A moved section's "above" / "below" can point at a section that now lives in another note: `database\CODE_MAP.md`,
`database\RESEARCH_METHODS.md` or `database\TOOLS.md`.

## Build / deploy / verify (there are NO automated tests — Haru playing IS the test)

```powershell
# Build = deploy. OutputPath is $(RELOADEDIIMODS), set machine-wide, so this writes
# straight into D:\H I O\persona 5 royal mods\Mods\p5r.accessibility\ — no copy step.
& "C:\Program Files\dotnet\dotnet.exe" build `
  "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\p5r.accessibility\p5r.accessibility.csproj" `
  -c Debug --nologo -v minimal
# COMPILE-CHECK while the game runs (it locks the deployed DLL): the same with `-o <scratch dir>` — nothing deployed.
```

  ⚠ Do not also redirect `BaseIntermediateOutputPath`: the project then globs its own
  `obj\*.cs` and fails with duplicate-assembly-attribute errors.

- **A locked-DLL / MSB3027 build error means the game is still running.** Never work around it for a DEPLOY: the game
  restarts after every deploy. Claude may close and relaunch it (rule 11, `reach_camp.ps1`) — ASKING first when it is
  Haru's game (below); say in the report what unsaved progress was lost. **Batch work so the game restarts once:**
  investigate and compile-check with the game open, then one close, build, verify, relaunch.
- **SHA256-verify both sides before telling Haru to relaunch** (the P4G "DEPLOY MATCH" rule):
  compare `$(RELOADEDIIMODS)\p5r.accessibility\p5r.accessibility.dll` against
  `p5r.accessibility\obj\Debug\p5r.accessibility.dll`.
  The SDK writes the git COMMIT into the DLL (`AssemblyInformationalVersion` "1.0.0+<sha>", obj\Debug\
  p5r.accessibility.AssemblyInfo.cs): the same commit builds the same hash, a new commit (a merge, a docs-only one)
  another — same code, new hash (2026-10-26: B9BBA3FA = 1b76365, 2BA5767D = its merge cde9e49).
- **Measuring how heavy the mod is** (the full review, 2026-10-26; its numbers: `plans\2026-10-26-full-review.md`): the
  SAME spot each time — slot 10 (Aiyatsbus Area 4's rest area, load only), Joker standing, the same view — 60 s in the
  field, 45 s with the camp menu open, the game behind Haru's windows through the background host (`launch.py 10 keys`);
  while it runs: `python database\tools\perfprobe.py <label> <seconds> <scratch dir>`. WITHOUT the mod: back up
  `D:\H I O\persona 5 royal mods\Apps\p5r.exe\AppConfig.json`, set its `EnabledMods` to `[]` for one launch (nothing
  speaks then: drive the title by `frida\screenshot.py`), and put the file back byte for byte. Reading it: the mod = the
  coreclr.dll threads (after the fixes ~6 % of one core in the field, ~1 % in the menu; the one hot thread is the audio
  mixer, its voices that sound); the process total swings a few points run to run with the game's own threads; frames =
  `stats.dinputCalls` per second; the graphics card sets them, with or without the mod.
- Release/trimmed publish: `p5r.accessibility\BuildLinked.ps1`.
- The mod is enabled in `D:\H I O\persona 5 royal mods\Apps\p5r.exe\AppConfig.json`
  (`EnabledMods`). ⚠ The launcher also has stale `p5r.exe_dup*` app entries with no mods —
  the real one is `p5r.exe`.
- Dependencies are auto-loaded from `ModConfig.json`: `reloaded.sharedlib.hooks`,
  `Reloaded.Memory.SigScan.ReloadedII`, `p5rpc.modloader`, `p5rpc.lib`.
- **Verification loop:** deploy → Haru plays and reports what they HEARD → read the live
  Reloaded log yourself (newest file in `%APPDATA%\Reloaded-Mod-Loader-II\Logs\`, readable while
  the game runs; Haru may also paste one into `database\log.txt`) and the game's memory with the
  `database\frida\` tools. `Config.DebugEnabled` defaults to **true** so `LogDebug` lines actually
  land; it once defaulted to false and silently threw away a whole session's diagnostics. Always
  locate the startup banner first; log lines from removed code mean a stale DLL is running.
  ⚠ The log is UTF-8: PowerShell's `Get-Content` without `-Encoding UTF8` (and `drive.ps1`'s echo)
  shows "Café" as "Cafأ©" / "Caf�?" — a display artefact, not a mod bug; `tail` in bash reads it right.
- **HARU'S PC LOADS RELOADED FROM THE GAME ITSELF (since 2026-12-06, the installer's Steam start, `plans\2026-12-06-installer-options.md`):**
  the game folder holds `wininet.dll` (the Ultimate ASI Loader) and `Reloaded.Mod.Loader.Bootstrapper.asi`; Reloaded's entry for the game
  says `DontInject: true`. So Steam's Play starts the mod, and `launch.py` / Reloaded's launcher start the game WITHOUT injecting - the
  log says "Loaded via: ...Bootstrapper.asi" (checked: the launch reached the field). Reloaded's console is OFF (`ReloadedII.json`
  ShowConsole false: no console window at all; the logs are written the same). ⚠ Never put the loader in as winmm.dll: Steam's overlay
  imports winmm.dll and carried it into the game's crash reporter, which started Reloaded with a console and held the game. Logs are
  named in UTC (03.38 = 06:38 here); a log "~ crashpad_handler.txt" means Reloaded got into the crash reporter again. The old entry and
  settings: `scratchpad backup_steamstart` (session 2026-12-06).
- **Claude's verify loop WHILE HARU USES THE PC — the background control server** (`D:\Downloads\game-remote-server`,
  README there; how it was found: RE_FINDINGS §65). The game runs behind Haru's windows and never pauses:
  ```powershell
  # 1. (pad only) a virtual pad must be plugged in BEFORE the game starts:  PadDriver.exe serve   (hidden)
  # 2. the host, as a BACKGROUND command — it waits for the game's window, then serves http://127.0.0.1:8765
  python -u D:\Downloads\game-remote-server\remote_host.py --exe P5R.exe --auto
  # 3. launch → Thieves Guild "No" → title → Load Game → slot N → field; every step waits for the mod's spoken line
  python D:\Downloads\game-remote-server\games\p5r\launch.py 3 pad        # or: keys (keyboard scancodes, no device)
  # 4. press and listen in one call: the answer's "said" = the lines the mod spoke meanwhile (= the [Say] lines)
  curl "http://127.0.0.1:8765/do?t=y+wait:500+down&settle=1200"
  #    pad: a b x y up down left right lb rb lt rt start back, stick:lx,ly:ms, paddown:lt / padup:lt (the Third Eye)
  #    ⚠ THE MOD'S PAD LAYER (PadKeys, 2026-10-26) never sees the server's pad: the host answers the game's XInputGetState
  #    itself, past the mod's hook. To test it: `PadDriver.exe serve` before the launch, the host with
  #    `--parts query,wndproc,keyboard,keys,tolk,trace` (no pad), and PadDriver tokens — `PadDriver.exe chord:lt+a:200`,
  #    `chord:lt+rs=32767,0:300` (the right stick), `chord:ls+rs:200`; the [Say] lines from the log.
  #    mod keys (virtual-key, hex): vk:DD = ], vk:DB = [, vk:BB = =, vk:BD = -, vk:DC = \, vk:50 = P, vk:08 = Backspace,
  #    vk:BC = , (where am I), Shift: vkdown:10+vk:BF+vkup:10;   game keys (scancode, hex): dik:1C Enter, dik:01 Esc, dik:0F Tab, arrows C8 D0 CB CD
  # 5. /off = hand the game back (it pauses behind; the host stays attached, /on resumes), /close = close the game
  #    ⚠ /close ends the host too: start a new one before the next launch.py, or the game starts with no host (2026-11-12)
  ```
  A deploy still needs the game closed: `/close` (it hands the front window back after Steam's Big Picture pops up),
  build + DEPLOY MATCH, then steps 2–3 again. `screenshot.py` works as before. ⚠ Behind another GAME the game crawls
  (7–9 frames a second): no long tests while Haru plays something else.
  **What reaches what (moved from CLAUDE.md, 2026-11-03; each cost a test that tested nothing):**
  - `dik:` keys reach the GAME only, `vk:` keys only the MOD (its GetAsyncKeyState): a mod reaction to a game key needs both,
    `vkdown:27+dik:CD+wait:250+vkup:27` (a Tycoon arrow test pressed `dik:` alone, 2026-10-22).
  - The server's PAD never reaches the mod's pad hook (the layer test: step 4's note above), nor do its `dik:` keys reach the
    mod's DirectInput hook: a pad-to-keyboard switch can't be tested through the server (2026-10-26).
  - With the host attached a REAL key does not reach the game either (a PadDriver scancode key moved nothing, 2026-11-01): what
    InputBlock hides is tested with PadDriver's `chord:lstick=x,y:ms`.
  - A bare `dik:` tap can be LOST on a menu: two N presses in a row (the camp's party toggle) toggled once, and a snapshot diff
    between them showed nothing. Hold a menu key 120 ms (`dik:31:120`) and check the screen after it (2026-11-04).
  - The server's `rb` pad token can stay HELD: the battle's targets kept cycling by themselves, four lines a press, until
    `padup:rb` (2026-11-06). Its pad is no stand-in for a player's: the RB that left Haru's command screen at step 16 did not here.
  - In battle, Guard asks "Guard?": `dik:2E` (C) opens it, Enter (`dik:1C`) confirms; a second C closes it (2026-11-06).
  - In battle's command menu on the keyboard, Attack is Space (`dik:39`) and Rush is Tab (`dik:0F`): Enter does nothing there - 30
    Enters sat on "Queen's turn" (2026-11-15). F8 (the scene player) is `vk:77`; `vk:76` is F7 and does nothing (2026-11-15).
  - `launch.py` is run ONCE: run again to read what it printed, it walks its menu steps over the loaded game (a second run
    pressed keys at the Airsoft Shop, 2026-11-27). Filter its output the first time (`| grep -v "host:\|agent:"`).
  - A script that waits through a scene must also answer the line ALREADY on screen when it starts (the newest `[Dialogue] text`
    among the log's last lines): it missed one twice and waited minutes (`scratchpad scene_wait.py`, 2026-11-06).
  - With no `setup_done` in mod_settings.json (an older backup restored, a fresh install) the SETUP WIZARD opens over the title
    and `launch.py` stops at "title cursor not on Load Game": Escape it with `vkdown:1B+wait:80+vkup:1B` (it hears `vk:` keys
    only), then drive the title with `dik:` keys (two launches, 2026-10-29).
  **Learned 2026-10-17 (an FE3H session drove Eden at the same time):**
  - ⚠ ONE PORT PER HOST. The Eden host (`eden_host.py`) also serves 8765; a second host on the same port starts without an
    error, but every call goes to the FIRST one (P5R's launch talked to Eden's host — it refused the press). Check
    `curl -s http://127.0.0.1:8765/stats` first; when anything answers, run P5R's host with `--port 8766` and
    `launch.py <slot> keys 8766`. Both games run fine side by side (P5R slower).
  - ⚠ NEVER kill a host that is attached (`taskkill /F` on remote_host.py): the game died with it. Close through the
    host's `/close` (or `/quit` to leave the game running). ⚠ `/quit` on a game the host's `launch.py` had started CLOSED it (2026-11-15,
    no crash logged): to change a host's parts on a test game, `/close` and launch again.
  - ⚠ An AUTO WALK or DRIVE test needs the host WITHOUT its pad part (`--parts query,wndproc,keyboard,keys,tolk`): the pad part answers the
    game's pad read itself, past the mod's hook, and the fed stick never arrives - the walk logs "moving 0.0 m/s" and ends stuck (2026-11-15).
  - ⚠ `/close` does not always keep Big Picture out of the front: twice it took the front as the host finished. Run
    `python database\tools\front_back.py [chrome.exe]` after a close (hands the front from Big Picture back to that
    process's newest window). A stalled launch (P5R ~43 MB, no window, the host gives up "no game window"):
    `python database\tools\kill_guarded.py <pid>` (kills it, hands the front back for 12 s).
  - `launch.py` drives a P5R that is already running (it skips the launch).
  - `launch.py` always answers the network question ("Thieves Guild … connect?") NO. ONLINE (Network Fusion needs it):
    `python database\tools\launch_online.py [slot] keys` — the same launcher, that one answer patched to Yes in memory.
  - ⚠ RELOADED'S "Oh Noes!" (2026-10-21; seen 4 times since 10-20): "Failed to Load Reloaded-II … IP relative memory operand is
    too far away" (its own ProcessExitHook) — then its launcher sits on an "Unknown Error" window (`Get-Process Reloaded-II`,
    MainWindowTitle) and every NEXT launch hangs after FileEmulationFramework (P5R ~46 MB, no window). Close that launcher
    (`CloseMainWindow`), `kill_guarded.py` the hung P5R, launch again: it worked at once.
  - ⚠ The host gives the game back after 100 MINUTES on its own ("100 minutes are up"): a running recorder then dies
    (connection refused) and the game shows "Connection with device lost" (Enter dismisses it). Start the host again — it
    attaches to the running game — before each long batch (2026-10-19 night).
  - Steering Joker by keys from outside: `field_pos.py`'s `read()` for the position, `walktest --path` for waypoints, the
    camera held north (W north, S south, A west, D east), `dik:<scancode>:<ms>` presses; check the PROMPT before Enter (a
    Shadow next to a door turns "Go to" into "Ambush").
  **Learned 2026-10-19 (behind osu!, slots 6 / 5 and a New Game):**
  - An Enter during an anime MOVIE PAUSES it (MOV001 stood on frame 630 — `frida\movie_watch.py` shows it); the next press
    resumes. Wait movies out without pressing.
  - `launch.py` only LOADS a save. A New Game: its steps up to "Press any button" (copy them), then at the title move by
    what is said (left from Load Game: New Game, Config, ????) and Enter; the voice language, the disclaimers and
    "I agree." follow, then Igor and MOV001. The difficulty list comes later, in the interrogation room.
  - The keyboard keys in battle (`frida\keys_dump.py` lists them all): Q the enemy panel (K / L move its rows), E the
    Persona's skills, R Items, F the gun, Tab Rush (and the Hold Up's All-Out), Enter / Space confirm, Escape back.
  - Between runs: the hardware-error count (Haru, 2026-10-19, after the GPU slot's crash of 2026-10-18; a rise = stop and
    tell Haru): `Get-WinEvent -FilterHashtable @{LogName='System'; ProviderName='Microsoft-Windows-WHEA-Logger';
    StartTime=<the last check>}`.
  - Pad only: `PadDriver.exe serve` before the game starts. `/off` hands the game back (it pauses behind), `/on` resumes,
    `/close` closes it, `/quit` leaves it running.
  - The game's anime OPENING plays after the boot logos when nothing is pressed (after the Thieves Guild "No") and when the
    "Press any button" screen is left idle (Haru) — `launch.py` / a New Game copy press a button every 4 s while waiting
    for "Press any button" and SKIP it. To capture it: Escape from the title menu back to "Press any button", then
    `movie_watch.py` + `burst.py` started together, nothing pressed.
- **Claude's own verify loop with the PC to itself (Haru asleep or away, rule 11):**
  ```powershell
  # close the game → build + DEPLOY MATCH → launch → Thieves Guild "No" → movie → Load Game →
  # slot 3 → Yes → Y (camp open). Each step waits for the mod's own [Say] line, so a wrong
  # screen stops the run instead of pressing blindly. -NoDeploy skips the build, -NoCamp stops in the field,
  # -Slot N loads another slot (default 3). If it times out waiting for "Thieves Guild" with the
  # log stuck at mod loading (P5R ~47 MB, no CPU), the launch stalled: Stop-Process P5R and rerun
  # with -NoDeploy (the deploy already matched).
  powershell -ExecutionPolicy Bypass -File database\tools\reach_camp.ps1 [-NoDeploy] [-NoCamp] [-Slot N]
  # a key PadDriver has no token for (e.g. Numpad 1 = vk 0x61, scancode 0x4F), without restarting the pad server
  powershell -ExecutionPolicy Bypass -File database\tools\sendkey.ps1 0x61 0x4F
  # press pad tokens, then print only the [Say] / error lines the mod logged meanwhile
  database\tools\drive.ps1 "down wait:600 a wait:2000"
  ```
  PadDriver has no I / J / K / L tokens (the battle panel keys): `sendkey.ps1` with I 0x49 0x17, J 0x4A 0x24,
  K 0x4B 0x25, L 0x4C 0x26. Keys HELD TOGETHER (the Third Eye while walking): `python database\tools\keyhold.py
  down:1D wait:1200 down:20 wait:3000 up:20 up:1D` (keyboard scancodes; the pad's LT + keyboard keys do NOT combine —
  Joker did not move). Walking with the Third Eye held is slow, and Shadows catch him: Rush (Tab) ends a fight. ⚠ Read the `[Say]` before every confirm press: the scanner lists NEAREST first, so a
  scripted `]` + Backspace can pick another target — one such run in the Velvet Room sent `a` presses into Igor's
  fusion menus.
  Haru's saves (2026-09-28; ⚠ since 2026-10-26 slot 3 holds Haru's NEW GAME: never touch it): slot 6 = their Palace save (Kamoshida, West Building
  safe room; slot 4 an older one). Save over a slot ONLY when Haru allows it, and say where it now loads in the report;
  to keep Haru's unsaved progress before a deploy, save to an EMPTY slot (a safe room's Start menu in a Palace).
  ⚠ **Before pressing anything, make sure Haru isn't playing.** If `P5R.exe` started after your
  last deploy and the newest log shows fresh `[Say]` lines, it is Haru's game: timing presses once
  sped through Haru's own library scene. Ask before closing or driving it.
- **Haru's play sessions are the scarce resource.** When something resolves wrongly, make the
  probe MEASURE its own error and log the answer (deltas, candidate formulas, raw bytes) so one
  session settles it — do not guess-and-ask-again. Remove the probe once it has answered.

```powershell
# Extract a CPK (P5R decryption is wired in — without it CRILAYLA entries hard-crash)
database\tools\CpkExtractor\bin\Release\net9.0\CpkExtractor.exe <in.cpk> <outDir> [pathFilter]
database\tools\CpkExtractor\bin\Release\net9.0\CpkExtractor.exe --list <in.cpk> [pathFilter]
database\tools\BmdDecompiler\bin\Release\net9.0\BmdDecompiler.exe <in.bmd> [out.msg]
database\tools\BfDecompiler\bin\Release\net9.0\BfDecompiler.exe  <in.bf>  [out.flow]
```
## Recording scenes (moved from CLAUDE.md, 2026-10-24: the scene work is done; these are its traps)

- The descriptions (`database\scenes\*.txt`) are DONE (Haru, 2026-10-24; the backlog: `plans\2026-10-23-scenes-gap-ledger.md`).
- A scene the game plays with NO id (the Velvet Room's executions) is known by its file, event_proc + 0x0C (RE_FINDINGS §80).
- A scene names a character as the game's speaker label does AT THAT SCENE (the event's BMD speaker table: "Sakamoto" until E124_001).

Cutscene descriptions (`database\scenes\*.txt`): anime movies OFFLINE (`tools\movie_sheets.py`), in-engine scenes LIVE
  (`frida\scene_capture.py`, then `tools\scene_sheets.py`) — the commands in TOOLS.md, the method in RE_FINDINGS §80, §83.
  ⚠ Work in STORY order from `tools\scene_order.py` (the game's calendar), never by scene number: the story borrows scenes
  from other ranges (six prologue scenes were missed, 2026-10-20). What shows WITH a line is `^` (said first), after it `@`.
  Out of story order, a calling-card scene hangs after its last line (the recorder says "stalled"; the scene is already
  whole: `/close`, relaunch, go on) and a scene right after a boss fight ends the game a minute later: record a battle's
  scenes LAST in a batch (RE §83; five restarts, 2026-10-21). Scene files reach the mod folder only with a build.
  ⚠ `scene_order.py --missing` sees only scenes the scripts call BY NUMBER: Confidant ranks (the CMM table) and variable
  calls are invisible — the inventory is the game's shipped EVT list (`plans\2026-10-22-scene-gap.tsv`; "all done" was
  wrong by ~670 scenes, 2026-10-22). ⚠ Never anchor on a CHOICE's own text: the mod matches dialogue lines only (ten
  silent cues, RE §94). A scene with variants (girlfriend, guest, party, shift, romance) gets cues every variant shares.
  ⚠ A recorder runs ONLY as a background command, after checking no other `scene_capture.py` runs (`Get-CimInstance
  Win32_Process -Filter "Name='python.exe'"`): one started with `( … &)` ran unseen, two pressed Enter, one crashed (2026-10-23).

## The test player and the sweeps (the night of 2026-11-02; `database\tools\player_run`)

A game driven through the background server by what a player has, with Shadows paused by `frida\shadows_off.py`. Tonight's 14 bugs came from it; RE §112 tells them.
- `bash run_sweep.sh <slot> <out> --bot <minutes>`: load a slot (retrying the known launch hang), then `dungeon_bot.py`: U, Backspace, Enter, V, the battle keys; it logs every hop and stops when U names one target five times. That stop is a bug or a puzzle: read the last hops.
- `bash run_sweep.sh <slot> <out> [--actions | --only-actions --teleport] 151_1 151_2 ...`: `palace_sweep.py`, every row of the lists walked, per field by F9, counting which end with the prompt. Needs `event_test` and `test_no_fog` in mod_settings.json before launch. It opens a shut door the walk stops at, so a door that leads out of the map shows as TIMEOUT: not the mod's.
- `hide_test.py` every hiding spot: the walk, the game's target, Space. `row_probe.py "Climb 1" [taps]` one action row by teleport, then small steps. `hook_probe.py` the hook panel per step. `door_dump.py` / `hook_dump.py` what the game holds now. `walk_row.py <field> <tries>` walk the selected row to a field, pressing Enter on prompts. `stick_test.py` the real stick (PadDriver; the host without its `pad` part). All run from this folder, game up.
- ⚠ Slot 13 is the checkpoint these use for the Tower: Claude's, overwrite it only after reading "Slot 13" in the list; the overwrite question opens on No.
- **The city sweep** (`palace_sweep.py --city`, the night of 2026-11-15): the real world's categories, a field may name its division (`3_2_1`),
  the host WITHOUT its pad part. ⚠ Leave out the interiors that open a menu on entry (Kichijoji's Darts & Billiards 5_2, the jazz club 5_3):
  the sweep's free() presses Tab and Enter, which started a darts game, and every later F9 jump was refused until the game was closed.
- **The stick walk against the rail** (plan `plans\2026-11-12-stick-walk.md`; ⚠ the rail and its `stick_walk` switch were REMOVED 2026-11-15 -
  a rail run needs a build from before, main 6afac9a7 the last): the same fields swept once per walker, each from its own launch
  (`scratchpad night_keys.py rail|stick` set `stick_walk` before it; the walker was read at the mod's start), then `python sweep_compare.py
  <rail.txt> <stick.txt>`. ⚠ Run BOTH with `--fresh` (an F9 jump to the field's entrance before every row): without it the rows follow on from
  wherever the last walk ended, and a walker left at a shut door answers "Door, here." for every row behind it — a walk that never happened,
  which the night of 2026-11-13 counted as reached (the rail's 154_2: 1 of 26). sweep_compare now lists a "here" row against a walked one as
  "not compared", never as worse or better.

## Battle moments: capturing a battle's cutscenes and a boss's skills (`database\tools\battle_moments`, 2026-11-29/30)

- `battle_moments.py` extracts every cutscene call of the decompiled battle event scripts (scratchpad `flow_battle\EN\BATTLE\EVENT\SCRIPT`)
  into JSON; `capture_list.py` adds the boss's death (999). A script that sets its cutscene numbers at run time (`LOAD(enc, sVar0)`: the
  gatekeepers, most Mementos targets) gets its list from its cutscene FOLDER instead (`folder_list.py`: BASE\BATTLE\EVENT\BCD\<script>\<n>),
  and `scene_map.py` tells which number plays under which line through its helper procedures.
- `battle_test_script.py on <dir> <json>` = a TEST-ONLY replacement of the battle's event script (deployed mod root, P5REssentials) that
  plays every cutscene at the battle's start, each after a "Test: Cutscene E N." line; `ai <ENEMY dir> <unit> ACT...` = the boss's AI
  doing the listed skills in turn (`675:x` anyone but Joker - attacks only; a BUFF aimed so ended the game twice: `rnd` / `mine`; `620:240`
  a unit by id). ALWAYS `off` after; `status` must say "off".
  ⚠ Replace ONLY the unit whose skills you want: a second unit's AI often feeds the battle's event script (Maruki's turns set the
  params 0358 reads; the god's arms are suspended / resumed by the god's own AI) - replacing it ended the game after one skill, every
  time (2026-11-30). `patch <ENEMY dir> <unit> "<line>;;<line>"` puts lines at the top of the boss's REAL AI instead
  (night_skills: `UNIT=PATCH:<file>`). A boss that changes form or calls parts by its HP: the PHASE TEST below.
- PHASE TEST (2026-11-30): `phase_test.py on <flow_battle> SCRIPT CLOCK [UNIT ...] --enc N` turns every HEALTH check above 0 % of the
  listed AIs (AI_CHK_MYHP / FRHP / FRIDHP) and of the battle script (AI_CHK_ENIDHP / ENHP) into a TURN COUNT, highest threshold first:
  each listed AI counts its own actions into a global none of the battle's scripts touch (`--enc` names the encounter so its other
  units' AIs are scanned too), or, when all 32 are used (the god of control), sets story flags 12800+ (unused by every script) from a
  free local param. The battle script heals the party at every action's end (RECOVERY_ALL) and the party guards. The boss's own AI and
  script then play every phase in order. `night_phases.py 9 "ENC|SCRIPT|CLOCK,UNIT...[|battle_live record args]" ...` runs them in
  a row (kept as `battle_live\<enc>_phases`). Traps: EVERY listed form counts (Shido's lion stops acting once the Wings come: a count
  kept by the lion alone froze there); a 0 % check (a death) is kept, so a phase that waits for a PART's death (Kamoshida's trophy,
  Madarame's paintings, Okumura's robots, Sae's first form) loops with the party guarding: such a job attacks first
  (`--keys dik:39,dik:1C --aim <name> --aim-off <line> --then-keys dik:2E,dik:1C`); stop a run by killing its `battle_live.py record`
  once the last phase is in (the runner then closes the game and turns the test off).
  A STRONG JOKER for a wave fight (Haru's idea, 2026-11-30): the F9 tester's `persona ID LEVEL [SKILL]` (Izanagi-no-Okami 360, Myriad
  Truths 713) through `--pre persona+360+99+713`; `--skill-pick Myriad.Truths --guard-who Mona,Panther,...` (only Joker acts - the
  others scrolling their lists made every turn ~10 s slower), `--attack-on RE` (plain attacks from a line on: a boss worn down slowly
  so its HP skills come), `--guard-on RE` / `--drive-on RE` (guard and back), `--down RE` (a choice's wrong answers), `--gate COND`
  (count only while a hidden form is out). A unit whose checks are on ANOTHER unit's health (the god's arms: AI_CHK_FRIDHP(239, 70))
  is listed too, or it waits for good.
- PERSONA SKILL LOOKS (2026-11-30/12-01): `skill_jobs.py [ID ...] [--first F9LINE ...]` makes night_phases jobs that give Joker a
  level-99 Valkyrie (19) carrying six skills (the F9 tester's `persona` + `skill` lines) in the god's battle held in its first phase;
  `battle_live --skill-pick` casts each named skill once in turn (then repeats). `skill_sheets.py <out> <recording ...>` draws 12
  pictures per skill from its first "Joker used X.". `cmm_skills.py` reads the confidant skill table from a running game (the third
  awakening's skills); `awaken_owners.py` evolves every member (F9 `evolve N`) and reads their Personas. One launch = 6 skills, ~7 min.
  F9 lines for any member (2026-12-01): `skill MEMBER PERSONA SKILL` / `unskill MEMBER PERSONA SKILL` (ADD_ / REMOVE_PERSONA_SKILL,
  member 1 = Joker; an awakened Persona holds 8, so one goes first) - Haru's skill-test setup: Valkyrie 99 with six described
  skills, members 2 - 6 evolved, each with their awakening skill (scratchpad skill_test_battle_test.txt, checked by memory read).
- PICTURES OF PIECES AND CARDS (2026-12-01, the attic, RE §147): `blender -b --factory-startup --python tools\place_render\obj_render.py --
  <out.png> <M003_NNN.GMD>` renders one field model alone from four sides (unlit textures; a 2 x 2 x 2 placeholder at the origin is
  left out of the frame); `python -X utf8 tools\place_render\obj_tex_sheet.py <out.png> 071 139 ...` puts a field-3 model's own
  textures on one sheet (their names often say what the piece is); `python -X utf8 frida\model_dump.py [out.txt]` lists every model
  the running game has loaded (kind, resId, major_minor, anim, flags; read-only). A CONFIDANT CARD: play the Confidant's event with F8
  (`scene_capture.py "722_42=confidant 33 3"`: its CMM_RANKUP shows the card; never CMM_RANKUP from F9 - it waits outside an event);
  the recorder's clock stops while the card is up, so take its screenshots from a watcher on the mod's log ("Rank up. Confidant").
- Unattended: `night_capture.py 9 ENC:SCRIPT ...` (one launch each from slot 9: on, host, launch, `battle_live.py capture`, close, off;
  a launch hung near 43 MB is killed and retried) and `night_skills.py 9 "ENC|UNIT=ACT,...|..."` (the same with `battle_live.py record`,
  the party guarding; kept as `battle_live\<enc>_skills`). `capture_sheet.py` draws a capture, the scratchpad's `skills_sheet.py` a skill
  recording; `check_battle.py <file> <dir>` checks every anchor (only in that battle's own text, names its text holds).
- ⚠ DISK: one capture is 0.3 - 1 GB of pictures. The night of 2026-11-30 filled C: to 0 MB (a commit failed to write its lock): the
  WHOLE `database\screenshots` folder (177,114 files, 65 GB) now lives on D:\P5R_Access_screenshots behind a junction at the old path
  (Haru's yes, 2026-11-30), and night_capture stops below 5 GB free on C:.

## Save slots (moved from CLAUDE.md, 2026-11-01; Haru saves too, so the load list is the truth)

The rule is in CLAUDE.md: slot 1 is never touched, every other slot may be loaded, Claude saves only into 12, 13 and 14 (Haru, 2026-11-02: "you can overwrite slot 12 13 14 as you want"). No slot is empty.

THE LOAD LIST AS READ 2026-11-15 night (`launch.py 99 keys` walks the whole list and loads nothing: no slot 99, so it stops before
confirming; `/close` after). Re-read it before relying on a slot: Haru saves into any of them, 13 and 14 included.
| Slot | What the list says | Whose |
|---|---|---|
| 1 | Wed July 27, Afternoon, Leblanc, level 33, 46 h 21 min, Normal | Haru's live game: NEVER touched |
| 2 | Wed May 4, Evening, Leblanc, level 12, Easy | Haru's earlier playthrough, load only |
| 3 | Tue July 26, Afternoon, Futaba's Palace, level 31, Normal | Haru's, load only |
| 4 | Mon April 18, After School, Kamoshida's Palace, level 11, Easy | Haru's, load only |
| 5 | Sun April 24, Afternoon, Leblanc, level 11, Easy | Haru's, load only |
| 6 | Mon April 18, After School, Velvet Room, level 11, Easy | Haru's, load only |
| 7 | Tue July 26, Afternoon, Futaba's Palace, level 30, Normal | Haru's, load only |
| 8 | Thu May 5, Evening, Leblanc, level 12, Easy | Haru's May 5 Den copy, load only |
| 9 | Tue July 26, Futaba's Palace (a copy), level 33, EASY; Joker's Odin with Null Phys / Fire / Ice / Psy / Nuke (ShrineFox menu, that launch only); party Joker / Morgana / Ann / Makoto | CLAUDE'S boss-test save since 2026-11-29 (Haru: "save in slot 9 before starting"); the battle tests start from it |
| 10 | Mon May 9, After School, Mementos, level 14, Easy | Haru's, load only |
| 11 | Wed May 18, After School, Madarame's Palace, level 15, Easy | Haru's, load only |
| 12 | Wed May 18, After School, Madarame's Palace, level 15, Easy | CLAUDE's (both Buttons pressed): save here freely |
| 13 | Tue July 26, Afternoon, Futaba's Palace, level 33, Normal | Haru's start of Futaba's Palace: ask before overwriting |
| 14 | Tue May 24, After School, Madarame's Palace (the heist day), level 20, named "ren", 46 h 21 min, Normal | put there by Haru 2026-11-15: ask before overwriting |
| 15 | Sun May 22, Afternoon, Madarame's Palace, level 19, Easy | Haru's heist day, load only |
| 16 | Thu April 21, After School, Kamoshida's Palace, level 11, Easy | Haru's, load only |

The history below explains how each got there.
- 2026-11-11 night (Haru's word: "load my slot one then save it to slot 14"): 14 = a COPY of Haru's slot 1 — Tuesday June 21, After
  School, Kaneshiro's Palace, Bank Entrance, level 24 (the level-91 test save below is GONE). Claude's test save for the third Palace;
  F9 jumps reach its later fields (154_11 plays a story scene first). ⚠ Into a LATER Palace its Shadows ambush the June party at once (3 of 6
  Okumura runs, 2026-11-15): plan one short check a launch and expect to `/close` (nothing is saved).
- (2026-11-06; the lines below are older): 1 = Haru's live game (Friday May 20, Madarame's Palace, level 19). Claude's: 12 = May 18,
  Madarame's Palace safe room (both Buttons pressed); 13 = Saturday May 21, Ginza Ticket Gate, level 13. 14 = HARU's own save (2026-11-06
  afternoon): Sunday May 22, Madarame's Palace Museum Entrance, Joker with Izanagi-no-Okami Picaro (level 91, Myriad Truths) "so testing
  will be easier" — the boss by F9 `battle 840` from there (Royal's Madarame, both phases); load it, overwrite only on Haru's word.
  15 = Haru's heist day, May 22 (153_51's safe room, then 153_9): the crane lever, the swing, the locked hall door. Load only.
- 1 = Haru's release playthrough, its April 15 Palace save. 2 = the earlier playthrough (Wednesday May 4).
- 3 = the release playthrough in Kamoshida's library book puzzle: Monday April 18, After School, level 7, 6 h 48 min, in East Building 3F's safe room (read from the load list, 2026-11-01).
- 4 = Kamoshida's Palace April 18, level 11, 13 h 53 min, Easy (2026-11-01). 6 = Kamoshida's Palace April 18. 16 = its first safe room April 21.
- 7 = Claude's New Game.
- 8 = Haru's May 5 Den copy, load only. 9 = May 9, "never touch" (2026-10-24, before Haru's "all my saves except 1"). 10 = May 9 in Mementos (Aiyatsbus Area 4's rest area), load only.
- 11 = Haru's May 8 (Haru saved over Claude's May 6), load only. 12 = Claude's copy of Haru's May 9 hideout, Mementos open (2026-10-25).
- 14 = Haru's April 21 save, Claude may overwrite it. 15, 16 = Haru's April 21 saves, load only.
- 13 = Claude's checkpoint (the night of 2026-11-02): slot 3's playthrough carried on by the test player: April 18, the Annex's Safe Room, the library solved, the Will Seed taken, level 7 or so. ⚠ It was the only empty slot: NO EMPTY SLOT IS LEFT, so Claude can save nowhere new without Haru's word, except over this one, which is Claude's own.

## Release (Unseen Desire, public since 2026-10-30; the rule: CLAUDE.md "Release and updates")

- TWO VERSIONS (Haru, 2026-11-03; `plans\2026-11-03-two-versions.md`): `manifest.json` = Stable, read by every installer; `testing\manifest.json` =
  Testing, read by installers since 0.1.1 and offered while newer than Stable; one store. `publish_update.py` must be told which:
  `--testing` (Stable untouched), `--promote` (Testing becomes Stable), `--withdraw` (Testing comes down), `--stable` (a fix that cannot
  wait). No `--go` = a dry run. `site_page.py preview` renders the page with the local build as Testing. `publish_test.py` runs the whole
  publish path offline, nothing leaves the PC. `release\stable_0.1.0` = the local 0.1.0, as `build_release.py` wipes `release\site`.
- AN UPDATE: raise the version in `p5r.accessibility\ModConfig.json`, commit → `python database\tools\release\build_release.py --notes
  "…"` → `publish_update.py --testing` (what it would send) → `publish_update.py --testing --go`. It sends only the changed content-named
  files, the mirror before the list, the list LAST, then the page, and only then removes a zip no list names; it checks every link.
  ⚠ Promoting Testing AND sending a new Testing in one go: `--promote --go` FIRST, while `site\page.html` and `WHAT-TO-EXPECT.txt`
  still hold the old version's texts — the promote re-renders the page from the local page.html; then the new texts, the version,
  `build_release.py`, `--testing` (2026-11-15: 0.1.5 promoted, then 0.1.6 sent). The promote uploads what-to-expect.html from the local
  `installer\WHAT-TO-EXPECT.txt` too: with the new version's text already committed, serve the old one for the promote
  (`git show HEAD~1:installer/WHAT-TO-EXPECT.txt > installer/WHAT-TO-EXPECT.txt`, then `git checkout` it back) - 0.1.6 / 0.1.7, the night
  of 2026-11-15. Run the `--testing` dry run AGAIN after a promote: its zips to remove change (0.1.6's zip, Stable now, must stay).
  ⚠ Claude Code's permission check may refuse `publish_update.py`, even a dry run, before Haru has said yes to the send ("Create
  Public Surface", 2026-11-05); after Haru's explicit word it ran. Never work around it: ask Haru, or Haru runs it
  (`! python database\tools\release\publish_update.py --testing`).
- A FIX RELEASE STRAIGHT TO STABLE (0.1.8, 2026-11-26: Haru, "stable will be 0.1.8 and testing will stay empty"): `--stable` (dry run, then `--go`)
  takes an older Testing down by itself with its zip (a Testing no newer than the new Stable); no `--withdraw` needed - its dry run was refused
  by the permission check as destructive.
- THE INSTALLER ALONE (no mod change): `installer_only.py`, then `publish_update.py --stable`, or `--testing` while a Testing is up. A full `build_release.py` rebuilds the
  mod's DLL, which carries its git commit: every player would download a "new" DLL of the same code.
- Testers before a release: `tester_kit.py --upload` (the installer with the release beside it, under the mirror's random
  folder). The page: `site\page.html` + `site_page.py`; its "How far it goes today" is rewritten BY HAND for each release.
- THE HOME PAGE heavenay.com/ (`/opt/heavenay/site/index.html`): the games as cards since 2026-11-29 (`plans\2026-11-29-heavenay-home-layout.md`),
  its copy `site\home.html`. Other projects add their games to the LIVE file: fetch it and compare before an upload; a copy on the server first
  (`index.html.bak-<what>-<date>`), then `.new` and `mv`, on Haru's yes. Headless Edge draws no narrower than 492 px: a phone width in an iframe.
- To hear the title's UPDATE NOTICE (`UpdateNotice`): set the deployed `ModConfig.json` ModVersion lower (0.1.7) for the launch and put it
  back (game closed; back it up with mod_settings.json). Only the first bytes of each list are fetched (`UpdateCheck`: the lists are ~600 KB,
  `"version"` their first key).
- ⚠ Cloudflare keeps the mirror's FIXED names (the installer) up to 4 h after an update; content-named store files are never
  stale. Every decision of the release: `plans\2026-10-29-release-prep-ledger.md`.

- WHERE: the server (its ssh login: `database\tools\release\private.json`, PRIVATE - never in the public copy; ssh by key), Caddy serving `/opt/heavenay/site` (no directory listing):
  `/opt/heavenay/site/unseenDesire/` = the page (`index.html`, `what-to-expect.html`), `manifest.json`, `files\<sha256>` (the
  store: every file by its content), the installer and the zip. The MIRROR: Cloudflare R2, FE3H's bucket "fe3h" (Haru's choice
  "for now"), rclone `D:\rclone-current-windows-amd64\rclone-v1.75.0-windows-amd64\rclone.exe`, remote `heavenay:fe3h`, served
  at https://fe3h.heavenay.com/: the installer and the zip at the root, the store at `unseenDesire/files/`. The installer reads
  the list from heavenay.com and each file from the mirror FIRST (the server sends ~0.5 MB/s, the mirror ~13), eight at once;
  a mirror that keeps failing is left for the run.
- BUILT by `build_release.py` into `release\` (git-ignored): `release\site` = manifest + store + the installer + the zip; a
  Release build with PathMap, the dependency mods copied from Reloaded's Mods folder, scanned for personal paths (it refuses
  to publish when one shows). The sounds go locked into `sounds.pak` (`sound_pack.py`; the same sounds give the same file).
  Two builds in a row of the same commit are identical, the installer exe excepted.
- STAGING (how 0.1.0 waited, private): `/opt/heavenay/staging/unseenDesire` (outside every Caddy root) + the mirror under a
  random folder named only in `release\mirror_prefix.txt`; `go_live.py --go` made it public once (done). `publish_update.py`
  aims at staging while the live folder holds no `manifest.json`.
- TESTED (0.1.0's release; the path is now `publish_test.py`): a copy of publish_update.py with its folders swapped for throwaway ones (`/opt/heavenay/staging/<test>` + a random mirror folder,
  removed after); the installer headless in test mode from a folder of its own: `"Unseen Desire Installer.exe" --unattended
  --mode with|without --folder <dir> --test <dir>` [--source <dir>] [--channel stable|testing] [--kind update]` (the PC's Reloaded untouched; it refuses while the game runs; its log:
  `%TEMP%\P5RAccessInstaller_unattended.txt`). A release folder BESIDE the exe (manifest.json + files\) is used instead of
  heavenay.com; `test-mode.txt` beside it forces test mode.
- THE INSTALLER'S CODE: `installer\P5RAccessInstaller` (WinForms, stock controls only, so NVDA reads them). Compile-check without
  touching the release: `dotnet build installer\P5RAccessInstaller\P5RAccessInstaller.csproj -c Debug --nologo -v minimal -o <scratch>`.
- TRAPS (2026-11-03): read the site with curl: Python 3.8's OpenSSL 1.1.1d says "certificate has expired" for heavenay.com, whose
  certificate runs to January 2027 (curl and the installer's .NET are fine). `--notes` never names a channel: `--promote` copies the
  list as it is, so "Testing version: …" would stay on Stable. UI Automation's `SelectionItemPattern.Select()` on the installer's window
  takes the front (twice while Haru used the PC); only reading it does not, with the window started by `wShowWindow = 4`
  (SW_SHOWNOACTIVATE).

## Line endings (moved from CLAUDE.md, 2026-10-19)

The repository keeps each file's endings byte for byte (`core.autocrlf=false`): the mod's `.cs` files and most docs are
CRLF, some files LF. The Edit tool keeps a file's endings; the WRITE tool writes LF (a rewritten CRLF file turns into a
whole-file diff); a Python edit must read and write BYTES (or `newline=""`) — 2026-10-17 a text-mode script flattened
twelve CRLF files; `sed -i` flattens them too (2026-10-18). After any scripted or rewritten edit run
`python database\tools\eol_fix.py 8a11033` (each file back to its baseline style; new files take their folder's style) and
check `git diff --stat` stays small.
`eol_fix.py main` cannot repair a file whose broken endings are already COMMITTED on main - main is its baseline: rebuild the file
from the commit before (`git show HEAD~1:<file>`, the change made again by a bytes script) and amend (2026-12-14: a `sed -i` on
NEXT_SESSION.md, a 597-line diff).

From the Bash tool, `grep -c $'\r$'` is no test of a file's endings: it counted 357 CRLF lines of 357 in a file Python read as
LF (2026-11-27). Ask Python: `b"\r\n" in open(path, "rb").read()`.

`eol_fix.py` also prints `LOST BACKSLASH? <file>:<line>` for a changed file holding a control character a shell or a heredoc
left where a backslash was: an octal escape (`plans\2026` → a C1 character), `\v`, `\f`, `\a`, `\b`, or a tab inside a word
(`database\tools`). It reports and never fixes: put the path back by hand. Twelve were found on 2026-10-26, written over
weeks into the board, CODE_MAP, RE_FINDINGS, three tools and a C# comment.

The mod menu's help, `database\help_content.json` (CRLF, one item per line), is edited as DATA with
`database\tools\help_json.py` (`load()` / `dumps()` / `PATH`; `python database\tools\help_json.py check` = the file
round-trips byte for byte): groups "help" (the keyboard's mod keys, one short line each), "controller", "tips".
