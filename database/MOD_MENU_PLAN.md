# The mod's settings menu — plan (prepared 2026-09-27)

## ✅ DECIDED AND BUILT (2026-09-27): option C — the spoken menu on F1

Haru chose C ("the menu like p4g, where it's not something you can see"), keyboard to open it "for
now", the pad to drive it once open, and nothing may move in the game while it is open. The design
below was approved in chat ("All good"); Claude then built and verified it alone (RE_FINDINGS §52).

| | |
|---|---|
| open / close | F1 (keyboard only); Escape or pad B at the top also closes |
| move | Up / Down or d-pad: sections, then rows; both wrap. Section moves play the category flip, row moves the item tick |
| change | Left / Right or d-pad: a value, or a sound's volume (plays the sound). Enter or A: open a section, toggle a checkbox or a sound |
| speech | row: "Name, value. Description. N of M."; change: "Name, new value." |
| while open | the game gets NO keyboard and NO pad input; keys held at close stay hidden until released; mod keys pause |
| General | Menu and animation descriptions (the look lines, the All-Out's brawl and finish too: always / once per session (default) / once ever / never); Always lock the camera to north (checkbox, off); Always turn on wall sounds (checkbox, off) |
| Sounds | nine sounds, each on / off + volume 0–200 % (step 10, default 100 = today's loudness): beacon real world, beacon Metaverse, Third Eye tone, turn cue, arrival, category, item, walls (on / off = the O key, this session), door |
| Help | `database\help_content.json` (shipped flat; edit, copy to the mod folder, restart): the scanner, getting there, sounds and the camera, where and when, this menu |
| Restore defaults | Enter twice within 5 s |
| saved | `mod_settings.json` in the mod folder, at every change (keep it out of release zips) |

Code: `Components\ModMenu.cs` (the menu), `Input\InputBlock.cs` (the two hooks), `ModSettings.cs`
(persistence + `Defaults`), `SoundSettings.cs`, `Components\Looks.cs` (every look line asks it),
`Audio\OneShot.cs` (`UiSounds`). Later: a pad combination to open it; option A as polish.

Haru (2026-09-27): "we want to make a mod menu, and I wish I can make the mod settings in the game
settings with a new tab for accessibility, means it'll be native but I'm not sure how possible is
that, so let's prepare so the next session takes off."

## What exists today

- **Nothing is saved.** The only persisted settings are Reloaded's own (`Config.cs`: Debug Mode, the
  extracted-data folder). Every in-game toggle resets at launch: wall sounds (O, off), street names
  (Numpad 9, on), and every sound level is a constant in code (`FieldNavigator`: categoryFlip 0.2,
  categoryItem 0.45; `RouteGuide`: beacon2 / beacon3, turn cue 0.6, beaconReach 0.7; `WallTones`: the
  four wall sounds + door).
- **P4G Access already solved the menu** (read-only reference: `<P4G>\database\SETTINGS_MENU.md`,
  `Components\SettingsMenu.cs`, `ModSettings.cs`, `SoundSettings.cs`, `help_content.json`): a
  mod-drawn SPOKEN menu on F1 / LT+RT+Start — Sound volumes (every sound, 0–200 %, preview on change),
  Readers on/off, Help (every control + game tips, from an editable JSON), Restore defaults (double
  Enter); saved instantly to `mod_settings.json`. Its hard part was INPUT CAPTURE: two hooks hid the
  menu's keys and pad buttons from the game until every key was released after closing (the tail of
  the closing Escape once closed the game's pause menu underneath), and synthesized arrows need
  `KEYEVENTF_EXTENDEDKEY` or NVDA swallows them as numpad review keys.

## Prior art — searched 2026-09-27 (Haru: "is there no mod that tried this in P5R modding?")

**No known P5R mod adds a tab or an option to the game's own Settings screen.** What exists:
- **Amicitia / ShrineFox "Persona 5 (Royal) Mod Menu"** (github.com/ShrineFox/Persona-5-Mod-Menu,
  github.com/Amicitia/Persona-5-Royal-Mod-Menu; PC through Reloaded-II + `p5rpc.misc.modmenu`): a full
  trainer written in flowscript + messagescript that REPLACES THE SQUARE-BUTTON FUNCTION in the field;
  its menus are the game's own message windows and choice lists — option B's precedent, and our
  readers already read that kind of window. Scripts built with AtlusScriptCompiler into the Essentials
  CPK folder.
- **SpyPigeon's `p5rpc.tools.modmenu`** (github.com/SpyPidgeon/p5rpc.tools.modmenu, GameBanana WIP
  100310): C++ with detours + an ImGui OVERLAY drawn over the game, "20 % complete" (run flowscript
  functions; party / table / file editing planned). Not native, and an ImGui overlay is not readable by
  a screen reader — not a model for us.
- **Everyone else** (Custom Bonus Tweaks, p5rpc.uitoggler, …) keeps settings in Reloaded-II's own
  "Configure Mod" window, OUTSIDE the game — where our Debug Mode setting already sits.
- The closest native precedent is from P4G PC: "Custom Sub Menu" added entries to P4G's in-game
  sub-menu; nothing like it was found for P5R's camp menu or Settings.

So option A would be a first; option B follows the one proven in-game P5R mod menu.

## Finding: a NATIVE tab in the game's Settings is hard-coded, not data

From the decompilation of the tab list's own handler, **FUN_140C29F90** (`C:\p5r_re\scripts\exmenu.out`;
labels in `config_range.out`), task `ConfigCategoryMenu`:

- On create (message −3) it builds the list widget with **5 items** and passes **5 fixed screen
  positions** (`thunk_FUN_157A46E70(widget, 0, positions, 5)`, positions from float constants
  `DAT_14199DEB0`…). The captions are artwork (CLAUDE.md: "option and tab captions are sprites").
- On confirm it switches on the tab index — **a hard-coded switch**: 0 → creates task `ConfigExMenu`
  (System; `FUN_1401943D0(…, "ConfigExMenu", …)` + `thunk_FUN_14B68F130(task, mode)`), 1 → Sound
  (`FUN_140C43220`), 2 → Graphics (`FUN_140C35EC0`), 3 → Display (`FUN_140C31580`), 4 → Key
  Configuration (`FUN_140C3E8E0`). Each screen is a C++ object of the PC port, much of its logic in
  `thunk_FUN_14B…` / `thunk_FUN_157…` functions (readable, but slower going — CLAUDE.md Ghidra note 6).
- The System screen's rows are setting IDS (`obj + 0x20 + row*2`), labels / descriptions looked up by
  id in the game's tables, values bytes at `obj + 0x388 + id*0x20` in the game's own settings state,
  which the game SAVES to its config file (RE_FINDINGS §9).

So a 6th tab means: a hook on FUN_140C29F90 to make 6 items (and a 6th position), a new caption
sprite (SPD emulation can add one), and a whole screen for index 5 — either our own object (drawing
code we do not have) or the System engine with OUR ids, which then collide with the game's value
table and its save file. Doable in principle, several sessions of RE, crash risk in the Settings
code, and every new setting needs its own native plumbing. What it buys: SIGHTED people see it. For
Haru the speech is the same as the options below.

## The options (Haru decides)

| | A. Native "Accessibility" tab | B. Menu made of the game's own windows | C. Spoken mod menu (P4G style) |
|---|---|---|---|
| looks like | a 6th tab in Settings | the game's message box + choice list, like "…What should I do?" | nothing on screen (speech only) |
| open it | Settings → the 6th tab | a mod key (or a field button, as the Amicitia mod menu does) | a mod key (F1 / pad combo), anywhere; can also be offered from the Settings tab list |
| values | native on/off / sliders, if we can reuse the System engine | chosen from a list ("Wall sounds: on / off"); a volume = pick a level, no left/right | left/right adjust with a sound preview, like P4G |
| reads with | our Settings reader (extend) | our dialogue + choice readers (already work) | its own speech |
| unknowns | the 6th tab's screen; the id / value table and the save file; a caption sprite | how the mod opens a choice box with ITS OWN text (a BMD via file emulation + a flowscript procedure, or message variables); can C# start a script procedure? | the INPUT hook (keep the game blind while open) — P5R's input manager is partly known (`*(0x142959770)`, RE_FINDINGS §50c) |
| effort / risk | high / high | medium / medium | low–medium / low (proven design) |

**Recommendation:** C first — it gives Haru every setting, previews and help now, on a design Haru
already used for a whole game — **with an entry point inside the game's Settings** (on the tab list the
mod says "Accessibility settings: F1", or a pad button opens it there). Keep A as a later polish if a
visible tab still matters (e.g. for a public release to sighted helpers). B is the middle road if
"looks native" matters more than sliders.

## What the menu would hold (to confirm with Haru)

- **Sounds**: one volume per sound — navigation beacon (real world / Metaverse), Third Eye tone, turn
  cue, arrival, category / entry clicks, wall sounds, door sound.
- **Speech**: "N of M" positions on/off; LOOK lines on/off (once per session today); descriptions read
  automatically (items, skills, Challenge modes) on/off; ambient chatter on/off.
- **Navigation defaults** (saved): wall sounds on at start, street names on at start, camera hold.
- **Help**: every mod key (the scanner, P, Ctrl, \, Backspace, O, Numpad 1/5/7/8/9…) + short tips.
- **Restore defaults.** Everything saved at once to `mod_settings.json` in the mod folder.

## First steps for the next session, per option

- **C:** port P4G's `ModSettings` / `SoundSettings` (persistence + defaults), a `SettingsMenu`
  component on `Hotkeys`, and FIND P5R's input read to mask while open (text-first won't help — start
  from the input manager `*(0x142959770)` and its keyboard / pad read functions; DirectInput keyboard,
  the pad through the same manager). Prototype the capture with PadDriver + sendkey (rule 11).
- **B:** read the Amicitia mod menu's `.flow` / `.msg` (how it opens and loops a SEL), check whether a
  builtin can run a script procedure from C# (`database\tools\flow_builtin_addr.py`), and whether the
  BMD emulator can add our messages to an always-loaded file.
- **A:** decompile `thunk_FUN_14B68F130` (the System screen's constructor: where its id list comes
  from, per mode), the value table's size and the config save, and the tab widget's item / caption
  source (`thunk_FUN_157A46E70`, `thunk_FUN_157B53310`).
