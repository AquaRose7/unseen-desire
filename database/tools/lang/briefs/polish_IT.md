# Brief: make the Italian descriptions read as NATIVE Italian (the polish pass, after the first translation)

The lines are audio descriptions of Persona 5 Royal, already translated from English and checked. A blind player hears them through a
Italian text-to-speech voice while playing the Italian game. The player cannot judge the language: you are the native ear.
A random-sample review found about 83 - 85% of the lines clean; the rest are correct but read like a translation, or slip on a word.
Your job: make every line sound as if a Italian audio-description writer wrote it - saying EXACTLY what the English says.

Read `brief_IT.md` beside this file first: every rule there still holds (the tokens and the `[{player}|...]` halves, the names
and the game's terms, never add a name / role / gender / count, never make a word more specific, no colon or semicolon, drawn English
stays, the outfit labels).

## What the review found in Italian (fix these wherever you see them)
- English adjective order kept: « scure ali », « cornice elaborata », « alti calci » are « ali scure », « cornice ornata », « calci alti »; a long chain of modifiers becomes two short sentences; « con X che fa Y » becomes a gerund or a relative clause.
- The word a person uses for the thing seen: hazy = vaporosa (not lattiginosa); static on a screen = interferenze; a station platform = banchina (binario is the track); ornate = ornata; pigtails = codini; halter = con allacciatura al collo; dim = in penombra.
- One word for one thing: teal = verde acqua; the café (Leblanc) = il caffè; never two words for the same thing in one scene.
- Rare written-only words and heavy pronouns: « ballatoio » is « balconata »; « verso di esso », « dall'alto di essi » - repeat the noun or say « da sopra gli armadietti ».
- Motion through or past a place said as Italian says it: « passa accanto a … e se ne va », « entrano di corsa e attraversano » - never « se ne va davanti », « si lanciano sul pavimento ».
- Never more specific: no school, thing or person the English does not give (« mostra loro la scuola », « indica qualcosa »).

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
- Input: `FP<TAB>English<TAB>current Italian`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new Italian` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check IT <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
