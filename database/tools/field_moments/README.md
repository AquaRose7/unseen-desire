# Field moments - the field scripts' animations, as data and drawings

Plan: `database\plans\2026-11-28-field-moments.md` (ledger beside it). The descriptions: `database\field_moments\Fmmm_nnn.txt`.

1. Decompile the field scripts (once, ~2 min with 12 at a time): every `.BF` under `D:\P5R_Extracted\EN\SCRIPT\FIELD`, `EN\FIELD\*`,
   `BASE\FIELD\*`, `BASE\SCRIPT\FIELD`, `BASE\SCHEDULER`, `EN\FACILITY` through `database\tools\BfDecompiler` into a scratch folder,
   same relative paths (`.flow` + `.msg` side by side).
2. `python -X utf8 moments.py <flow root> <out dir> [--field F010_003] [--check-velvet]` -> `<out>\Fmmm_nnn.json` (a field event's
   scripts: `Kmmm_nnn`, a Palace's my-palace hits: `Mmmm_nnn`). `--check-velvet` checks the Velvet Room's known moments ("VELVET OK").
   2026-11-28: 657 fields, 20,240 procedures with a camera or an animation; 2,244 with a FIXED camera shot AND an animation.
3. `python -X utf8 render_moments.py <field json> <out dir> [--proc NAME] [--when 11931=1,171=0]` -> one sheet per moment (Blender in
   the background; `moment_render.py` is its Blender side).

What the JSON knows and does not (2026-11-28):
- Handles: `pc:n` (party slot), `party:id`, `char:C####_###_##` (FLD_NPC_SEARCH_RESHND(char, minor, sub) names the model),
  `clone:<handle>+<pack>` (FLD_MODEL_CLONE_ADDMOTION: the pack `AF<char>_<pack>.GAP`, index 60 + k = its k-th BASE action),
  `obj:id`, `item:id`, `npcid:id` (an NPC TABLE row: its model is NOT resolved yet), `unknown` (a handle passed in from outside).
- A hit procedure `MAIN_<nn>_...` takes its camera from `N_CAM_<nn>_..._SET` of the same script (the hit system calls it first).
- Animation indices below 60 are the model's BASE field set: its table (FIELD\FTD\FLDANIM.FTD?) is not decoded yet.
- Conditions: `"11931=1"` = BIT_CHK(11931) == 1 in force; `"?"` = a test that is not a plain flag (a count, a date, a call).
