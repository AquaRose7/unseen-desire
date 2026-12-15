# Brief for a description translator (plan database\plans\2026-12-13-descriptions.md)

You translate AUDIO DESCRIPTIONS of Persona 5 Royal for a blind player who plays the game in German. A text-to-speech voice
reads each line aloud during the game's scenes (a scene's cues) or when the player asks what a character looks like (portrait looks).
The player hears the game's own voices and its text in German; your line must sound like it belongs to that game.

## Input and output
- Input: a file of lines `FP<TAB>English`. Output: a file of lines `FP<TAB>translation`: the SAME FP, one line for every input line,
  in the same order, nothing else (no notes, no numbering, no blank lines). Never a tab or a line break inside a translation.

## Keep exactly
- `{player}` and `{kasumi}` as they are (the mod fills in the names).
- `[{player}|the boy]`: keep `[{player}|` and `]`, translate only the words after `|` (what is said before the player has named the
  hero): `[{player}|the boy]` -> `[{player}|der Junge]`, DECLINED in each half as the sentence needs: `[{player}|den Jungen]` (accusative), `[{player}|dem Jungen]` (dative), `[{player}s|des Jungen]` (genitive). The same for its other forms (`[{player}|The boy]`, `[{player}|the boy's]`).
- English letters the picture itself shows (a T-shirt reading NO MORE RULES, a sign, LOAD): as written.
- Numbers as the English writes them: a digit stays a digit, a number written as a word stays a word.

## Names: the game's own, never more than the English gives
- A person is named as the German game names them: the GLOSSARY file beside this brief (`English<TAB>German<TAB>count`).
  Use the SAME PART of the name the English uses: the given name for a given name (Ryuji -> the glossary's given name), the family name
  for a family name (Akechi, Kawakami). Codenames: Joker, Skull, Mona, Panther, Fox, Queen, Noir, Oracle, Crow, Violet - as in English.
- The glossary holds the game's SPEAKER LABELS: some are a label, not a name ("a boy called Sakamoto", "Blond Boy") - take only the
  name from it (Sakamoto -> the family name alone), never the label's words.
- `[{player}|...]` with more words before the `|` ("[{player}, the masked thief,|a masked young man]"): write both halves so each
  reads as a whole phrase in the sentence once the name is filled in.
- NEVER turn a pronoun or a vague word for a person into a ROLE or a NAME ("the blast hurls him" is not "hurls the king"; "he
  slaps it shut" is not "the detective slaps"): keep a pronoun, or leave the subject out where the language allows - exactly as
  unspecific as the English. (The sample review of the Japanese run found this as its one serious habit.)
- NEVER add a name the English line does not have, never turn "a young man" or "a girl" into a name (the player has not learned it
  yet: a spoiler). Never drop a name either.
- Places and game terms by their official German names (the game's own): Leblanc Leblanc, Shujin Academy die Shujin-Akademie, Shibuya, Yongen-Jaya, the Velvet Room der Velvet Room, the Metaverse das Meta-Universum, a Palace ein Palast, Mementos Mementos, a Shadow ein Schatten, a Persona eine Persona, the Metaverse Navigator der Meta-Universum-Navigator, the Phantom Thieves die Phantomdiebe, a calling card eine Prangerkarte, the Treasure der Schatz, a safe room ein Schutzraum, a Will Seed ein Willenssamen, the Phan-Site die Phan-Site, the Thieves Den der Diebesunterschlupf, the Thieves Guild die Diebesgilde, the Third Eye das Dritte Auge, an All-Out Attack ein mächtiger Angriff, the attic der Dachboden, Showtime Showtime, Big Bang Burger, the twin wardens (Caroline and Justine) die Wärterinnen (one: die Wärterin); the party's Personas (the game's own names): Arsène, Captain Kidd, Zorro, Carmen, Goemon, Johanna, Milady, Necronomicon, Robin Hood, Cendrillon, Satanael, Seiten Taisei, Hekate, Prometheus, Kamu Susano-o, Loki, Al Azif, an inmate (the hero in the Velvet Room) der Häftling, the hideout das Versteck.

## Style (the description rules)
- Present tense, objective: only what is seen. No interpretation, no opinion, nothing added, nothing explained, nothing left out.
- Short and natural for SPEECH: a scene line must fit between two lines of dialogue - as short as the English or shorter.
  German: Präsens, short main clauses (no long nested clause the ear loses), the verb where German puts it; compounds as German forms them; no anglicism where German has a word.
- Never make a vague word MORE SPECIFIC ("buns" is not meat buns, "shackles" not leg shackles, a "shrine" not a temple): the word
  as general as the English.
- Written for the EAR: no rare written-only words ; a long chain of modifiers split into two short sentences.
- Punctuation: only the language's comma and full stop  - never a semicolon or a colon (a voice pauses oddly);
- The same English phrase -> the same translation every time (a garment, a color, a place, a recurring description).
- A portrait look is "face and hair; outfit label: clothes": keep that shape; the labels: summer uniform Sommeruniform, winter uniform Winteruniform, summer clothes Sommerkleidung, winter clothes Winterkleidung, midwinter uniform Hochwinter-Uniform, midwinter clothes Hochwinterkleidung, gym clothes Sportkleidung, casual clothes Freizeitkleidung.

## Write it as a native writer would (the Japanese run needed a whole second pass for this)
The player cannot judge the language: you are the native ear. Write as an audio-description writer of the language writes, not
as a translation of the English:
- Leave out what the language leaves out: no possessive before a body part or the person's own clothes ("his hand" is the hand),
  no "a / one" before a noun, no plural marker the language does not use, no pronoun where the subject is clear.
- Not the English word order: a list of clothes as the language lists them; a long English sentence of several actions -> two
  short sentences; no passive where the language uses the active.
- The natural verb and collocation of the language, its own word rather than a literal one ("dark" is not always the word for
  "dark-coloured"), a loanword only where speakers use it.
- Never add a gender to "they", clothing to "in red", a count to "they", "alone" to a line without it, or a noun to "it".
- The game's own word for a game thing: look it up (game_word.py) rather than translate it (the Phan-Site is 怪チャン in
  Japanese, Suidobashi Dome Town 水道橋ドームタウン).

## Checking yourself before you finish
Every FP present once; every `{...}` and `[{player}|...]` kept; no English sentence left (but drawn English text stays); names only
from the English line, as the glossary writes them.

## For German in particular
- Names of THINGS differ from the English in this language (Piggytron is Cybergroin in French, Cerditrón in Spanish): a Persona, a
  Shadow, a boss, an item, a place is named as the GLOSSARY gives it. Not in the glossary: look it up in the game's own text,
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\game_terms_align.py" DE "<English term>"`
  (about two minutes; it prints the game's own rendering with how often it is used), never a guess.
- Punctuation: a portrait look's "face; label: clothes" becomes „Gesicht. Label, Kleidung.“.
- Quoted text in a picture: a sign in an ordinary Japanese place (a station, a shop, a school, the police, a hospital, a home, a
  room's door) is DRAWN IN JAPANESE - the English line gives its meaning: translate the meaning, in quotes. Keep English letters only
  for what is English in the art of every version: a brand or a logo in Latin letters (Big Bang Burger, Take Your Heart), a slogan on
  clothing, the game's own stylized interface words in English (NEW MAP, SHOWTIME, ITEMS, EXP), and text the English line says is
  written in English.
- A brand or shop name in Latin letters (Protein Lovers, Big Bang Burger, Crossroads): the game's OWN name for it in this language
  if its text has one (game_terms_align.py; the Chinese games call Crossroads 新男大姐), else as written - never built from the
  glossary's words (its "Protein" is an item, its "Lovers" an arcana).
