using System.Text;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// NAME ENTRY — "Sign your name" in the interrogation room (Haru, 2026-10-18: "the name field which we need to work on";
/// RE_FINDINGS §73f). Task <c>name_entry</c> (update FUN_140FB7A10, its input FUN_140FBE7B0; C:\p5r_re\scripts\name_entry*.out),
/// the same task for the team name later (work + 0x2D1C = 1, nameEntry_team.spd). Measured live with typed keys:
///   work + 0x14  outer state, 4 = running      + 0x18  inner state: 0 typing, 3 checking, 4 / 5 the message, 6 / 7 closing
///   work + 0x24  byte 1 = past the given name (OK reached; stays 1 for the family name)
///   work + 0x27  byte 1 = the keyboard box is open (Enter opens it)      + 0xC94  byte 1 = OK has the cursor
///   work + 0x24D8  the GIVEN name, + 0x26D8  the FAMILY name — UTF-16, fullwidth letters, padded with U+3000
/// The game asks the given name first ("Confirm Given Name"), then the family name ("Confirm Family Name"), then says it
/// back ("Ren Amamiya. That is my name." — DialogueReader). Here: what the screen is, each typed letter, which field the
/// box is for, and the name on OK. The screen's words are artwork, quoted off the screen.
/// The GROUP's name (May 5, "A Name for the Group...", work + 0x2D1C = 1; measured live 2026-10-19 with real keys): ONE field,
/// work + 0x28D8, filled with "The Phantoms" (its space U+3000); Enter opens the same box (+ 0x27), H ("Confirm" on the screen;
/// actions 19 and 59 are both H / the same pad button) takes the name, and Enter in the box does too — then the game's
/// "The Phantoms. Let's go with this name." (DialogueReader, [f 4 28]) and "I'm finished. / Let me rewrite that.".
/// </summary>
internal unsafe class NameEntry
{
    private const string TaskName = "name_entry";
    /// <summary>The screen as it opens (a burst of E101_001, 2026-12-06; Haru: "selict defeclty and name you can use f9 to jump to that
    /// seen").</summary>
    private const string Look =
        "The clipboard in his hand turns red and a red streak shoots across the screen through it, carrying the name line as white " +
        "dashes with a small box at its start; SIGN YOUR NAME stands in black-and-white ransom-note letters at the left, his bruised " +
        "face and the pen in his hand behind it.";
    private const int OffOuter = 0x14, OffInner = 0x18, OffPastGiven = 0x24, OffBox = 0x27, OffOk = 0xC94, OffTeam = 0x2D1C;
    private const int OffGiven = 0x24D8, OffFamily = 0x26D8, OffTeamName = 0x28D8, FieldBytes = 0x40;
    private const int Running = 4, Typing = 0;
    private const int TeamConfirmAction = 19;

    private readonly byte[] _buf = new byte[FieldBytes];

    internal NameEntry()
    {
        new Thread(Poll) { IsBackground = true, Name = "P5RAccess.NameEntry" }.Start();
    }

    private void Poll()
    {
        nint openWork = 0;
        string given = "", family = "";
        bool box = false, ok = false, past = false, onField = false;
        string lastField = "";
        long lastFieldAt = 0, fieldAt = 0, okAt = 0, boxAt = 0;
        bool fieldBack = false;
        int field = 0;                                  // 0 given, 1 family: the field the box was last opened for
        while (true)
        {
            Thread.Sleep(50);
            try
            {
                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName));
                int outer = 0, inner = 0, team = 0;
                if (work == 0 || !TryReadRaw(work + OffOuter, &outer, 4) || outer != Running || !TryReadRaw(work + OffInner, &inner, 4))
                { openWork = 0; NamePicker.Reset(); ScreenUp = false; continue; }
                ScreenUp = true;
                TryReadRaw(work + OffTeam, &team, 4);
                if (team != 0)
                {
                    // the group's name: one field, already filled ("The Phantoms")
                    string t = Read(work + OffTeamName, spaces: true) ?? given;
                    NamePicker.Personal = NamePicker.OkUp = NamePicker.FamilyWithText = false;
                    NamePicker.FieldLine = ModWords.Fill("name.group_field", "Group name: {s1}", ("s1", t.Length > 0 ? t : ModWords.Get("name.empty", "empty")));
                    NamePicker.FieldEmpty = t.Length == 0;
                    if (work != openWork)
                    {
                        openWork = work; given = t; box = false;
                        string confirm = KeyBindings.Keys(TeamConfirmAction) ?? "Confirm";
                        Speech.SayAsync(ModWords.Fill("name.team_open", "{s1}: {s2}. {s3} takes it; Enter opens the keyboard box to type another, and Enter again takes that one.",
                            ("s1", ScreenWords.Get("name.team", "A name for the group")), ("s2", t.Length > 0 ? t : ModWords.Get("name.empty", "empty")), ("s3", confirm)));
                        continue;
                    }
                    Team = true;
                    if (inner != Typing) { NamePicker.BoxOpen = false; continue; }
                    byte boxT = 0;
                    TryReadRaw(work + OffBox, &boxT, 1);
                    NamePicker.BoxOpen = boxT == 1;
                    if (boxT == 1 && !box) Speech.SayAsync(t.Length > 0
                        ? ModWords.Fill("name.box_group", "{s1}. Group name: {s2}. {s3}", ("s1", ScreenWords.Get("name.keyboard", "Keyboard")), ("s2", t), ("s3", TypeHint()))
                        : ModWords.Fill("name.box_group_empty", "{s1}. Group name, empty. {s2}", ("s1", ScreenWords.Get("name.keyboard", "Keyboard")), ("s2", TypeHint())));
                    if (t != given) Echo(given, t);
                    given = t; box = boxT == 1;
                    continue;
                }
                if (work != openWork)
                {
                    openWork = work; given = Read(work + OffGiven) ?? ""; family = Read(work + OffFamily) ?? ""; box = ok = past = onField = false; field = 0;
                    // Enter opens the keyboard box (the screen's own key glyph); OK takes the Confirm keys, read live.
                    string okKeys = KeyBindings.Keys(KeyBindings.Confirm) ?? "Confirm";
                    Speech.SayAsync(Looks.After(ModWords.Fill("name.open", "{s1} Enter opens the keyboard box: type your given name, then Enter, then {s2} on OK. The family name follows the same way.",
                        ("s1", ScreenWords.Get("name.title", "Sign your name.")), ("s2", okKeys)), "name.entry", Look));
                    continue;
                }
                Team = false;
                if (inner != Typing) { NamePicker.Reset(); onField = false; continue; }

                byte boxNow = 0, okNow = 0, pastGiven = 0;
                TryReadRaw(work + OffBox, &boxNow, 1);
                NamePicker.BoxOpen = boxNow == 1;
                TryReadRaw(work + OffOk, &okNow, 1);
                TryReadRaw(work + OffPastGiven, &pastGiven, 1);
                NamePicker.OkUp = boxNow == 0 && okNow == 1;
                string g = Read(work + OffGiven) ?? given, f = Read(work + OffFamily) ?? family;
                NamePicker.Personal = true;
                NamePicker.FieldLine = pastGiven == 1 ? ModWords.Fill("name.family", "Family name: {s1}", ("s1", f.Length > 0 ? f : ModWords.Get("name.empty", "empty")))
                                                      : ModWords.Fill("name.given", "Given name: {s1}", ("s1", g.Length > 0 ? g : ModWords.Get("name.empty", "empty")));
                NamePicker.FieldEmpty = (pastGiven == 1 ? f : g).Length == 0;

                // the cursor moved between the given and the family name (the given confirmed, or back with Backspace on an empty family name -
                // Haru found it, 2026-12-06): no echo of the fields' swap, the move is said below
                bool moved = (pastGiven == 1) != past, back = moved && pastGiven == 0;
                if (moved) { given = g; family = f; field = pastGiven; }
                if (boxNow == 1 && !box)
                {
                    field = pastGiven == 1 ? 1 : 0;      // the family name's box once the given name went through OK
                    string now = field == 0 ? g : f;
                    string nameBox = field == 0 ? (now.Length > 0 ? ModWords.Fill("name.given", "Given name: {s1}", ("s1", now)) : ModWords.Get("name.given_empty", "Given name, empty"))
                                           : (now.Length > 0 ? ModWords.Fill("name.family", "Family name: {s1}", ("s1", now)) : ModWords.Get("name.family_empty", "Family name, empty"));
                    Speech.SayAsync($"{ScreenWords.Get("name.keyboard", "Keyboard")}. {nameBox}. {TypeHint()}");
                    boxAt = Environment.TickCount64;
                    NamePicker.Disarm();          // editing again: a finish pressed before is not a confirm any more (review 27)
                }
                // the game empties the name as its box opens for editing: no bare "Empty" after the box's own line
                if (Environment.TickCount64 - boxAt < 600) { if (g.Length == 0) given = g; if (f.Length == 0) family = f; }
                if (g != given) { Echo(given, g); field = 0; }
                else if (f != family) { Echo(family, f); field = 1; }
                // the cursor ON A NAME FIELD with the box closed - reached any way: the given name confirmed, back from the family name, the game's
                // "I'm not finished yet", the box closed onto it (Haru, 2026-12-06: "given name haru, then x key to continue enter to edit")
                bool field0 = boxNow == 0 && okNow == 0;
                // (once: the move from the given to the family name passes an in-between state and arrived twice - Haru, 2026-12-06)
                // ...said once the cursor has RESTED there 0.3 s: the second finish passes the field for a frame on its way to OK and the game's
                // "That is my name" (Haru, 2026-12-06: "it's still repeating"); the same line within 2.5 s only once
                if (field0 && (!onField || moved)) { fieldAt = Environment.TickCount64; fieldBack |= back; }
                if (!field0) { fieldAt = 0; fieldBack = false; }
                if (fieldAt != 0 && Environment.TickCount64 - fieldAt >= 300)
                {
                    string fl = FieldLine(pastGiven == 1, g, f, fieldBack);
                    if (fl != lastField || Environment.TickCount64 - lastFieldAt > 2500) Speech.SayAsync(fl);
                    NamePicker.Disarm();          // the cursor rests on a name: the finish did not reach OK (review 27)
                    (lastField, lastFieldAt, fieldAt, fieldBack) = (fl, Environment.TickCount64, 0, false);
                }
                NamePicker.FamilyWithText = field0 && pastGiven == 1 && f.Length > 0;
                // the screen's OK: confirmed for the player after the box's second finish (NamePicker); reached any other way, said
                // (said once the cursor RESTS on OK 0.3 s: H on the given name passes it on the way to the family name - Haru, 2026-12-06)
                if (okNow == 1 && !ok) okAt = NamePicker.TakeConfirm() ? 0 : Environment.TickCount64;
                if (okNow != 1) okAt = 0;
                if (okAt != 0 && Environment.TickCount64 - okAt >= 300)
                {
                    string now = field == 0 ? g : f;
                    string named = field == 0 ? ModWords.Fill("name.given", "Given name: {s1}", ("s1", now.Length > 0 ? now : ModWords.Get("name.empty", "empty")))
                                              : ModWords.Fill("name.family", "Family name: {s1}", ("s1", now.Length > 0 ? now : ModWords.Get("name.empty", "empty")));
                    Speech.SayAsync($"{named}. {AgainHint()}");
                    okAt = 0;
                }
                given = g; family = f; box = boxNow == 1; ok = okNow == 1; past = pastGiven == 1; onField = field0;
            }
            catch (Exception ex)
            {
                LogError($"[NameEntry] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The name screen is up (KeyHelp's F2), and whether it is the group's.</summary>
    internal static volatile bool ScreenUp, Team;

    /// <summary>The way back from the family name: deleting on an empty name (the picker's B sends Backspace).</summary>
    private static string BackHint() => KeyBindings.PadInUse
        ? Input.PadWords.Say(ModWords.Get("name.back_pad", "B on an empty name goes back to the given name."))
        : ModWords.Get("name.back_keys", "Backspace on an empty name goes back to the given name.");

    /// <summary>The cursor on a name field, the box closed: the name, then its keys - continue (the screen's Confirm, action 19: H, the pad's
    /// own), edit (Enter, the pad's A); on an empty family name, the way back. An EMPTY name has no continue: the screen's key help shows
    /// only "Keyboard" then (seen 2026-12-06), so the line says only how to type it.</summary>
    private static string FieldLine(bool family, string g, string f, bool back)
    {
        bool pad = KeyBindings.PadInUse;
        string now = family ? f : g;
        string cont = KeyBindings.Keys(TeamConfirmAction) ?? "Confirm", edit = pad ? KeyBindings.Keys(KeyBindings.Confirm) ?? "Confirm" : ModWords.Get("key.enter", "Enter");
        string named = family ? ModWords.Fill("name.family", "Family name: {s1}", ("s1", now.Length > 0 ? now : ModWords.Get("name.empty", "empty")))
                              : ModWords.Fill("name.given", "Given name: {s1}", ("s1", now.Length > 0 ? now : ModWords.Get("name.empty", "empty")));
        string line = $"{(back ? ModWords.Get("name.back_to_given", "Back to the given name. ") : "")}{named}. "
                    + (now.Length > 0 ? ModWords.Fill("name.continue_edit", "{s1} to continue, {s2} to edit.", ("s1", cont), ("s2", edit)) : ModWords.Fill("name.type_it", "{s1} to type it.", ("s1", edit)));
        if (family && f.Length == 0) line += pad ? Input.PadWords.Say(ModWords.Get("name.b_back", " B goes back to the given name.")) : ModWords.Get("name.backspace_back", " Backspace goes back to the given name.");
        return line;
    }

    /// <summary>On OK: the same key again confirms, Back returns to the name (Haru, 2026-12-06).</summary>
    private static string AgainHint() => KeyBindings.PadInUse
        ? Input.PadWords.Say(ModWords.Get("name.again_pad", "Start again to confirm, or B to go back."))
        : ModWords.Fill("name.again_keys", "{s1} again to confirm, or {s2} to go back.", ("s1", KeyBindings.Keys(KeyBindings.Confirm) ?? "Confirm"), ("s2", KeyBindings.Keys(KeyBindings.Cancel) ?? "Cancel"));

    /// <summary>F2 on the name screen (Haru, 2026-12-06: "we need to add f2 in that menu"): its keys for the device in the hands.</summary>
    internal static string KeyLine()
    {
        bool pad = KeyBindings.PadInUse;
        string confirm = KeyBindings.Keys(KeyBindings.Confirm) ?? "Confirm", back = KeyBindings.Keys(KeyBindings.Cancel) ?? "Cancel";
        if (Team)
            return pad
                ? Input.PadWords.Say(ModWords.Fill("name.keys_group_pad", "Group name keys. {s1} takes the name. A opens the letters: up and down choose one, left the small letters, right the capitals, A enters it, B deletes, Start takes the name.",
                    ("s1", KeyBindings.Keys(TeamConfirmAction) ?? "Confirm")))
                : ModWords.Fill("name.keys_group", "Group name keys. {s1} takes the name. Enter opens the keyboard box: type the name, Backspace deletes, Enter takes it.",
                    ("s1", KeyBindings.Keys(TeamConfirmAction) ?? "Confirm"));
        return pad
            ? Input.PadWords.Say(ModWords.Get("name.keys_pad", "Name keys. A opens the letters: up and down choose one, left the small letters, right the capitals, A enters it, B deletes, Start finishes the name. Then Start again confirms it, B goes back. The given name first, then the family name; B on an empty family name goes back to the given name."))
            : ModWords.Fill("name.keys", "Name keys. Enter opens the keyboard box: type the name, Backspace deletes, Enter finishes it. Then {s1} again confirms it, {s2} goes back. The given name first, then the family name; Backspace on an empty family name goes back to the given name.",
                ("s1", confirm), ("s2", back));
    }

    /// <summary>How to type: the keyboard, or with a controller in the hands the picker's buttons (NamePicker).</summary>
    private static string TypeHint()
    {
        // the box opened after the game asked for Steam's keyboard and was refused (SteamKeyboard): logged, so a test shows the hook at work
        if (Environment.TickCount64 - Input.SteamKeyboard.RefusedAt < 3000) Log("[NameEntry] Steam's keyboard was asked for and refused: the game's own box");
        return KeyBindings.PadInUse ? NamePicker.Instructions() : ScreenWords.Get("name.typehint", "Use the keyboard to enter a name.");   // the box's own line (§153)
    }

    /// <summary>A typed letter, then the name so far ("a, Ha"; Haru, 2026-12-06: "does the mod read what you typed so far like H Ha Har Haru");
    /// a deleted one "Deleted a, H"; anything else the whole field.</summary>
    private static void Echo(string was, string now)
    {
        if (now.Length == was.Length + 1 && now.StartsWith(was)) Speech.SayAsync(now.Length == 1 ? Letter(now[0]) : $"{Letter(now[^1])}, {now}");
        else if (was.Length == now.Length + 1 && was.StartsWith(now)) Speech.SayAsync(ModWords.Fill("name.deleted", "Deleted {s1}, {s2}", ("s1", Letter(was[^1])), ("s2", now.Length > 0 ? now : ModWords.Get("name.empty", "empty"))));
        else Speech.SayAsync(now.Length > 0 ? now : ModWords.Get("name.empty_cap", "Empty"));
    }

    private static string Letter(char c) => c == ' ' ? ModWords.Get("name.space", "space") : NameLetters.Say(c);   // "e acute", "cap E acute" (every language, 2026-12-10)

    /// <summary>The field's text: fullwidth letters folded to ASCII, the U+3000 padding dropped \u2014 or, for the group's name
    /// (<paramref name="spaces"/>), U+3000 read as the space it is inside "The Phantoms". Null when unreadable.</summary>
    private string? Read(nint at, bool spaces = false)
    {
        fixed (byte* b = _buf)
        {
            if (!TryReadRaw(at, b, FieldBytes)) return null;
            var sb = new StringBuilder();
            for (int i = 0; i + 1 < FieldBytes; i += 2)
            {
                char c = (char)(b[i] | b[i + 1] << 8);
                if (c == '\0') break;
                if (c == '\u3000') { if (spaces) sb.Append(' '); continue; }
                sb.Append(c is >= '\uFF01' and <= '\uFF5E' ? (char)(c - 0xFEE0) : c);
            }
            return spaces ? sb.ToString().TrimEnd() : sb.ToString();
        }
    }
}
