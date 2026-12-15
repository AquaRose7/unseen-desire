# Audio description rules (research, 2026-11-27)

Haru (2026-11-27): "we need to know the audio description rules so we base our work on them". The published standards, read by a
web-fetch agent; written for film / TV / teaching video, so they apply to the game with judgment. Sources:
[D1] DCMP Description Key, What to Describe (https://dcmp.org/learn/618) · [D2] DCMP Description Key, How to Describe
(https://dcmp.org/learn/617) · [N] Netflix Audio Description Style Guide v2.5
(https://partnerhelp.netflixstudios.com/hc/en-us/articles/215510667-Audio-Description-Style-Guide-v1-0).

## What to describe, in what order
1. What is needed to follow the story, and what would "confuse or mislead" if left out [D1].
2. Priority: WHO (main and relevant characters), WHAT (actions, expressions), WHERE (setting), WHEN (time, weather) [N 1.2].
3. Context first (the setting), then detail [D1].
4. Faces and body language, above all when they CONTRADICT the words; left out when they only repeat them [N].
5. Directions by the viewer's body, landmarks, clock positions or compass points [D2, N].
6. Colors, shapes, sizes, textures when they matter; basic colors; sizes against familiar things [D1, N].
7. Text on screen: a fixed pattern ("Words appear: ...") and read as written [D2, N 2.1].

## When to describe
8. Never over essential dialogue [D2, N]. (The mod: between lines, never cutting a voice.)
9. "Do not try to fill every pause" [D2]; a tense silence is kept [N 4.2].
10. As close to the action as possible; ahead of it only when needed [D2].
11. A sound's source only if it is unfamiliar and matters [D2].
12. Lyrics count as dialogue [D2, N].

## Who is who
13. One name for a character, always the same; before the name is known, an obvious feature [D1].
14. Before a name is said in the dialogue: a descriptor first ("a bearded man, Jack"); a character meant to stay unknown is not named [N].
   (The mod's spoiler rule says the same: a name as the scene's own text gives it.)
15. Person first ("a swimmer with one leg"); every character described to the same level of detail [N].
16. No guessing race, ethnicity or gender; general words when unsure [D1, N].

## Words
17. Present tense, active voice: "Ted breaks the window" [D2, N].
18. Third person; "you" only when a character speaks to the player [D2, N 4.1].
19. Whole sentences; fragments only when time is very short [D2].
20. "a" to bring a thing in, "the" after; a pronoun only when it is clear who [D2].
21. A precise verb, not an adverb on a weak one: "hobbles", not "walks with difficulty" [N].
22. Objective: what is seen, not inferred feelings or opinions [D1, D2, N]; "seems" is the same kind of guess. A REACTION the
    picture shows IS seen: a face or a body that shows it ("stunned", "flustered", "shyly", "her face burns red"), and the
    expression on the dialogue PORTRAIT beside the text box - a sighted player sees it, so it is part of the scene (Haru,
    2026-12-04: "to match the real player experience ... the player know what happened to the character as a reaction"; a
    ruling of 12-03 that cut portrait faces was reversed). What no picture shows stays out: a motive, a thought, an opinion.
    A SOUND is the player's to hear: an open mouth in a picture is not a scream - the audio decides the word (Haru, 2026-12-04:
    MOV064's "screams" were crying sounds, "she make sounds but they aren't lowd": "sobs"). Unsure how loud: "her mouth open".
    A line that only says someone speaks or calls out describes nothing - the player hears the voice (Haru, 2026-12-05, MOV252's
    "Violet calls out": "that's not a discription"); a line written in the picture (burned-in subtitles) is not typed either.
    But text the picture shows that NO voice says - a chat on a phone - IS read out: with English voices and subtitle
    reading off, nothing else says it (Haru, 2026-12-05, MOV063: "they are not voiced ... will make it weird").
    A short Japanese word the picture shows is given in romaji WITHOUT a translation, no macrons (TTS stumbles on them):
    MOV061's banner "koyasai" (Haru, 2026-12-05: "let's not put the translation for it"). Longer Japanese text stays in English.
    A FACE is read at FULL SIZE before it is described, above all an expression that would be odd in the moment: on a small
    picture parted lips read as a smile, and a sound in the scene is not always the face's own (MOV004: the chuckle is the
    old man's off screen - the boy only looks up; Haru, 2026-12-05: "is he really smileing, I feel it's weird in such seen").
23. No film words ("flashback"): describe what shows it [D1, N 5.4].
24. One glossary: the same words for the same things all through [D1, N 1.4].

## How much
25. The most important things in the time there is; detail "if and when time permits" [D1].
26. Nothing that is not vital to the scene [N 1.1].
27. Little time and much on screen: bring characters in a few at a time [N].
28. A montage: sum it up, or a couple of key pictures [D2, N 5.3].

## Characters, places, scene changes
29. First appearance: the main traits: age range, build, hair, clothes, visible disability [D1, N].
30. Later: consistent with the first; relationships once they are known [N].
31. A scene change when it matters [D1]; after a cut, WHERE the action is and WHO is there [N 5.2].
32. Place, time and weather when they bear on the scene [N]; an unfamiliar place named and explained briefly [N].
33. No guessing how much time has passed without something that shows it [D1].
34. Extended description goes BEFORE the content, not after [D1].
35. No censoring: violence and the like described plainly [N 1.3].

## Rules the mod learned (moved from CLAUDE.md, 2026-11-27; each cost a shipped bug)
- ONE OUTFIT, ONE COLOR, from the outfit's own TEXTURE: a recorded frame shows it under the scene's light (the beach grayed Makoto's
  white swimsuit and Yusuke's white hoodie, the vault's purple grayed Shadow Kaneshiro's white suit) and a portrait under its own
  shading ("pale gray", "teal"). Check a color against the model (`tools\outfit_pair.py`: the portrait beside the body textures) and
  every other place that outfit is described (`tools\outfit_colors.py` lists a garment given two colors); a recording from the
  April 9 save dresses a model-000 person in April's clothes (`evt_timeline.py <scene>` lists the cast's models) (Haru, 2026-12-13:
  the swimsuit gray in a scene and white in the movie; 31 lines in 17 files unified).

- A scene cue's ANCHOR must be a line of the scene's own dialogue (its BMD's [Message] text): a recording's `lines.txt` holds every
  [Say] - reply choices, phone chats, item popups, the mod's own reader lines - and a cue anchored on one never plays (E309_602's chat,
  Haru's log). Anchors match FORWARD from the last one said: one whose words come earlier skips the cues between; two "@" on one line
  play only the first. Check with `tools\scene_strict.py` and `tools\scene_anchor_kinds.py` (2026-11-27, ledger `plans\2026-11-27-scene-refine-ledger.md`).
- A Confidant rank, hangout or outing plays on ANY day: its description names no weather, sky, season, time of day or a recurring
  character's everyday clothes - the game dresses them by the date (a scene's costume number is a category) and paints the spots
  in day, cloud and night versions; keep what the scene fixes (work clothes, costumes, the night calls). 180 files said a pink coat
  or a cherry tree for any day (Haru, 2026-11-27; RE §140).
- A STORY scene has one date, and a person the game dresses by date (EVT model field 0) wears THAT date's outfit, not the one in
  a recording made from a save of another date: summer from June 6 to September 30, midwinter January - February, the uniform on
  a school day (RE §147 "Which outfit a date gives"). Read the scene's date from the scheduler (`CALL_EVENT` in SCHEDULER_MM),
  write its outfit, or no garment where the day's uniform-or-clothes is not certain. 65 lines in 60 scenes carried another season's or day's clothes:
  Haru's pink coat in September, Yusuke's white jacket in June, Akechi's camel coat on a January holiday (2026-12-04).
- The same for its SKY, TIME and TREES: an outdoor area with weather / time lightings (ENV2mmm_nnn_DXY) shows the scene's real
  slot and weather - Station Square on Christmas Eve's evening is NIGHT, June has no cherry blossoms, a rainy June afternoon is
  blue with umbrellas - while some scenes keep their own light (the station walkway's hard sun on a rainy day). The old
  recordings were April 19 after school (sunny, warm dusk) or April 9 afternoon (cloudy): a sky, sun or blossom written from
  them is checked against the scene's real day and slot (scheduler + CLDWEATHER; scratchpad sky_all.py) and, where the area
  follows the calendar, recorded on a quiet day of that kind (RE §148c).
- A SCENE can play different pictures by the game's flags: before one description is written for a scene, read its timeline's
  command conditions (`.EVT`: command count at + 0x40, table at + 0x44, 0x30 bytes each), record each variant
  (`frida\scene_capture.py --name=`) and give each picture its own line, `?n` / `!n` (`SceneScript.Conditioned`). The attic
  workout plays four by how often he trained; its one description said the first for ever (2026-11-15, RE §73g).
- A LOOK (`persona_looks.txt`) is written from the model's render AND agrees with the game: its Background text (he / she, what it
  is, what it holds — Messiah was "she", the game says he) and, in doubt, the game's own screen; a render's eyes, glows and thin
  parts are not the game's (Haru, 2026-11-05: "check the ingame description for the persona with the pictures"). A model can hold
  TWO textures for one part (Madarame's hair: grey-white and brown; the render took the white, the game draws the brown): the game's
  screen decides (2026-11-06).
- A PALACE ROOM's line (`place_looks.txt`, `MMM_NNN@x,y,z`) takes its anchor from the room list (`walktest <staging> --unanchored
  place_looks.txt`, the room's point), never typed by hand: one typed anchor for 151_004 stood in the wrong room. Written from the
  render AT that point (`place_render\render_palace.py F<field> <out> --spots "x,y,z"`), then `walktest <staging> --anchors
  place_looks.txt` over the WHOLE file: every anchor in its own space (the night of 2026-11-28, 409 lines; ledger
  `plans\2026-11-28-night-list.md`).
- A FIELD MOMENT's "@" (database\field_moments) waits for the dialogue WINDOW to close, never for the next line: one message can have more
  pages and the game can add lines in the same window - Caroline's "You don't have time to be playing around, Inmate!" has a second page,
  "Hurry back to your prison!", and the Velvet door's description came on it, before the animation (Haru, 2026-11-28). An "@" on a
  moment is what plays after the window closes; a "^" is what happened before its line. (`SceneScript.OnLineHeld`.)
- THE PROLOGUE names the hero only "Joker" (Haru, 2026-11-29: "the prologue doesn't show the names that will be spoiler"): his name is
  signed in the interrogation AFTER it, and its other speakers are Boyish Voice / Girl's Voice. A prologue description (F150, hook 601)
  writes "Joker", never {player}, and names nobody else; check_names.py accepts a written-in Joker only where the scene's own text uses it.
- TWO DESCRIPTIONS OF ONE THING DISAGREE (a battle line against a scene, a Persona or enemy panel look): settle it on a PICTURE
  before changing either. The model render (`database\screenshots\looks\EM*.png`, `PS*.png`) shows the true colours with no stage
  light, but it can be untextured (Jose's balloons rendered silver; gold in every scene) or glitched (Akechi's black mask rendered as
  a white face): then the scene's or battle's own frames win. Lighting that changes a colour in one scene stays as that scene shows it.
  (The cross-check of 2026-11-30, Haru: "check that the descriptions we wrote in battle are matched with the scenes ... and personas".)
- A look that COUNTS what is drawn (stars, hearts, pieces) takes the count from the live screen, never one written for the usual case:
  the Confidant card's look said "a row of ten stars", and Kasumi's card before her reveal draws five (rank 4: four lit; the card's own
  count is in its work, RE §147). Check a general look against every variant the game can show (2026-12-01).
- A description is said WHEN ITS PICTURE COMES UP, not at the next game line: the scene's own script (`tools\evt_timeline.py`, the EVT)
  gives every cut and fade to the frame; an opening or a "back in ..." after a white flash said at the first line came 2 - 5 s late
  (~150 moved in the recheck of 2026-12-02, `plans\2026-12-02-scene-recheck-ledger.md`; `tools\evt_timing.py` lists the candidates).
- A line MOVED to its moment names only who and what is ON SCREEN at that second: the man in the cap named 6 s before he appears,
  a phone "in hand" before it is lifted, a curtain "opening" that was already open - anyone arriving later gets a timed line of
  their own at their entrance. And its OLD words are checked as if new: "smiling", "glasses gone", "alone", "grinning", "walks
  back in" were in old lines and never shown (the recheck's reviews, 2026-12-02).
- A stretch where the picture changes and nothing is said: `tools\evt_gaps.py` / `evt_worklist.py` (from the script, not the
  recorder's line frames, which run late behind a description's hold); a stretch of small shifts needs no words - settled with its
  reason in `plans\2026-12-02-evt-gaps-settled.txt`.
- A PART A RECORDING NEVER SAW is opened by its own condition: every EVT command carries one (a flag, a count, the scene's local
  data; flags bit 0 = the command is off) - `tools\evt_jumps.py --why` names it, the scene's script shows what sets it, and F9's
  `bit` / `count` / `confidant` lines open it for `scene_capture.py --name=f1` (the store's rush, the jazz club's singer, White
  Day's call; 2026-12-03). A timed line in such a part is passed on the other path only when its jump is over 2 s; a shorter jump,
  or a person who is a model swapped into shared frames, needs `?flag` (the coffee's friend, `?3830`).
- A TIMED LINE BEFORE A JUMP is never heard: E762_001 / E766_001's openings sat at 0.5 s and the clock jumps from frame 2 / 4 -
  `tools\evt_passed.py`. One less than 1 s before a jump's LANDING is said by the path that lands there - `evt_passed.py --landing`
  (the maid cafe's photo line: anchored on its own path's line instead).
- A LINE NAMING SOMEONE whose model the EVT shows only on a flag (a conditional MSD_) carries that flag: Morgana in the console
  scenes (`?66`); a slot the script swaps (a visiting friend) is "a friend", the dialogue says who.
- A PERSON'S LOOK FOLLOWS THE MODEL DRAWN, not the character: Y on a field person keys on the model the game draws (`Field.OutfitOf`;
  the model's TEXTURES say what it shows). Morgana is drawn in the real world as model 000, textures c0003_t01_cat_low - a plain cat -
  and Y said his Metaverse form's face line until Haru heard it (2026-12-06). A character with several BODIES gets each body's line.
- A LINE VARIANT CAN COME WITH A MOTION VARIANT by the same local data: Sumire's "Sorry about that" (White Day) has a variant
  on the call path where she is already standing - a description there stays anchored on its own path's line, not timed.

- A FIELD MOMENT whose picture comes BEFORE any line starts on a CHANGE of the script's own count or flag (`start count|flag N ->
  V`, database\field_moments): never as the field loads (the loading screen ran ~5 s ahead) nor on the next line (Yongen-Jaya's walk
  was told after it, Haru 2026-12-14: "played after the animation"). The value it waits for must be set ONLY by that scene's script:
  search every BF for it before shipping (104102: one SET_COUNT in the whole game).

- A Persona's, Shadow's or boss's look says only what is SEEN: no background, no lore, no mood or opinion ("it looks stern and imposing") (Haru, 2026-12-06: "we only want to put the description not a background or opinion").
