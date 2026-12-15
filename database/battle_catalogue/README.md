# Battle catalogue — every event battle, offline (2026-10-20)

From the game's own files (EN): all 204 BATTLE/EVENT/SCRIPT/*.BF decompiled, BATTLE/MESSAGE/*.BMD, the battle goal table
(FIELD/PANEL/MISSION_LIST/MISSION_LIST.TBL → btl_mission_title.ftd). Plan: `database\plans\2026-10-20-boss-precheck.md`;
RE_FINDINGS §87. Files here:
- `event_battles_digest.txt` — per script: speakers, goals added / removed, choices (question + options), tutorials, local /
  global AI params, unusual builtins.
- `event_battles_builtins.txt` — every builtin across the 204 scripts with its count.
- `jyokyohelp_messages.txt` — the STATUS STRIP's 596 messages by INDEX (the index the strip entry holds at + 0x18):
  name | text. `Components\Battle\BattleStrip` speaks them.

## What each boss asks of the reader (✓ = a reader covers it; ? = not seen live)
| fight | boss | goals (btl rows) | special order (guiOrder, DATCHARAORDER) | other |
|---|---|---|---|---|
| 0301 | Kamoshida | 12 13 14 15 32 ✓ | steal the crown; a second one "who taunts" (Hero_10) ✓ / ? | heard live: all of it |
| 0302 | Madarame | — | paint over him (Ryuji, Morgana, Ann, Yusuke) ? | strip: "The right eye cannot move!" … "Inflicted with paint..." |
| 0304 | Kaneshiro | — | THROW AN ITEM to distract him (the members' lines name the item: a variable) ? — may show an item list | strip: "Kaneshiro's distracted by the item...", "Piggytron is spinning faster!" |
| 0305 | the Beast (Futaba's Palace, Wakaba) | — | — | |
| 0306 | Cognitive Wakaba | — | fire the ballista ? | a QUIZ of choices (SEL) — the choice reader ✓ |
| 0308 | Okumura (Corporobo) | 16 17 25–31 ("<member> is targeted!") ✓ | — | a TIME LIMIT: TIMER_SET_VISIBLE — the timer is not read (?) |
| 030A | Sae | 18 19 20 ✓ | expose her cheating ? | the ROULETTE: BTL_ROULETTE_BET → choices "A risky, high-return bet" / "A safer, low-return bet", red / black, pockets (DATROULETTEBET.BMD) — choices ✓ ?; guiRouletteBet@btl not read |
| 030E–0310 | Shido | — | — | choices ✓ |
| 0313 | Holy Grail | 21 22 ✓ | cut the supply lines ? | |
| 0358 | Maruki (Royal) | 72–79 ("No physical attack skills!" …), 92–100 ✓ | — | |
| Palace hold-ups 02C9 … 02F9 | Aino, Saeki, Amai, Fuwa, Mariko, Oi, Chiyo, Saburi | — | — | negotiation rounds = choices ✓ |

## Royal's follow-up offer (DATCOOPERATE.BMD, guiCooperate@btl)
A member offers to take over — "I got this, man!" (Ryuji), "Allow me to follow up on that!" (Yusuke) — with a Yes / No
(characoop_se); the "special" set ("Let's do this together!") fits SHOWTIME. The Gui element is kind 6 (constructor
FUN_140ABEBC0); its fields are not read yet — needs a live offer (a Confidant rank unlocks the follow-up; SHOWTIME comes with the story
and has its own tutorial — Haru, 2026-10-21).
