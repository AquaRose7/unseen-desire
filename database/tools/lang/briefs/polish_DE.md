# Brief: make the German descriptions read as NATIVE German (the polish pass, after the first translation)

The lines are audio descriptions of Persona 5 Royal, already translated from English and checked. A blind player hears them through a
German text-to-speech voice while playing the German game. The player cannot judge the language: you are the native ear.
A random-sample review found about 83 - 85% of the lines clean; the rest are correct but read like a translation, or slip on a word.
Your job: make every line sound as if a German audio-description writer wrote it - saying EXACTLY what the English says.

Read `brief_DE.md` beside this file first: every rule there still holds (the tokens and the `[{player}|...]` halves, the names
and the game's terms, never add a name / role / gender / count, never make a word more specific, no colon or semicolon, drawn English
stays, the outfit labels).

## What the review found in German (fix these wherever you see them)
- Calques in long descriptions: « mit einem erhobenen Knie » is « mit angewinkeltem Knie »; « hängt offen in einem leeren Blick » is « Der Kiefer hängt offen, der Blick ist leer »; « stößt einen Finger in Anns Richtung » is « zeigt mit dem Finger auf Ann ».
- Long nested sentences the ear loses: split them; the verb where German puts it.
- Never more specific: « Getränkeautomaten » / « Essensautomat » for vending / ticket machines, « Verkäufer » for a clerk (« Verkaufskraft »), « Teich » for a pool (« Lache »).
- Rare, written-only words: « birst » (zerspringt), « hasten » (eilen).
- One form: tile = Fliesen; orangefarben, türkisfarben (declined), never « orangen » / « oranges » / « türkisen ».
- A number the English writes as a word stays a word (zwei, not 2).
- The SIU is « die Sonderermittlungseinheit » - never the letters SEE (a voice reads « See »); teal = petrolfarben, turquoise = türkisfarben; the counter in Leblanc = Tresen.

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
- Input: `FP<TAB>English<TAB>current German`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new German` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check DE <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
