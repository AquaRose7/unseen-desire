using static p5r.accessibility.Utils;

namespace p5r.accessibility.Native;

/// <summary>
/// The game's NAMED-TASK REGISTRY — every screen and overlay runs as a task registered under
/// a readable name, and its state lives in a "work" struct hanging off the node. This is the
/// way into screens that draw their text as ARTWORK (most of P5R's menus), where there is no
/// text call to hook the way there is for dialogue.
///
/// Lifted from the game's own <c>FindTaskByName</c> @ image+0x193D50 (RE_FINDINGS.md §5):
///
///   node = *(u64*)(image + 0x2530FB0);  while (node) { ...; node = *(u64*)(node + 0x80); }
///   node = *(u64*)(image + 0x2530FA0);  while (node) { ...; node = *(u64*)(node + 0x70); }
///
/// ⚠ TWO lists with DIFFERENT next-pointer offsets — walking only one silently misses half
/// the registry. ⚠ The name is a POINTER at node+0x18 (the game's compare dereferences it);
/// node+0x10 is an integer, and P4G's layout does not transfer.
/// </summary>
internal static unsafe class TaskRegistry
{
    private static readonly (int head, int next)[] Lists =
    {
        (0x2530FB0, 0x80),
        (0x2530FA0, 0x70),
    };

    private const int OffName = 0x18;
    /// <summary>Work struct — same offset P4G used. The task's own state lives here;
    /// <c>work + 0x02</c> is the state/phase every handler switches on.</summary>
    internal const int OffWork = 0x48;
    private const int MaxNodes = 400;

    // THE COST (full review, 2026-10-26): about a hundred readers look their screen up every 30–60 ms, closed or not — 1,500
    // walks a second. A node was three reads and a decoded string (garbage the GC then pauses every thread for, the game's
    // own inside the mod's hooks included). Now: ONE read of the node's head (the name pointer + 0x18, the function + 0x30,
    // the next pointers + 0x70 / + 0x80); a name in the game's IMAGE (a literal: it never changes) is decoded once and cached;
    // any other name is compared in place, byte for byte. No allocation per node.
    private const int HeadBytes = 0x88;

    /// <summary>The task node registered under this name, or 0 if it is not running.</summary>
    internal static nint FindNode(string name) => Find(name, 0, null);

    /// <summary>Walk both lists: the first node named <paramref name="name"/> (and running <paramref name="function"/> when
    /// not 0); with <paramref name="into"/>, every one, written there.</summary>
    private static nint Find(string name, nint function, nint[]? into)
    {
        byte* head = stackalloc byte[HeadBytes];
        int found = 0;
        foreach (var (headOff, nextOff) in Lists)
        {
            nint node = 0;
            if (!TryReadRaw(BaseAddress + headOff, &node, 8)) continue;

            for (int i = 0; node != 0 && i < MaxNodes; i++)
            {
                if (!TryReadRaw(node, head, HeadBytes)) break;
                if ((function == 0 || *(nint*)(head + OffFunction) == function) && NameIs(*(nint*)(head + OffName), name))
                {
                    if (into == null) return node;
                    into[found++] = node;
                    if (found >= into.Length) return found;
                }
                node = *(nint*)(head + nextOff);
            }
        }
        return into == null ? 0 : found;
    }

    /// <summary>Every task's name now, in list order (a log line's: KeyHelp's F2 on a screen not written yet). Not for a poll: it decodes each name.</summary>
    internal static List<string> Names()
    {
        var names = new List<string>();
        byte* head = stackalloc byte[HeadBytes];
        foreach (var (headOff, nextOff) in Lists)
        {
            nint node = 0;
            if (!TryReadRaw(BaseAddress + headOff, &node, 8)) continue;
            for (int i = 0; node != 0 && i < MaxNodes; i++)
            {
                if (!TryReadRaw(node, head, HeadBytes)) break;
                if (*(nint*)(head + OffName) is var p && p >= 0x10000 && ReadCStringRpm(p, 64) is { Length: > 0 } n) names.Add(n);
                node = *(nint*)(head + nextOff);
            }
        }
        return names;
    }

    /// <summary>ONE walk for several names: the first node (in list order) named any of <paramref name="names"/>, and which
    /// name (-1 and 0 when none runs) — a reader of several screens, each its own task, asked once per poll.</summary>
    internal static nint FindAny(string[] names, out int which)
    {
        byte* head = stackalloc byte[HeadBytes];
        foreach (var (headOff, nextOff) in Lists)
        {
            nint node = 0;
            if (!TryReadRaw(BaseAddress + headOff, &node, 8)) continue;

            for (int i = 0; node != 0 && i < MaxNodes; i++)
            {
                if (!TryReadRaw(node, head, HeadBytes)) break;
                nint name = *(nint*)(head + OffName);
                for (int k = 0; k < names.Length; k++)
                    if (NameIs(name, names[k])) { which = k; return node; }
                node = *(nint*)(head + nextOff);
            }
        }
        which = -1;
        return 0;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, string> _imageNames = new();
    private static nint _imageEnd;

    /// <summary>Is the C string at <paramref name="ptr"/> exactly <paramref name="name"/>?</summary>
    private static bool NameIs(nint ptr, string name)
    {
        if (ptr < 0x10000) return false;
        if (_imageEnd == 0) _imageEnd = ImageEnd();
        if (ptr >= BaseAddress && ptr < _imageEnd)
        {
            if (!_imageNames.TryGetValue(ptr, out var known))
            {
                known = ReadCStringRpm(ptr, 64);
                if (!string.IsNullOrEmpty(known)) _imageNames[ptr] = known;   // a failed / empty read is tried again (review minor)
            }
            return string.Equals(known, name, StringComparison.Ordinal);
        }
        return BytesAre(ptr, name);
    }

    /// <summary>The name's bytes and its terminator read in place (page by page, as ReadCStringRpm) and compared.</summary>
    private static bool BytesAre(nint p, string name)
    {
        int len = name.Length;
        if (len > 63) return ReadCStringRpm(p, 64) == name;
        byte* b = stackalloc byte[64];
        for (int got = 0; got <= len;)
        {
            int chunk = Math.Min(len + 1 - got, 0x1000 - (int)((ulong)(p + got) & 0xFFF));
            if (!TryReadRaw(p + got, b + got, chunk)) return false;
            got += chunk;
        }
        for (int i = 0; i < len; i++)
            if (b[i] != name[i]) return false;
        return b[len] == 0;
    }

    /// <summary>The end of the game's image (its PE SizeOfImage); BaseAddress when unreadable (then no name counts as a literal).</summary>
    private static nint ImageEnd()
    {
        int lfanew = 0;
        uint size = 0;
        return TryReadRaw(BaseAddress + 0x3C, &lfanew, 4) && lfanew is > 0 and < 0x1000
               && TryReadRaw(BaseAddress + lfanew + 0x50, &size, 4) && size > 0 ? BaseAddress + (nint)size : BaseAddress;
    }

    /// <summary>
    /// EVERY node registered under this name, written into <paramref name="into"/>; returns how
    /// many. Some tasks exist several times at once — `MSG_PNL_PROC` has one instance per
    /// screen that can raise a dialog — and <see cref="FindNode"/> only ever sees the first.
    /// </summary>
    internal static int FindNodes(string name, nint[] into) => into.Length == 0 ? 0 : (int)Find(name, 0, into);

    /// <summary>Work struct of a node, or 0 — a registered task can have no work yet.</summary>
    internal static nint WorkOf(nint node)
    {
        nint work = 0;
        return node != 0 && TryReadRaw(node + OffWork, &work, 8) ? work : 0;
    }

    /// <summary>
    /// The task's update function (node+0x30), or 0. ⚠ A NAME DOES NOT IDENTIFY A SCREEN: after
    /// New Game a second <c>TITLE_DRAW</c> runs the opening-contract code (FUN_1413713B0), not the
    /// title screen's (FUN_14138E3C0), with unrelated state numbers — its state 12 is a fade
    /// timer, and the title reader announced "New Game" over it. Check the function too.
    /// </summary>
    internal static nint FunctionOf(nint node)
    {
        nint fn = 0;
        return node != 0 && TryReadRaw(node + OffFunction, &fn, 8) ? fn : 0;
    }
    private const int OffFunction = 0x30;

    /// <summary>The first node registered under <paramref name="name"/> whose update function is
    /// at image + <paramref name="functionOffset"/>, or 0.</summary>
    internal static nint FindNode(string name, int functionOffset) => Find(name, BaseAddress + functionOffset, null);

    /// <summary>
    /// ⚠ DO NOT use this to validate a cached node — it is not sufficient, and it caused a
    /// real bug: backing out of a settings sub-screen destroys and recreates the category
    /// task, but the FREED node still held its old name string, so the check passed, the mod
    /// kept reading a dead work struct, and the screen went silent until Haru reopened the
    /// menu. **Look the task up fresh instead** (<see cref="FindNode"/>) — the registry is
    /// ~60 entries and readers poll on a background thread, so correctness is nearly free.
    /// Kept only for cheap "is this still plausibly the same task" logging.
    /// </summary>
    internal static bool StillNamed(nint node, string name) => node != 0 && NameAt(node) == name;

    private static string NameAt(nint node)
    {
        nint namePtr = 0;
        if (!TryReadRaw(node + OffName, &namePtr, 8) || namePtr == 0) return "";
        return ReadCStringRpm(namePtr, 64);
    }
}
