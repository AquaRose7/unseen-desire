# Brief: make the Japanese descriptions read as NATIVE Japanese (the polish pass)

The lines are audio descriptions of Persona 5 Royal, already translated from English. A blind Japanese player hears them through a
Japanese text-to-speech voice while playing the Japanese game, between the game's own voiced lines. The translation is CORRECT but
often reads like a translation. Your job: make every line sound as if a Japanese audio-description writer (バリアフリー音声ガイドの
ディスクリプション) wrote it in Japanese - while saying EXACTLY what the English says. You are the native ear the player does not have.

Read `brief_JP.md` beside this file first: every rule there still holds (the tokens, the names, the outfit labels, never add a name or
a role, never make a word more specific, 、 and 。 only, drawn English stays English, never pad).

## What native means here (fix these)
- Translationese pronouns: Japanese leaves out what is clear. Drop 彼の / 彼女の before a body part or the person's own clothes
  (彼女は彼女の髪を払う -> 彼女は髪を払う; 彼の手から -> 手から when only one person is in the line). Keep 彼 / 彼女 only where leaving
  it out would make WHO unclear (two people in the line). Never replace a pronoun with a name or a role.
- English word order and English lists: a look's clothes as a native list, not 「〜、〜、〜を身につけている」 chains:
  「白いブラウスに紺のスカート、黒いハイソックス。」 A long sentence of several actions: two short sentences.
- Literal English words: "dark" is not always 暗い色の (濃い色の, 黒っぽい, 紺の - only as specific as the English allows: "dark blue" 紺,
  "dark" alone 濃い色の or 暗い色の); "a man" is 男, not 一人の男; no 〜することができる, no passive where Japanese uses the active, no
  たち where Japanese uses no plural.
- Natural verbs and collocations a Japanese writer uses (髪を払う, 腕を組む, 肩をすくめる, 目を伏せる ...), the natural counter, the natural
  particle. Katakana only where Japanese speakers use the loanword (スカート, サンダル, ジャケット), a Japanese word otherwise.
- Description style: present tense, plain form; 体言止め is natural for a look or a setting (「赤いソファと木のカウンター。」);
  the 〜している / 〜する ending varied, not every sentence the same.
- For the EAR: a word a voice could misread or a listener could mishear (同音異義語 in a short line, a rare kanji, a reading the voice may
  get wrong: 生物, 上手, 一日, 方) replaced by a plain word; a long の chain broken up.
- Consistency inside a run: consecutive lines of one scene use the same words for the same thing.

## What you must NOT do
- Change what is said: no meaning added, dropped or interpreted (no emotion the English does not state, no "seems", no explanation).
- Make a line longer than it needs to be: a scene line must fit between two lines of dialogue. Native usually means SHORTER.
- Touch the names, the codenames, the game terms, the outfit labels, the tokens, the drawn English.
- Rewrite a line that already reads as native Japanese: leave it out of your output.
- Add "alone" (一人きり, 二人きり) or a count where the English has none; turn "the others" into 仲間 (it is ほかのみんな).
- Change a term to "match" another line unless both clearly mean the same thing.

## Words already settled (use these)
ドクロ (skull, not 髑髏), バインダー (clipboard), 側近 (aides), 王笏 (scepter), 議場 (the parliament's "speaker's floor"), びっくりマーク / はてなマーク (the ! and ? over a head),
a teacher named with 先生 (乾先生, 宇佐美先生), 濃い色の for a bare "dark" colour.

## Input and output
- Input: `FP<TAB>English<TAB>current Japanese`, in the game's order (consecutive lines are often one scene).
- Output: ONLY the lines you change, `FP<TAB>new Japanese` (the whole line), with the Write tool. Then the checker:
  `python -X utf8 "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\lang\desc_lines.py" --check JP <your output file>`
  must end "N lines, 0 problems"; fix and re-run until it does.
