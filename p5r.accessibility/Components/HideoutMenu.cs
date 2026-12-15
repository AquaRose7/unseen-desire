using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The HIDEOUT menu (the team's meeting spot — Shujin's rooftop in April: Send Calling Card / Hold
/// Meeting / Infiltrate Palace / EXIT) and, in the same task, a Palace SAFE ROOM's menu. Task
/// <c>safety room</c> (created by FUN_1412BA870 for FLD_SFTYROOM_MENU; update FUN_1412B0D60, draw
/// FUN_1412B46F0), confirmed on the rooftop 2026-09-27, slot 5 (RE_FINDINGS §50d):
///
///   work + 0x00  int   state   9 = taking input (a choice runs its script in 0xA.. and comes back)
///   work + 0x0C  int   MODE    1 = a Palace safe room, otherwise the hideout
///   work + 0x10  uint  MASK    bit i set = row id i is shown (FLD_SFTYROOM_MENU_SETMASK; rooftop
///                              4/24: 0xFFFFFFC7 → rows 0 1 2 6)
///   work + 0x14  int   CURSOR  an index into the row ids below (it skips hidden rows)
///   work + 0x18 + i*4  int     row ids 0..6 (the confirm switches on them) · + 0x34 int rows
///
/// The labels are ARTWORK (field/safety_room/p5_azito_saferoom.spd, rendered and read); which label
/// belongs to which id comes from the help lines the scripts keep in the same order
/// (FLD_HELP.BF / DNG_HELP.BF): hideout 0 calling card … 6 leave; safe room 1 discuss, 2 break,
/// 3 other safe room, 5 save, 6 leave. The safe room is NOT seen live yet.
/// The hideout's ROW IDS, as seen live on May 9 (screenshot 2324: Hold Meeting, Infiltrate Palace, View Requests, Explore
/// Mementos, EXIT; work ids 0..6, mask 0xFFFFFFF6): 0 Send Calling Card, 1 Hold Meeting, 2 Infiltrate Palace, 3 never shown,
/// 4 View Requests, 5 Explore Mementos, 6 Exit. The script's AZITO_MENU_SET (FIELD/SAFETY_ROOM/SAFETY_FLD.BF; a set bit of
/// FLD_SFTYROOM_MENU_SETMASK = hidden, the work keeps its inverse) hides 0 without a calling-card target, 2 on Dec 24, 3 always,
/// 4 and 5 until Mementos opens (bit 6233). (The morning of 2026-10-25 took the ids from the order of the script's procedures —
/// … target, exec_mementos, save, exit — and said "Explore Mementos" on View Requests and "Save" on Explore Mementos: Haru
/// caught it. Id 3 is most likely the old Save, Royal's H key now.) The screen also draws its keys at the bottom: "Tab Menu",
/// "Space Confirm", "Alt Network", "H Save" (actions 2, 37, 19) — said after the first row.
/// </summary>
internal unsafe class HideoutMenu
{
    private const string TaskName = "safety room";
    private const int MenuFunction = 0x12B0D60;
    private const int StateInput = 9, ModeSafeRoom = 1;

    private static readonly string?[] HideoutRows =
        { "Send Calling Card", "Hold Meeting", "Infiltrate Palace", null, "View Requests", "Explore Mementos", "Exit" };
    private static readonly string?[] SafeRoomRows =
        { null, "Discuss", "Break Time", "Go to Other Safe Room", null, "Save", "Exit" };

    /// <summary>THE TRIP INTO THE METAVERSE from the hideout (the looks recheck, night 2026-12-06: ~6 s that said nothing - burst
    /// `mementos_go`; the Palace's `palace_go`): armed when the menu goes from Infiltrate Palace or Explore Mementos, said when
    /// "Let's go." is confirmed, or as the hideout's task goes after "Enter the Palace"; the arrival's own place line follows.</summary>
    private const string TripLook = "Black blots edged in red spread over the view and swallow it.";
    private const int RowInfiltrate = 2, RowMementos = 5;

    private const string Look =
        "The team is gathered around you; the choices are hand-cut labels stacked down the left, with a big EXIT sign under " +
        "them, and the Phan-Site poll's card sits at the bottom right.";

    private readonly Thread _thread;

    /// <summary>The HIDEOUT's menu waiting for input - this reader's own test (its task by name AND function, the input state), not the safe
    /// room's mode, whose menu draws no bar of its own: KeyHelp's screen (the review, 2026-11-26: a name-only test said the hideout's bar).</summary>
    internal static bool HideoutUp()
    {
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, MenuFunction));
        int state = 0, mode = 0;
        return work != 0 && TryReadRaw(work, &state, 4) && state == StateInput && TryReadRaw(work + 0x0C, &mode, 4) && mode != ModeSafeRoom;
    }

    internal HideoutMenu()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.HideoutMenu" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* w = stackalloc byte[0x38];
        nint spokenWork = 0;
        int spokenCursor = -1, spokenId = -1;
        bool inMenu = false;
        long tripArmedAt = 0, tripConfirm = 0;   // the menu went from a Metaverse row: the next choice within 90 s decides
        long palaceAt = 0;                       // "Enter the Palace" confirmed: the look as the hideout's task goes

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                // the trip: the ONE choice confirmed after the menu went from Infiltrate Palace / Explore Mementos decides. Mementos'
                // "Let's go." starts it at once; the Palace's "Enter the Palace" has a line after it, and the blots start as the
                // hideout's task goes (both seen live, review 30): its look waits for that
                if (tripArmedAt != 0)
                {
                    long confirmed = Volatile.Read(ref SelectionCursor.ConfirmedAt);
                    if (Environment.TickCount64 - tripArmedAt > 90_000) tripArmedAt = 0;
                    else if (confirmed != tripConfirm)
                    {
                        tripArmedAt = 0;
                        string chosen = SelectionCursor.ConfirmedText;
                        if (chosen.StartsWith("Let's go", StringComparison.Ordinal)) { if (Looks.Take("metaverse.trip")) Speech.SayAsync(Describe.DescWords.Say(TripLook)); }   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
                        else if (chosen.StartsWith("Enter the Palace", StringComparison.Ordinal)) palaceAt = Environment.TickCount64;   // lang: English (the game's English words; other languages: the refinement is skipped - ledger)
                    }
                }

                nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode(TaskName, MenuFunction));
                if (work == 0 || !TryReadRaw(work, w, 0x38))
                {
                    if (palaceAt != 0 && Environment.TickCount64 - palaceAt < 60_000 && Looks.Take("metaverse.trip")) Speech.SayAsync(Describe.DescWords.Say(TripLook));
                    palaceAt = 0; tripArmedAt = 0;   // the hideout is gone: nothing later is its trip
                    spokenWork = 0; inMenu = false; spokenId = -1;
                    continue;
                }
                if (*(int*)w != StateInput)
                {
                    // the menu left its input on a Metaverse row (the task stays up through Morgana's question - seen live): armed
                    if (inMenu && spokenId is RowInfiltrate or RowMementos)
                        (tripArmedAt, tripConfirm) = (Environment.TickCount64, Volatile.Read(ref SelectionCursor.ConfirmedAt));
                    inMenu = false;
                    continue;
                }

                int cursor = *(int*)(w + 0x14), rows = *(int*)(w + 0x34);
                if (rows is <= 0 or > 7 || (uint)cursor >= (uint)rows) continue;
                bool opening = work != spokenWork, returning = !inMenu;
                if (returning) { tripArmedAt = 0; palaceAt = 0; }   // back at the menu's input: that choice did not start a trip
                if (!opening && !returning && cursor == spokenCursor) continue;

                bool safeRoom = *(int*)(w + 0x0C) == ModeSafeRoom;
                uint mask = *(uint*)(w + 0x10);
                int* ids = (int*)(w + 0x18);
                var labels = safeRoom ? SafeRoomRows : HideoutRows;

                int shown = 0, position = 0;
                for (int i = 0; i < rows; i++)
                {
                    if ((mask >> ids[i] & 1) == 0) continue;
                    shown++;
                    if (i == cursor) position = shown;
                }
                int id = ids[cursor];
                // the label in the game's language, off its own art (P5_AZITO_SAFEROOM.SPD; ScreenWords "hideout.N" / "saferoom.N", RE §153)
                string label = (uint)id < (uint)labels.Length && labels[id] is { } l ? ScreenWords.Get($"{(safeRoom ? "saferoom" : "hideout")}.{id}", l) : $"option {id}";
                if (label.StartsWith("option")) Log($"[Hideout] unlabelled row id {id} (mode {*(int*)(w + 0x0C)})");   // lang: mod text

                string line = position > 0 ? $"{label}, {ModWords.Of(position, shown)}." : $"{label}.";
                if (opening)
                {
                    string intro = safeRoom ? ModWords.Get("hideout.safe_room", "Safe Room.") : ModWords.Get("hideout.title", "Hideout.");
                    line = safeRoom ? intro + " " + line : KeyHelp.WithKeys(Looks.After(intro + " " + line, "hideout", Look), "hideout");
                }

                spokenWork = work;
                spokenCursor = cursor;
                spokenId = *(int*)(w + 0x0C) == ModeSafeRoom ? -1 : id;   // a safe room's 2 / 5 are Break Time / Save
                inMenu = true;
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Hideout] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }
}
