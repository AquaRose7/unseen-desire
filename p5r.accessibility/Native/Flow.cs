using System.Collections.Concurrent;
using p5rpc.lib.interfaces;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The ONE door to the game's flowscript builtins (p5rpc.lib's <see cref="IFlowCaller"/>):
/// position, facing, field ids, and later teleport / movement.
///
/// How p5rpc.lib runs a call (read from its source, `Components/FlowCaller.cs`): the caller's
/// thread enqueues the call and SLEEPS until the game's main loop has executed it — one queued
/// call per frame, no timeout. So:
///   - never call a builtin from a hook or the game thread's pump (deadlock);
///   - a call made while the game is unfocused blocks until focus returns (P5R freezes);
///   - its queue is a plain <c>Queue&lt;T&gt;</c>, NOT thread-safe — every call in this mod
///     therefore goes through THIS single worker thread, one job at a time.
///
/// Safety outside a field was checked in the decompilation (database\RE_FINDINGS.md §19):
/// the FLD_ getters null-check the field task and return -1 / 0, and a model handle that is
/// not in the resource table is ignored. Jobs still start with FLD_GET_MAJOR and stop on -1.
/// </summary>
internal static class Flow
{
    private static IFlowCaller? _caller;
    private static readonly BlockingCollection<Action<IFlowCaller>> _jobs = new(8);
    private static Thread? _worker;
    private static int _pending;     // posted and not finished — the idle test counts these, not the queue's Count (a job taken
                                     // but not yet marked busy read as idle: full review, 2026-10-26)

    internal static void Initialise(IFlowCaller caller)
    {
        _caller = caller;
        _worker = new Thread(Run) { IsBackground = true, Name = "P5RAccess.Flow" };
        _worker.Start();
    }

    /// <summary>
    /// Queue a job (a key press). Jobs run in order, one at a time. False when nothing can run
    /// it — the library is missing, or eight jobs are already waiting (each call costs a frame).
    /// </summary>
    internal static bool TryPost(Action<IFlowCaller> job) => _caller != null && Add(job);

    private static bool Add(Action<IFlowCaller> job)
    {
        Interlocked.Increment(ref _pending);
        if (_jobs.TryAdd(job)) return true;
        Interlocked.Decrement(ref _pending);
        return false;
    }

    /// <summary>Queue a BACKGROUND job (guidance polling) only when nothing else is running or
    /// waiting, so it can never make a key press wait.</summary>
    internal static bool TryPostIfIdle(Action<IFlowCaller> job)
    {
        if (_caller == null || Volatile.Read(ref _pending) != 0) return false;
        _quiet.AddOrUpdate(job, Quiet);           // a background job never speaks, not even "not ready" (full review)
        return Add(job);
    }

    /// <summary>Nothing running or waiting: a job posted earlier that never started was DROPPED (the scripts were not ready) —
    /// its poster's "busy" flag must be let go (F8 / F9 stayed "Busy." for the session: review, 2026-10-21).</summary>
    internal static bool IsIdle => Volatile.Read(ref _pending) == 0;

    /// <summary>Queue a BACKGROUND job that stays SILENT when the game's scripts are not ready: it is dropped without "Game
    /// scripts are not ready yet." (that line answers a key press) and its caller tries again (ModTutorial).</summary>
    internal static bool TryPostQuiet(Action<IFlowCaller> job)
    {
        if (_caller == null) return false;
        _quiet.AddOrUpdate(job, Quiet);
        return Add(job);
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Action<IFlowCaller>, object> _quiet = new();
    private static readonly object Quiet = new();

    /// <summary>
    /// Breathing room after each builtin: the library marks a call finished a moment BEFORE it
    /// dequeues it, and our next enqueue must not race that dequeue.
    /// </summary>
    internal static void Settle() => Thread.Sleep(3);

    private static void Run()
    {
        foreach (var job in _jobs.GetConsumingEnumerable())
        {
            try
            {
                if (_caller!.Ready()) job(_caller);
                else if (!_quiet.TryGetValue(job, out _)) Speech.SayAsync(Components.ModWords.Get("flow.not_ready", "Game scripts are not ready yet."));
            }
            catch (Exception ex)
            {
                // where, too: the clinic's OverflowException (2026-10-28) named no place, so its code could not be found from the log
                string where = string.Join(" | ", (ex.StackTrace ?? "").Split('\n').Take(3).Select(l => l.Trim()));
                LogError($"[Flow] job failed: {ex.GetType().Name}: {ex.Message} — {where}");
            }
            finally
            {
                // the next job's first call must not race the library's dequeue of this one's last (full review)
                Settle();
                Interlocked.Decrement(ref _pending);
            }
        }
    }
}
