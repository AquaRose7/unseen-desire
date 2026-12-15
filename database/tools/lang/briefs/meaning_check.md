# Brief: the MEANING check of the descriptions (every language, after the polish)

The lines are audio descriptions of Persona 5 Royal for a blind player, translated from English and polished to read as native
{LANGUAGE}. Samples found them 86 - 95% clean; what is left is mostly MEANING: a word that says a little more, a little less or
something else than the English. A blind player cannot see the picture to correct us - the line is all they get.

Your ONLY job: read every line beside its English and find where the {LANGUAGE} does not say what the English says. Not style:
the line was already polished by a native writer; leave its wording alone unless the meaning is wrong.

## What counts
- ADDED: a thing, a colour, a number, a name, a role, a gender, an emotion, a "seems", a reason the English does not give
  ("the others" made "his friends"; "a clerk" given a gender; "they" given a gender; "coffee" when the English says "the cup").
- DROPPED: a thing, a colour, an action, a direction, a place the English gives (a line that lost "lit red", "up", "behind it").
- SPECIFIC: a general English word made specific ("beams" -> laser beams, "a shelf" -> a store shelf, "red jewel" -> a ruby,
  "shoes" -> leather shoes, "a sash" -> a belt).
- WRONG: a word that means something else (a ship's "port" side translated as a harbour; a grappling hook that "fires" turned
  into gunfire; "a smirk" turned into a sneer; who does what to whom swapped; a relation turned round - the band ABOVE the walls
  became below them; "her sister" made the wrong sister).
- NOT a fault: a different but equivalent wording, a split sentence, a natural order, the game's own names and terms (the glossary
  and the names may differ from the English on purpose: Mona is Morgana's codename; Shadow Mariko is 球子 / 타마코 in the Asian
  games), drawn English kept in Latin letters, a sign translated in quotes.
- A GENDER in a language whose nouns have one: the ordinary generic form is NOT a fault - French, Spanish and Italian's
  masculine (un employé, el dependiente, il commesso), German's common neutral nouns (Bedienung, Verkaufskraft). Never replace a
  plain noun with a circumlocution ("una persona del negozio"). A woman the game shows (Sumire's coach) stays feminine. The
  fault is a gender the English withholds made explicit where the language had no need to (a pronoun, an adjective, "she").

## Keep
- Every `{token}` and every `[{player}|...]` exactly; the particle either-form after a slot in Korean.
- No colon or semicolon; the punctuation of the brief (`brief_{CODE}.md` beside this file - read its first part).
- The fix changes as little as it can: the wrong word, the missing clause - not the rest of the line.

## Input and output
- Input: `FP<TAB>English<TAB>current {LANGUAGE}`, in the game's order (consecutive lines are often one scene: use them for who is who).
- Output: ONLY the lines with a meaning fault, `FP<TAB>the whole corrected {LANGUAGE} line`, with the Write tool, and beside it a short
  list `FP CATEGORY: what was wrong` in your final message. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check {CODE} <your output file>`
  must end "N lines, 0 problems".
