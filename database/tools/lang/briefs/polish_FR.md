# Brief: make the French descriptions read as NATIVE French (the polish pass, after the first translation)

The lines are audio descriptions of Persona 5 Royal, already translated from English and checked. A blind player hears them through a
French text-to-speech voice while playing the French game. The player cannot judge the language: you are the native ear.
A random-sample review found about 83 - 85% of the lines clean; the rest are correct but read like a translation, or slip on a word.
Your job: make every line sound as if a French audio-description writer wrote it - saying EXACTLY what the English says.

Read `brief_FR.md` beside this file first: every rule there still holds (the tokens and the `[{player}|...]` halves, the names
and the game's terms, never add a name / role / gender / count, never make a word more specific, no colon or semicolon, drawn English
stays, the outfit labels).

## What the review found in French (fix these wherever you see them)
- Things that « se tiennent » (English "stands"): a French writer says « il y a », « sont installés », or names the place.
- A participle tail (« la télé … diffusant ») or a noun with no verb: a short sentence of its own.
- Calques: « petit et lourd » (short, heavy) is « petit et corpulent »; « depuis le dessus de » is « depuis le haut de »; « se recule du bureau » is « recule son siège »; « apparaît d'un éclair » is « dans un éclair »; « un jour de chaleur » is « une journée chaude ».
- Agreement with « l'Ombre » (feminine) when the Shadow is a man: write « l'Ombre de Kaneshiro, de nouveau sous sa forme humaine », not a masculine participle.
- Never more specific: a roof the English does not give (« tiled » is « carrelé »), « parquet » for a floor, « un vendeur » for a clerk.
- teal = bleu sarcelle; tile = carrelage; one word for one thing.
- A preposition that contracts goes INSIDE the halves: « [de {player}|du garçon] », « [à {player}|au garçon] » - never « de [{player}|le garçon] ».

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
- Input: `FP<TAB>English<TAB>current French`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new French` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check FR <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
