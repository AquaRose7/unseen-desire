# P5R PC modding / RE ecosystem — research digest (2026-08-05)

What the community has already published, so we never RE something that's already public.
Everything here was verified by fetching the actual repo/page on 2026-08-05 unless flagged.

## Denuvo: present, but NOT an RE obstacle (MEASURED 2026-08-05 — supersedes the research guess)

The research pass inferred from "Denuvo exists" (PCGamingWiki, the May 2024 Denuvo outage) that
the disk exe would be encrypted and useless for static analysis. **We measured it instead, and
that inference was wrong.**

Dumped the loaded module at the main menu (`frida/dump_module.py`, every page readable) and
byte-compared against the disk exe: `.xcode` 23.4 MB → **0 bytes differ**; `.code` 9.8 MB → 947
differ (0.009%); `.sdata` 339 MB → 1,930 differ (0.0005%). Strings are plaintext
(`FLD_GET_MAJOR` present; 140k+ printable strings; the literal "Denuvo" appears once,
"VMProtect" zero times).

**Conclusion: the game code ships plaintext and runs unmodified — static analysis of the disk
exe is fully valid**, and the normal Ghidra headless loop applies. Denuvo here is a
licensing/anti-tamper wrapper, not a code-encryption layer.

Caveats: a small `.shared` section (17 KB — the same name P4G's VMProtected region used) differs
15.9% at runtime = live state; if a function ever decompiles to garbage, suspect targeted
virtualization there and pivot to data tables / live diffing (the P4G playbook). Section names
are protector-mangled: real code is `.xcode` + `.code`, NOT the 4 KB `.text` stub.

Still true and worth following: the whole p5rpc ecosystem resolves addresses by **startup
signature scanning** (`IStartupScanner`, RIP-relative resolution) rather than hardcoded VAs.
Hardcoding works here (ASLR off, game long-unpatched) but sig-scans survive future patches.

## The 5 most valuable resources

1. **AnimatedSwine37/p5rpc.lib** — github.com/AnimatedSwine37/p5rpc.lib (GPL-3.0, NuGet
   `p5rpc.lib.interfaces`, consumed via `GetController<IP5RLib>()`).
   - **~2,163 flowscript builtins callable from C#** (FLD_GET_MAJOR/MINOR, calendar, BIT flags,
     hundreds of state queries) — the P5R equivalent of P4G's COMM dispatch work, already done.
   - **Sequencer component**: BATTLE / FIELD / CALENDAR / TITLE_SCREEN state with an
     `EventStarted` event — a ready-made "what screen am I on" primitive (author warns BATTLE is
     over-reported; verify).
   - Proven sig patterns in `Components/FlowCaller.cs`: flow context global
     `4C 8B 05 ?? ?? ?? ?? 41 8B 50 ?? 29 CA`; flow function group table
     `4C 8D 3D ?? ?? ?? ?? 8B F5`; main-loop hook `E8 ?? ?? ?? ?? FF 05 ?? ?? ?? ?? 83 0D ?? ?? ?? ?? 10`.
   - Uses a **main-loop hook game-thread pump** for cross-thread calls — the exact pattern our
     P4G collision probes used; proves it works on P5R.
   - Limitation: message/selection flow functions unsupported (no bf context).
2. **Sewer56/p5rpc.modloader** + docs at sewer56.dev/p5rpc.modloader — already installed. CPK
   redirection via `P5REssentials/CPK`, auto-merge of `.tbl`/PAK/`.bf`/`.bmd`/`.spd`, FEmulator
   dirs (`FEmulator/BF`, `FEmulator/BMD`), hot reload, Localisation Framework. Same
   merged-cache corruption failure mode we saw on P4G (expect a `Cache\P5R_en` sibling).
3. **FearlessRevolution P5R cheat table** — fearlessrevolution.com/viewtopic.php?t=21800 — the
   only public battle/party struct map: HP/SP/bullets pointers, party lineup, palace-session
   data, AOB scripts convertible to our hooks. Forum-hosted; versions drift.
4. **Secre-C/p5rpc.flowscriptframework** — register NEW flowscript functions cleanly
   (`IFlowFramework.Register()`), replacing P4G's fragile field.flow softhook + ImportedOnly
   import trick. Same author: **p5rpc.evtCommandLogger** (live evt/ecs cutscene command tap —
   gold for cutscene description triggers) and **p4g64.EventLogger** (its P4G twin, comparable
   architecture).
5. **tge-was-taken/Atlus-Script-Tools** (AtlusScriptCompiler, `-Library P5R -Encoding P5`) +
   **Amicitia wiki** (BF/BMD/MSG format pages) + **docs.shrinefox.com** (P5R PC mod support +
   scripting intro) — the script/message backbone for dialogue features.

## Also useful

- **RyoTune/SharedScans** (`SharedScans.Interfaces` NuGet) — share sig-scans between mods; the
  standard way to publish found addresses.
- **RyoTune/Ryo** — audio add/replace framework, supports P5R (alternative for our cue sounds).
- **Amicitia/Persona-5-Royal-Mod-Menu** — full in-game trainer written ENTIRELY in
  flowscript/messagescript (replaces the Square-button function). Proves teleports/state
  manipulation are reachable from script alone — our BIT-gated teleport mechanism has a direct
  P5R analogue; its .flow/.msg sources are working samples.
- **SpyPidgeon/p5rpc.tools.modmenu** (2026-09-27 search) — C++ detours + ImGui OVERLAY mod menu, WIP
  (~20 %): runs flowscript functions, party / table editing planned. Not screen-reader readable. No P5R
  mod was found that adds options to the game's OWN Settings screen (`MOD_MENU_PLAN.md` → Prior art).
- **DeathChaos25/P5NameTBLEditor** — NAME.TBL extract/repack: character/persona/skill/item name
  strings (data-side name source, like P4G's init_free.bin enemy names).
- **DeathChaos25/p5_library_ex** — extended flowscript function library (documents IDs beyond
  stock).
- **ShrineFox/AtlusMSGEditor** — text-editing project manager supporting P5R PC.
- **rirurin/opengfd** — Rust reimplementation of the Atlus GFD engine (P5R/Metaphor) — deepest
  public struct-level engine knowledge (object/task/graphics structures), graphics-oriented.
  Also rirurin/ghidra-scripts (Persona-targeted helpers).
- **AnimatedSwine37/p5r.enhance.cbt.reloaded**, **p5rpc.rpc** (reads live location/time state),
  **Ruimusume/P5R** (item IDs; Switch-focused, verify before trusting).

## Accessibility survey (2026-08-11) — what the community has that WE can use

**The decisive question for any mod is HOW IT DRAWS ITS TEXT**, because that decides whether
our existing readers see it for free:

| how the mod renders | readable by us? | why |
|---|---|---|
| edits the game's **message files** (`.bmd`/`.msg`) | ✅ **free** | our reader reads the loaded message buffer, so injected text is just more text |
| built in **flowscript** (uses the game's own message/selection windows) | ✅ **free** | `DialogueReader` + `SelectionCursor` already read those windows |
| draws its **own overlay** (custom UI, ImGui-style, numpad-driven) | ❌ | never touches the game's text path; would need separate RE |

### Worth adopting

1. **Cheat-sheet family** — *Classroom and Confidant Cheat Sheet* (Haalyle,
   gamebanana.com/mods/408100; also /399412, /589952, /410923 multi-language) marks the
   optimal classroom/confidant answers **inside the dialogue options themselves**, installed
   as a normal mod-loader mod. This is the P5R answer to "which confidant choice is best",
   and because it rides the message system our choice reader should speak the markers with
   **zero mod work**. ⚠ TEST FIRST: if a marker is a colour/control code rather than a
   character, our decoder length-skips it and it is silent — in that case we'd read the
   marker's control code deliberately.
2. **Speak Your Mind** (gamebanana.com/mods/502763) — flags the highest-point dialogue
   option with a `+` symbol (and can grant full points regardless of answer). Same mechanism,
   same free-accessibility expectation. Note its indicator assumes a matching-arcana Persona.
3. **Secre-C/p5rpc.flowscriptframework** (gamebanana.com/mods/510809) — register NEW
   flowscript functions **without replacing existing ones**. This is the piece P4G never had:
   our fast-travel / "what can I do today" features can be OUR OWN script functions instead
   of P4G's fragile `field.flow` softhook + a dependency on someone else's sub-menu.
4. **Amicitia/Persona-5-Royal-Mod-Menu** — a full trainer written entirely in flowscript +
   messagescript (personas, skills, items, **confidant ranks**, date/weather, clipping),
   opened by replacing the Square-button function. **Because it is script-based, its menus
   use the game's own message windows — our readers would already read it.** The closest
   analogue to P4G's customSubMenu, and the `.flow`/`.msg` sources are working samples for
   building ours. ⚠ Repo is archived/marked obsolete — treat as reference, not a dependency.

### Useful but NOT accessible as-is

- **Zolika1351 ZMenu** (zolika1351.pages.dev/mods/persona5menu) — the most capable trainer:
  **warp to any level**, save/load teleport coordinates, edit confidant XP/level, items,
  party. But it draws its own overlay and is driven by F7 + numpad, so **our reader cannot
  see it**. Its *capabilities* are the interesting part (teleport especially); making it
  readable would be a separate RE job. Steam only, not GamePass.
- **Secre-C/p5rpc.evtCommandLogger** — dev tool: dumps event/cutscene commands live. The
  route to cutscene-description triggers when we get there.
- **Tutorial Skip / Quick Intro** family — reduce unskippable time; relevant to test loops
  more than to accessibility.

**Strategic conclusion:** prefer script-based and message-file-based mods. They are readable
for free, which means a community QoL mod can become an accessibility feature at no cost —
the P4G customSubMenu lesson, but with better tooling here.

### GitHub sweep for time-savers (2026-08-11)

**Data sets worth integrating (not mods — just answers we can speak on demand):**

- **sexnine/p5-negotiation-guide** — complete shadow-negotiation answers for P5/P5R.
  Shadow negotiation is a timed multiple-choice exchange with personality-dependent answers;
  sighted players use a wiki mid-fight. Having the answers locally makes it an **on-demand
  hint**, and it is exactly the kind of levelling P4G's analysis gating did.
- **JadaMaar/Persona5R-fusion-helper** — generates/visualises P5R fusion trees. Fusion is a
  deep, multi-screen menu; a planner that answers "what makes X" would spare a lot of
  blind navigation. Both are data/algorithms we'd consume, so no dependency risk.

**RE resources — thin, as expected:**

- **rirurin/opengfd** — Rust reimplementation of parts of Atlus' GFD engine (P5R, Metaphor,
  Catherine FB, the Dancing games). Its README does NOT enumerate task/object/UI/message
  structs, and it is built as a Reloaded dependency rather than documentation, so treat it
  as **source to read when stuck on an engine struct**, not a spec. Same author's
  `ghidra-scripts` and `Atlus-Script-Tools` are general-purpose helpers.
- ⚠ rirurin's recent output is mostly **Persona 3 Reload** (Unreal Engine) — different
  engine, so `p3rpc.*` / `riri.*` repos do not transfer to P5R. `riri.flowscriptframework`
  is the P3R twin of the P5R flowscript framework, useful only as a design reference.
- The `persona-5-royal` GitHub topic has **no** RE/symbol/offset repositories — it is themes,
  guides and a fusion tool. **This re-confirms the 2026-08-05 finding: there is no public
  P5R.exe symbol dump or address database.** Our own `RE_FINDINGS.md` is the asset here.

## Verified absences (searched 2026-08-05 — don't waste time hunting)

- **No public Ghidra/IDA database, symbol dump, or address gist for P5R.exe** (Denuvo makes
  sharing dumps legally radioactive). Menu structs, the task system, and the dialogue renderer
  must be re-derived in-house — P4G's named-task-registry + snapshot-diff methods are the right
  hypotheses.
- **No prior accessibility work for P5R PC** — no mod, no forum thread, no prototype; the P4G
  Access repo has zero forks. This mod would be the first.
- **Lyall has no P5RFix** (only P5StrikersFix, a different game).
- Rirurin has no dedicated P5R struct-research repo (his current work is P3R/Unreal).
