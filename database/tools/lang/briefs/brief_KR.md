# Brief for a description translator (plan database\plans\2026-12-13-descriptions.md)

You translate AUDIO DESCRIPTIONS of Persona 5 Royal for a blind player who plays the game in Korean. A text-to-speech voice
reads each line aloud during the game's scenes (a scene's cues) or when the player asks what a character looks like (portrait looks).
The player hears the game's own voices and its text in Korean; your line must sound like it belongs to that game.

## Input and output
- Input: a file of lines `FP<TAB>English`. Output: a file of lines `FP<TAB>translation`: the SAME FP, one line for every input line,
  in the same order, nothing else (no notes, no numbering, no blank lines). Never a tab or a line break inside a translation.

## Keep exactly
- `{player}` and `{kasumi}` as they are (the mod fills in the names).
- `[{player}|the boy]`: keep `[{player}|` and `]`, translate only the words after `|` (what is said before the player has named the
  hero): `[{player}|the boy]` -> `[{player}|소년]`. A PARTICLE right after a slot ({player}, {kasumi}, {name}, any `{x}`, or a `[...|...]` group) is written in its either-form, because the name is the player's own: 이(가), 을(를), 은(는), 와(과), (으)로 - `[{player}|소년]이(가) 문을 연다`, `{name}와(과) 함께` - the mod picks the right one when it fills the name. Everywhere else write the particle itself. A name-switch slot `[Kasumi|...]` is written `[카스미|...]`. The same for its other forms (`[{player}|The boy]`, `[{player}|the boy's]`).
- English letters the picture itself shows (a T-shirt reading NO MORE RULES, a sign, LOAD): as written.
- Numbers as the English writes them: a digit stays a digit, a number written as a word stays a word.

## Names: the game's own, never more than the English gives
- A person is named as the Korean game names them: the GLOSSARY file beside this brief (`English<TAB>Korean<TAB>count`).
  Use the SAME PART of the name the English uses: the given name for a given name (Ryuji -> the glossary's given name), the family name
  for a family name (Akechi, Kawakami). Codenames: Joker 조커, Skull 스컬, Mona 모나, Panther 팬서, Fox 폭스, Queen 퀸, Noir 누아르, Oracle 내비, Crow 크로우, Violet 바이올렛.
- The glossary holds the game's SPEAKER LABELS: some are a label, not a name ("a boy called Sakamoto", "Blond Boy") - take only the
  name from it (Sakamoto -> the family name alone), never the label's words.
- `[{player}|...]` with more words before the `|` ("[{player}, the masked thief,|a masked young man]"): write both halves so each
  reads as a whole phrase in the sentence once the name is filled in.
- NEVER turn a pronoun or a vague word for a person into a ROLE or a NAME ("the blast hurls him" is not "hurls the king"; "he
  slaps it shut" is not "the detective slaps"): keep a pronoun, or leave the subject out where the language allows - exactly as
  unspecific as the English. (The sample review of the Japanese run found this as its one serious habit.)
- NEVER add a name the English line does not have, never turn "a young man" or "a girl" into a name (the player has not learned it
  yet: a spoiler). Never drop a name either.
- Places and game terms by their official Korean names (the game's own): Leblanc 르블랑, Shujin Academy 슈진 고교, Shibuya 시부야, Yongen-Jaya 욘겐자야, the Velvet Room 벨벳 룸, the Metaverse 이세계, a Palace 팰리스, Mementos 메멘토스, a Shadow 섀도, a Persona 페르소나, the Metaverse Navigator 이세계 내비, the Phantom Thieves 괴도단, a calling card 예고장, the Treasure 보물, a safe room 세이프 룸, a Will Seed 응어리, the Phan-Site 괴도 채널, the Thieves Den 마이 팰리스, the Third Eye 서드 아이, an All-Out Attack 총공격, the twin wardens (Caroline and Justine) 쌍둥이 간수, an inmate 죄수, the hideout 아지트, the attic 다락방, a Confidant 코옵, a beef-bowl shop 규동 가게, the maid café 메이드 카페, batting cages 배팅 센터, social stats 인간 파라미터, a convenience store 편의점, the station square 역 앞 광장, the gym Protein Lovers 프로테인 러버즈, the bar Crossroads 뉴커머, Showtime 쇼타임, HP / SP as HP / SP; the party's Personas (the game's name table): Arsène 아르센, Captain Kidd 캡틴 키드, Zorro 조로, Carmen 카르멘, Goemon 고에몬, Johanna 요한나, Milady 밀라디, Necronomicon 네크로노미콘, Robin Hood 로빈 후드, Cendrillon 상드리용, Satanael 사타나엘, Seiten Taisei 제천대성, Hecate 헤카테, Prometheus 프로메테우스, Kamu Susano-o 카무스사노오, Loki 로키, Al Azif 알 아지프, Mercurius 메르쿠리우스, Astarte 아스타르테, Vanadis 바나디스후드, 상드리용, 사타나엘, 헤카테, 로키.

## Style (the description rules)
- Present tense, objective: only what is seen. No interpretation, no opinion, nothing added, nothing explained, nothing left out.
- Short and natural for SPEECH: a scene line must fit between two lines of dialogue - as short as the English or shorter.
  Korean: the plain written style of audio description (해라체: ~한다, ~하고 있다), present tense, no honorifics (no ~합니다, no ~요); natural Korean word order; a common Korean word rather than a loanword where Koreans use one.
- Never make a vague word MORE SPECIFIC ("buns" is not meat buns, "shackles" not leg shackles, a "shrine" not a temple): the word
  as general as the English.
- Written for the EAR: no rare written-only words ; a long chain of modifiers split into two short sentences.
- Punctuation: only the language's comma and full stop  - never a semicolon or a colon (a voice pauses oddly);
- The same English phrase -> the same translation every time (a garment, a color, a place, a recurring description).
- A portrait look is "face and hair; outfit label: clothes": keep that shape; the labels: summer uniform 하복, winter uniform 동복, summer clothes 여름 사복, winter clothes 겨울 사복, midwinter uniform 한겨울 교복, midwinter clothes 한겨울 사복, gym clothes 체육복, casual clothes 사복.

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

## For Korean in particular
- Names of THINGS differ from the English in this language (Piggytron is Cybergroin in French, Cerditrón in Spanish): a Persona, a
  Shadow, a boss, an item, a place is named as the GLOSSARY gives it. Not in the glossary: look it up in the game's own text,
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\game_terms_align.py" KR "<English term>"`
  (about two minutes; it prints the game's own rendering with how often it is used), never a guess.
- Punctuation: a portrait look's "face; label: clothes" becomes "얼굴. 라벨, 옷.".
- Quoted text in a picture: a sign in an ordinary Japanese place (a station, a shop, a school, the police, a hospital, a home, a
  room's door) is DRAWN IN JAPANESE - the English line gives its meaning: translate the meaning, in quotes. Keep English letters only
  for what is English in the art of every version: a brand or a logo in Latin letters (Big Bang Burger, Take Your Heart), a slogan on
  clothing, the game's own stylized interface words in English (NEW MAP, SHOWTIME, ITEMS, EXP), and text the English line says is
  written in English.
- A brand or shop name in Latin letters (Protein Lovers, Big Bang Burger, Crossroads): the game's OWN name for it in this language
  if its text has one (game_terms_align.py; the Chinese games call Crossroads 新男大姐), else as written - never built from the
  glossary's words (its "Protein" is an item, its "Lovers" an arcana).
- Places and shops by the game's own names (read from its text; use these, a sign drawn in Latin letters aside): Inokashira Park 이노카시라 공원; Ogikubo Ramen 오기쿠보 라멘집; Odaiba Seaside Park 오다이바 해변공원; Ueno Museum 우에노 미술관; Tsukishima Monja 츠키시마 몬자 전문점; Takenoko Street 타케노코 거리; Motomachi Chinatown 모토마치 차이나타운; Maihama Destinyland 마이하마 데스티니 랜드; Ikebukuro Planetarium 이케부쿠로 플라네타륨; Meiji Shrine 메이지 신궁; Suidobashi Dome Town 스이도바시 돔 타운; Shibuya Wilton Hotel 시부야 호텔 플루톤 도쿄; Ginza Sushi Bar 긴자 고급 초밥집; Jinbocho Book Town 진보쵸 고서점 거리; Ichigaya Fishing Pond 이치가야 낚시터; Shinagawa Aquarium 시나가와 수족관; Nakano 나카노 상점가; the Diet Building 의사당; the Inogami Line 이노가미선; Okumura Foods 오쿠무라 푸드; Untouchable 언터처블; Gun About 건너바우트; Big Bang Burger 빅뱅버거; Crossroads 뉴커머; Penguin Sniper 팽귄 스나이퍼; Tokyo Tower 도쿄타워; Jazz Jin 재즈 진; the painting Sayuri 사유리.
