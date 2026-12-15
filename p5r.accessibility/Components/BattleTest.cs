using p5r.accessibility.Input;
using p5r.accessibility.Native;
using p5rpc.lib.interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// CLAUDE'S BATTLE TESTER (Haru, 2026-10-20: "like how we call events can we call fights and bosses and tutorial battles to
/// test them … in general we call things to test now"): F9 runs every line of <c>battle_test.txt</c> in the mod folder, in
/// order, through the game's own builtins on the Flow worker. Hidden like the scene player (F8): off unless "event_test" is
/// true in mod_settings.json (database\tools\test_settings.py on); no menu row. For a throwaway game that is never saved.
/// Each builtin's handler was decompiled first (RE_FINDINGS §87; C:\p5r_re\scripts\battletest_builtins.out):
///   eventbattle MAJOR MINOR BATTLE — CALL_EVENTBATTLE (FUN_140B2AFC0): the intro scene E{MAJOR}_{MINOR}, then event battle
///       BATTLE; it returns 0 every frame until the battle ends (as CALL_EVENT does) — the game's own TEST.BF: Kamoshida
///       173 1 769, Madarame 215 2 770, Kaneshiro 264 2 772, Futaba's Palace 299 2 773 / 302 2 774, Okumura 344 2 776,
///       Sae 388 2 778, Akechi 422 1 779 / 422 3 781, Shido 424 2 782 …
///   battle ENCOUNT — CALL_BATTLE (FUN_140B2C1C0): queues an encounter and switches to battle, returns 1 at once.
///   hp / sp MEMBER VALUE — SET_HP / SET_SP (FUN_141576E20 / …F20): the member's value, returns 1.
///   personalv MEMBER PERSONA LEVEL — SET_PERSONA_LV (FUN_141579C80): returns 1.
///   persona ID LEVEL [SKILL] — gives JOKER a Persona for a boss test (Izanagi-no-Okami 360, Myriad Truths 713; Haru,
///       2026-11-30): ADD_PERSONA_STOCK (FUN_141579E50: Joker's first free stock slot, nothing when it is full), SET_PERSONA_LV
///       (member 1 = Joker), ADD_PERSONA_SKILL (FUN_14157AD70), SET_EQUIP_PERSONA (FUN_14157EE10: equips it if Joker has it);
///       all return 1 at once (C:\p5r_re\scripts\skill_persona_add.out, set_equip_persona.out). A test launch is never saved.
///   tutorial A B — CALL_TUTORIAL.
///   nameentry / groupname — CALL_NAME_ENTRY / CALL_PHANTOM_NAME_ENTRY (in a free field it gets no keys: the real screen is E101_001's, `bitoff 12052` then `event 101 1`).
///   bit FLAG — BIT_ON (FUN_141575FB0 → FUN_154E1D450): sets the flag, returns 1 on every path; a script's number (10228)
///       or the full id (0x40000077) both work (C:\p5r_re\scripts\velvet_bits2.out).
///   confidant ARCANA RANK — CMM_OPEN (FUN_140D4D1C0) then CMM_SET_LV (FUN_140D4D020, capped at 10): both return 1; the
///       rank is set only on an opened Confidant, hence the open first. Strength (12) rank 3 = Lockdown, the Velvet door
///       sets its flag itself (cmmFunctionTable, RE_FINDINGS §88).
///   partyin ID / partyout ID — FLD_PARTY_IN (FUN_141160A70) / FLD_PARTY_OUT (FUN_141160870): the line-up (u16 × 4 at
///       0x142853770; a full one has its LAST place replaced) and the following models; 0 only while the model loads, then 1
///       (C:\p5r_re\scripts\party_in.out). Party ids: 2 Skull, 3 Mona, 4 Panther, 5 Fox, 6 Queen, 7 Noir, 8 Oracle, 9 Crow, 10 Violet.
/// THE DAILY-LIFE ACTIVITIES (2026-10-21, RE_FINDINGS §89; C:\p5r_re\scripts\activities_builtins*.out; the game's own calls in
/// FINI_009_003 batting, FINI_010_013 fishing, FHIT_003_002_00 crossword + TV, FINI_005_002 darts + billiards):
///   field MAJOR MINOR ENTRANCE DIVISION — CALL_FIELD (FUN_150D2D050: asks for the field on its first frame, 1 after), then
///       waits (memory reads, up to 60 s) until the field is that one and Joker can move. Fishing pond 10 13 0 0, batting
///       cages 9 3 0 0, Kichijoji's darts and billiards bar 5 2 0 0, Leblanc 3 2 3 1.
///   event MAJOR MINOR — CALL_EVENT (as F8): billiards = 767 101; darts = 767 1 (solo: `bit 5354` first, as the bar does).
///   kfevent MAJOR MINOR DIVISION ENTRANCE — CALL_KF_EVENT (PREPARE_CALL_KF_EVENT, FUN_141188CB0: starts the "key free event
///       boot" task on its first frame, 0 while it runs, then 1; C:\p5r_re\scripts\kfevt_getters.out), then waits (60 s) until the
///       field reads that event (Field.TryGetFieldEvent). The May 5 buffet, as its scheduler does: `bit 96`, `count 16 181100`,
///       `kfevent 181 101 0 800`.
///   count N VALUE — SET_COUNT (FUN_154EDC4B0, returns 1).   bitoff FLAG — BIT_OFF (FUN_154E27BA0, returns 1).
///   fishing — BIT_ON 106, CALL_FISHING_POND (FUN_141189CD0: 0 every frame while the fishing scene runs; it waits for the
///       field to be ready first), BIT_OFF 106: the pond's own order.
///   batting — CALL_BATTING_CENTER (FUN_141189F90, the same shape). The course is a flag the cages' shop sets (4316 …).
///   dartslist — CALL_DARTS_MEMB_LIST (FUN_141580330): the partner list; 0 until it closes with a pick (logged).
///   crossword N — CROSSWORD_START (returns 1 at once) + CROSSWORD_ENDSYNC (0 while "cross_word" is up); Leblanc passes its
///       count 76 (the next puzzle).
///   tv — CALL_TV_PROGRAM + TV_PROGRAM_ENDSYNC: today's program, read in the message window.
///   stampshop / mementosshop — CALL_STAMP_SHOP (FCL_STAMP_SHOP) / CALL_MEMENTOS_SHOP (FCL_MS_PROC): 0 while the screen is up.
///   jobs — CALL_ARBEIT_BOOK (the job magazine, <see cref="JobListings"/>). calendar — CALL_CALENDAR: the day moves on.
///   bookread FLAGS — CALL_BOOK_READ (FUN_140BE8810, C:\p5r_re\scripts\call_book_read.out: starts task cmp_book and returns
///       0 while it lives, 1 when it closes): Leblanc's attic table opens it as the DVD player 0x20000 and the game console
///       0x40000 (FSCR3030_000_000, SUB_DVDPlay_MAIN / SUB_TVGame_MAIN). The jazz club needs no line of its own: `count 320
///       GUEST` + `field 5 3 0 0` (FHIT_005_001 Main_JazzClub does the same after its partner list; its init plays E767_201).
///   item ID COUNT — SET_ITEM_NUM (FUN_141576FC0 → FUN_140D68840: sets the count, returns 1; C:\p5r_re\scripts\cmm_buttons2.out):
///       the DVD player 0x3046 and the console 0x31E5 (the attic table's GET_ITEM_NUM), the discs and the games.
///   friend KIND — SELECT_FRIEND(KIND, 0, 0) (FUN_140C81350: task CMP_FRIEND_SELECT_PROC, 0 while it lives, then 1 with the
///       picked member id, logged; C:\p5r_re\scripts\select_friend*.out): "Who should I invite?" — the jazz club passes 147.
///       Its rows are entries of the CALLER's selection message: from F9 they draw blank.
///   chat TITLE — CALL_CHAT_DIRECT (FUN_140BCB960, C:\p5r_re\scripts\chat_direct.out: plays the phone chat whose title index
///       is TITLE — the chat record's short + 8 — live, bubble by bubble, as a scene does; 0 on its first frame, then 1). The May 5
///       group chat after the buffet = 20 (2026-10-25: a scene's chat lost its bubbles, PhoneChat).
///   moneypanel / moneypaneloff — CALL_GLOBAL_MONEY_PANEL (FUN_140C49290: 0 until the panel is shown, then 1) /
///       DEL_GLOBAL_MONEY_PANEL (FUN_140C491D0: 0 while it is closing, 1 when gone; C:\p5r_re\scripts\time_money.out).
///   vintageshop — CALL_VINTAGE_SHOP (FUN_140F46A30: task FCL_VINTAGE_SHOP_DRAW, 0 while it lives, then 1; Kichijoji's secondhand
///       clothes shop, FHIT_005_001; C:\p5r_re\scripts\vp_vintage.out, vintage_shop.out).
/// Numbers are decimal or 0x hex; '#' starts a comment. (START_PC_LEVEL_UP is left out: it returns 0 while an earlier
/// level-up screen is up — the worker would wait on a screen. FAKE_DATE_SET is left out: it changes only the date DRAWN in
/// the corner, CHANGE_DAY_DISP_PROC, not the calendar.)
/// </summary>
internal sealed class BattleTest
{
    internal BattleTest()
    {
        Hotkeys.Register("run battle test", Hotkeys.VkF9, Run);
        Hotkeys.Register("run battle test (battle)", Hotkeys.VkF9, Run, battle: true);
    }

    private static volatile bool _running, _started;

    private static void Run()
    {
        if (!ModSettings.GetBool(SceneTest.SettingKey, false)) return;
        // `state` alone: what is on screen, for a test tool that must not press into a menu (the place captures pressed Enter into the
        // batting cages and the burger shop, 2026-12-01; Haru: "we should make it know about menus dialog and other stuf"). Answered here
        // on the key thread, no builtin: the Flow worker drops jobs while the game's scripts are busy.
        if (FirstLine() == "state")   // lang: id
        {
            var (kind, id) = CheckPrompt.Current;
            string where = Field.TryGetCurrent(out int ma, out int mi, out int dv) ? $"{ma:D3}_{mi:D3}_{dv}" : "none";
            // a choice list too (the burger shop's "Is there anything else?": Enter took "Order takeout" again and again): open, and its
            // options in cursor order, so a tool can go down to the one that leaves
            string choices = SelectionCursor.ChoiceOpen ? string.Join("|", SelectionCursor.Options.Select(o => o.Text.Replace(' ', '_'))) : "";
            Log($"[BattleTest] state: screen={KeyHelp.Screen()} free={Field.JokerCanMove()} talk={DialogueReader.TalkOnScreen} prompt={kind}:{id} field={where} choice={SelectionCursor.ChoiceOpen} options={choices}");
            return;
        }
        // `type TEXT`: the text into the open name box as the name picker types it (the language's own way, RE §152) - here on the key thread
        // like `state`: the name screen runs inside a scene, whose scripts keep the Flow worker dropping jobs
        if (FirstLine().StartsWith("type "))   // lang: id
        {
            string raw = FirstLine(lower: false), text = raw.Substring(raw.IndexOf(' ') + 1).Trim();
            Speech.SayAsync($"Test: type {text}.");
            NamePicker.TypeForTest(text);
            return;
        }
        // a job the Flow worker DROPPED (the scripts were not ready) never ran Play's finally: "Busy." for the session (review)
        if (_running && !_started && Flow.IsIdle) _running = false;
        if (_running) { Speech.SayAsync("Busy."); return; }
        _running = true;
        _started = false;
        if (!Flow.TryPost(Play)) { _running = false; Speech.SayAsync("Busy."); }
    }

    /// <summary>battle_test.txt's first line, lower case, its comment cut ("" when none).</summary>
    private static string FirstLine(bool lower = true)
    {
        try
        {
            string path = Path.Combine(ModDir, "battle_test.txt");
            string first = File.Exists(path) ? File.ReadLines(path).Select(l => l.Split('#')[0].Trim()).FirstOrDefault(l => l.Length > 0) ?? "" : "";
            return lower ? first.ToLowerInvariant() : first;
        }
        catch (IOException) { return ""; }
    }

    private static void Play(IFlowCaller f)
    {
        _started = true;
        try
        {
            string path = Path.Combine(ModDir, "battle_test.txt");
            var lines = (File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>())
                .Select(raw => raw.Split('#')[0].Trim()).Where(l => l.Length > 0).ToArray();
            int ran = 0;
            for (int at = 0; at < lines.Length; at++)
            {
                string line = lines[at];
                bool more = at + 1 < lines.Length;
                string[] p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var n = p.Skip(1).Select(Number).ToArray();
                if (n.Any(x => x is null)) { Speech.SayAsync($"Bad test line: {line}."); continue; }
                int A(int i) => i < n.Length ? n[i]!.Value : 0;
                Speech.SayAsync($"Test: {line}.");
                Log($"[BattleTest] {line}");
                switch (p[0].ToLowerInvariant())
                {
                    case "eventbattle" when n.Length == 3: f.CALL_EVENTBATTLE(A(0), A(1), A(2)); break;
                    case "battle" when n.Length == 1: f.CALL_BATTLE(A(0)); break;
                    case "movie" when n.Length == 1: f.MOVIE_PLAY(A(0)); break;
                    case "hp" when n.Length == 2: f.SET_HP(A(0), A(1)); break;
                    case "sp" when n.Length == 2: f.SET_SP(A(0), A(1)); break;
                    case "personalv" when n.Length == 3: f.SET_PERSONA_LV(A(0), A(1), A(2)); break;
                    case "persona" when n.Length is 2 or 3:
                        f.ADD_PERSONA_STOCK(A(0));
                        f.SET_PERSONA_LV(1, A(0), A(1));
                        if (n.Length == 3) f.ADD_PERSONA_SKILL(1, A(0), A(2));
                        f.SET_EQUIP_PERSONA(A(0));
                        break;
                    // skill PERSONA SKILL: one more skill on a Persona Joker holds (ADD_PERSONA_SKILL, FUN_14157AD70: into its first
                    // free slot of 8, nothing when full or already there; returns 1). evolve MEMBER: a party member's third awakening
                    // (PERSONA_EVOLUTION_02, FUN_14157E490: member 2 - 10 -> Persona 242 - 250, returns 1) - the skill recordings
                    // of 2026-11-30 (plans/2026-11-30-skill-looks-list.md). A test launch is never saved.
                    case "skill" when n.Length == 2: f.ADD_PERSONA_SKILL(1, A(0), A(1)); break;
                    // skill MEMBER PERSONA SKILL / unskill MEMBER PERSONA SKILL: any member's Persona (Haru's skill test, 2026-12-01:
                    // the awakened Personas hold 8 skills, so one goes first). REMOVE_PERSONA_SKILL = FUN_14157AE60, returns 1.
                    case "skill" when n.Length == 3: f.ADD_PERSONA_SKILL(A(0), A(1), A(2)); break;
                    case "unskill" when n.Length == 3: f.REMOVE_PERSONA_SKILL(A(0), A(1), A(2)); break;
                    case "evolve" when n.Length == 1: f.PERSONA_EVOLUTION_02(A(0)); break;
                    case "tutorial" when n.Length == 2: f.CALL_TUTORIAL(A(0), A(1)); break;
                    case "bit" when n.Length == 1: f.BIT_ON(A(0)); break;
                    case "confidant" when n.Length == 2: f.CMM_OPEN(A(0)); f.CMM_SET_LV(A(0), A(1)); break;
                    case "partyin" when n.Length == 1: f.FLD_PARTY_IN(A(0)); break;
                    case "partyout" when n.Length == 1: f.FLD_PARTY_OUT(A(0)); break;
                    case "field" when n.Length == 4:
                        // only where Joker can move: a CALL_FIELD posted in a battle (the sweep's F9 during an ambush) ran when the
                        // battle ended, and the game died there (access violation at P5R.exe + 0x10217CC, 2026-10-29)
                        if (!Field.JokerCanMove()) { Speech.SayAsync("Field: only where Joker can move. Test stopped."); return; }
                        f.CALL_FIELD(A(0), A(1), A(2), A(3));
                        if (!WaitForField(A(0), A(1), more)) { Speech.SayAsync("Test stopped."); return; }
                        break;
                    // goto X Y Z: Joker there, a body width off walls (WalkMap.SafeNear: placed in a wall he was pushed through it);
                    // camera YAW: the camera turned there at once (FLD_ROT_WORLD_CAMERA, the camera keys' builtin; the mod's hold
                    // let go) — the Third Eye's pictures from straight behind a Shadow (plan 2026-10-29 §2)
                    case "goto" when n.Length == 3:
                    {
                        if (!Field.JokerCanMove() || !Field.TryGetCurrent(out int ma, out int mi, out _)) { Speech.SayAsync("Goto: only where Joker can move."); return; }
                        var to = new System.Numerics.Vector3(A(0), A(1), A(2));
                        if (Components.Navigation.WalkMap.For(ma, mi) is { } map) to = map.SafeNear(to);
                        int pc = f.FLD_PC_GET_RESHND(0); Flow.Settle();
                        f.FLD_MODEL_SET_TRANSLATE(pc, to.X, to.Y, to.Z, 0); Flow.Settle();
                        Log($"[BattleTest] goto ({to.X:F0}, {to.Y:F0}, {to.Z:F0})");
                        break;
                    }
                    // turn Joker on the spot (the yaw in degrees, the game's: 0 = +z) - a prompt that wants a facing comes up only facing
                    // its thing (the object pictures, 2026-12-02); FLD_MODEL_SET_ROTATE as the stick walk's TurnFor, never mid-action
                    case "face" when n.Length == 1:
                    {
                        if (!Field.JokerCanMove() || Field.InAction()) { Speech.SayAsync("Face: only where Joker can move."); return; }
                        int pcf = f.FLD_PC_GET_RESHND(0); Flow.Settle();
                        f.FLD_MODEL_SET_ROTATE(pcf, 0f, A(0), 0f, 0); Flow.Settle();
                        break;
                    }
                    case "camera" when n.Length == 1: Camera.Hold(-1); f.FLD_ROT_WORLD_CAMERA(A(0), 0); Flow.Settle(); break;
                    // scene MAJOR MINOR NUM PROC: a FIELD SCRIPT's procedure run as the game runs another script (FSCR0151_004_105:
                    // READ, READ_SYNC, EXEC, FREE) - a field moment replayed where a save stands, to see its real shots (Haru, 2026-11-28:
                    // "yes I want you to do that"; RE §145b). PROC is the decompiler's "Procedure Index". Decompiled (fld_script_builtins*.out):
                    // READ_SYNC answers 0 only while the file loads, EXEC only while the procedure runs - this line ends with the scene
                    case "scene" when n.Length == 4:
                    {
                        // free for 2 s on end: right after a `field` jump he counts as free a moment before the field's own entry script
                        // holds him, and a scene run then never ended (152_1, 2026-11-28)
                        long freeSince = 0;
                        if (!WaitUntil(30, () =>
                            {
                                if (!Field.JokerCanMove()) { freeSince = 0; return false; }
                                if (freeSince == 0) freeSince = Environment.TickCount64;
                                return Environment.TickCount64 - freeSince > 2000;
                            }))
                        { Speech.SayAsync("Scene: only where Joker can move. Test stopped."); return; }
                        int h = f.FLD_SCRIPT_READ(A(0), A(1), A(2)); Flow.Settle();
                        if (h < 0) { Speech.SayAsync("Scene script not found. Test stopped."); return; }
                        f.FLD_SCRIPT_READ_SYNC(h); Flow.Settle();
                        f.FLD_SCRIPT_EXEC(h, A(3)); Flow.Settle();
                        f.FLD_SCRIPT_FREE(h); Flow.Settle();
                        Log($"[BattleTest] scene done: FSCR{A(0):0000}_{A(1):000}_{A(2):000} procedure {A(3)}");
                        break;
                    }
                    case "event" when n.Length == 2: f.CALL_EVENT(A(0), A(1)); break;
                    case "kfevent" when n.Length == 4:
                        f.PREPARE_CALL_KF_EVENT(A(0), A(1), A(2), A(3));
                        if (!WaitUntil(60, () => Field.TryGetFieldEvent(out int ma, out int mi) && ma == A(0) && mi == A(1)))
                        { Speech.SayAsync("Field event not reached. Test stopped."); return; }
                        break;
                    case "count" when n.Length == 2: f.SET_COUNT(A(0), A(1)); break;
                    case "bitoff" when n.Length == 1: f.BIT_OFF(A(0)); break;
                    // the name screens (their own flags first: bitoff 12052 = 0x40000114 the name, CALL_NAME_ENTRY returns at once while it is set)
                    case "nameentry" when n.Length == 0: f.CALL_NAME_ENTRY(); break;
                    case "groupname" when n.Length == 0: f.CALL_PHANTOM_NAME_ENTRY(); break;
                    case "fishing" when n.Length == 0: f.BIT_ON(106); f.CALL_FISHING_POND(); f.BIT_OFF(106); break;
                    case "batting" when n.Length == 0: f.CALL_BATTING_CENTER(); break;
                    case "dartslist" when n.Length == 0: Log($"[BattleTest] partner: {f.CALL_DARTS_MEMB_LIST()}"); break;
                    case "crossword" when n.Length == 1: f.CROSSWORD_START(A(0)); f.CROSSWORD_ENDSYNC(); break;
                    case "tv" when n.Length == 0: f.CALL_TV_PROGRAM(); f.TV_PROGRAM_ENDSYNC(); break;
                    case "stampshop" when n.Length == 0: f.CALL_STAMP_SHOP(); break;
                    case "mementosshop" when n.Length == 0: f.CALL_MEMENTOS_SHOP(); break;
                    case "jobs" when n.Length == 0: f.CALL_ARBEIT_BOOK(0); break;
                    case "calendar" when n.Length == 0: f.CALL_CALENDAR(); break;
                    // a time or a weather for the place pictures (plan 2026-12-01-evening-weather.md): SET_NEXT_DAY (FUN_141576280: month,
                    // day, time slot; returns 1 on every path) makes that date the calendar's next, the day change goes there
                    case "date" when n.Length == 3: f.SET_NEXT_DAY(A(0), A(1), A(2)); f.CALL_CALENDAR(); break;
                    case "bookread" when n.Length == 1: f.CALL_BOOK_READ(A(0)); break;
                    case "item" when n.Length == 2: f.SET_ITEM_NUM(A(0), A(1)); break;
                    case "friend" when n.Length == 1: Log($"[BattleTest] friend: {f.SELECT_FRIEND(A(0), 0, 0)}"); break;
                    case "chat" when n.Length == 1: f.CALL_CHAT_DIRECT(A(0)); break;
                    case "moneypanel" when n.Length == 0: f.CALL_GLOBAL_MONEY_PANEL(); break;
                    case "moneypaneloff" when n.Length == 0: f.DEL_GLOBAL_MONEY_PANEL(); break;
                    case "vintageshop" when n.Length == 0: Log($"[BattleTest] vintage: {f.CALL_VINTAGE_SHOP()}"); break;
                    default: Speech.SayAsync($"Unknown test line: {line}."); continue;
                }
                Flow.Settle();
                ran++;
                Log($"[BattleTest] done: {line}");
            }
            if (ran == 0) Speech.SayAsync("No battle test.");
        }
        finally { _running = false; }
    }

    /// <summary>After CALL_FIELD: waits until the new field is up (60 s); when more lines follow, also until Joker can move — up
    /// to 10 minutes, because the field's own scripts may talk first (the fishing pond's attendant and her menu held Joker past
    /// 60 s, and the old single wait said "Field not reached." in the right field). False = the rest of the file must not run:
    /// a line after a timed-out wait started the billiards event in the middle of a darts game (2026-10-21). A last line waits
    /// only for the field, so the Flow worker is free while the field's own menus are used. Free memory reads only.</summary>
    private static bool WaitForField(int major, int minor, bool more)
    {
        if (!WaitUntil(60, () => Field.TryGetCurrent(out int ma, out int mi, out _) && ma == major && mi == minor))
        {
            Speech.SayAsync("Field not reached.");
            return false;
        }
        // the next line runs only IN that field: the batting cages' dialogue held Joker, he went home, and `batting` ran at Leblanc 10 minutes
        // later - CALL_BATTING_CENTER there killed the game (access violation at P5R.exe + 0x4CFDA4F, 2026-11-26)
        bool There() => Field.TryGetCurrent(out int ma, out int mi, out _) && ma == major && mi == minor;
        if (more && !WaitUntil(600, () => !There() || Field.JokerCanMove()) || !There())
        {
            Speech.SayAsync(There() ? "Joker still cannot move." : "Field left. Test stopped.");
            return false;
        }
        return true;
    }

    private static bool WaitUntil(int seconds, Func<bool> done)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(250);
            if (done()) return true;
        }
        return false;
    }

    private static int? Number(string s) =>
        s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)   // lang: id
            ? int.TryParse(s[2..], System.Globalization.NumberStyles.HexNumber, null, out int h) ? h : null
            : int.TryParse(s, out int d) ? d : null;
}
