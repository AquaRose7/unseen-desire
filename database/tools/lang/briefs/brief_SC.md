# Brief for a description translator (plan database\plans\2026-12-13-descriptions.md)

You translate AUDIO DESCRIPTIONS of Persona 5 Royal for a blind player who plays the game in Simplified Chinese (the game's Simplified Chinese). A text-to-speech voice
reads each line aloud during the game's scenes (a scene's cues) or when the player asks what a character looks like (portrait looks).
The player hears the game's own voices and its text in Simplified Chinese (the game's Simplified Chinese); your line must sound like it belongs to that game.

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
- A person is named as the Simplified Chinese (the game's Simplified Chinese) game names them: the GLOSSARY file beside this brief (`English<TAB>Simplified Chinese (the game's Simplified Chinese)<TAB>count`).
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
- Places and game terms by their official Simplified Chinese (the game's Simplified Chinese) names (the game's own): Leblanc 卢布朗, Shujin Academy 秀尽学园, Shibuya 涩谷, Yongen-Jaya 四轩茶屋, the Velvet Room 天鹅绒房间, the Metaverse 异世界, a Palace 宫殿, Mementos 印象空间, a Shadow 暗影, a Persona 人格面具, the Metaverse Navigator 异世界导航App, the Phantom Thieves 怪盗团, a calling card 预告信, the Treasure 秘宝, a safe room 安全屋, a Will Seed 欲石, the Phan-Site 怪ch (the game's own short name: 怪盗 + ch for channel - not garbled), the Thieves Den 我的宫殿, the Third Eye 第三只眼, an All-Out Attack 总攻击, the twin wardens (Caroline and Justine) 双胞胎看守, an inmate 囚犯, the hideout 秘密基地, the attic 阁楼, a Confidant 协助者, a beef-bowl shop 牛丼店, the maid café 女仆咖啡店, batting cages 棒球练习场, social stats 人格指数, a convenience store 便利店, the station square 站前广场, the gym Protein Lovers 蛋白质爱好者, the bar Crossroads 新男大姐, Showtime SHOWTIME, HP / SP as HP / SP; the party's Personas (the game's name table): Arsène 亚森, Captain Kidd 船长基德, Zorro 佐罗, Carmen 卡门, Goemon 五右卫门, Johanna 琼安, Milady 米莱迪, Necronomicon 死灵之书, Robin Hood 罗宾汉, Cendrillon 灰姑娘, Satanael 撒旦耶尔, Seiten Taisei 齐天大圣, Hecate 赫卡忒, Prometheus 普罗米修斯, Kamu Susano-o 神须佐之男, Loki 洛基, Al Azif 阿尔阿吉夫, Mercurius 墨丘利, Astarte 阿斯塔尔塔, Vanadis 凡娜迪丝撒旦耶尔, 赫卡忒, 洛基 (check one you are unsure of with the tool below).

## Style (the description rules)
- Present tense, objective: only what is seen. No interpretation, no opinion, nothing added, nothing explained, nothing left out.
- Short and natural for SPEECH: a scene line must fit between two lines of dialogue - as short as the English or shorter.
  Simplified Chinese of the mainland: present, objective, short clauses; Chinese punctuation ，。; natural measure words; no translated English word order.
- Never make a vague word MORE SPECIFIC ("buns" is not meat buns, "shackles" not leg shackles, a "shrine" not a temple): the word
  as general as the English.
- Written for the EAR: no rare written-only words ; a long chain of modifiers split into two short sentences.
- Punctuation: only the language's comma and full stop  - never a semicolon or a colon (a voice pauses oddly);
- The same English phrase -> the same translation every time (a garment, a color, a place, a recurring description).
- A portrait look is "face and hair; outfit label: clothes": keep that shape; the labels: summer uniform 夏季制服, winter uniform 冬季制服, summer clothes 夏季便服, winter clothes 冬季便服, midwinter uniform 隆冬制服, midwinter clothes 隆冬便服, gym clothes 运动服, casual clothes 便服.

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

## For Simplified Chinese in particular
- Names of THINGS differ from the English in this language (Piggytron is Cybergroin in French, Cerditrón in Spanish): a Persona, a
  Shadow, a boss, an item, a place is named as the GLOSSARY gives it. Not in the glossary: look it up in the game's own text,
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\game_terms_align.py" SC "<English term>"`
  (about two minutes; it prints the game's own rendering with how often it is used), never a guess.
- Punctuation: ， and 。, and 、 between the items of a list (a voice reads it as a short pause, as a Chinese writer lists) - never ； or ：; a portrait look's "face; label: clothes" becomes 脸。标签，衣服。.
- Quoted text in a picture: a sign in an ordinary Japanese place (a station, a shop, a school, the police, a hospital, a home, a
  room's door) is DRAWN IN JAPANESE - the English line gives its meaning: translate the meaning, in quotes. Keep English letters only
  for what is English in the art of every version: a brand or a logo in Latin letters (Big Bang Burger, Take Your Heart), a slogan on
  clothing, the game's own stylized interface words in English (NEW MAP, SHOWTIME, ITEMS, EXP), and text the English line says is
  written in English.
- A brand or shop name in Latin letters (Protein Lovers, Big Bang Burger, Crossroads): the game's OWN name for it in this language
  if its text has one (game_terms_align.py; the Chinese games call Crossroads 新男大姐), else as written - never built from the
  glossary's words (its "Protein" is an item, its "Lovers" an arcana).
- Places and shops by the game's own names (read from its text; use these, a sign drawn in Latin letters aside): Inokashira Park 井之头公园; Ogikubo Ramen 荻洼拉面店; Odaiba Seaside Park 台场海滨公园; Ueno Museum 上野美术馆; Tsukishima Monja 月岛文字烧店; Takenoko Street 竹之子小路; Motomachi Chinatown 元町中华街; Maihama Destinyland 埋滨戴斯德尼乐园 (埋滨, not 舞滨); Ikebukuro Planetarium 池袋天文馆; Meiji Shrine 明治神宫; Suidobashi Dome Town 水道桥巨蛋娱乐世界; Shibuya Wilton Hotel 东京涩谷布尔顿酒店; Ginza Sushi Bar 银座高级寿司店; Jinbocho Book Town 神保町古书店街; Ichigaya Fishing Pond 市谷钓场; Shinagawa Aquarium 品川水族馆; Nakano 中野商业大楼区; the Diet Building 议事堂; the Inogami Line 井之上线; Okumura Foods 奥村食品; Untouchable 严禁触碰; Gun About (half-width Latin letters); Big Bang Burger 爆炸汉堡; Crossroads 新男大姐; Penguin Sniper 企鹅狙击手; Tokyo Tower 东京塔; Jazz Jin 爵士人; the painting Sayuri 小百合.
