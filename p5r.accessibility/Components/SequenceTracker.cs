using p5rpc.lib.interfaces;
using static p5rpc.lib.interfaces.Sequence;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// Screen-state tracker built on p5rpc.lib's Sequencer — the P5R equivalent of P4G's
/// hard-won "what screen am I on" primitive, for free. Announces meaningful state
/// transitions (Field / Battle / Event / Calendar / …) and logs every change + every
/// EventStarted (major/minor cutscene id) for RE reference.
///
/// ⚠ ECOSYSTEM.md warns the author says BATTLE is over-reported — we log everything
/// so Haru's play sessions tell us how trustworthy each state is before anything
/// load-bearing (like the battle-only speech spam guard) is gated on it.
/// </summary>
internal class SequenceTracker
{
    private readonly ISequencer _sequencer;

    /// <summary>Latest state, readable by any component. ⚠ Treat BATTLE as untrustworthy.</summary>
    internal static SequenceType Current { get; private set; } = SequenceType.NONE;

    private string? _lastSpoken;

    internal SequenceTracker(IP5RLib lib)
    {
        _sequencer = lib.Sequencer;
        _sequencer.SequenceChanged += OnSequenceChanged;
        _sequencer.EventStarted += OnEventStarted;
        // Speech.InBattle deliberately NOT wired to this — see the BATTLE note below.
        Log("[Sequence] Tracker attached (SequenceChanged + EventStarted).");
    }

    private void OnSequenceChanged(SequenceInfo info)
    {
        Current = info.CurrentSequence;

        // ⚠ BATTLE IS UNRELIABLE — MEASURED, not just the upstream warning (2026-08-06).
        // Haru's first session reported "Battle" all over non-battle play, and the log
        // agrees: TITLE_RAPID -> BATTLE at the title screen, then CALENDAR_RESET -> BATTLE.
        // So BATTLE is logged but NEVER spoken, and nothing is gated on it until we have
        // a real battle detector of our own. CALENDAR/CALENDAR_RESET are equally noisy at
        // boot (they fire before the title screen), so they stay silent too.
        var line = info.CurrentSequence switch
        {
            SequenceType.FIELD => "Field",
            SequenceType.EVENT => "Cutscene",
            SequenceType.MOVIE => "Movie",
            SequenceType.DUNGEON_RESULT => "Dungeon results",
            _ => null   // BATTLE, CALENDAR*, TITLE*, LOAD, INIT_READ, viewers, NONE
        };
        // Repeat suppression: the sequencer bounces between states (…-> NONE ->
        // CALENDAR_RESET -> BATTLE) and re-announcing the same thing is noise.
        if (line != null && line != _lastSpoken)
        {
            _lastSpoken = line;
            // queued, non-interrupting: this runs on p5rpc.lib's event, which may be the game's own thread — never Tolk
            // there (full review, 2026-10-26: it was Speech.Say, synchronous)
            Speech.SayEventAsync(line);
        }
        Log($"[Sequence] {info.LastSequence} -> {info.CurrentSequence}" +
            (info.EventInfo != null ? $" (event {info.EventInfo.Major}_{info.EventInfo.Minor})" : ""));
    }

    private void OnEventStarted(EventInfo info)
    {
        // Cutscene identity — E<Major>_<Minor> maps straight onto the extracted
        // EN\EVENT_DATA\MESSAGE\E###\E###_###.BMD naming; published as LastEvent.
        var was = LastEvent;
        LastEvent = new EventId(info.Major, info.Minor, was.Serial + 1);
        if (info.Major == 100 && info.Minor == 2) JokerNamed = true;
        Log($"[Sequence] EventStarted: major={info.Major} minor={info.Minor}");
    }

    internal readonly record struct EventId(int Major, int Minor, int Serial);

    /// <summary>The prologue has called him JOKER (Haru, 2026-11-25: "in the prologue it says masked boy before, in the cutscene a girl names him Joker"):
    /// E100_002, the casino's guards ("Take 'em down, Joker!"), the prologue's first scene that names him. This session: the prologue has no save.</summary>
    internal static volatile bool JokerNamed;

    /// <summary>The last in-engine event the game started (its E###_### id) and a serial bumped on every start — for the
    /// cutscene descriptions (CutsceneDescriptions): the serial tells a replay of the same event apart. Kept in a box, swapped
    /// whole, so a reader on another thread never sees half of one event and half of the next.</summary>
    internal static EventId LastEvent
    {
        get => _lastEvent?.Value ?? new EventId(0, 0, 0);
        private set => _lastEvent = new EventIdBox(value);
    }
    private static volatile EventIdBox? _lastEvent;
    private sealed record EventIdBox(EventId Value);
}
