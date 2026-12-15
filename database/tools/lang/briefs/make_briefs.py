"""The descriptions' per-language translator briefs, filled from desc_brief.md (2026-12-14). The terms are the game's own, found by
game_terms_align.py; the outfit labels and the boy's word are rulings (plans\\2026-12-13-descriptions-ledger.md).
    python -X utf8 database\\tools\\lang\\briefs\\make_briefs.py        writes brief_<LANG>.md beside this script"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
TEMPLATE = os.path.join(os.path.dirname(HERE), "desc_brief.md")
EN_CODES = "Joker, Skull, Mona, Panther, Fox, Queen, Noir, Oracle, Crow, Violet - as in English"

LANG = {
    "FR": dict(
        LANGUAGE="French",
        BOY="`[{player}|le garçon]`. A preposition that CONTRACTS with the article goes INSIDE both halves: `[à {player}|au garçon]`, "
            "`[de {player}|du garçon]` (never `à [{player}|le garçon]`); never elide before the name (`de {player}`, not `d'{player}`)",
        CODENAMES=EN_CODES,
        TERMS="Leblanc Leblanc, Shujin Academy la Shujin Academy, Shibuya, Yongen-Jaya, the Velvet Room la Chambre de velours, the "
              "Metaverse le Métavers, a Palace un Palais, Mementos le Mémento, a Shadow une Ombre, a Persona une Persona, the Metaverse "
              "Navigator le Navigateur de Métavers, the Phantom Thieves les Voleurs fantômes, a calling card une carte de visite, the "
              "Treasure le Trésor, a safe room un abri, a Will Seed une Graine de convoitise, the Phan-Site le Fan-site, the Thieves Den "
              "le Repaire des voleurs, the Thieves Guild la Guilde, the Third Eye le Troisième œil, an All-Out Attack un Assaut général, "
              "the attic le grenier, Showtime Showtime, Big Bang Burger, the twin wardens (Caroline and Justine) les gardiennes (one: la gardienne); the party's Personas (the game's own names): Arsène, Capitaine Kidd, Zorro, Carmen, Goemon, Jeanne (Johanna), Milady, Necronomicon, Robin des Bois, Cendrillon, Satanaël, Seiten Taisei, Prométhée, Kamu Susano-o, Loki, Al Azif, an inmate (the hero in the Velvet Room) le prisonnier, the hideout la planque, a Confidant un confident",
        STYLE="French: présent de l'indicatif, no « on voit », no passé simple; natural articles; no anglicism where French has a word; "
              "a mixed or unknown group is « ils ».",
        LABELS="summer uniform uniforme d'été, winter uniform uniforme d'hiver, summer clothes tenue d'été, winter clothes tenue "
               "d'hiver, midwinter uniform uniforme de plein hiver, midwinter clothes tenue de plein hiver, gym clothes tenue de sport, "
               "casual clothes tenue décontractée",
        PUNCT="a portrait look's \"face; label: clothes\" becomes « Visage. Label, vêtements. »"),
    "DE": dict(
        LANGUAGE="German",
        BOY="`[{player}|der Junge]`, DECLINED in each half as the sentence needs: `[{player}|den Jungen]` (accusative), "
            "`[{player}|dem Jungen]` (dative), `[{player}s|des Jungen]` (genitive)",
        CODENAMES=EN_CODES,
        TERMS="Leblanc Leblanc, Shujin Academy die Shujin-Akademie, Shibuya, Yongen-Jaya, the Velvet Room der Velvet Room, the Metaverse "
              "das Meta-Universum, a Palace ein Palast, Mementos Mementos, a Shadow ein Schatten, a Persona eine Persona, the Metaverse "
              "Navigator der Meta-Universum-Navigator, the Phantom Thieves die Phantomdiebe, a calling card eine Prangerkarte, the "
              "Treasure der Schatz, a safe room ein Schutzraum, a Will Seed ein Willenssamen, the Phan-Site die Phan-Site, the Thieves "
              "Den der Diebesunterschlupf, the Thieves Guild die Diebesgilde, the Third Eye das Dritte Auge, an All-Out Attack ein "
              "mächtiger Angriff, the attic der Dachboden, Showtime Showtime, Big Bang Burger, the twin wardens (Caroline and Justine) die Wärterinnen (one: die Wärterin); the party's Personas (the game's own names): Arsène, Captain Kidd, Zorro, Carmen, Goemon, Johanna, Milady, Necronomicon, Robin Hood, Cendrillon, Satanael, Seiten Taisei, Hekate, Prometheus, Kamu Susano-o, Loki, Al Azif, an inmate (the hero in the Velvet Room) der Häftling, the hideout das Versteck",
        STYLE="German: Präsens, short main clauses (no long nested clause the ear loses), the verb where German puts it; compounds as "
              "German forms them; no anglicism where German has a word.",
        LABELS="summer uniform Sommeruniform, winter uniform Winteruniform, summer clothes Sommerkleidung, winter clothes "
               "Winterkleidung, midwinter uniform Hochwinter-Uniform, midwinter clothes Hochwinterkleidung, gym clothes Sportkleidung, "
               "casual clothes Freizeitkleidung",
        PUNCT="a portrait look's \"face; label: clothes\" becomes „Gesicht. Label, Kleidung.“"),
    "ES": dict(
        LANGUAGE="Spanish (the game's Spanish is from Spain: castellano)",
        BOY="`[{player}|el chico]`. A preposition that CONTRACTS with the article goes INSIDE both halves: `[a {player}|al chico]`, "
            "`[de {player}|del chico]` (never `a [{player}|el chico]`)",
        CODENAMES=EN_CODES,
        TERMS="Leblanc Leblanc, Shujin Academy el Instituto Shujin, Shibuya, Yongen-Jaya, the Velvet Room la Habitación Terciopelo, "
              "the Metaverse el Metaverso, a Palace un Palacio, Mementos Mementos, a Shadow una Sombra, a Persona una Persona, the "
              "Metaverse Navigator el Navegador del Metaverso, the Phantom Thieves los Ladrones Fantasma, a calling card un aviso, the "
              "Treasure el Tesoro, a safe room una habitación segura, a Will Seed una Semilla de Deseo, the Phan-Site la Fansite, the "
              "Thieves Den la Guarida de los Ladrones, the Thieves Guild el Gremio de Ladrones, the Third Eye el Tercer Ojo, an All-Out "
              "Attack un ataque combinado, the attic el ático, Showtime Showtime, Big Bang Burger, the twin wardens (Caroline and Justine) las alcaidesas (one: la alcaidesa); the party's Personas (the game's own names): Arsène, Capitán Kidd, el Zorro, Carmen, Goemon, Johanna, Milady, Necronomicón, Robin Hood, Cendrillon, Satanael, Seiten Taisei, Prometeo, Kamu Susano-o, Loki, Al Azif, an inmate (the hero in the Velvet Room) el recluso, the hideout el escondite, a Confidant un confidente",
        STYLE="Spanish (Spain): presente, natural articles, the vocabulary of Spain (móvil, ordenador); no anglicism where Spanish has "
              "a word; a mixed or unknown group is « ellos ».",
        LABELS="summer uniform uniforme de verano, winter uniform uniforme de invierno, summer clothes ropa de verano, winter clothes "
               "ropa de invierno, midwinter uniform uniforme de pleno invierno, midwinter clothes ropa de pleno invierno, gym clothes "
               "ropa de deporte, casual clothes ropa informal",
        PUNCT="a portrait look's \"face; label: clothes\" becomes «Cara. Etiqueta, ropa.»"),
    "IT": dict(
        LANGUAGE="Italian",
        BOY="`[{player}|il ragazzo]`. A preposition that CONTRACTS with the article goes INSIDE both halves: `[di {player}|del ragazzo]`, "
            "`[a {player}|al ragazzo]`, `[da {player}|dal ragazzo]`, `[in {player}|nel ragazzo]`, `[su {player}|sul ragazzo]` "
            "(never `di [{player}|il ragazzo]`)",
        CODENAMES=EN_CODES,
        TERMS="Leblanc Leblanc, Shujin Academy la Shujin Academy, Shibuya, Yongen-Jaya, the Velvet Room la Stanza di Velluto, the "
              "Metaverse il Metaverso, a Palace un Palazzo, Mementos i Memento, a Shadow un'Ombra, a Persona una Persona, the Metaverse "
              "Navigator il Navigatore del Metaverso, the Phantom Thieves i Ladri Fantasma, a calling card una lettera di sfida, the "
              "Treasure il Tesoro, a safe room una Safe Room, a Will Seed un Seme della bramosia, the Phan-Site il Phan-Site, the Thieves "
              "Den il Covo dei Ladri, the Third Eye il Terzo occhio, an All-Out Attack un Assalto, the twin wardens (Caroline and Justine) "
              "le custodi (one: la custode), an inmate il prigioniero, the hideout il ritrovo, the attic la mansarda, a Confidant un "
              "confidente, a beef-bowl shop un locale di beef bowl, the maid café il maid café, batting cages le gabbie di battuta, social "
              "stats le doti sociali, a convenience store un convenience store, the station square la piazza della stazione, Showtime "
              "Showtime, HP / SP as HP / SP; the party's Personas (the game's name table): Arsène Arsène, Captain Kidd Capitan Kidd, Zorro Zorro, Carmen Carmen, Goemon Goemon, Johanna Ioanna, Milady Milady, Necronomicon Necronomicon, Robin Hood Robin Hood, Cendrillon Cenerentola, Satanael Satanael, Seiten Taisei Seiten Taisei, Hecate Ecate, Prometheus Prometeo, Kamu Susano-o Kamu Susano-o, Loki Loki, Al Azif Al Azif, Mercurius Mercurio, Astarte Astarte, Vanadis Vanadis"
              "Necronomicon, Robin Hood, Cenerentola (Cendrillon), Satanael, Loki",
        STYLE="Italian: presente indicativo, short sentences, natural articles; no anglicism where Italian has a word; a mixed or unknown "
              "group is « loro » with masculine agreement.",
        LABELS="summer uniform uniforme estiva, winter uniform uniforme invernale, summer clothes abiti estivi, winter clothes abiti "
               "invernali, midwinter uniform uniforme di pieno inverno, midwinter clothes abiti di pieno inverno, gym clothes tuta da "
               "ginnastica, casual clothes abiti casual",
        PUNCT="a portrait look's \"face; label: clothes\" becomes «Viso. Etichetta, abiti.»"),
    "KR": dict(
        LANGUAGE="Korean",
        BOY="`[{player}|소년]`. A PARTICLE right after a slot ({player}, {kasumi}, {name}, any `{x}`, or a `[...|...]` group) is written "
            "in its either-form, because the name is the player's own: 이(가), 을(를), 은(는), 와(과), (으)로 - `[{player}|소년]이(가) 문을 "
            "연다`, `{name}와(과) 함께` - the mod picks the right one when it fills the name. Everywhere else write the particle itself. A name-switch slot `[Kasumi|...]` is written `[카스미|...]`",
        CODENAMES="Joker 조커, Skull 스컬, Mona 모나, Panther 팬서, Fox 폭스, Queen 퀸, Noir 누아르, Oracle 내비, Crow 크로우, Violet 바이올렛",
        TERMS="Leblanc 르블랑, Shujin Academy 슈진 고교, Shibuya 시부야, Yongen-Jaya 욘겐자야, the Velvet Room 벨벳 룸, the Metaverse 이세계, "
              "a Palace 팰리스, Mementos 메멘토스, a Shadow 섀도, a Persona 페르소나, the Metaverse Navigator 이세계 내비, the Phantom Thieves "
              "괴도단, a calling card 예고장, the Treasure 보물, a safe room 세이프 룸, a Will Seed 응어리, the Phan-Site 괴도 채널, the "
              "Thieves Den 마이 팰리스, the Third Eye 서드 아이, an All-Out Attack 총공격, the twin wardens (Caroline and Justine) 쌍둥이 "
              "간수, an inmate 죄수, the hideout 아지트, the attic 다락방, a Confidant 코옵, a beef-bowl shop 규동 가게, the maid café 메이드 "
              "카페, batting cages 배팅 센터, social stats 인간 파라미터, a convenience store 편의점, the station square 역 앞 광장, the gym Protein Lovers 프로테인 러버즈, the bar Crossroads 뉴커머, Showtime "
              "쇼타임, HP / SP as HP / SP; the party's Personas (the game's name table): Arsène 아르센, Captain Kidd 캡틴 키드, Zorro 조로, Carmen 카르멘, Goemon 고에몬, Johanna 요한나, Milady 밀라디, Necronomicon 네크로노미콘, Robin Hood 로빈 후드, Cendrillon 상드리용, Satanael 사타나엘, Seiten Taisei 제천대성, Hecate 헤카테, Prometheus 프로메테우스, Kamu Susano-o 카무스사노오, Loki 로키, Al Azif 알 아지프, Mercurius 메르쿠리우스, Astarte 아스타르테, Vanadis 바나디스"
              "후드, 상드리용, 사타나엘, 헤카테, 로키",
        STYLE="Korean: the plain written style of audio description (해라체: ~한다, ~하고 있다), present tense, no honorifics (no ~합니다, "
              "no ~요); natural Korean word order; a common Korean word rather than a loanword where Koreans use one.",
        LABELS="summer uniform 하복, winter uniform 동복, summer clothes 여름 사복, winter clothes 겨울 사복, midwinter uniform 한겨울 교복, "
               "midwinter clothes 한겨울 사복, gym clothes 체육복, casual clothes 사복",
        PUNCT="a portrait look's \"face; label: clothes\" becomes \"얼굴. 라벨, 옷.\""),
    "SC": dict(
        LANGUAGE="Simplified Chinese (the game's Simplified Chinese)",
        BOY="`[{player}|少年]`. A name-switch slot `[Kasumi|...]` (her name before / after the player knows it) is written `[霞|...]`, her name as the game writes it",
        CODENAMES="in ORDINARY (half-width) English letters, as the mod says them: Joker, Skull, Mona, Panther, Fox, Queen, Noir, Crow, Violet; Oracle is NAVI (never the full-width ＳＫＵＬＬ of the name table: a voice reads half-width letters as a word)",
        TERMS="Leblanc 卢布朗, Shujin Academy 秀尽学园, Shibuya 涩谷, Yongen-Jaya 四轩茶屋, the Velvet Room 天鹅绒房间, the Metaverse 异世界, "
              "a Palace 宫殿, Mementos 印象空间, a Shadow 暗影, a Persona 人格面具, the Metaverse Navigator 异世界导航App, the Phantom "
              "Thieves 怪盗团, a calling card 预告信, the Treasure 秘宝, a safe room 安全屋, a Will Seed 欲石, the Phan-Site 怪ch (the game's own short name: 怪盗 + ch for channel - not garbled), the "
              "Thieves Den 我的宫殿, the Third Eye 第三只眼, an All-Out Attack 总攻击, the twin wardens (Caroline and Justine) 双胞胎看守, "
              "an inmate 囚犯, the hideout 秘密基地, the attic 阁楼, a Confidant 协助者, a beef-bowl shop 牛丼店, the maid café 女仆咖啡店, "
              "batting cages 棒球练习场, social stats 人格指数, a convenience store 便利店, the station square 站前广场, the gym Protein Lovers 蛋白质爱好者, the bar Crossroads 新男大姐, Showtime SHOWTIME, "
              "HP / SP as HP / SP; the party's Personas (the game's name table): Arsène 亚森, Captain Kidd 船长基德, Zorro 佐罗, Carmen 卡门, Goemon 五右卫门, Johanna 琼安, Milady 米莱迪, Necronomicon 死灵之书, Robin Hood 罗宾汉, Cendrillon 灰姑娘, Satanael 撒旦耶尔, Seiten Taisei 齐天大圣, Hecate 赫卡忒, Prometheus 普罗米修斯, Kamu Susano-o 神须佐之男, Loki 洛基, Al Azif 阿尔阿吉夫, Mercurius 墨丘利, Astarte 阿斯塔尔塔, Vanadis 凡娜迪丝"
              "撒旦耶尔, 赫卡忒, 洛基 (check one you are unsure of with the tool below)",
        STYLE="Simplified Chinese of the mainland: present, objective, short clauses; Chinese punctuation ，。; natural measure words; no "
              "translated English word order.",
        LABELS="summer uniform 夏季制服, winter uniform 冬季制服, summer clothes 夏季便服, winter clothes 冬季便服, midwinter uniform "
               "隆冬制服, midwinter clothes 隆冬便服, gym clothes 运动服, casual clothes 便服",
        PUNCT="， and 。, and 、 between the items of a list (a voice reads it as a short pause, as a Chinese writer lists) - never ； or ：; a portrait look's \"face; label: clothes\" becomes 脸。标签，衣服。"),
    "TC": dict(
        LANGUAGE="Traditional Chinese (the game's Traditional Chinese)",
        BOY="`[{player}|少年]`. A name-switch slot `[Kasumi|...]` (her name before / after the player knows it) is written `[霞|...]`, her name as the game writes it",
        CODENAMES="in ORDINARY (half-width) English letters, as the mod says them: Joker, Skull, Mona, Panther, Fox, Queen, Noir, Crow, Violet; Oracle is NAVI (never the full-width ＳＫＵＬＬ of the name table: a voice reads half-width letters as a word)",
        TERMS="Leblanc 盧布朗, Shujin Academy 秀盡學園, Shibuya 澀谷, Yongen-Jaya 四軒茶屋, the Velvet Room 天鵝絨房間, the Metaverse 異世界, "
              "a Palace 殿堂, Mementos 印象空間, a Shadow 陰影, a Persona 人格面具, the Metaverse Navigator 異世界導航App, the Phantom "
              "Thieves 怪盜團, a calling card 預告信, the Treasure 祕寶, a safe room 安全小屋, a Will Seed 慾石, the Phan-Site 怪頻 (the game's own short name for the channel), the "
              "Thieves Den MY PALACE, the Third Eye 第三隻眼, an All-Out Attack 總攻擊, the twin wardens (Caroline and Justine) 雙胞胎看守, "
              "an inmate 囚犯, the hideout 祕密基地, the attic 閣樓, a Confidant 協助者, a beef-bowl shop 牛丼店, the maid café 女僕咖啡廳, "
              "batting cages 打擊練習場, social stats 人格指數, a convenience store 便利商店, the station square 站前廣場, the gym Protein Lovers 蛋白質愛好者, the bar Crossroads 新男大姐, Showtime SHOWTIME, "
              "HP / SP as HP / SP; the party's Personas (the game's name table): Arsène 亞森, Captain Kidd 船長基德, Zorro 蘇洛, Carmen 卡門, Goemon 五右衛門, Johanna 瓊安, Milady 米萊迪, Necronomicon 死靈之書, Robin Hood 羅賓漢, Cendrillon 灰姑娘, Satanael 撒坦耶爾, Seiten Taisei 齊天大聖, Hecate 黑卡蒂, Prometheus 普羅米修斯, Kamu Susano-o 神須佐之男命, Loki 洛基, Al Azif 阿爾阿吉夫, Mercurius 莫丘利, Astarte 阿斯塔爾塔, Vanadis 凡娜迪絲"
              "撒坦耶爾, 黑卡蒂, 洛基 (check one you are unsure of with the tool below)",
        STYLE="Traditional Chinese as the game writes it (Taiwan usage: 手機, 影片, 電腦): present, objective, short clauses; Chinese "
              "punctuation ，。; natural measure words; no translated English word order.",
        LABELS="summer uniform 夏季制服, winter uniform 冬季制服, summer clothes 夏季便服, winter clothes 冬季便服, midwinter uniform "
               "隆冬制服, midwinter clothes 隆冬便服, gym clothes 運動服, casual clothes 便服",
        PUNCT="， and 。, and 、 between the items of a list (a voice reads it as a short pause, as a Chinese writer lists) - never ； or ：; a portrait look's \"face; label: clothes\" becomes 臉。標籤，衣服。"),
}

# The game's own names of places and shops, read from its text (game_word.py "new hangout spot", "Inogami Line" ...; 2026-12-14):
# the translators completed lookups that gave fragments by guessing (舞滨 for the game's 埋滨, 竹下通 for 竹之子小路, 井神线 for 井之上线).
PLACES = {
    "IT": "Inokashira Park = Parco Inokashira; Odaiba Seaside Park = Seaside Park di Odaiba; Ueno Museum = Museo di Ueno; "
          "Takenoko Street = Takenoko (Harajuku Takenoko); Motomachi Chinatown = Chinatown di Motomachi; Maihama Destinyland = Destinyland di Maihama; "
          "Ikebukuro Planetarium = Planetario di Ikebukuro; Meiji Shrine = Santuario Meiji; Suidobashi Dome Town = Dome Town di Suidobashi; "
          "Shibuya Wilton Hotel = Wilton Hotel di Shibuya; Ginza Sushi Bar = Sushi Bar di Ginza; Jinbocho Book Town = Book Town di Jinbocho; "
          "Ichigaya Fishing Pond = Lago Ichigaya; Shinagawa Aquarium = Acquario di Shinagawa; the Diet Building = il Palazzo della Dieta; "
          "the Inogami Line = la linea Inogami; Okumura Foods, Untouchable, Gun About, Big Bang Burger as written; Penguin Sniper, Jazz Jin as written; the painting Sayuri = la Sayuri",
    "KR": "Inokashira Park 이노카시라 공원; Ogikubo Ramen 오기쿠보 라멘집; Odaiba Seaside Park 오다이바 해변공원; Ueno Museum 우에노 미술관; "
          "Tsukishima Monja 츠키시마 몬자 전문점; Takenoko Street 타케노코 거리; Motomachi Chinatown 모토마치 차이나타운; "
          "Maihama Destinyland 마이하마 데스티니 랜드; Ikebukuro Planetarium 이케부쿠로 플라네타륨; Meiji Shrine 메이지 신궁; "
          "Suidobashi Dome Town 스이도바시 돔 타운; Shibuya Wilton Hotel 시부야 호텔 플루톤 도쿄; Ginza Sushi Bar 긴자 고급 초밥집; "
          "Jinbocho Book Town 진보쵸 고서점 거리; Ichigaya Fishing Pond 이치가야 낚시터; Shinagawa Aquarium 시나가와 수족관; "
          "Nakano 나카노 상점가; the Diet Building 의사당; the Inogami Line 이노가미선; Okumura Foods 오쿠무라 푸드; "
          "Untouchable 언터처블; Gun About 건너바우트; Big Bang Burger 빅뱅버거; Crossroads 뉴커머; Penguin Sniper 팽귄 스나이퍼; Tokyo Tower 도쿄타워; Jazz Jin 재즈 진; the painting Sayuri 사유리",
    "SC": "Inokashira Park 井之头公园; Ogikubo Ramen 荻洼拉面店; Odaiba Seaside Park 台场海滨公园; Ueno Museum 上野美术馆; "
          "Tsukishima Monja 月岛文字烧店; Takenoko Street 竹之子小路; Motomachi Chinatown 元町中华街; Maihama Destinyland 埋滨戴斯德尼乐园 "
          "(埋滨, not 舞滨); Ikebukuro Planetarium 池袋天文馆; Meiji Shrine 明治神宫; Suidobashi Dome Town 水道桥巨蛋娱乐世界; "
          "Shibuya Wilton Hotel 东京涩谷布尔顿酒店; Ginza Sushi Bar 银座高级寿司店; Jinbocho Book Town 神保町古书店街; "
          "Ichigaya Fishing Pond 市谷钓场; Shinagawa Aquarium 品川水族馆; Nakano 中野商业大楼区; the Diet Building 议事堂; "
          "the Inogami Line 井之上线; Okumura Foods 奥村食品; Untouchable 严禁触碰; Gun About (half-width Latin letters); "
          "Big Bang Burger 爆炸汉堡; Crossroads 新男大姐; Penguin Sniper 企鹅狙击手; Tokyo Tower 东京塔; Jazz Jin 爵士人; the painting Sayuri 小百合",
    "TC": "Inokashira Park 井之頭公園; Ogikubo Ramen 荻窪拉麵店; Odaiba Seaside Park 台場海濱公園; Ueno Museum 上野美術館; "
          "Tsukishima Monja 月島文字燒店; Takenoko Street 竹之子小路; Motomachi Chinatown 元町中華街; Maihama Destinyland 埋濱戴斯德尼樂園 "
          "(埋濱, not 舞濱); Ikebukuro Planetarium 池袋天文館; Meiji Shrine 明治神宮; Suidobashi Dome Town 水道橋巨蛋娛樂世界; "
          "Shibuya Wilton Hotel 東京澀谷布爾頓飯店; Ginza Sushi Bar 銀座高級壽司店; Jinbocho Book Town 神保町古書店街; "
          "Ichigaya Fishing Pond 市谷釣場; Shinagawa Aquarium 品川水族館; Nakano 中野商業大樓區; the Diet Building 議事堂; "
          "the Inogami Line 井之上線; Okumura Foods 奧村食品; Untouchable 嚴禁觸碰; Gun About (half-width Latin letters); "
          "Big Bang Burger 爆炸漢堡; Crossroads 新男大姐; Penguin Sniper 企鵝狙擊手; Tokyo Tower 東京鐵塔; Jazz Jin 爵士人; the painting Sayuri 小百合",
}

EXTRA = """
## For {LANGUAGE} in particular
- Names of THINGS differ from the English in this language (Piggytron is Cybergroin in French, Cerditrón in Spanish): a Persona, a
  Shadow, a boss, an item, a place is named as the GLOSSARY gives it. Not in the glossary: look it up in the game's own text,
  `python -X utf8 "C:\\Program Files (x86)\\Steam\\steamapps\\common\\P5R\\Persona 5 Royal Access\\database\\tools\\lang\\game_terms_align.py" {CODE} "<English term>"`
  (about two minutes; it prints the game's own rendering with how often it is used), never a guess.
- Punctuation: {PUNCT}.
- Quoted text in a picture: a sign in an ordinary Japanese place (a station, a shop, a school, the police, a hospital, a home, a
  room's door) is DRAWN IN JAPANESE - the English line gives its meaning: translate the meaning, in quotes. Keep English letters only
  for what is English in the art of every version: a brand or a logo in Latin letters (Big Bang Burger, Take Your Heart), a slogan on
  clothing, the game's own stylized interface words in English (NEW MAP, SHOWTIME, ITEMS, EXP), and text the English line says is
  written in English.
- A brand or shop name in Latin letters (Protein Lovers, Big Bang Burger, Crossroads): the game's OWN name for it in this language
  if its text has one (game_terms_align.py; the Chinese games call Crossroads 新男大姐), else as written - never built from the
  glossary's words (its "Protein" is an item, its "Lovers" an arcana).
"""


def main():
    tpl = open(TEMPLATE, encoding="utf-8").read()
    for code, v in LANG.items():
        s = tpl
        for k, val in v.items(): s = s.replace("{" + k + "}", val)
        s = s.replace("(in Japanese: 裸地, 翅)", "").replace("(、 and 。 in Japanese)", "")
        s = s.replace("\n  a portrait look's \"face; label: clothes\" becomes face。 label、 clothes。 in Japanese.", "")
        s += EXTRA.replace("{LANGUAGE}", v["LANGUAGE"].split(" (")[0]).replace("{CODE}", code).replace("{PUNCT}", v["PUNCT"])
        if code in PLACES:
            s += ("- Places and shops by the game's own names (read from its text; use these, a sign drawn in Latin letters aside): "
                  + PLACES[code] + ".\n")
        open(os.path.join(HERE, f"brief_{code}.md"), "w", encoding="utf-8", newline="\n").write(s)
        print("brief", code, s.count("{"), "braces left")


if __name__ == "__main__":
    main()
