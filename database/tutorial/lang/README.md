# The tutorial pages in the game's other languages

Haru, 2026-12-10: "the tutorials are important and short so we want to put them in all the languages as a first step". Each
`<CODE>\pages.txt` (FR IT DE ES JP KR SC TC) holds, in that language, every page English has in `..\game_pages.txt` (our pages after
the game's own in 34 of its tutorials) and in the mod's four tutorials (`..\navigation.msg`, `rooms.msg`, `map_cursor.msg`,
`walking.msg`, their controller words in `Components\ModTutorial.cs`). `build_tutorial.py --lang <CODE>` builds them into that
language's own tutorial files; English keeps its own sources, untouched.

## The file

```
TITLE 15 <the mod tutorial's title>        (15 Navigation, 16 Rooms, 17 Map Cursor, 18 Sounds and Auto Walk)
MOD 15                                     (a mod tutorial: exactly as many pages as its .flow shows - 8, 1, 3, 3)
- a page (shown and read)
  pad: the same page in the controller's words (read instead while a pad is used; never shown)
DUNGEON 2                                  (a game tutorial, as in game_pages.txt: the same pages in the same order)
- ...
```

## The rules (each from English's own rules or the language work, 2026-12-10)

- The same pages, in the same order, as English. A page wraps to at most 4 lines: 50 letters in French, Italian, German and Spanish,
  25 wide characters in Japanese, Korean and Chinese (measured on each language's own tutorial pages). The builder stops on a longer one.
- What the MOD SAYS is quoted in the page's language, as the mod now says it (2026-12-12, the mod's own words in the player's
  language: `database\gamedata\mod_words.txt`; before, choice A kept them English): the scanner's lists (« Sorties », « Trésors »),
  example lines (« Saut : cachette, sud-ouest, 6 mètres »), single words (« Derrière elle », « sur la cible »), the menu's « Général ».
  A quote is the mod's line for that language, built from its own templates and words (the action's name is the game's own,
  FLDACTIONNAME: « Sauter »); an English line changed later changes the quotes here by hand. Quotes: « » in French, Italian and
  Spanish, „ “ in German (the EFIGS table has no ” and no ’), 「」 in Japanese, Korean and Chinese; inside a Japanese quote a colon is
  「、」 (the table draws no full-width colon).
- GAME things take the game's own word in that language (`database\tools\lang\game_terms.py <CODE>`: the tutorial titles side by
  side): Third Eye = Troisième œil / Terzo occhio / Drittes Auge / Tercer ojo / サードアイ / 서드 아이 / 第三只眼 / 第三隻眼, Shadow =
  Ombre / Ombra / Schatten / sombra / シャドウ / 섀도 / 暗影 / 陰影, Palace, Safe Room, Treasure Demon, Will Seeds, the Reaper ...
- Keys keep the names the mod says (W, A, S, D, Shift, I, J, K, L, Tab, Backspace, Home, F1, F2, G, O, P, U); spelled keys are
  translated (minus, equals, brackets, slash, period, semicolon, apostrophe). Since 2026-12-10 every key a page names that sits by place
  (letters and the punctuation keys, not Shift, Tab, F2 ...) is a TOKEN as in English (`<I>`, `<minus>`, `<brackets>`, `<Slash>` at a
  sentence's start): the game draws a US keyboard's key in the language's own word (`..\key_words.txt`) and the mod says the player's.
  `--check-lang` checks a page names the same keys as English's. `{Confirm}` and `{Dash}` stay as written (the game's key
  pictures). Controller buttons keep their names (LT, RT, LB, RB, A, B, X, Y, Start); stick, d-pad and click are translated.
- Input\PadWords swaps button names for a PlayStation pad's by whole capitalised words: a pad line never uses a lone capital A or Y
  as a word of the language (Spanish "Y", French "A"), nor "Start" as a German noun; in Japanese, Korean and Chinese a button name has
  a space on each side (a letter glued to a CJK letter is no word to it).
- Never "the mod" in a page, "you'll hear" instead (Haru, 2026-11-26) - except where English itself names the mod menu (MOD 18).
- `build_tutorial.py --check-lang` checks all of this that a script can: page counts, tokens, pad lines, the mod word, line widths.
