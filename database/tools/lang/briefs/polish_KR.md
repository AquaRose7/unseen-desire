# Brief: make the Korean descriptions read as NATIVE Korean (the polish pass, after the first translation)

The lines are audio descriptions of Persona 5 Royal, already translated from English and checked. A blind player hears them through a
Korean text-to-speech voice while playing the Korean game. The player cannot judge the language: you are the native ear.
A random-sample review found about 83 - 85% of the lines clean; the rest are correct but read like a translation, or slip on a word.
Your job: make every line sound as if a Korean audio-description writer wrote it - saying EXACTLY what the English says.

Read `brief_KR.md` beside this file first: every rule there still holds (the tokens and the `[{player}|...]` halves, the names
and the game's terms, never add a name / role / gender / count, never make a word more specific, no colon or semicolon, drawn English
stays, the outfit labels).

## What the review found in Korean (fix these wherever you see them)
- Never make a pronoun or « they » specific: no name where the English says « he » (모르가나는, 유스케의 for « his »), no count for « them » (두 사람): keep 그가 / 그들을, or drop the subject as Korean does.
- The plain spoken word the ear catches at once: 벽감 is 움푹 들어간 곳, 연석 is 길가, 메달리온 is 원형 무늬, 쉐브론 is V자 무늬; never 장갑복 (heard as « gloves »).
- One word per thing across the table, the commoner one: 휴대폰, 엘리베이터, 일행 (the party), 잉크; one word for one corridor.
- The neutral verb, a shade no stronger than the English: a smirk is 씩 웃다 (not 비웃다), rush in is 달려 들어오다, leave is 뜨다 / 떠나다, thrust a finger is 뻗다; an overpass is 고가.
- Drawn interface words stay as written (GET!!, STOCK FULL!!) - but the reading / video / retro-game menus are DRAWN IN KOREAN (독서. 뭘 읽을까…): keep those Korean words. A drawn English word takes its particle directly: STOCK FULL!!이.
- Long sentences chained with 고 / 며 (a hat, a street, a room): two short sentences.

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
- Input: `FP<TAB>English<TAB>current Korean`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new Korean` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check KR <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
