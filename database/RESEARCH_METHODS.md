# RESEARCH METHODS — reading a screen, hooks, Ghidra, and the P4G methodology

Moved here word for word from CLAUDE.md on 2026-10-17, when CLAUDE.md was trimmed to its rules and commands.
A moved section's "above" / "below" can point at a section that now lives in another note: `database\CODE_MAP.md`,
`database\RESEARCH_METHODS.md` or `database\TOOLS.md`.

Contents: the task registry · reading a menu (the repeatable recipe + its rules) · the hard-won hook rules · the Ghidra
headless recipe · the hard-won methodology from P4G (RE / hunting, crash safety, input / speech / UX, dev loop).

**✅ Every baked-art screen goes through the TASK REGISTRY** (solved 2026-08-11):
`Native\TaskRegistry.cs` wraps the game's `FindTaskByName`; `Components\TitleMenu.cs` is the
reference example. The Settings-era story behind the rules below is RE_FINDINGS §5–§18.

### Reading a menu (the repeatable recipe)

- **Text first.** `scan_text.py "<phrase read off a screenshot>"` — if the words exist in
  memory, `find_ptrs_to.py` on the hit tells you what owns them: a STATIC pointer means a
  loaded table (follow it with Ghidra xrefs), a heap pointer leads back to a task work struct.
  ⚠ **The static block `0x1428C4100..0x1428C4480` points at MANY loaded string tables** (config
  names / descriptions, calendar days, confidant names…; `static_tables.py` lists them) — look
  there before hunting any fixed UI string. If the words are NOT in memory, they are artwork:
  render the DDS / SPD and read it before authoring (§47c, §49). If they sit in a loaded MESSAGE
  file, find its slot by a message NAME (`VelvetData.FindMessageSlot("myth_000", 0, …)`) — slot
  numbers are handed out at load time.
- **Find the screen's task with a timeline:** `boot_capture.py` lists every task created and
  destroyed while you drive the game there — the new task IS the screen.
- **Decompile the screen's DRAW function BEFORE hunting live.** `ListRange.py` names the
  functions (developer labels survive); the draw function names every field — cursor, scroll,
  value arrays, focus flags. Key Configuration took four confirmations, not a hunt.
- **Then confirm each field with ONE deliberate move** — Claude presses it itself (PadDriver;
  `step_diff.py` presses and diffs in one call), or Haru — and a `screenshot.py` of what is drawn.
  For option NAMES that are sprites, run a screenshot-on-change recorder (`value_capture.py`,
  `field_capture.py`, `state_capture.py`) while the options are stepped through — one round
  instead of one per option.
- **Prototype the reader outside first** (`msg_panel.py`, `gsel_read.py`, `mission_read.py`):
  print what the mod would speak and compare it to the screenshot before writing mod code.
- **Find the INPUT state** with `open_watch.py <task>` before shipping (see "OPEN, not READY").
- **If the screen's task is a script VM** (`fld_r1_menu`, `chatProc` — the map, phone chats),
  what it shows lives in the tasks it DRIVES or on message CONTEXTS (`ctx_watch.py`), not in its
  own work struct (§44).
- **Speak on the game's INPUT / toggle, never at the end of an animation**, and time it:
  `say_latency.py` prints ms from each press to each `[Say]`. The City card waited for its slide-in
  and every line came ~1.1 s late; speaking on the toggle made it ~350 ms, like any other move.
  Same for animations: the title intro is on screen from TITLE_DRAW state 2, not 4 (§48e).
- **When no draw function can be found:** `task_dump.py` (every live task), `watch_menu.py
  <PATTERN> <seconds> <span>` (watches every matching task while open, reports cursor candidates
  on exit), `slot_diff.py` / `step_diff.py` (a two-point diff around ONE move beats time-based
  watching), `verify_paths.py` ("why is this screen silent?" — replays the mod's own pointer path
  hop by hop, no rebuild). In the mod: `TaskRegistry.FindNode(name)` FRESH every poll →
  `WorkOf(node)` → follow the screen's pointer → cursor, read-only.

**Rules, each paid for with a silent or wrong screen (the stories: RE_FINDINGS §7–§18):**

- ⚠⚠ **Reach a field the way the game does — through its pointer.** The Settings cursors live
  behind a pointer at `widget+0x5C`; every large DIRECT offset ever "found" was a neighbouring
  heap object at a per-run distance — right for a whole session, silent after a restart.
- ⚠⚠ **Stepping 0,1,2… proves a field is A cursor, not that the offset is stable or belongs to
  THIS screen** — check it against what is drawn. **`widget+0x40` is NOT a row count** (7 for a
  4-row and for a 20-row screen): guard with `cursor < rows` and nothing else.
- **Row names and counts come from the SCREEN, not a table** (Graphics draws 7 of its section's
  9 `CMPTABLE.BIN` rows). A label array shorter than the real row count is silent, not truncated.
- ⚠ **A screen is OPEN while its task exists — not READY.** Menu tasks are created on entry and
  destroyed on exit (a parent lives on under its child) — ⚠ but the SHOP tasks outlive a visit,
  idling in state 7, and `fcl_shop_weapon` lingered after Untouchable closed: there, gate on the
  state and identify the shop by its data pointer, not by which task exists (§45a). Gate speech on
  the INPUT state the handler's decompilation confirms (load: `work+0x14 == 8` and `work+0x18`
  bit 0, §14; title: option row = 12) — the load screen's data arrives ~690 ms after its task, and
  "not the idle state" announced "New Game" over the intro. A label and its first item go in ONE
  utterance, because `SayAsync` interrupts; a question's first CHOICE queues behind it (§48e).
  ⚠ **A work ADDRESS does not identify an opening:** a new task can land where the last one was freed
  (Igor's first menu came back silent; Thief Assist returns after its Yes / No at the same address,
  §51) — treat a break in the input state, or the task being gone, as a new opening, and forget the
  reader's "already spoken" key then (re-entering the compendium on the same row said nothing).
- **One task can serve several MODES** (`fclCmbCpd` = View, Register and the summon question by its
  state at work+0x2C): gate each reader on its mode — the other mode's list is simply not there
  (Register Personas was silent, §51e).
- **Several tasks can share a name** (`MSG_PNL_PROC` exists once per screen that can raise a
  dialog; `FindNode` returns an idle one): use `TaskRegistry.FindNodes`. A name does not identify
  a screen either: two tasks are called `TITLE_DRAW` (title FUN_14138E3C0, opening contract
  FUN_1413713B0) — `TaskRegistry.FindNode(name, functionOffset)` also matches the update function
  at node+0x30. Shop tasks are identified by their DATA pointer (§45a).
- **List cursors are usually a WINDOW position + a scroll** (save slots `+0xE30` / `+0xE34`, Key
  Configuration `+0x9878` / `+0x9940`): verify by stepping PAST the first screenful.
- **Don't throw away a correct finding, and don't build on an unmeasured belief.** One wrong
  member does not falsify a group (V Sync is a byte elsewhere; the other Display values were
  right); an empty windowed search says nothing about the rest of the struct. "Tasks linger"
  and "every screen finds its cursor the same way" each became the bug they were meant to fix.
  **A working screen is evidence: when a fix touches shared code, ask what it does to the others.**
- **Baked-art LABELS are unreadable** (sprite names are internal: `MYPALACE` is the Thieves Den) —
  author them from screenshots. **Locked entries mirror the game** (speak `????` as drawn).
  **A sprite the CODE picks (a status stamp, a rank letter) is read from its SPD:** the draw call's sprite id → the SPD's
  sprite entry (header + 0x16 count, + 0x1C offset; 0xA0 bytes: + 0 id, + 4 texture id, + 0x20 x y w h, + 0x70 its comment
  name in cp932) → crop it from its texture (entries of 0x30 at + 0x18: id, 0, data offset, size; a DDS). The CROP says what
  is drawn; the name only hints at the meaning (調査 investigation, 特定 identified, 成功 success, 不明 unknown) — the Request
  screen's stamps and its D C B A S letters, P5CAMP_00SPD.SPD, RE §101f.
  ⚠ **A string table is not proof of what is drawn** (the tactics table says "Prioritize HP", the
  screen "Heal/Support"; Igor's "Execute Persona" is drawn "Create New Personas"): check every
  table-sourced label against a screenshot. Baked TEXT (poems, the warning) is artwork too — render
  the DDS / SPD (Pillow opens P5R's DDS) and read it before authoring. When the game PICKS the
  artwork from a small table (Assist: place label by field, activity picture by id), replicate the
  pick; a same-looking text table (FLDPARAMUPFUNCNAME) held junk.
- **A screen can own an INPUT field besides its state** (crafting: work+0x04 = 1 input / 9 script
  running) — re-read the step when input comes back after a dialog. **Where data can land a sample
  before the cursor** (Confidant profile, Calendar events) speak a line only once two polls agree.
- **Entries can be CODES** (a generic select's rows: a variable, a grey colour, a help number, and
  the game hides one of each pair by a mask) — read the mask, never assume entry = cursor.
- **The PC port draws many lists with its own element class** (vtable 0x14199D560): task node + 0x50
  = MouseWork, a per-screen pointer slot = the element (+0x20 rows, +0x5C cursor) —
  `VelvetData.MouseList`; `frida\mouse_lists.py <task>` shows which slot. **A list does not show what the game will REFUSE** (fusion: level too high,
  already owned) — say it on the row. **Say the player's KEYS** (`KeyBindings.Keys(action)`), never
  pad glyph names — the screen draws pad glyphs whenever a pad is plugged in.
- **Read far fields from the GAME, not from a short local copy.** A reader copied 0x200 bytes of
  a work struct and then read its scroll at + 0xA44 out of that copy — past its end: the Sports
  Store was silent (§45c). Size the copy to the furthest field, or `TryReadRaw` that field alone.
- **Hunting tools stay OUTSIDE the mod** (`database\frida\*.py`, read-only RPM) — no probe ships
  and no rebuild is needed to investigate. When this was broken, Haru pushed back ("won't a live
  hunt be better for this?") and was right.
- `watch_menu.py` prints its focus % at the BOTTOM: P5R pauses when unfocused, so a run under ~80%
  focus is void.

### ⚠ Hard-won hook rules (each cost a real bug here)

1. **Take a hooked function's arity/return from the CALLEE's own decompilation**, never from
   a call site. A 3-arg delegate on the 4-arg `SetText` silently corrupted a register and
   **suppressed the game's voice acting** — no crash, no log entry.
2. **Never call Tolk from a hook or per-frame path** — `Speech.SayAsync` (background worker).
   Tolk is IPC: called on the game thread it stalled P5R enough to SUPPRESS the voice acting —
   silently, no crash, nothing in the log.
3. **Never ship a per-line "try formulas until one looks right" search.** It produced
   confident WRONG speaker names. Pin the one confirmed rule; return nothing on failure.
4. **Record layouts differ per path** — selection and dialogue disagree on the same struct.
5. **RIP OUT anything that turns out unneeded, not working, or not worth it — immediately.**
   Haru's rule (2026-08-08): *"if we put a hook or thing and it shows as unneeded or not
   worth it or not working, let's not make the code and the game heavy with it — remove it.
   We're doing a lot of testing now in early dev so we don't want to make things harder in
   future."* Diagnostics are temporary: delete a probe in the same change that uses its answer;
   dead ends worth remembering go to `Components\legacy\` (excluded from compilation).
6. **A CAPTURE hook for an answer computed too deep to copy** (the City card's daily schedule,
   `FieldMap`, FUN_14123FDD0): hook the function the draw asks, record its answer, return it
   untouched — and read everything around it from memory as usual.

Where things are: "Workspace layout" below.

### Ghidra headless recipe (same as P4G's)

1. Write the target VA into `C:\p5r_re\scripts\decompile_target.txt`.
2. ```
   & "C:\ghidra\ghidra_12.0.4_PUBLIC_20260303\ghidra_12.0.4_PUBLIC\support\analyzeHeadless.bat" `
     "C:\p5r_re\project" P5R -process P5R.exe -noanalysis `
     -scriptPath "C:\p5r_re\scripts" -postScript DecompileFunction.py
   ```
   Exit code 255 with output printed is fine. Each invocation costs ~1–2 min. Other scripts:
   `FindXrefsTo.py`, `FindCallersOf.py`, `FindWritersTo.py`, `BatchDecompile.py` (reads
   `batch_targets.txt` — ⚠ one `0x`-prefixed address per line: bare hex is parsed as DECIMAL and
   every entry comes back "NO FUNCTION"), `ListRange.py` (reads `range_target.txt` — lists every function in an
   address range with size, caller count and referenced strings; **the fastest way to map a
   whole module in ONE run**; `ListRanges.py` does several ranges from `ranges_target.txt`), `DumpVtable.py`, `ByteStringSearch.py`, `FindXrefsMulti.py`
   (reads `xref_targets.txt`, bare hex per line — xrefs to a STATIC are how every screen's
   code was found from a data hit; xrefs to a task's NAME string find the code that creates it). `ByteStringSearch.py` keeps its
   KEYWORDS in the file: copy it with the task's name as the keyword (`ByteStringSearch_mypmsg.py`) and it names the functions that
   reference the string - the Den's INFO window's creator in one run (2026-11-28).
   `CallArgs.py` (reads `callargs_target.txt`: `<func va> <callee va>`) prints the instructions
   before every call to that callee — the argument Ghidra hid as `FUN_x()` (a flag id).
   `BatchDecompile.py` writes `batch_decompile.out`, which the next run overwrites: copy it if you
   will want it again. Several `-postScript` flags can be chained in one invocation to save the
   1–2 min startup. (2026-10-19) `FindDisp.py` (reads `ranges_target.txt`: line 1 `start end`, line 2 the values) lists
   the functions in a range whose instructions use a struct OFFSET or scalar (→ `disp.out`) — who reads a work's + 0x1788;
   `DumpPointers.py` (reads `range_target.txt`: `start end`) dumps 8-byte pointers with the function each points into (→
   `pointers.out`) — a handler table read without a decompile (the message-code table, RE_FINDINGS §48a).
   `DisasmRange.py` (reads `disasm_target.txt`: `start end`) disassembles a range where Ghidra has no function (the
   protected 0x148… code) and prints every instruction — what a caller loads before a call (the movie key's caller, §77).
3. Ghidra 12 scripts need `# @runtime Jython` + `# @category Analysis` headers or Python
   "isn't available". Run headless from the MAIN session with `dangerouslyDisableSandbox: true`
   (subagents can't reach `C:\p5r_re`).
4. **Ghidra's auto-analysis left the developers' own debug/profiler labels attached to
   functions** (`CalcMsgMng`, `itfChatDraw`, `itfBacklogDraw`, `bustupLipAnim`, …). `ListRange.py`
   surfaces them — they name whole subsystems for free and are the cheapest orientation
   available. Prefer this over crawling call-by-call.
5. Ghidra's decompiler WARN spam about unresolvable constructors / non-existent memory is
   Denuvo-region noise, not failure.
6. **A `thunk_FUN_14B…` / `thunk_FUN_15…` callee is not automatically unreadable.** The gamepad
   binding lookup sits in that address range and decompiled cleanly. Try it before giving up.
   A function that decompiles to one jump ("Could not recover jumptable") is a switch:
   `database\tools\disasm.py` + the table read off the disk exe gives every case.
7. **The decompiler's `(&DAT_x)[n * 8]` on an 8-byte-element array means a stride of 0x40**, not
   8. The message-context registry is `0x142952E78 + slot*0x40`; `slot*8` also lands on a
   plausible-looking object belonging to a different file. This trap has now bitten twice.

## Hard-won methodology from P4G (follow these; each cost real pain)

**RE / hunting:**
1. **Snapshot-diff is the default hunt method.** The blind user parks the game in state A, snap
   (heap via `cursor_hunt.py`, statics via `bss_snap.py`), they change ONE thing, snap again;
   a 4-6 snap zigzag + find/find2 isolates almost anything. External RPM readers are crash-safe.
2. **In-process bulk scans and Frida deep scans crashed P4G repeatedly — don't.** For a value the
   mod must dump live, ship a temporary `[XxxDiag]` log line the user triggers, then remove it.
   (The background control server's agent is the ONE Frida injection in use: it hooks a handful of Windows
   functions and never scans — its one search of the game image is done by the host from outside, §65.)
3. **Check the task registry FIRST for any "silent screen"** (P4G ran every UI screen as a
   named task; P5R's registry is solved — `Native\TaskRegistry.cs`). Heap structs usually live inside a
   task's work allocation or are pointed to from it; never ship a per-poll heap sweep.
4. Reach a field through the game's pointer; never build on an unmeasured belief ("Reading a menu" → Rules).
5. **Get identity from the game's OWN data** (its tables, its loaded localized BMDs, its lists) —
   NEVER from a guessed/hand-built mapping. A guessed portrait→id table shipped wrong names in P4G.
   **P5R re-taught this on 2026-08-07:** speaker names resolved by inferring a struct layout came
   out confidently WRONG (the protagonist's choices announced as "Ryuji"; Sojiro under three
   names). The fix was to stop inferring and hook the function the game itself uses — **its
   arguments and field offsets are ground truth.** When identity keeps resolving wrongly, that is
   the signal to go find the game's own accessor, not to refine the guess.
6. Task names may end in a NON-PRINTABLE byte, not NUL (P4G) — compare accordingly.

**Crash safety (all four P4G crash signatures came from violating these):**
7. `IsReadable`/`TryReadRaw` on EVERY pointer hop, including the FINAL deref. Stale pointers race
   scene transitions. `AccessViolationException` is UNCATCHABLE in .NET 9 — it kills the game
   silently.
7b. **Never `stackalloc` inside a poll loop** — it is freed only when the METHOD returns, and a
   `Poll()` never does: the stack grows until the game dies. Use a local (`ulong`) or a helper method.
8. **NEVER VirtualQuery on a per-frame/per-poll path** — VAD-lock contention against the game's
   allocator caused system-wide menu heaviness in P4G. Read with RPM-style raw reads instead.
9. AsmHooks: scratch registers only per the P4G rules (RIP-truncation crash signature); root every
   hook/delegate so the GC can't collect it.
10. Prefer read-only polling over hooking engine internals — two P4G interactable-scanner hooks
    crashed the game and were never retried.

**Input / speech / UX:**
11. ✅ **Claude can drive the game with full control (Haru, 2026-09-25):** launch, close, press, look —
    commands under "Build / deploy / verify", tokens in `database\TOOLS.md`. ⚠ Since 2026-09-30: while Haru uses the
    PC, ONLY through the background control server (top of this file, "Who drives when"); what follows here is the
    direct way, for when Haru is asleep or away. Prefer the pad (keys go to
    whatever window is in front); keys need their scancode (DirectInput ignores scancode 0, §11). Quit
    PadDriver only after the game is closed (unplugging freezes it). Claude hears the mod through the
    `[Say]` log lines. Never press confirm where it is irreversible.
    ⚠ PadDriver's `front` can bring the game's CONSOLE window to the front (its title is the P5R.exe path) instead of
    the game ("Persona 5 Royal"): the game stays unfocused, so it PAUSES — moves do nothing, screenshots repeat the same
    frame, while the mod's own keys still answer (it reads keys globally). Check the foreground window's title; fix with
    `SetForegroundWindow` on the window titled "Persona 5 Royal", then press without `front`.
12. Normalize U+3000 (fullwidth space) → space centrally in the speech layer only.
13. Never gate one reader on another component's volatile state (caused an intermittent mute).
    P5R corollary: don't gate on p5rpc.lib's Sequencer `BATTLE` either — it is wrong.
13c. **Don't filter repeats at all: if the game displays a line, read it.** A
    `text != _lastSpoken` guard silently swallowed re-interacting with the same object, and
    replacing it with a timed window was just complexity with no observed problem behind it.
    Haru's rule, and it is the right one: *"if the same dialog repeated just read it."*
13d. **Bound UI state by EVENTS, not stopwatches.** The speaker-continuation run ends when
    the message context changes (re-triggering an interaction opens a new one), not after
    N seconds. Timers to paper over a missing signal are a smell — find the signal.
14. ⚠ **P4G's navigation rule does NOT apply here (Haru, 2026-09-19):** the goal is a player who
    WALKS THEMSELVES, guided by our pathfinder; auto-walk is not counted on, teleport is a fallback
    (RUN_TRANSLATE is a straight rail, §19–§20). Overworld and Metaverse may need different answers.
14b. **Only list what is really in the map NOW** — the field files list every spot an area can ever
    have (Leblanc's has Sayuri from day one); filter by the HTB flag slots (§22).
15. Spoiler rule (Haru, 2026-09-27: EVERYWHERE, not only in battles): never leak a name/stat the player hasn't legitimately seen (P4G gated dungeon
    names, enemy stats behind analysis, arcana reveals). Build the gate in from day one. A screen's
    own "?????" is part of the gate: the compendium panel hides an unregistered Persona's name
    (status bit 0x10000000) and the first reader spoke it anyway (§51e).

**Dev loop** (DEPLOY MATCH and the newest log: "Build / deploy / verify" above):
18. Diag/log lines: when gating a log with `#if DEBUG`, check whether it's the body of a braceless
    `if` — wrapping only the log line leaves an empty statement (broke the P4G Release build twice).
19. **A double backslash in a Bash-tool command reaches the program as ONE:** Python code in a heredoc turned
    `database\tools\reach_camp.ps1` into "database<TAB>ools<line break>each_camp.ps1" in three docs, silently. Edit docs
    with backslash paths through the Edit / Write tools (or `chr(92)` in a script file), then `grep -c $'\t'` them.
    The PowerShell tool also parses inline `python -c "…"` code as PowerShell (`rd(` = Remove-Item, a refused command):
    put anything longer than a line in a script file (the session scratchpad) and run that.

Every load-bearing P4G primitive is found (dialogue §3b–§3e, task registry §5, position / camera
§19–§33, BIT flags §22, flowscript COUNTs §49, menu cursors "Reading a menu"); p5rpc.lib calls the
builtins from C# (`Native\Flow.cs`), so only a NEW flowscript function would need an injection route.
