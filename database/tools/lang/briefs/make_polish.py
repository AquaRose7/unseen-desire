"""The polish briefs for the European languages, from polish_EU.md and what each sample review found (2026-12-14).
    python -X utf8 database\\tools\\lang\\briefs\\make_polish.py      writes polish_<LANG>.md beside this script"""
import os

HERE = os.path.dirname(os.path.abspath(__file__))
FOUND = {
    "FR": ("French", [
        "Things that « se tiennent » (English \"stands\"): a French writer says « il y a », « sont installés », or names the place.",
        "A participle tail (« la télé … diffusant ») or a noun with no verb: a short sentence of its own.",
        "Calques: « petit et lourd » (short, heavy) is « petit et corpulent »; « depuis le dessus de » is « depuis le haut de »; « se recule du "
        "bureau » is « recule son siège »; « apparaît d'un éclair » is « dans un éclair »; « un jour de chaleur » is « une journée chaude ».",
        "Agreement with « l'Ombre » (feminine) when the Shadow is a man: write « l'Ombre de Kaneshiro, de nouveau sous sa forme humaine », not a "
        "masculine participle.",
        "Never more specific: a roof the English does not give (« tiled » is « carrelé »), « parquet » for a floor, « un vendeur » for a clerk.",
        "teal = bleu sarcelle; tile = carrelage; one word for one thing.",
        "A preposition that contracts goes INSIDE the halves: « [de {player}|du garçon] », « [à {player}|au garçon] » - never « de [{player}|le garçon] ».",
    ]),
    "DE": ("German", [
        "Calques in long descriptions: « mit einem erhobenen Knie » is « mit angewinkeltem Knie »; « hängt offen in einem leeren Blick » is « Der "
        "Kiefer hängt offen, der Blick ist leer »; « stößt einen Finger in Anns Richtung » is « zeigt mit dem Finger auf Ann ».",
        "Long nested sentences the ear loses: split them; the verb where German puts it.",
        "Never more specific: « Getränkeautomaten » / « Essensautomat » for vending / ticket machines, « Verkäufer » for a clerk "
        "(« Verkaufskraft »), « Teich » for a pool (« Lache »).",
        "Rare, written-only words: « birst » (zerspringt), « hasten » (eilen).",
        "One form: tile = Fliesen; orangefarben, türkisfarben (declined), never « orangen » / « oranges » / « türkisen ».",
        "A number the English writes as a word stays a word (zwei, not 2).",
        "The SIU is « die Sonderermittlungseinheit » - never the letters SEE (a voice reads « See »); teal = petrolfarben, turquoise = türkisfarben; the counter in Leblanc = Tresen.",
    ]),
    "ES": ("Spanish (Spain)", [
        "« se escabulle » adds stealth to « darts »: « sale corriendo », « echa a correr ».",
        "« antifaz » for a mask: « máscara »; « yace »: « está tumbado/a »; « estática » on a screen: « interferencias »; « tickets »: "
        "« billetes ».",
        "The article before a Shadow: « la Sombra de Kaneshiro ».",
        "Spanish of Spain: « a los lados », not « a los costados ».",
        "Never more specific: « tejas » (a roof) for « tiled » (« azulejos »), « cinta » for « tied with pink », « espada » for a blade.",
        "One word: teal = verde azulado; a beam = haz; Leblanc is « la cafetería »; the SIU is « la Unidad Especial de Investigación » "
        "(never the letters UEI, the ear does not get them).",
        "A convenience store is « tienda de autoservicio » (the game's own); a preposition that contracts goes INSIDE the halves: « [a {player}|al chico] », « [de {player}|del chico] ».",
    ]),
    "IT": ("Italian", [
        "English adjective order kept: « scure ali », « cornice elaborata », « alti calci » are « ali scure », « cornice ornata », « calci alti »; a "
        "long chain of modifiers becomes two short sentences; « con X che fa Y » becomes a gerund or a relative clause.",
        "The word a person uses for the thing seen: hazy = vaporosa (not lattiginosa); static on a screen = interferenze; a station platform = "
        "banchina (binario is the track); ornate = ornata; pigtails = codini; halter = con allacciatura al collo; dim = in penombra.",
        "One word for one thing: teal = verde acqua; the café (Leblanc) = il caffè; never two words for the same thing in one scene.",
        "Rare written-only words and heavy pronouns: « ballatoio » is « balconata »; « verso di esso », « dall'alto di essi » - repeat the noun "
        "or say « da sopra gli armadietti ».",
        "Motion through or past a place said as Italian says it: « passa accanto a … e se ne va », « entrano di corsa e attraversano » - "
        "never « se ne va davanti », « si lanciano sul pavimento ».",
        "Never more specific: no school, thing or person the English does not give (« mostra loro la scuola », « indica qualcosa »).",
    ]),
    "SC": ("Simplified Chinese", [
        "Never more specific than the English: beams = 光束 (not 激光束), a shelf = 架子 (not 货架); a grappling hook that « fires » is 射出钩索 (never 开火, gunfire); the plain, "
        "general word unless the English names the thing.",
        "Long place lines keep every relation as the English gives it: translate each clause with its own place word and material first, then "
        "smooth the order (« walls of polished copper under a wavy dark band » - the band is ABOVE the walls).",
        "Calques and unusual words: a smirk = 得意地笑 (not 冷笑, a sneer); plum purple = 紫红色; salmon pink = 橙粉色; a shrine gate = 鸟居; "
        "« 房间本身 », « 骨头做的手 » and a repeated « 一只……一只 » read as translation - say it the way a Chinese writer would.",
        "English order in « A corridor of X on a floor of Y »: short parallel clauses, the subject first (走廊两侧是X，地面是Y).",
        "One rendering per term in the whole table (the startle mark - the comic « ! » flashing over someone - is always 惊叹号); the codenames as written in the brief "
        "(Joker, Panther, NAVI), never in capitals.",
    ]),
    "KR": ("Korean", [
        "Never make a pronoun or « they » specific: no name where the English says « he » (모르가나는, 유스케의 for « his »), no count for "
        "« them » (두 사람): keep 그가 / 그들을, or drop the subject as Korean does.",
        "The plain spoken word the ear catches at once: 벽감 is 움푹 들어간 곳, 연석 is 길가, 메달리온 is 원형 무늬, 쉐브론 is V자 무늬; never "
        "장갑복 (heard as « gloves »).",
        "One word per thing across the table, the commoner one: 휴대폰, 엘리베이터, 일행 (the party), 잉크; one word for one corridor.",
        "The neutral verb, a shade no stronger than the English: a smirk is 씩 웃다 (not 비웃다), rush in is 달려 들어오다, leave is 뜨다 / "
        "떠나다, thrust a finger is 뻗다; an overpass is 고가.",
        "Drawn interface words stay as written (GET!!, STOCK FULL!!) - but the reading / video / retro-game menus are DRAWN IN KOREAN "
        "(독서. 뭘 읽을까…): keep those Korean words. A drawn English word takes its particle directly: STOCK FULL!!이.",
        "Long sentences chained with 고 / 며 (a hat, a street, a room): two short sentences.",
    ]),
    "TC": ("Traditional Chinese", [
        "One word for one thing across the table: the friends = 夥伴們 (not 同伴們); a café = 咖啡廳; Leblanc's bar counter = 吧檯, a shop's "
        "counter = 櫃檯; the startle mark (the comic « ! » over someone) = 驚嘆號; a gallery = 畫廊, a museum = 美術館.",
        "Never more specific than the English, never a part dropped: a shelf = 架子 (not 貨架), a balcony is not 包廂, « tied with pink » "
        "is not 髮繩, « bruised » is not 滿臉瘀青; « reaches up TO it » keeps its target, « fires UP » keeps its direction.",
        "English-order 的-chains that blur two things (a door and an arch): split the sentence, one thing per clause.",
        "The natural object word: a chest sash = 肩帶 / 綬帶 (not 腰帶), bars = 鐵條 (not 欄杆), a smirk = 得意地笑 (not 冷笑, a sneer); "
        "« 骨頭手 » reads as translation - say it as a Taiwanese writer would.",
        "Taiwan usage, not mainland: 影片, 網路, 計程車, 便利商店.",
    ]),
}


def main():
    tpl = open(os.path.join(HERE, "polish_EU.md"), encoding="utf-8").read()
    for code, (lang, found) in FOUND.items():
        s = tpl.replace("{LANGUAGE}", lang.split(" (")[0]).replace("{CODE}", code).replace("{FOUND}", "\n".join("- " + f for f in found))
        open(os.path.join(HERE, f"polish_{code}.md"), "w", encoding="utf-8", newline="\n").write(s)
        print("polish", code)


if __name__ == "__main__":
    main()
