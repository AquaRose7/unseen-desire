using System.Runtime.InteropServices;
using p5r.accessibility.Input;
using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// A NAME WITH A CONTROLLER, AND ITS OK (Haru, 2026-12-06: "let's make 2 columns one for small and one for capital letters, you move up and down /
/// left / right, A to enter and B to delete and start to confirm"; "when pressing start / enter the first time let it say first name: Haru, press
/// again to confirm or back to cancel, then another start will take you"). While the name screen's keyboard box is open (NameEntry:
/// <see cref="BoxOpen"/>) the pad belongs to this picker - PadKeys.Take hides it from the game: up / down go through the letters, left the small
/// column, right the capitals, A types the letter, B deletes, Start finishes. The letters go in the way a keyboard's do: posted to the game's window
/// as WM_CHAR, Backspace as WM_KEYDOWN / UP (measured in the real name screen, E101_001, 2026-12-06).
/// THE BOX HAS ITS OWN OK: the first finish (a typed carriage return - Start here, Enter on the keyboard) moves the cursor from the text to the lit
/// OK beside it ("Confirm Given Name"), the box still open - no flag in the work tells it (three snapshots, 2026-12-06), so the picker follows the
/// presses: finish lights it (<see cref="OkLit"/>), the game's Back (B, Escape, C) returns to the text, a second finish closes the box onto the
/// screen's OK, which this then confirms for the player (the pad's A or the keyboard's Enter, one moment) - two presses in all.
/// </summary>
internal sealed class NamePicker
{
    /// <summary>The keyboard box is open (NameEntry writes it every poll).</summary>
    internal static volatile bool BoxOpen;

    /// <summary>The box is closed and the screen's OK has the cursor (NameEntry).</summary>
    internal static volatile bool OkUp;

    /// <summary>The box's own OK is lit (the first finish): typing is off, Back returns to the text, finish closes the box.</summary>
    internal static volatile bool OkLit;

    /// <summary>What the field holds, for the lines: "Given name: Haru" (NameEntry writes it every poll); the group's: "Group name: The Phantoms".</summary>
    internal static volatile string FieldLine = "";

    /// <summary>The cursor is on the family name with the box closed and the name not empty: Back / Backspace does nothing there (the game goes
    /// back to the given name only from an empty one) - the picker says so (Haru, 2026-12-06: "if you press back / backspace and the family
    /// name has text we'll say delete the family name to go back").</summary>
    internal static volatile bool FamilyWithText;

    /// <summary>The field the box edits is empty (NameEntry): a finish then closes the box at once onto the name, no lit OK first (measured
    /// 2026-12-06: one typed carriage return on the empty given name closed the box, the OK cursor 0) - so no "again to confirm" is said,
    /// the field's own line follows.</summary>
    internal static volatile bool FieldEmpty;

    /// <summary>The name's own screen (not the group's): its screen OK is confirmed for the player after the second finish.</summary>
    internal static volatile bool Personal;

    private const ushort Up = 0x0001, Down = 0x0002, Left = 0x0004, Right = 0x0008, Start = 0x0010, A = 0x1000, B = 0x2000;
    private const uint WmKeyDown = 0x0100, WmKeyUp = 0x0101, WmChar = 0x0102, VkBack = 0x08;
    private const int VkReturn = 0x0D, VkEscape = 0x1B, VkC = 0x43, VkBackKey = 0x08, DikReturn = 0x1C;
    private static int _index, _column;   // the letter and the column (NameLetters: small, capitals, then a European language's accented ones)
    private static IReadOnlyList<NameLetters.Column>? _columns;   // the game's language's (Instructions sets them; the first press, if it came first)
    private static IReadOnlyList<NameLetters.Column> Columns => _columns ??= NameLetters.For(Native.GameLanguage.Code);
    private static long _confirmBy;       // the second finish: the screen's OK is confirmed if it comes before this (TickCount64)
    private static bool _confirmPad;

    [DllImport("user32.dll")] private static extern bool PostMessageW(nint hwnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("kernel32.dll")] private static extern nint GetConsoleWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint FindWindowW(string? className, string? title);

    /// <summary>The window a real key goes to: the foreground one, when it is the game's own and not its console; else 0 (review 27: the
    /// process's "main window" was looked up per press, and may be the console).</summary>
    private static nint GameWindow()
    {
        nint w = GetForegroundWindow();
        if (w == 0 || w == GetConsoleWindow()) return 0;
        GetWindowThreadProcessId(w, out uint pid);
        return pid == (uint)Environment.ProcessId ? w : 0;
    }

    internal NamePicker() => new Thread(Run) { IsBackground = true, Name = "P5RAccess.NamePicker" }.Start();

    private static HangulBuilder? _hangul;   // the Korean column's syllable (NameLetters: Korean)
    private static HangulBuilder Hangul => _hangul ??= new HangulBuilder(Native.GameText.Draws);
    private static bool OnHangul => Columns[_column].Hangul;
    private static string Letters => Columns[_column].Letters;
    private static char Current => Letters[_index];
    private static string Say(char c) => NameLetters.Say(c);
    /// <summary>What the cursor is on, as said: a letter, or the Korean builder's sound or syllable.</summary>
    private static string Shown => OnHangul ? Hangul.Said : Say(Current);

    /// <summary>What the box line says with a controller in the hands, then the letter the picker starts on (it starts on the first each time).
    /// The game's language decides the columns (NameLetters): two in English and Chinese, four in French, Italian, German, Spanish and
    /// Japanese, Korean's syllable builder first.</summary>
    // the letter state is reset by NameEntry's thread (Instructions) and moved by the picker's: one at a time (review, 2026-12-11: a reset
    // in the middle of a press could index past the new column - an exception, the picker deaf a second)
    private static readonly object Gate = new();

    internal static string Instructions()
    {
        lock (Gate) return InstructionsLocked();
    }

    private static string InstructionsLocked()
    {
        (_index, _column, _columns, _hangul) = (0, 0, NameLetters.For(Native.GameLanguage.Code), null);
        string columns = string.Join(", ", Columns.Select(c => c.Name));
        if (OnHangul)
            // the pad's names on the fixed words only: a column's or a letter's name ("A") is not a button
            return Input.PadWords.Say(ModWords.Get("picker.hangul", "Up and down choose; A picks the first sound, then the vowel, then the last sound, and types the syllable; B goes back a pick. Left and right the columns: {s1}. A enters a letter, B deletes, Start finishes."))
                .Replace("{s1}", columns) + $" {Shown}.";   // lang: id (a slot)
        if (Columns.Count <= 2) return Input.PadWords.Say(ModWords.Get("picker.two", "Up and down choose a letter, left the small letters, right the capitals. A enters it, B deletes, Start finishes.")) + $" {Shown}.";
        return Input.PadWords.Say(ModWords.Get("picker.columns", "Up and down choose a letter; left and right the columns: {s1}. A enters it, B deletes, Start finishes."))
            .Replace("{s1}", columns) + $" {Shown}.";   // lang: id (a slot)
    }

    /// <summary>Letters into the box as the game's language takes them: typed characters (WM_CHAR, as a keyboard's), or - Japanese, a Korean
    /// syllable - an input method's finished text (Input.ImeText; the Japanese box takes nothing else, RE §152).</summary>
    private static void Type(nint window, string text)
    {
        if (window == 0 || text.Length == 0) return;
        if (NameLetters.ThroughInputMethod(Native.GameLanguage.Code, text))
        {
            if (!ImeText.Type(window, text)) Speech.SayAsync(ModWords.Get("picker.not_typed", "Not typed."));   // the input method's way in is not there (review, 2026-12-11)
        }
        else foreach (char c in text) PostMessageW(window, WmChar, c, 1);
    }

    /// <summary>The F9 tester's <c>type TEXT</c> (Claude's live check of the typing, no pad needed): the text into the open box as the picker
    /// types it - a letter at a time, as presses come (a burst left the Chinese box's cursor behind: its Backspace then took the letter
    /// before the last) - the game's window found by its class (the test runs behind other windows). Off the key thread.</summary>
    internal static void TypeForTest(string text)
    {
        // only into an open name box: the posted letters go to the game's window whatever it shows (review, 2026-12-11)
        if (!BoxOpen) { Log("[NamePicker] type: no name box is open"); return; }
        nint window = FindWindowW("P5R", null);
        Task.Run(() =>
        {
            foreach (char c in text) { Type(window, c.ToString()); Thread.Sleep(300); }
        });
    }

    /// <summary>Left or right through the columns (stopping at the ends): the letter on the same row where the column has one; the column's
    /// name first where there are more than Haru's two.</summary>
    private static void Step(int by)
    {
        int to = Math.Clamp(_column + by, 0, Columns.Count - 1);
        bool moved = to != _column;
        _column = to;
        if (!OnHangul && _index >= Letters.Length) _index = 0;
        Speech.SayAsync(moved && Columns.Count > 2 ? $"{Columns[_column].Name}, {Shown}" : Shown);
    }

    /// <summary>The second finish was pressed and the screen's OK has just come up: it is confirmed now (true) - NameEntry then says nothing there.</summary>
    internal static bool TakeConfirm()
    {
        if (Environment.TickCount64 > Interlocked.Exchange(ref _confirmBy, 0)) return false;
        if (_confirmPad) InputBlock.TapPad(A);
        else InputBlock.TapKey(DikReturn);
        return true;
    }

    /// <summary>A finish that did not reach the screen's OK (a box opened again, the cursor rests on a name, the screen ended): no confirm
    /// may follow it - pressing OK for the player is the one thing here that must never come unasked (review 27).</summary>
    internal static void Disarm() => Interlocked.Exchange(ref _confirmBy, 0);

    /// <summary>The name screen ended or left typing: every state of the picker off, so no key stays the picker's.</summary>
    internal static void Reset()
    {
        BoxOpen = OkUp = OkLit = FamilyWithText = false;
        Disarm();
    }

    private static void Lit(bool pad)
    {
        OkLit = true;
        Speech.SayAsync(pad ? $"{FieldLine}. " + Input.PadWords.Say(ModWords.Get("picker.lit_pad", "Start again to confirm, or B to go back."))
                            : ModWords.Fill("picker.lit_keys", "{s1}. {s2} again to confirm, or {s3} to go back.", ("s1", FieldLine), ("s2", ModWords.Get("key.enter", "Enter")),
                                ("s3", KeyBindings.Keys(KeyBindings.Cancel) ?? "Cancel")));
    }

    private static void Unlit()
    {
        OkLit = false;
        Speech.SayAsync(ModWords.Fill("picker.back", "Back to the name. {s1}.", ("s1", FieldLine)));
    }

    private static void Finish(bool pad)
    {
        // the second finish: the box closes onto the screen's OK, confirmed then (the name's own screen; the group's takes the name itself)
        OkLit = false;
        if (!Personal) return;
        _confirmPad = pad;
        Interlocked.Exchange(ref _confirmBy, Environment.TickCount64 + 2000);
    }

    private void Run()
    {
        ushort was = 0;
        bool enterWas = false, escWas = false, cWas = false, backspaceWas = false, boxWas = false;
        long boxAt = 0;
        while (true)
        {
            Thread.Sleep(20);
            try
            {
                bool box = BoxOpen;
                if (box != boxWas) { OkLit = false; boxWas = box; boxAt = Environment.TickCount64; }   // a box opened or closed: its text has the cursor again
                ushort now = InputBlock.PadButtons;
                ushort pressed = (ushort)(now & ~was);
                was = now;
                // the keyboard's own keys, seen as the game sees them (Enter reaches the box as the window's typed carriage return)
                bool focus = GameHasFocus();
                bool enter = focus && (GetAsyncKeyState(VkReturn) & 0x8000) != 0, esc = focus && (GetAsyncKeyState(VkEscape) & 0x8000) != 0,
                     c = focus && (GetAsyncKeyState(KeyLayout.Vk(VkC)) & 0x8000) != 0;
                bool backspace = focus && (GetAsyncKeyState(VkBackKey) & 0x8000) != 0;
                bool enterPressed = enter && !enterWas, backPressed = esc && !escWas || c && !cWas && OkLit;
                if (focus && FamilyWithText && !box && (backspace && !backspaceWas || (pressed & B) != 0))
                    Speech.SayAsync(ModWords.Get("picker.delete_family", "Delete the family name to go back to the given name."));
                (enterWas, escWas, cWas, backspaceWas) = (enter, esc, c, backspace);
                // (the Enter that OPENED the box is not a finish: its edge can land just after the box flag)
                if (box && enterPressed && Environment.TickCount64 - boxAt > 300) { if (OkLit) Finish(pad: false); else if (!FieldEmpty) Lit(pad: false); }
                if (box && OkLit && backPressed) Unlit();
                // the pad is read by every window: a press while the player is elsewhere is not the game's (review 27)
                if (pressed == 0 || !focus) continue;
                if (OkUp && (pressed & Start) != 0) { InputBlock.TapPad(A); continue; }   // reached OK some other way: Start confirms
                // a press in the box's first moment is the one that OPENED it (A) or moved the game on (Start, its continue): never the picker's
                // (Start on the given name opened the family box and was taken as a finish - Haru, 2026-12-06)
                if (!box || Environment.TickCount64 - boxAt < 300) continue;
                nint window = GameWindow();
                if (OkLit)
                {
                    // the lit OK: Start closes the box (then the screen's OK is confirmed), B is the game's own Back (PadKeys lets it through)
                    if ((pressed & Start) != 0 && window != 0) { PostMessageW(window, WmChar, '\r', 1); Finish(pad: true); }
                    else if ((pressed & B) != 0) Unlit();
                    continue;
                }
                lock (Gate)
                {
                    if ((pressed & Up) != 0) { if (OnHangul) Hangul.Move(-1); else _index = (_index + Letters.Length - 1) % Letters.Length; Speech.SayAsync(Shown); }
                    if ((pressed & Down) != 0) { if (OnHangul) Hangul.Move(+1); else _index = (_index + 1) % Letters.Length; Speech.SayAsync(Shown); }
                    if ((pressed & Left) != 0) Step(-1);
                    if ((pressed & Right) != 0) Step(+1);
                    if (window == 0) continue;
                    if ((pressed & A) != 0)
                    {
                        if (!OnHangul) Type(window, Current.ToString());
                        else if (Hangul.Pick() is char syllable) Type(window, syllable.ToString());
                        else Speech.SayAsync(Hangul.Said);   // on to the vowel, the last sound
                    }
                    if ((pressed & B) != 0 && OnHangul && Hangul.Back()) Speech.SayAsync(Hangul.Said);   // back a pick, not a letter
                    else if ((pressed & B) != 0)
                    {
                        PostMessageW(window, WmKeyDown, (nint)VkBack, 1);
                        PostMessageW(window, WmKeyUp, (nint)VkBack, unchecked((nint)0xC0000001));
                    }
                    // the first finish: the box's OK lights - on an empty name the box closes at once instead (FieldEmpty)
                    if ((pressed & Start) != 0) { PostMessageW(window, WmChar, '\r', 1); if (!FieldEmpty) Lit(pad: true); }
                }
            }
            catch (Exception ex)
            {
                LogError($"[NamePicker] {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
