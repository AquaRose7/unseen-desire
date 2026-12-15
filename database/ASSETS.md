# ASSETS.md — Extracted game data (2026-08-06)

All five CPKs are fully extracted and verified. This is the raw-material library for
every future text/table/script feature.

## Where everything lives

| CPK | Extracted to | Files | Size on disk |
|---|---|---|---|
| `EN.CPK` (English localization) | `D:\P5R_Extracted\EN\` | 8,584 | 3.1 GB |
| `BASE.CPK` (main game data) | `D:\P5R_Extracted\BASE\` | 44,934 | 60.4 GB |
| `SOUND_E.CPK` | `D:\P5R_Extracted\SOUND_E\` | 3,352 | 3.0 GB |
| `SOUND_J.CPK` | `D:\P5R_Extracted\SOUND_J\` | 3,352 | 3.2 GB |
| `MOVIE_JE.CPK` | `D:\P5R_Extracted\MOVIE_JE\` | 103 | 7.3 GB |

- Extraction logs: `D:\P5R_Extracted\_logs\`.
- **Full per-CPK file listings** (searchable index, size + path per line):
  `database\cpk_listings\{EN,BASE,SOUND_E,SOUND_J,MOVIE_JE}.txt`. Grep these before
  touching the 60 GB tree.
- File counts match the CPK directories exactly; zero zero-byte files; random BMD/DDS/BF/TBL
  spot-checks all show correct magic (`MSG1` big-endian, `DDS `, `FLW0`, sane TBL sections).
- `EN.CPK` files override same-path `BASE.CPK` files at runtime (localization overlay).
  For any text asset, check `EN\` first, fall back to `BASE\`.

## ⚠ THE ENCRYPTION TRAP (cost one crashed extraction run)

**P5R's CRILAYLA-compressed CPK entries are encrypted.** Extracting them without the
P5R decryption function makes `CriLayla.Decompress` read wild pointers →
`AccessViolationException`, hard process crash (exit 0xC0000005). Uncompressed entries
(most sound/movies, some small BMDs/TBLs/BFs) extract fine without it, which makes
small-sample tests **falsely reassuring** — test files worked, then the bulk run crashed
in seconds.

Fix (already in `database\tools\CpkExtractor\Program.cs`):

```csharp
InPlaceDecryptionFunction P5RDecrypt =
    CriFsLib.Instance.GetKnownDecryptionFunction(KnownDecryptionFunction.P5R);
// pass P5RDecrypt (not null) to CpkHelper.ExtractFile
```

The delegate no-ops on unencrypted entries, so it is always safe to pass.

## Toolchain state (all rebuilt + verified on real P5R files 2026-08-06)

| Tool | State |
|---|---|
| `database\tools\CpkExtractor` | P5R decryption wired in; csproj HintPaths fixed to the real mods dir (`D:\H I O\persona 5 royal mods\Mods\crifs.v2.hook\x64\`). |
| `database\tools\BmdDecompiler` | Now prefers `AtlusEncoding.Persona5RoyalEFIGS` + library `P5R` (falls back to P4 names). Verified: battle BMD → readable English with speaker labels. |
| `database\tools\BfDecompiler` | Same encoding/library fix. Verified: enemy AI `.BF` → clean FlowScript with named builtins (`AI_CHK_MYHP`, `BIT_ON`, `AI_ACT_SKILL`, …). |

All three tools' csproj files had a literal `<reloaded-mods>` placeholder (invalid XML —
they had never been rebuilt in this tree). Real path is `D:\H I O\persona 5 royal mods\Mods\`.

## Layout highlights (where mod-relevant data sits)

- `EN\EVENT_DATA\MESSAGE\E###\E###_###.BMD` — event/cutscene dialogue, localized.
- `BASE\BATTLE\TABLE\*.TBL` — PERSONA, SKILL, ITEM, UNIT, ENCOUNT, PLAYER, VISUAL tables
  (13 TBLs; big-endian, section-size-prefixed — same family as P4G's).
- `BASE\BATTLE\SCRIPT\ENEMY\BTL_AI####.BF` — per-enemy AI flowscripts.
- `EN\BATTLE\ANALYZE\BOSS_NAME_*.DDS` — **boss names on the Analyze screen are baked DDS
  art, not text** → a P4G-style "silent screen"; plan on task-registry/struct reads there.
- `BASE\FIELD\` — field data (relevant to the navigation work in `RE_FINDINGS.md`).
- `BASE\INIT\`, `EN\INIT\` — boot-time resident data (look here for NAME.TBL-style
  name tables via PAK containers).
- `EN\TUTORIAL\`, `EN\CAMP\` (menu), `EN\FACILITY\`, `EN\COMMUNITY\` (confidants) —
  localized UI/system text by subsystem.

Sound is CriWare ACB/AWB (cue names in ACBs may matter later for audio triggers);
movies are USM. Neither is needed for the text pipeline.

## The Reloaded II install on this machine (moved here from CLAUDE.md, 2026-09-28)

Machine-specific — keep these paths out of any public repo.

- Launcher: `D:\Downloads\Release\Reloaded-II.exe`. Mods folder: `D:\H I O\persona 5 royal mods\Mods\`
  (`$(RELOADEDIIMODS)`, the build's output path). The P5R app is `p5r.exe`; its enabled mods are in
  `D:\H I O\persona 5 royal mods\Apps\p5r.exe\AppConfig.json` (the stale `p5r.exe_dup*` entries have no mods).
- Already installed and working there: `p5rpc.modloader` (supports p5r.exe), ALL file-emulation frameworks
  (`.bf` FlowScript, `.bmd`, `.pak`, `.spd`, `.awb`), SigScan, SharedLib.Hooks, the CriFs hook, and `p5rpc.lib` —
  the full framework stack the P4G mod depended on, P5R-native (Reloaded's Persona ecosystem was built FOR P5R first).
