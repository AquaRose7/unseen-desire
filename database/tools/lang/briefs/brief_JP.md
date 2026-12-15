# Brief for a description translator (plan database\plans\2026-12-13-descriptions.md)

You translate AUDIO DESCRIPTIONS of Persona 5 Royal for a blind player who plays the game in Japanese. A text-to-speech voice
reads each line aloud during the game's scenes (a scene's cues) or when the player asks what a character looks like (portrait looks).
The player hears the game's own voices and its text in Japanese; your line must sound like it belongs to that game.

## Input and output
- Input: a file of lines `FP<TAB>English`. Output: a file of lines `FP<TAB>translation`: the SAME FP, one line for every input line,
  in the same order, nothing else (no notes, no numbering, no blank lines). Never a tab or a line break inside a translation.

## Keep exactly
- `{player}` and `{kasumi}` as they are (the mod fills in the names).
- `[{player}|the boy]`: keep `[{player}|` and `]`, translate only the words after `|` (what is said before the player has named the
  hero): `[{player}|the boy]` -> `[{player}|少年]`. The same for its other forms (`[{player}|The boy]`, `[{player}|the boy's]`).
- English letters the picture itself shows (a T-shirt reading NO MORE RULES, a sign, LOAD): as written.
- Numbers as digits.

## Names: the game's own, never more than the English gives
- A person is named as the Japanese game names them: the GLOSSARY file beside this brief (`English<TAB>Japanese<TAB>count`).
  Use the SAME PART of the name the English uses: the given name for a given name (Ryuji -> the glossary's given name), the family name
  for a family name (Akechi, Kawakami). Codenames: Joker ジョーカー, Skull スカル, Mona モナ, Panther パンサー, Fox フォックス, Queen クイーン, Noir ノワール, Oracle ナビ, Crow クロウ, Violet ヴァイオレット.
- NEVER turn a pronoun or a vague word for a person into a ROLE or a NAME ("the blast hurls him" is not "hurls the king"; "he
  slaps it shut" is not "the detective slaps"): keep a pronoun, or leave the subject out where the language allows - exactly as
  unspecific as the English. (The sample review of the Japanese run found this as its one serious habit.)
- NEVER add a name the English line does not have, never turn "a young man" or "a girl" into a name (the player has not learned it
  yet: a spoiler). Never drop a name either.
- The glossary's names of THINGS (Persona, enemy, item, arcana ...) apply only where the English means that thing: "Protein Lovers"
  on a vending machine is not the Lovers arcana. A teacher or person the glossary gives only as a LABEL ("歴史の乾") is named by the
  name alone with the title the scene uses (乾先生).
- The outfit words are the same in scene lines as in portrait looks: summer clothes 夏の私服 (never 夏服, the summer uniform).
- Places and game terms by their official Japanese names (the game's own): Leblanc ルブラン, Shujin Academy 秀尽学園, Shibuya 渋谷, Yongen-Jaya 四軒茶屋, the Velvet Room ベルベットルーム, the Metaverse メタバース, a Palace パレス, Mementos メメントス, a Shadow シャドウ, a Persona ペルソナ, the Metaverse Navigator イセカイナビ, the Phantom Thieves 怪盗団, a calling card 予告状, the Treasure オタカラ, a Safe Room セーフルーム, a Will Seed イシ.

## Style (the description rules)
- Present tense, objective: only what is seen. No interpretation, no opinion, nothing added, nothing explained, nothing left out.
- Short and natural for SPEECH: a scene line must fit between two lines of dialogue - as short as the English or shorter.
  Japanese: plain form (常体: 〜する / 〜している), no です/ます, no honorifics; 「、」 and 「。」; a Japanese word where there is one, not katakana English.
- Never make a vague word MORE SPECIFIC ("buns" is not meat buns, "shackles" not leg shackles, a "shrine" not a temple): the word
  as general as the English.
- Written for the EAR: no rare written-only words (in Japanese: 裸地, 翅); a long chain of modifiers split into two short sentences.
- Punctuation: only the language's comma and full stop (、 and 。 in Japanese) - never a semicolon or a colon (a voice pauses oddly);
  a portrait look's "face; label: clothes" becomes face。 label、 clothes。 in Japanese.
- The same English phrase -> the same translation every time (a garment, a color, a place, a recurring description).
- A portrait look is "face and hair; outfit label: clothes": keep that shape; the labels: summer uniform 夏服, winter uniform 冬服, summer clothes 夏の私服, winter clothes 冬の私服, midwinter uniform 真冬の制服, midwinter clothes 真冬の私服, gym clothes 体操着, casual clothes 私服.

## Never pad
Never add words a line does not say to get past the checker ("in English letters", "you can see", "large"): English
letters the English line itself holds (a sign, a logo) are allowed and the checker does not count them.

## Checking yourself before you finish
Every FP present once; every `{...}` and `[{player}|...]` kept; no English sentence left (but drawn English text stays); names only
from the English line, as the glossary writes them.
