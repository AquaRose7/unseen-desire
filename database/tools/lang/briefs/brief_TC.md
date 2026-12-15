# Brief for a description translator (plan database\plans\2026-12-13-descriptions.md)

You translate AUDIO DESCRIPTIONS of Persona 5 Royal for a blind player who plays the game in Traditional Chinese (the game's Traditional Chinese). A text-to-speech voice
reads each line aloud during the game's scenes (a scene's cues) or when the player asks what a character looks like (portrait looks).
The player hears the game's own voices and its text in Traditional Chinese (the game's Traditional Chinese); your line must sound like it belongs to that game.

## Input and output
- Input: a file of lines `FP<TAB>English`. Output: a file of lines `FP<TAB>translation`: the SAME FP, one line for every input line,
  in the same order, nothing else (no notes, no numbering, no blank lines). Never a tab or a line break inside a translation.

## Keep exactly
- `{player}` and `{kasumi}` as they are (the mod fills in the names).
- `[{player}|the boy]`: keep `[{player}|` and `]`, translate only the words after `|` (what is said before the player has named the
  hero): `[{player}|the boy]` -> `[{player}|少年]`. A name-switch slot `[Kasumi|...]` (her name before / after the player knows it) is written `[霞|...]`, her name as the game writes it. The same for its other forms (`[{player}|The boy]`, `[{player}|the boy's]`).
- English letters the picture itself shows (a T-shirt reading NO MORE RULES, a sign, LOAD): as written.
- Numbers as the English writes them: a digit stays a digit, a number written as a word stays a word.

## Names: the game's own, never more than the English gives
- A person is named as the Traditional Chinese (the game's Traditional Chinese) game names them: the GLOSSARY file beside this brief (`English<TAB>Traditional Chinese (the game's Traditional Chinese)<TAB>count`).
  Use the SAME PART of the name the English uses: the given name for a given name (Ryuji -> the glossary's given name), the family name
  for a family name (Akechi, Kawakami). Codenames: in ORDINARY (half-width) English letters, as the mod says them: Joker, Skull, Mona, Panther, Fox, Queen, Noir, Crow, Violet; Oracle is NAVI (never the full-width ＳＫＵＬＬ of the name table: a voice reads half-width letters as a word).
- The glossary holds the game's SPEAKER LABELS: some are a label, not a name ("a boy called Sakamoto", "Blond Boy") - take only the
  name from it (Sakamoto -> the family name alone), never the label's words.
- `[{player}|...]` with more words before the `|` ("[{player}, the masked thief,|a masked young man]"): write both halves so each
  reads as a whole phrase in the sentence once the name is filled in.
- NEVER turn a pronoun or a vague word for a person into a ROLE or a NAME ("the blast hurls him" is not "hurls the king"; "he
  slaps it shut" is not "the detective slaps"): keep a pronoun, or leave the subject out where the language allows - exactly as
  unspecific as the English. (The sample review of the Japanese run found this as its one serious habit.)
- NEVER add a name the English line does not have, never turn "a young man" or "a girl" into a name (the player has not learned it
  yet: a spoiler). Never drop a name either.
- Places and game terms by their official Traditional Chinese (the game's Traditional Chinese) names (the game's own): Leblanc 盧布朗, Shujin Academy 秀盡學園, Shibuya 澀谷, Yongen-Jaya 四軒茶屋, the Velvet Room 天鵝絨房間, the Metaverse 異世界, a Palace 殿堂, Mementos 印象空間, a Shadow 陰影, a Persona 人格面具, the Metaverse Navigator 異世界導航App, the Phantom Thieves 怪盜團, a calling card 預告信, the Treasure 祕寶, a safe room 安全小屋, a Will Seed 慾石, the Phan-Site 怪頻 (the game's own short name for the channel), the Thieves Den MY PALACE, the Third Eye 第三隻眼, an All-Out Attack 總攻擊, the twin wardens (Caroline and Justine) 雙胞胎看守, an inmate 囚犯, the hideout 祕密基地, the attic 閣樓, a Confidant 協助者, a beef-bowl shop 牛丼店, the maid café 女僕咖啡廳, batting cages 打擊練習場, social stats 人格指數, a convenience store 便利商店, the station square 站前廣場, the gym Protein Lovers 蛋白質愛好者, the bar Crossroads 新男大姐, Showtime SHOWTIME, HP / SP as HP / SP; the party's Personas (the game's name table): Arsène 亞森, Captain Kidd 船長基德, Zorro 蘇洛, Carmen 卡門, Goemon 五右衛門, Johanna 瓊安, Milady 米萊迪, Necronomicon 死靈之書, Robin Hood 羅賓漢, Cendrillon 灰姑娘, Satanael 撒坦耶爾, Seiten Taisei 齊天大聖, Hecate 黑卡蒂, Prometheus 普羅米修斯, Kamu Susano-o 神須佐之男命, Loki 洛基, Al Azif 阿爾阿吉夫, Mercurius 莫丘利, Astarte 阿斯塔爾塔, Vanadis 凡娜迪絲撒坦耶爾, 黑卡蒂, 洛基 (check one you are unsure of with the tool below).

## Style (the description rules)
- Present tense, objective: only what is seen. No interpretation, no opinion, nothing added, nothing explained, nothing left out.
- Short and natural for SPEECH: a scene line must fit between two lines of dialogue - as short as the English or shorter.
  Traditional Chinese as the game writes it (Taiwan usage: 手機, 影片, 電腦): present, objective, short clauses; Chinese punctuation ，。; natural measure words; no translated English word order.
- Never make a vague word MORE SPECIFIC ("buns" is not meat buns, "shackles" not leg shackles, a "shrine" not a temple): the word
  as general as the English.
- Written for the EAR: no rare written-only words ; a long chain of modifiers split into two short sentences.
- Punctuation: only the language's comma and full stop  - never a semicolon or a colon (a voice pauses oddly);
- The same English phrase -> the same translation every time (a garment, a color, a place, a recurring description).
- A portrait look is "face and hair; outfit label: clothes": keep that shape; the labels: summer uniform 夏季制服, winter uniform 冬季制服, summer clothes 夏季便服, winter clothes 冬季便服, midwinter uniform 隆冬制服, midwinter clothes 隆冬便服, gym clothes 運動服, casual clothes 便服.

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

## For Traditional Chinese in particular
- Names of THINGS differ from the English in this language (Piggytron is Cybergroin in French, Cerditrón in Spanish): a Persona, a
  Shadow, a boss, an item, a place is named as the GLOSSARY gives it. Not in the glossary: look it up in the game's own text,
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\game_terms_align.py" TC "<English term>"`
  (about two minutes; it prints the game's own rendering with how often it is used), never a guess.
- Punctuation: ， and 。, and 、 between the items of a list (a voice reads it as a short pause, as a Chinese writer lists) - never ； or ：; a portrait look's "face; label: clothes" becomes 臉。標籤，衣服。.
- Quoted text in a picture: a sign in an ordinary Japanese place (a station, a shop, a school, the police, a hospital, a home, a
  room's door) is DRAWN IN JAPANESE - the English line gives its meaning: translate the meaning, in quotes. Keep English letters only
  for what is English in the art of every version: a brand or a logo in Latin letters (Big Bang Burger, Take Your Heart), a slogan on
  clothing, the game's own stylized interface words in English (NEW MAP, SHOWTIME, ITEMS, EXP), and text the English line says is
  written in English.
- A brand or shop name in Latin letters (Protein Lovers, Big Bang Burger, Crossroads): the game's OWN name for it in this language
  if its text has one (game_terms_align.py; the Chinese games call Crossroads 新男大姐), else as written - never built from the
  glossary's words (its "Protein" is an item, its "Lovers" an arcana).
- Places and shops by the game's own names (read from its text; use these, a sign drawn in Latin letters aside): Inokashira Park 井之頭公園; Ogikubo Ramen 荻窪拉麵店; Odaiba Seaside Park 台場海濱公園; Ueno Museum 上野美術館; Tsukishima Monja 月島文字燒店; Takenoko Street 竹之子小路; Motomachi Chinatown 元町中華街; Maihama Destinyland 埋濱戴斯德尼樂園 (埋濱, not 舞濱); Ikebukuro Planetarium 池袋天文館; Meiji Shrine 明治神宮; Suidobashi Dome Town 水道橋巨蛋娛樂世界; Shibuya Wilton Hotel 東京澀谷布爾頓飯店; Ginza Sushi Bar 銀座高級壽司店; Jinbocho Book Town 神保町古書店街; Ichigaya Fishing Pond 市谷釣場; Shinagawa Aquarium 品川水族館; Nakano 中野商業大樓區; the Diet Building 議事堂; the Inogami Line 井之上線; Okumura Foods 奧村食品; Untouchable 嚴禁觸碰; Gun About (half-width Latin letters); Big Bang Burger 爆炸漢堡; Crossroads 新男大姐; Penguin Sniper 企鵝狙擊手; Tokyo Tower 東京鐵塔; Jazz Jin 爵士人; the painting Sayuri 小百合.
