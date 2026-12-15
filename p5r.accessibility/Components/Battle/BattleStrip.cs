using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components.Battle;

/// <summary>
/// The battle's STATUS STRIP — the message box top left: a boss's hints ("Kamoshida's eyes are wide open...", "The right eye
/// cannot move!"), a state running out ("Attack reverted!"), "Out of ammo!", "You failed to escape!", "Status ailment
/// recovered!", "Mona frenzies!" … (battle/message/datJyokyoHelp.bmd, 596 messages; RE_FINDINGS §87). The object is
/// <c>JyokyoHelp@GUI@btl</c> (vtable 0x14198BC58) at Package + 0x438 (constructor FUN_140AD72E0):
///   + 0x10 / + 0x18 the head / tail of its ENTRIES (node + 0 next), + 0x20 how many, + 0x28 (signed byte) the message-window
///   slot its file sits in (0x23 in Kamoshida's fight; the destructor frees DAT_142952E78 + slot × 0x40 — MessagePanel's slots).
///   An entry: + 0x12 the side (2 an enemy, 1 the party — measured twice), + 0x14 the unit id, + 0x18 the MESSAGE (index into
///   the file): 187 "Kamoshida's eyes are wide open..." with id 465 after Lustful Slurp; 50 "ATK/DEF/Accuracy/Evasion up!" as
///   Neo Cadenza landed (strip catches, 2026-10-20).
/// Each new entry is said as the game draws it (its name variables filled from the slot's context), queued with the battle
/// feed — except what the feed already words, with whom ("Joker: attack up." for "Attack up!", an ailment, a wall, a break,
/// Charge): <see cref="Worded"/>.
/// </summary>
internal unsafe class BattleStrip
{
    private const long JyokyoHelpVtable = 0x14198BC58;

    /// <summary>The strip's messages the feed already says with whom: the stats raised or lowered (44–65, 277, 279–284), stats
    /// nullified (66–69, every slot back to normal), Charge / Concentrate (70–73), breaks (74–81, 195–198), Tetraja and the walls
    /// put up (88–103, 203–206), the ailments inflicted (134–159), the party's raised stats (244–247), "Now weak to all affinities!"
    /// (341: the paint, "Mona: painted, weak to all affinities." — BattleText.PaintedBit; its entry's id is the painted member's).</summary>
    private static readonly HashSet<int> Worded = Ranges((44, 81), (88, 103), (134, 159), (195, 198), (203, 206), (244, 247),
        (277, 277), (279, 284), (341, 341));

    private static HashSet<int> Ranges(params (int From, int To)[] ranges)
    {
        var set = new HashSet<int>();
        foreach (var (from, to) in ranges) for (int i = from; i <= to; i++) set.Add(i);
        return set;
    }

    private readonly Thread _thread;
    private const long SettleMs = 250;

    internal BattleStrip()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.BattleStrip" };
        _thread.Start();
    }

    private void Poll()
    {
        var spoken = new HashSet<(nint Node, int Id, int Message)>();
        var seen = new HashSet<(nint, int, int)>();
        var firstSeen = new Dictionary<(nint, int, int), long>();
        while (true)
        {
            Thread.Sleep(40);
            try
            {
                nint package = BattleState.InBattle ? BattleState.Package : 0;
                nint strip = 0;
                long vt = 0;
                if (package == 0 || !TryReadRaw(package + 0x438, &strip, 8) || strip < 0x10000
                    || !TryReadRaw(strip, &vt, 8) || vt != JyokyoHelpVtable)
                { spoken.Clear(); firstSeen.Clear(); continue; }

                sbyte slot = -1;
                nint node = 0;
                TryReadRaw(strip + 0x28, &slot, 1);
                if (!TryReadRaw(strip + 0x10, &node, 8)) continue;
                seen.Clear();
                long now = Environment.TickCount64;
                for (int n = 0; node >= 0x10000 && n < 16; n++)
                {
                    int id = 0, message = -1;
                    nint next = 0;
                    if (!TryReadRaw(node + 0x14, &id, 4) || !TryReadRaw(node + 0x18, &message, 4) || !TryReadRaw(node, &next, 8)) break;
                    var key = (node, id, message);
                    seen.Add(key);
                    // The game fills a message's variables a moment AFTER its entry appears: the Disaster Shadow's "<item>
                    // dropped!" read "dropped!" once and "Bead dropped!" once (2026-10-21) — read an entry once it has stood a
                    // quarter second (it stays up for seconds).
                    if (message >= 0 && !spoken.Contains(key))
                    {
                        if (!firstSeen.TryGetValue(key, out long since)) firstSeen[key] = since = now;
                        if (now - since >= SettleMs) { Say(slot, message, id); spoken.Add(key); }
                    }
                    node = next;
                }
                spoken.IntersectWith(seen);
                foreach (var gone in firstSeen.Keys.Where(k => !seen.Contains(k)).ToList()) firstSeen.Remove(gone);
            }
            catch (Exception ex)
            {
                LogError($"[BattleStrip] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static void Say(sbyte slot, int message, int id)
    {
        // "Attack and recovery up!" / "greatly up!" / "max up!" = the baton landing at level 1 / 2 / 3 (BattleText.BatonLanded)
        if (message is >= BattleText.BatonMessage1 and <= BattleText.BatonMessage1 + 2)
            Volatile.Write(ref BattleText.BatonLanded, message - BattleText.BatonMessage1 + 1);
        if (Worded.Contains(message)) return;
        string? text = slot >= 0 ? MessagePanel.ReadMessage(slot, message)?.Trim() : null;
        if (text is { Length: > 0 }) Speech.SayFeedAsync(text);
        // speak FIRST, log after (the logger can block); the side / id words are checked against the screen here
        Log($"[BattleStrip] message {message} id {id} slot {slot}: {text ?? "unreadable"}");
    }
}
