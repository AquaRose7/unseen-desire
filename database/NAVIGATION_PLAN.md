# NAVIGATION — plan for the first navigation session

Prepared 2026-09-17 at Haru's request ("basic navigation is the first thing we need after the
main menu; next session I want to focus on navigation"). Nothing here is built or tested yet.
**Everything marked ✅ was verified from files on disk; everything else is a plan.**

Read with: `RE_FINDINGS.md` §1–§3 (area-name tables, the position hunt, its traps),
`CLAUDE.md` rules 11, 14, 15 (no synthetic input; navigation ends in teleport or auto-walk,
never "announce directions"; spoiler gate), and P4G's `database\NAVIGATION.md` (read-only
reference for the UX that worked).

---

## 1. The finding that reshapes the plan — the game's own script API does the hard parts

P5R ignores synthetic keyboard input (measured, CLAUDE.md rule 11), so P4G's auto-walk could
never transfer. It does not need to. ✅ The P5R flowscript library (2,163 builtins, in
`database\tools\BfDecompiler\...\Libraries\Persona5Royal\Modules\Field\Functions.json`)
contains, and ✅ the installed `p5rpc.lib.interfaces.dll` exposes as typed C# methods on
`IFlowCaller`:

| need | builtin |
|---|---|
| the player's model handle | `int FLD_PC_GET_RESHND(int)`, `FLD_PC_GET_CURRENT_RESHND(int)` |
| **player position** | `float FLD_MODEL_GET_X_TRANSLATE(h)`, `…_Y_…`, `…_Z_…` |
| **player facing** | `float FLD_MODEL_GET_Y_ROTATE(h)`; camera: `FLD_CAMERA_GET_Y_ROT()` |
| **teleport** | `void FLD_MODEL_SET_TRANSLATE(h, x, y, z, int)`; `FLD_MODEL_SET_ROTATE(h, x, y, z, int)` |
| **AUTO-WALK** | `void FLD_MODEL_WALK_TRANSLATE(h, x, y, z)`, `void FLD_MODEL_RUN_TRANSLATE(h, x, y, z)` |
| distance between two models | `float FLD_MODEL_GET_DISTANCE(a, b)` |
| where am I | `FLD_GET_MAJOR()`, `FLD_GET_MINOR()`, `FLD_GET_DIV_INDEX()`, `FLD_GET_POS_INDEX()`, `FLD_GET_PREV_*` |
| change field | `CALL_FIELD(major, minor, pos, ?)` (not typed in the DLL — use the generic `CallFlowFunction`) |
| objects / NPCs / enemies | `FLD_OBJ_GET_RESHND()`, `FLD_NPC_SEARCH_RESHND(a,b,c)`, `FLD_SEARCH_CLOSEST_ENEMY()`, `FLD_GET_ENEMY_RESHND(a,b)`, `FLD_GET_TBOX()`, `FLD_OPEN_DOOR()`, `FLD_GET_DOOR_DIR()` |
| input / movement lock | `FLD_SET_PAD_LOCK(int)`, `FLD_SET_MOVE_LOCK(int)`, `FLD_PC_SET_MOVE_SPEED(f, f, int)` |
| safety | `IFlowCaller.Ready()` |

**This replaces the unfinished position hunt (RE_FINDINGS §2: 5.7 M candidates → 20, player
never separated from the party) with one function call**, and gives teleport AND auto-walk as
game features rather than hacks. `p5rpc.lib` is already a declared dependency and already
acquired in `Mod.cs` (`_p5rLib`); only `Sequencer` is used today.

⚠ **UNVERIFIED until run live:** that `FLD_PC_GET_RESHND`'s argument is a party index (0 =
Joker); that WALK/RUN_TRANSLATE path around obstacles rather than walking a straight line into
a wall; whether they need the pad locked first; whether SET_TRANSLATE's last int is a
"sync/immediate" flag; what happens when any of these is called outside a field.

## 2. The second finding — every field's targets are on disk, readable

✅ `D:\P5R_Extracted\BASE\FIELD\DATA\Fmmm_nnn_dd.FBN` — **1,212 field placement files.**
Big-endian block file: magic `FBN0`, then blocks `{type, version, size, count}` + fixed-size
entries holding world coordinates. `F001_001_00.FBN`: block type 1 (16 entries × 0x90, first at
7061.4, 1611.4, −5454.6 — trigger volumes), type 4 (16 × 0x29 — entrances / spawn points),
type 0xE (16 × 0x101). ✅ Also `FIELD\HIT\*.HTB` (680 hit tables), `FIELD\NPC\*.CLT` (NPC
placement), one `.bf` script per field (procedure names say what a trigger DOES).
Coordinates are in the thousands — consistent with RE_FINDINGS §2 ("real coordinates are tens
to thousands", never the 2–16 range where heap pointers masquerade as floats).

The P5 modding community documents FBN/HTB block types (Amicitia wiki, 010 Editor templates) —
harvest that before decoding by hand. This is the P5R analogue of P4G's static overworld
catalog (`OVERWORLD.md`), and it means targets need no per-area calibration walk.

✅ **Area names:** besides the two heap tables in RE_FINDINGS §1, the static string-table block
(`0x1428C4100..0x1428C4480`, RE_FINDINGS §13) holds a loaded table whose first entry is
`"Location Name 000"` (static `0x1428C4470`). Dump it next session: if it is indexed by field
id, the area name comes from the game's own table through the CURRENT field id — which is also
exactly what the spoiler rule requires (never scan or list the table; resolve only "here").

## 3. Session order — smallest safe step first, one deploy per step

**Step 0 — no game needed.** `Native\Flow.cs`: a thin guarded wrapper over `IFlowCaller`
(`Ready()` + "a field is loaded" gate, every call in try/catch, results handed to a worker —
never speak on the game thread). A hotkey poller (READING keys with `GetAsyncKeyState` is fine;
it is only INJECTED input the game ignores). Agree the key layout with Haru first.

**Step 1 — "Where am I?" (read-only, cannot break anything).** One key speaks: area name (if
the location table resolves) or field major/minor, then position and facing. This is the live
proof that the builtins work from our mod, and it answers the unknowns about
`FLD_PC_GET_RESHND`. Log raw values so one session settles them.

**Step 2 — teleport round trip.** Key A records the current spot; Haru walks away; key B calls
`FLD_MODEL_SET_TRANSLATE` back to it; Step 1's key confirms. Proves we can place the player.
Save first; test in a quiet overworld spot, not a Palace.

**Step 3 — auto-walk round trip.** Same, with `FLD_MODEL_RUN_TRANSLATE`. Questions this
answers in one go: does it pathfind or go straight; does it stop at walls or clip; does it need
`FLD_SET_PAD_LOCK`; does the camera follow; how do we know it ARRIVED (poll position until it
stops changing — an event, not a timer). If it walks straight lines only, teleport-near +
short walk (P4G's "warp + nudge") is the fallback and is already proven UX.

**Step 4 — targets for the current field.** Parse that field's FBN (+HTB) on a worker thread
from `D:\P5R_Extracted` (or from the loaded copy in memory if easy to reach), list entrances /
triggers, cycle with keys, distance + direction on demand, then go (Step 2/3 mechanism).

**Step 5 — names for targets.** From the field's script procedure names and message file, and
the NPC table. Until a target has a real name, say its type and number ("exit 3") — silence or
a neutral label beats a guessed name.

Later, not next session: Palaces (enemies: `FLD_SEARCH_CLOSEST_ENEMY`, cover, the 0xB0-stride
node array from RE_FINDINGS §2 which may be the path graph `FLD_LOAD_PATH_DATA` /
`FLD_MODEL_PATH_TRANSLATE` use), Mementos, the map screen, the beacon.

## 4. Risks, and the guard for each

| risk | guard |
|---|---|
| A flowscript builtin called at the wrong moment crashes the game (no field loaded, mid-transition, during an event) | Gate every call: `Ready()`, AND a field being present — prefer OUR reliable signals (a field task in `TaskRegistry`, found with `task_dump.py` in-field) over the Sequencer, whose BATTLE state is known wrong and whose FIELD state is unmeasured. Measure it in Step 1 before trusting it. |
| Builtins run on the wrong thread | ✅ p5rpc.lib marshals calls onto the game thread with a main-loop hook pump (`ECOSYSTEM.md` §1, `Components/FlowCaller.cs` upstream). So: call from OUR worker threads, never from inside a hook or the pump itself (deadlock), and expect each call to block until the next game frame — batch reads, do not poll at 40 ms with six calls each. ⚠ Stated upstream limitation: message/selection flow functions are unsupported (no bf context) — irrelevant to the FLD_ getters, unknown for WALK/RUN_TRANSLATE until Step 3. P5R freezes when unfocused, so a call made then may block until focus returns: keep the `GameHasFocus()` guard. |
| Teleport into geometry / out of bounds | Only ever teleport to positions the GAME produced: recorded player positions, FBN entrances. Never computed points. |
| Auto-walk never arrives | Arrival = position stops changing near the target; a stall = stopped far from it → say so and release any lock. Always release locks in `finally`. |
| Spoilers | Names resolve through the current field id only. The target list is only ever the CURRENT field's. |
| Haru's time | Steps 1–3 are one key press each to test. Probes log raw numbers so a wrong assumption is settled in the same session. |

## 5. What I need from Haru at the start

1. **A save to test in:** Joker walking ALONE in an open overworld area, not a Palace and not
   mid-event. Slot 2 (5/4 evening, Leblanc) looks right — solo movement is also what the old
   position hunt wanted (`NEXT_SESSION.md`), though with the builtins that matters less now.
2. **Key layout.** P4G used `-`/`=` category, `[`/`]` entry, `\` go, `p` beacon, numpad for
   recording. Same again, or different? Which keys does P5R's own keyboard layout leave free?
3. **Teleport or auto-walk as the default "go"?** P4G ended on warp + short walk. If P5R's
   RUN_TRANSLATE pathfinds well, full auto-walk may simply be better.
4. **What "basic navigation" must include for you to start playing** — my assumption: where am
   I, what is here, take me there. Tell me if something else comes first (for example
   announcing the area on every field change).
