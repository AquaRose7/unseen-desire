# Brief: make the Traditional Chinese descriptions read as NATIVE Traditional Chinese (the polish pass, after the first translation)

The lines are audio descriptions of Persona 5 Royal, already translated from English and checked. A blind player hears them through a
Traditional Chinese text-to-speech voice while playing the Traditional Chinese game. The player cannot judge the language: you are the native ear.
A random-sample review found about 83 - 85% of the lines clean; the rest are correct but read like a translation, or slip on a word.
Your job: make every line sound as if a Traditional Chinese audio-description writer wrote it - saying EXACTLY what the English says.

Read `brief_TC.md` beside this file first: every rule there still holds (the tokens and the `[{player}|...]` halves, the names
and the game's terms, never add a name / role / gender / count, never make a word more specific, no colon or semicolon, drawn English
stays, the outfit labels).

## What the review found in Traditional Chinese (fix these wherever you see them)
- One word for one thing across the table: the friends = 夥伴們 (not 同伴們); a café = 咖啡廳; Leblanc's bar counter = 吧檯, a shop's counter = 櫃檯; the startle mark (the comic « ! » over someone) = 驚嘆號; a gallery = 畫廊, a museum = 美術館.
- Never more specific than the English, never a part dropped: a shelf = 架子 (not 貨架), a balcony is not 包廂, « tied with pink » is not 髮繩, « bruised » is not 滿臉瘀青; « reaches up TO it » keeps its target, « fires UP » keeps its direction.
- English-order 的-chains that blur two things (a door and an arch): split the sentence, one thing per clause.
- The natural object word: a chest sash = 肩帶 / 綬帶 (not 腰帶), bars = 鐵條 (not 欄杆), a smirk = 得意地笑 (not 冷笑, a sneer); « 骨頭手 » reads as translation - say it as a Taiwanese writer would.
- Taiwan usage, not mainland: 影片, 網路, 計程車, 便利商店.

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
- Input: `FP<TAB>English<TAB>current Traditional Chinese`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new Traditional Chinese` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check TC <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
