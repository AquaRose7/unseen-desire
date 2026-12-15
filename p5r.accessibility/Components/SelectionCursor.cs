using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Choice-cursor reader — speaks the option under the cursor as you move between choices,
/// instead of reading the whole list at once (which is what the layout pass does) or only
/// the option you land on when confirming (which is all `SetText` mode 4 gives us).
///
/// Read-only POLLING by design. P4G's rule: prefer polling over hooking engine internals —
/// two interactable-scanner hooks crashed that game and were never retried. Nothing here
/// writes to the game, and every pointer hop is guarded.
///
/// Anchors, from `FUN_14166df70` (the selection-confirm path):
///   root    = *(u64*)(image + 0x293D008)        // message-system root object
///   slot    = *(i32*)(root + 0x21c)             // active message slot
///   context = *(u64*)(image + 0x2952E78 + slot*0x40)
///   context + 0x80 = selection state, context + 0x84 = the chosen index on confirm
///
/// The field that tracks the cursor WHILE MOVING is not yet identified, so this ships as a
/// diagnostic first: it watches a window of the context and logs which offset changes as
/// Haru moves between options. One session names the field; then this speaks.
/// </summary>
internal unsafe class SelectionCursor
{
    // ⚠ The first attempt walked a global (`DAT_14293d008` + 0x21c) to find the active slot
    // and logged NOTHING — Ghidra reports 2000+ xrefs to that symbol, i.e. it is the base of
    // a whole region, not a pointer variable, so the read was meaningless. The reliable
    // route is the one we already own: ShowMessage hands us the slot for every selection,
    // and DialogueReader publishes the resulting context here.
    internal static nint ActiveContext;

    // ✅ IDENTIFIED live (2026-08-07): ctx+0x82 and ctx+0x84 both follow the highlight in
    // lockstep — the Velvet Room prompt walked 0→1→2→0→1→2→1→0… exactly as Haru moved.
    // Use +0x82: it drops to -1 when the prompt closes, which doubles as the "no selection
    // active" signal (+0x84 keeps the chosen index for the confirm path to read).
    private const int CursorOffset = 0x82;

    private readonly Thread _thread;
    private nint _lastContext;
    private int _lastIndex = -1;
    private bool _sawHighlight;

    /// <summary>The options of the selection currently on screen, captured by
    /// <see cref="DialogueReader"/> from the layout pass (mode 3) in cursor order.</summary>
    internal static Choice[] Options = Array.Empty<Choice>();

    /// <summary>An option as laid out (no context known yet) and its page, decoded again with the prompt's own context when
    /// said: a MESSAGE VARIABLE in it (F2 44, RE_FINDINGS §47d) lives in that context — "Call Thieves Guild (3 left)." in a
    /// Shadow's hostage talk read "( left)" (Haru, 2026-10-28).</summary>
    internal readonly record struct Choice(string Text, nint Page);

    /// <summary>A choice is on screen with its highlight, from its first highlight until it closes — the phone chat holds Joker's
    /// reply bubble while it is (<see cref="PhoneChat"/>).</summary>
    internal static volatile bool ChoiceOpen;

    /// <summary>When the last choice was CONFIRMED (the text hook's mode 4, <see cref="DialogueReader"/>) — a chat's choice keeps
    /// its highlight after the confirm until the next message, so this, not <see cref="ChoiceOpen"/>, tells the pick is made.</summary>
    internal static long ConfirmedAt;

    /// <summary>The words of the option last CONFIRMED (the text hook's mode 4, beside <see cref="ConfirmedAt"/>): the hideout's
    /// "Let's go." starts the trip into the Metaverse (HideoutMenu).</summary>
    internal static volatile string ConfirmedText = "";

    internal SelectionCursor()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.SelectionCursor" };
        _thread.Start();
        Log("[Cursor] Selection-cursor watcher started.");
    }

    private void Poll()
    {
        while (true)
        {
            Thread.Sleep(30);
            try
            {
                // The game pauses when unfocused, and mod speech must never fire while
                // Haru is alt-tabbed away (RE_FINDINGS environment rule).
                if (!GameHasFocus()) continue;

                nint context = GetActiveContext();
                if (context == 0) { _lastContext = 0; _lastIndex = -1; ChoiceOpen = false; continue; }

                // A new prompt: forget the previous highlight so its first option is
                // announced rather than swallowed as "unchanged".
                if (context != _lastContext)
                {
                    _lastContext = context;
                    _lastIndex = -1;
                    _sawHighlight = false;
                }

                short index = -1;
                if (!TryReadRaw(context + CursorOffset, &index, 2)) continue;

                // -1 means "no highlight". That happens in TWO places, and they need
                // opposite handling:
                //   • briefly right after the prompt opens, before the game sets the initial
                //     highlight — disarming here killed choice reading entirely;
                //   • when the prompt closes on confirm — staying armed here made the mod
                //     blurt out the just-chosen option later, since the game reuses this
                //     memory.
                // Telling them apart only needs one bit: have we seen a real highlight yet
                // for this prompt?
                if (index < 0)
                {
                    if (_sawHighlight)
                    {
                        _sawHighlight = false;
                        ChoiceOpen = false;
                        _lastIndex = -1;
                        ActiveContext = 0;              // a new prompt re-arms via ShowMessage
                        Options = Array.Empty<Choice>();
                    }
                    continue;
                }
                _sawHighlight = true;
                ChoiceOpen = true;
                if (index == _lastIndex) continue;

                // The prompt's FIRST highlight queues behind the question, which is usually still
                // being read ("Loading this file. Is this okay?" was cut to "Load…" by "Yes" —
                // Haru, 2026-09-26); every later move is the player's and interrupts.
                bool first = _lastIndex < 0;
                _lastIndex = index;

                var options = Options;
                if (options.Length == 0) continue;   // list not captured yet

                // ⚠ The mask indexes the RAW page list, so Options must be the raw pages.
                // Proof from two prompts:
                //   MY_BED_SEL_01  pages [Sleep, Lay low until the deadline, Don't sleep yet]
                //                  — 'Lay low' is masked off when no deadline is running.
                //   DUNGEON_EXIT_SEL pages [*Special, Return to the real world, Don't leave yet]
                //                  — '*Special' is masked off.
                // Feeding it a pre-filtered list double-filtered the exit prompt: it dropped
                // 'Return to the real world' and left one unreachable option.
                // The game's own selection loop tests the low bit of the mask at ctx+0x78
                // and shifts right, skipping an option when its bit is set.
                uint mask = 0;
                TryReadRaw(context + 0x78, &mask, 4);

                var visible = new List<Choice>(options.Length);
                for (int i = 0; i < options.Length; i++)
                    if (((mask >> i) & 1) == 0) visible.Add(options[i]);

                // If the mask hides everything, it is not the field we think it is — fall
                // back to the unfiltered list rather than going silent.
                if (visible.Count == 0) visible.AddRange(options);

                if (index >= visible.Count) continue;

                var choice = visible[index];
                // decoded again only while its page still holds the text laid out: a page freed and reused by another message
                // would speak that message (review, 2026-10-28) — then the text of the layout stays
                string line = DialogueReader.ReadText(choice.Page) == choice.Text
                    && DialogueReader.ReadText(choice.Page, context) is { Length: > 0 } filled ? filled : choice.Text;
                if (line.Length == 0) continue;
                if (first) Speech.SayEventAsync(line);
                else Speech.SayAsync(line);
                if (line != choice.Text) Log($"[Cursor] option filled from its context: '{choice.Text}' -> '{line}'");
            }
            catch (Exception ex)
            {
                LogError($"[Cursor] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>The context of the selection currently on screen, published by
    /// <see cref="DialogueReader"/> when the game opens a choice prompt.</summary>
    private static nint GetActiveContext() => ActiveContext;
}
