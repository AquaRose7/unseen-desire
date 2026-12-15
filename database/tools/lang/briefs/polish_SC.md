# Brief: make the Simplified Chinese descriptions read as NATIVE Simplified Chinese (the polish pass, after the first translation)

The lines are audio descriptions of Persona 5 Royal, already translated from English and checked. A blind player hears them through a
Simplified Chinese text-to-speech voice while playing the Simplified Chinese game. The player cannot judge the language: you are the native ear.
A random-sample review found about 83 - 85% of the lines clean; the rest are correct but read like a translation, or slip on a word.
Your job: make every line sound as if a Simplified Chinese audio-description writer wrote it - saying EXACTLY what the English says.

Read `brief_SC.md` beside this file first: every rule there still holds (the tokens and the `[{player}|...]` halves, the names
and the game's terms, never add a name / role / gender / count, never make a word more specific, no colon or semicolon, drawn English
stays, the outfit labels).

## What the review found in Simplified Chinese (fix these wherever you see them)
- Never more specific than the English: beams = 光束 (not 激光束), a shelf = 架子 (not 货架); a grappling hook that « fires » is 射出钩索 (never 开火, gunfire); the plain, general word unless the English names the thing.
- Long place lines keep every relation as the English gives it: translate each clause with its own place word and material first, then smooth the order (« walls of polished copper under a wavy dark band » - the band is ABOVE the walls).
- Calques and unusual words: a smirk = 得意地笑 (not 冷笑, a sneer); plum purple = 紫红色; salmon pink = 橙粉色; a shrine gate = 鸟居; « 房间本身 », « 骨头做的手 » and a repeated « 一只……一只 » read as translation - say it the way a Chinese writer would.
- English order in « A corridor of X on a floor of Y »: short parallel clauses, the subject first (走廊两侧是X，地面是Y).
- One rendering per term in the whole table (the startle mark - the comic « ! » flashing over someone - is always 惊叹号); the codenames as written in the brief (Joker, Panther, NAVI), never in capitals.

## Native, in general
- English word order and English lists: a long English sentence of several actions -> two short sentences; a list of clothes or
  features as the language lists them; no passive where the language uses the active; no participle tail tacked on ("…, showing …").
- A noun left without its verb (an English fragment the language would not write) gets the natural verb, or becomes a clean short
  sentence of its own.
- The natural verb and collocation; a common word rather than a rare, written-only one (the ear must catch it at once).
- One word for one thing inside a scene and across the table (a colour, a material, a piece of clothing).

## What you must NOT do
- Change what is said: no meaning added, dropped or interpreted; no emotion, no "seems", no explanation.
- Make a line longer than it needs to be: a scene line must fit between two lines of dialogue. Native usually means SHORTER.
- Touch the names, the codenames, the game's terms, the outfit labels, the tokens, the drawn English.
- Rewrite a line that already reads as native: leave it out of your output.

## Input and output
- Input: `FP<TAB>English<TAB>current Simplified Chinese`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new Simplified Chinese` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check SC <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
