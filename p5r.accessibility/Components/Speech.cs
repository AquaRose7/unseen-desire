using p5r.accessibility.Components.Voice;

namespace p5r.accessibility;

/// <summary>
/// Central speech output + history, carried over from P4G Access. Every mod announcement
/// goes through <see cref="Say"/> (never raw <c>Tolk.Output</c>) so the last N lines are
/// kept in a ring buffer the player can repeat / scroll back through. <see cref="Record"/>
/// stores a line WITHOUT speaking it — used by a dialogue reader when auto-read is off,
/// so the text is still available to repeat while the game's voice plays.
/// </summary>
internal static class Speech
{
    private const int Max = 100;   // the last 100 lines (voice mode records every dialogue line here: 20 was too few)
    private static readonly List<string> _hist = new();
    private static int _navIdx = -1;            // current browse position; -1/Count = "at newest"
    private static readonly object _lock = new();

    // Anti-spam guard, P4G lesson: apply ONLY in battle (two readers ping-ponging the
    // same line), never globally — muting deliberate list re-reads feels broken.
    // P5R has no battle detection yet; components set this when that exists.
    internal static Func<bool> InBattle = () => false;
    private const long SpamWindowMs = 300;
    private static readonly Dictionary<string, long> _recentSaid = new();

    // The game's text separates words with the Japanese IDEOGRAPHIC SPACE (U+3000),
    // not an ASCII space — some screen readers stumble on it (words run together /
    // odd pauses). Swap it for a normal space so EVERY announcement reads cleanly.
    // Applied centrally (all readers route through Say/Record) so nothing is missed.
    // A name the game abbreviates with a period ("Izanagi-no-Okami Pic.") followed by the line's own ". " read "Pic.. World":
    // a lone doubled period becomes one (an ellipsis "..." is left alone).
    private static readonly System.Text.RegularExpressions.Regex DoubledPeriod = new(@"(?<!\.)\.\.(?!\.)", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static string Normalize(string s)
    {
        if (s.IndexOf('　') >= 0) s = s.Replace('　', ' ');
        return s.Contains("..") ? DoubledPeriod.Replace(s, ".") : s;
    }

    // ── Off-thread speech ────────────────────────────────────────────────────────
    // The output (Prism, Voice\PrismOutput; Tolk until 2026-10-29) is IPC to the screen reader and can block for tens of ms.
    // Calling it from a game-thread hook stalls the game: with the dialogue hook this
    // measurably SUPPRESSED the game's voice acting (Haru, 2026-08-07 — "if there is
    // voiced dialog now the mod prevents it from voicing"). Hooks must therefore enqueue
    // and return immediately; this worker does the talking.
    private enum Out { Say, Replay, Braille }
    private static readonly System.Collections.Concurrent.BlockingCollection<(string text, bool interrupt, Out how, long at)> _queue = new();
    private static long _lastOutputAt;   // when the last line went to the screen reader (TickCount64)
    private static long _floor;          // SilenceBefore: a line queued before this is not spoken (only recorded)
    private static Thread? _worker;

    private static void EnsureWorker()
    {
        if (_worker != null) return;
        lock (_lock)
        {
            if (_worker != null) return;
            _worker = new Thread(() =>
            {
                foreach (var (text, interrupt, how, at) in _queue.GetConsumingEnumerable())
                {
                    try
                    {
                        if (how == Out.Say) Say(text, interrupt, at);
                        else if (how == Out.Braille) PrismOutput.Braille(text);   // the display only (Output gives speech AND braille)
                        else
                        {
                            // a history replay: not recorded again - but it IS what was said last: a pad press that came before it (RT + d-pad
                            // with "Controller buttons stop speech" on) must not stop it as old speech (Haru, 2026-12-06: "the speech history
                            // isn't working in battle, when I press it most of the time it doesn't read")
                            Volatile.Write(ref _lastOutputAt, Environment.TickCount64);
                            PrismOutput.Output(text, interrupt);
                            Utils.LogDebug($"[Say] {text}");
                        }
                    }
                    catch { /* never let the speech thread die */ }
                }
            })
            { IsBackground = true, Name = "P5RAccess.Speech" };
            _worker.Start();
        }
    }

    /// <summary>
    /// Queue a line to be spoken WITHOUT blocking the caller. Use this from any hook or
    /// per-frame path; <see cref="Say"/> is for cold paths where blocking is harmless.
    /// </summary>
    internal static void SayAsync(string text, bool interrupt = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        EnsureWorker();
        _queue.Add((text, interrupt, Out.Say, Environment.TickCount64));
    }

    /// <summary>Speak a line from the history again, through the worker (never Tolk from the key thread), not re-recorded.</summary>
    private static void Replay(string text)
    {
        EnsureWorker();
        _queue.Add((text, true, Out.Replay, Environment.TickCount64));
    }

    /// <summary>A line VOICE MODE keeps silent (the game voices it): recorded to the history, and shown on a BRAILLE display
    /// all the same (Haru, 2026-10-28: "if a user use Braille device to read the mod text make it work" — every spoken line
    /// already reaches one through Tolk.Output; these never did). Nothing is spoken.</summary>
    internal static void RecordForBraille(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Record(text);
        EnsureWorker();
        _queue.Add((Normalize(text), false, Out.Braille, Environment.TickCount64));
    }

    /// <summary>
    /// Something that happens BECAUSE THE PLAYER MOVED — a check prompt, a street label, an area
    /// name, the camera turning — NEVER interrupts: it queues behind whatever is being said, in
    /// order, and nothing is lost. This is the Pathfinder mod's rule (wotr-access `Tts.Speak`:
    /// "speech NEVER interrupts by default"), adopted at Haru's request 2026-09-23. Only a
    /// deliberate key press and the game's own text may cut speech off. (A short-lived variant
    /// let an event cut the previous event; with polling at 60 ms the labels are early enough
    /// without it.)
    /// </summary>
    internal static void SayEventAsync(string text) => SayAsync(text, interrupt: false);

    private static long _protectedUntil;

    /// <summary>The longest the battle feed's hold reaches ahead: one skill description (12 s) and a line after it.</summary>
    private const long MaxHoldMs = 20000L;

    /// <summary>
    /// A battle FEED line ("Agi. Mocking Snowman took 70 damage. Weak."). It CUTS what the menus were saying (Haru,
    /// 2026-09-27: "the damage with the skill name should cut that") but queues behind another feed line still in its
    /// grace time — 400 ms + 55 ms per character, 1.2–3.5 s (P4G's timing). The turn line asks <see cref="FeedProtected"/>
    /// and queues then, so "X's turn" never cuts a result. Nothing else is held back: cursor moves always interrupt
    /// (a grace window that downgraded every line made the skill list read "without interruption").
    /// </summary>
    internal static void SayFeedAsync(string text, long maxGraceMs = 3500L)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        bool protectedNow = FeedProtected;
        // A long description (the All-Out's, AllOutLooks) passes a longer cap, so the results line queues behind it.
        long grace = Math.Clamp(400L + text.Length * 55L, 1200L, Math.Max(1200L, maxGraceMs));
        // A QUEUED line starts when the one before it ends, so the hold runs on from there; it never shortens: a short line queued
        // behind a skill's description ("SP costs reduced via Mastery of Magic!") cut the hold to its own 2.6 s, and the damage
        // line then cut the description (Myriad Truths, Haru, 2026-12-01: "when a skill kills the enemy the description stop").
        // At most MaxHoldMs ahead: the grace is an estimate (a fast voice ends sooner, a key press flushes the queue), and an unbounded
        // chain kept the turn and results lines queued long after the speech ended (review, 2026-12-01). One exchange: the battle feed
        // and the Hold Up thread both call this, and a lost extension would shorten the hold again.
        long now = Environment.TickCount64;
        while (true)
        {
            long until = Volatile.Read(ref _protectedUntil);
            long next = Math.Min(Math.Max(until, now) + grace, now + MaxHoldMs);
            if (Interlocked.CompareExchange(ref _protectedUntil, next, until) == until) break;
        }
        SayAsync(text, interrupt: !protectedNow);
    }

    /// <summary>When anything was last spoken (TickCount64): the tutorial prompts repeat only after 3 s of quiet.</summary>
    internal static long LastOutputAt => Volatile.Read(ref _lastOutputAt);

    /// <summary>True while the last feed line is inside its grace time.</summary>
    internal static bool FeedProtected => Environment.TickCount64 < Volatile.Read(ref _protectedUntil);

    private static long _descriptionUntil;

    /// <summary>
    /// A CUTSCENE DESCRIPTION timed by its scene: queued like an event, and the game's NEXT line waits behind it instead of
    /// cutting it off (Haru, 2026-10-20: "make it read then the dialog") — for its grace time (the feed's measure, 1.2–6 s),
    /// once: the line after that cuts as before.
    /// </summary>
    internal static void SayDescriptionAsync(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        Volatile.Write(ref _descriptionUntil, Environment.TickCount64 + Math.Clamp(400L + text.Length * 55L, 1200L, 6000L));
        SayAsync(text, interrupt: false);
    }

    /// <summary>True ONCE while a description is still inside its grace time: the game line asking queues behind it.</summary>
    internal static bool TakeDescriptionHold() => Environment.TickCount64 < Interlocked.Exchange(ref _descriptionUntil, 0);

    /// <summary>Speak a line AND record it to history. Drop-in for raw <c>Tolk.Output</c>.</summary>
    internal static void Say(string text, bool interrupt = true) => Say(text, interrupt, long.MaxValue);

    /// <param name="queuedAt">When it was queued: a line from before the last <see cref="SilenceBefore"/> is recorded in the history, not spoken.</param>
    private static void Say(string text, bool interrupt, long queuedAt)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = Normalize(text);
        // a pad press stopped what came before it: recorded, never spoken - and not counted by the spam guard, or the same line again inside its
        // window was muted too though the first was never heard (review, 2026-11-28)
        if (queuedAt < Volatile.Read(ref _floor)) { Record(text); return; }
        if (InBattle())   // spam guard is battle-only (see note above)
        {
            lock (_lock)
            {
                long now = Environment.TickCount64;
                if (_recentSaid.TryGetValue(text, out long t) && now - t < SpamWindowMs)
                {
                    _recentSaid[text] = now;   // keep refreshing so sustained spam stays muted
                    return;
                }
                _recentSaid[text] = now;
                if (_recentSaid.Count > 48)    // opportunistic prune of stale entries
                {
                    var stale = new List<string>();
                    foreach (var kv in _recentSaid) if (now - kv.Value > SpamWindowMs * 4) stale.Add(kv.Key);
                    foreach (var k in stale) _recentSaid.Remove(k);
                }
            }
        }
        Record(text);
        // SPEAK FIRST, log after. The logger writes to Reloaded's console synchronously and a write
        // took up to ~180 ms now and then: logged first, every line in the mod waited for it —
        // Haru felt it as lag in the town shops (measured with database\frida\cursor_latency.py:
        // the shop's own work took < 1 ms, the wait was all in front of Tolk).
        // a pad press stopped what came before it - also a line already taken from the queue when it came (review, 2026-11-28)
        if (queuedAt < Volatile.Read(ref _floor)) return;
        Volatile.Write(ref _lastOutputAt, Environment.TickCount64);
        PrismOutput.Output(text, interrupt);
        // Every spoken line in the log: this is how Claude hears the mod when it drives the game
        // itself (database\tools\PadDriver) with Haru away. One line per utterance, debug-gated.
        Utils.LogDebug($"[Say{(interrupt ? "" : "+")}] {text}");
    }

    /// <summary>Record a line to history WITHOUT speaking it (e.g. dialogue while auto-read is off).</summary>
    internal static void Record(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        text = Normalize(text);   // history/repeat should read the same clean text as Say
        lock (_lock)
        {
            if (_hist.Count > 0 && _hist[^1] == text) { _navIdx = _hist.Count; return; }  // skip consecutive dupes
            _hist.Add(text);
            if (_hist.Count > Max) _hist.RemoveAt(0);
            _navIdx = _hist.Count;   // a new line resets browsing to the newest
        }
    }

    /// <summary>Stop the screen reader mid-line, and drop what waits behind it — the pad's RT + X (Haru, 2026-10-26: "stop the
    /// screen reader from talking, so if they stuck in a long panel of text it stop it"; on the keyboard the screen reader's own
    /// Ctrl does it). From a poll thread, never a hook.</summary>
    internal static void Silence()
    {
        while (_queue.TryTake(out _)) { }
        PrismOutput.Stop();
    }

    /// <summary>A CONTROLLER BUTTON pressed at <paramref name="pressedAt"/> (PadSilence; the mod menu's "Controller buttons stop speech"): what was said
    /// BEFORE it stops - the line playing and those still waiting from before - and what came after stays: the line a menu says for that very press.
    /// From a poll thread, never a hook.</summary>
    internal static void SilenceBefore(long pressedAt)
    {
        // a FLOOR, not a drain: the worker skips what was queued before it (still into the history) as it reaches it - the queue is never taken
        // apart and refilled under the worker, which could reorder lines (review, 2026-11-28)
        long was;
        do { was = Volatile.Read(ref _floor); if (pressedAt <= was) break; } while (Interlocked.CompareExchange(ref _floor, pressedAt, was) != was);
        if (Volatile.Read(ref _lastOutputAt) < pressedAt) PrismOutput.Stop();
    }

    /// <summary>Re-speak the most recent line.</summary>
    internal static void RepeatLast()
    {
        lock (_lock)
        {
            if (_hist.Count == 0) { Replay(Components.ModWords.Get("speech.no_history", "No history.")); return; }
            _navIdx = _hist.Count - 1;   // on the newest: the next Shift + [ goes straight to the one before
            Replay(_hist[^1]);
        }
    }

    /// <summary>Browse history. dir = -1 older, +1 newer. Speaks the landed-on line.</summary>
    internal static void Step(int dir)
    {
        lock (_lock)
        {
            if (_hist.Count == 0) { Replay(Components.ModWords.Get("speech.no_history", "No history.")); return; }
            if (_navIdx < 0 || _navIdx > _hist.Count - 1) _navIdx = _hist.Count;  // start from newest
            int next = _navIdx + dir;
            if (next < 0) { _navIdx = 0; Replay(Components.ModWords.Fill("speech.history_start", "Start of history. {s1}", ("s1", _hist[0]))); return; }
            if (next > _hist.Count - 1) { _navIdx = _hist.Count - 1; Replay(Components.ModWords.Fill("speech.history_newest", "Newest. {s1}", ("s1", _hist[^1]))); return; }
            _navIdx = next;
            Replay(_hist[_navIdx]);
        }
    }
}
