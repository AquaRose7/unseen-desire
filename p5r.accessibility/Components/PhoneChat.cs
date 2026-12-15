using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The PHONE: the IM list (X on a pad / N on the keyboard in the field) and its chats.
/// RE_FINDINGS §45.
///
/// LIST — task <c>CHAT_SYSTEM_LIST</c> (FUN_140BCCCA0; rows drawn by FUN_140BD0300):
///   work + 0x04 short window cursor · + 0x08 short scroll → row · + 0x19C int row count
///   work + 0x0C + row * 8  u16 CHAT id (< 0x32)
///   chat record 0x1428688CC + id * 0x10: byte 0 flags (bit 0 read, bit 2 HOLD, bit 3 NEW) ·
///     byte 1 month · byte 2 day · short + 8 title index (valid while short + 8 ≥ 0)
///   title: chatTitleName.ctd (static 0x1428C41D0, 0x40 stride) · room: chatDataTable.ctd (static
///     0x1428C4150) short[title] — 1 = the group chat, else the party id (2 Ryuji, 4 Ann)
///   All checked row by row against the drawn list (18 chats, past the first screenful).
///
/// CHAT — task <c>CHAT_SYSTEM_CHAT</c> runs <c>camp/chat/scriptChat_%03d.bf</c>. Its BUBBLES are the list of task
/// <c>itfChatDraw</c> (FUN_141658A40 walks it; RE_FINDINGS §103): work + 0 → container; container + 8 → the list {int COUNT; + 8
/// the first node}; node + 0x10 the next, node + 0x18 → the bubble: + 0x04 int message-context SLOT (registry 0x142952E78 +
/// slot × 0x40; ctx + 8 = the chat's message file), + 0x08 int the MESSAGE's index in that file, + 0x0C int its PAGE — one bubble
/// per page —, + 0x10 on a reply (a selection record) the OPTION chosen, + 0x14 1 on Joker's reply (a reply is listed when its
/// choice opens: <see cref="ReplyWaits"/>). Live (Mishima's chat, 11
/// bubbles): 0/0, 1/0 … 1/4, 2/0 reply "Piece of cake.", 3/0 "You're amazing!", 6/0 … 6/2 — the answers to the options not
/// chosen (4, 5) are not in it. So the reader says exactly the bubbles drawn, in order: a scene's fast bubbles, Joker's replies
/// and a chat opened again (its history fills the list at once). The sender = the record's speaker id in the file's own table
/// (the dialogue reader's rule); a reply's = Joker's given name. Morgana's question and send-off are the message window's (the
/// dialogue reader), not bubbles. (Before: new records on message contexts, gaps filled from the file's order — it read all
/// three answers of a reply, and a quest chat named MSG_CHAT_quest02_nn not at all, 2026-10-25.)
/// A chat opened from the phone's list finds the LAST chat's bubbles still listed for ~0.5 s before the game empties and refills
/// the list: silent until its first bubble changes (each chat opened raises its tag, + 0x00), 2 s at most.
/// I / K (<see cref="MenuPanel"/>): the bubbles said in this chat, one at a time — I the one before, K the next, up to the
/// newest, where the cursor goes with every new one; J / L the sender, then the message.
/// </summary>
internal unsafe class PhoneChat
{
    private const int RecordBase = 0x28688CC, ListInputState = 4;
    private static readonly nint TitleTable = unchecked((nint)0x1428C41D0L);
    private static readonly nint RoomTable = unchecked((nint)0x1428C4150L);
    private const long Registry = 0x142952E78L;

    private const string Look =
        "A white hand pulls Joker's phone up over the left of the screen, the room still showing beside it: a red chat app, " +
        "IM, with the conversations stacked from newest to oldest, each with its date and the faces of who is in it.";

    private readonly Thread _thread;

    internal PhoneChat()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.PhoneChat" };
        _thread.Start();
    }

    private void Poll()
    {
        int spokenRow = -1;
        bool listOpen = false, chatOpen = false;
        int bubbles = 0;                                  // the bubbles said in this chat

        while (true)
        {
            Thread.Sleep(30);
            try
            {
                if (!GameHasFocus()) continue;
                nint list = TaskRegistry.WorkOf(TaskRegistry.FindNode("CHAT_SYSTEM_LIST"));
                bool inChat = TaskRegistry.FindNode("CHAT_SYSTEM_CHAT") != 0;

                if (inChat)
                {
                    if (!chatOpen)
                    {
                        chatOpen = true;
                        bubbles = 0;
                        _stuckAt = -1;
                        Said.Clear();
                        MenuPanel.Clear(PanelOwner);
                        // a chat opened from the list finds the LAST chat's bubbles still listed: the game empties and refills the
                        // list ~0.5 s later (measured: open 3.46 s, empty 3.94 s, the new 15 at 3.96 s) — wait for that
                        (_stale, _openedAt) = (ListId(out _), Environment.TickCount64);
                        _listId = default;
                        SnapshotFiles();
                    }
                    bubbles = SayNewBubbles(bubbles);
                    spokenRow = -1;
                    continue;
                }
                if (chatOpen) { chatOpen = false; MenuPanel.Clear(PanelOwner); Said.Clear(); }

                if (list == 0) { listOpen = false; spokenRow = -1; continue; }
                // only while the list takes input (its state short + 2 = 4, FUN_140BCCCA0, chat_list.out): a reply that sends Joker
                // somewhere ("Go right away") ends the chat in state 8 → 0xD, the game closing the phone itself, and the list read its
                // row again then, and once more later in the new place with the phone shut (Haru, 2026-11-09)
                ushort listState = 0;
                if (!TryReadRaw(list + 2, &listState, 2) || listState != ListInputState) continue;
                string? line = ListLine(list, out int row);
                if (line is null || row == spokenRow) continue;
                spokenRow = row;
                if (!listOpen)
                {
                    listOpen = true;
                    line = Looks.After($"IM. {line}", "phone", Look);
                }
                Speech.SayAsync(line);
            }
            catch (Exception ex)
            {
                LogError($"[Phone] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    /// <summary>"New, Calling card?, Ann, Tuesday, April 19, 2 of 18."</summary>
    private static string? ListLine(nint list, out int row)
    {
        row = -1;
        short* c = stackalloc short[2];
        int count = 0;
        if (!TryReadRaw(list + 0x19C, &count, 4) || count < 0 || count > 200) return null;
        if (count == 0) { row = 0; return ModWords.Get("chat.no_messages", "You have no messages."); }
        if (!TryReadRaw(list + 0x04, c, 2) || !TryReadRaw(list + 0x08, c + 1, 2)) return null;
        row = c[0] + c[1];
        if ((uint)row >= (uint)count) return null;

        ushort id = 0;
        byte* rec = stackalloc byte[0x10];
        if (!TryReadRaw(list + 0x0C + row * 8, &id, 2) || id >= 0x32) return null;
        if (!TryReadRaw(BaseAddress + RecordBase + id * 0x10, rec, 0x10)) return null;
        short title = *(short*)(rec + 8);
        if (title < 0) return null;
        string? name = FtdTable.Text(TitleTable, (uint)title, 0x40);
        if (name is null) return null;

        var parts = new List<string>();
        byte flags = rec[0];
        if ((flags & 4) != 0) parts.Add(ScreenWords.Get("chat.hold", "On hold"));   // the list's marks (FONT\CHAT\CHAT.SPD 45 / 40)
        else if ((flags & 8) != 0) parts.Add(ScreenWords.Get("chat.new", "New"));
        else if ((flags & 1) == 0) parts.Add("Unread");
        parts.Add(name);
        if (Room(title) is { } who) parts.Add(who);
        if (CampCalendar.DateText(rec[1], rec[2]) is { } date) parts.Add(date);
        parts.Add($"{ModWords.Of(row + 1, count)}");
        return string.Join(", ", parts) + ".";
    }

    private static string? Room(short title)
    {
        nint entries = FtdTable.Entries(RoomTable, out uint count);
        short room = 0;
        if (entries == 0 || (uint)title >= count || !TryReadRaw(entries + title * 2, &room, 2)) return null;
        return room == 1 ? "group chat" : room > 1 ? Party.Name(room) : null;
    }

    /// <summary>Say the bubbles past the first <paramref name="said"/> of the chat's list, in order; returns how many are said now.
    /// A bubble that does not read yet stops the run until the next poll; a list begun again starts over.</summary>
    private static int SayNewBubbles(int said)
    {
        var id = ListId(out nint list);
        if (list == 0) return said;
        // the last chat's list, not yet emptied: silent until the game refills it (or 2 s pass — then it is this chat's)
        if (id == _stale && id != default && Environment.TickCount64 - _openedAt < StaleMs) return said;
        // a list begun again (its first bubble another — the tag rises with every chat opened: 45, then 47) starts over; a
        // shorter count alone misses a refill that grows past the old one (11 old, then 15 new: only the last 4 were said)
        int count = 0;
        if (!TryReadRaw(list, &count, 4) || count is < 0 or > MaxBubbles) return said;
        if (id != _listId || count < said) { _listId = id; said = 0; Said.Clear(); MenuPanel.Clear(PanelOwner); }
        nint node = 0;
        if (count == said || !TryReadRaw(list + 8, &node, 8)) return said;
        for (int i = 0; i < count && node >= 0x10000; i++)
        {
            if (i >= said)
            {
                if (ReplyWaits(node, i == count - 1) || OldFile(node)) break;
                if (Bubble(node) is not { } line)
                {
                    // a bubble that never reads (no text, an odd record) must not hold back the rest: skipped after a second
                    // (the session review, 2026-10-25)
                    if (_stuckAt != i) (_stuckAt, _stuckSince) = (i, Environment.TickCount64);
                    if (Environment.TickCount64 - _stuckSince < StuckMs) break;
                    LogDebug($"[Phone] bubble {i + 1} of {count} did not read: skipped");
                    said = i + 1;
                }
                else
                {
                    Speech.SayAsync(line.Spoken, interrupt: false);
                    AddRow(line.Who, line.Text);
                    said = i + 1;
                    _reply = 0;                           // the next reply waits afresh, even on a reused bubble address
                }
            }
            if (!TryReadRaw(node + 0x10, &node, 8)) break;
        }
        return said;
    }

    /// <summary>
    /// Joker's REPLY bubble (+ 0x14 = 1) is listed the moment its choice OPENS, holding the first option: it was said at once
    /// and never again (Haru, 2026-10-27: "your message read as the first choice and it repeats even if you choose another
    /// choice" — "Haru: The what?" when the options came up, then "Right." chosen, 22:06). So the newest bubble, a reply, waits
    /// while the choice is open (<see cref="SelectionCursor.ChoiceOpen"/>), and a moment for its highlight to come; a reply
    /// before the newest (a chat opened again: its history) is chosen already.
    /// </summary>
    private static bool ReplyWaits(nint node, bool newest)
    {
        nint bubble = 0;
        int mine = 0;
        if (!newest || !TryReadRaw(node + 0x18, &bubble, 8) || bubble < 0x10000 || !TryReadRaw(bubble + 0x14, &mine, 4) || mine != 1)
            return false;
        long now = Environment.TickCount64;
        if (node != _reply) (_reply, _replySince, _replyChoice) = (node, now, false);
        // the pick CONFIRMED (the chat's highlight stays up until the next message): a moment for the option to land in the bubble
        long confirmed = Volatile.Read(ref SelectionCursor.ConfirmedAt);
        if (confirmed >= _replySince) return now - confirmed < ReplySettleMs;
        if (SelectionCursor.ChoiceOpen) { _replyChoice = true; return true; }
        return !_replyChoice && now - _replySince < ReplyWaitMs;
    }

    /// <summary>
    /// A bubble whose message context still holds the file it held when the chat OPENED: the chat's own file has not landed on
    /// it yet. The calling-card chat, opened by itself after Sojiro's lines, listed its first bubble (context slot 57, message
    /// 0) while slot 57 still held the scene's file, whose message 0 is "DUMMY" — said and kept in the I / K rows instead of
    /// Ryuji's "Man, there's so much I wanna write on the calling card" (Haru, 2026-10-28; the same bubble read right a moment
    /// later). It waits for the file to change, <see cref="OldFileMs"/> at most (a new file loaded where the old one was).
    /// </summary>
    private static bool OldFile(nint node)
    {
        if (Environment.TickCount64 - _openedAt >= OldFileMs) return false;
        nint bubble = 0;
        int slot = -1;
        if (!TryReadRaw(node + 0x18, &bubble, 8) || bubble < 0x10000 || !TryReadRaw(bubble + 4, &slot, 4) || slot is < 0 or >= 64) return false;
        return _openFiles[slot] != 0 && FileOf(slot) == _openFiles[slot];
    }

    private static void SnapshotFiles()
    {
        for (int s = 0; s < 64; s++) _openFiles[s] = FileOf(s);
    }

    /// <summary>The message file (ctx + 8) on context slot <paramref name="slot"/>, or 0.</summary>
    private static nint FileOf(int slot)
    {
        nint ctx = 0, bmd = 0;
        if (!TryReadRaw(unchecked((nint)Registry) + slot * 0x40, &ctx, 8) || ctx < 0x10000 || !TryReadRaw(ctx + 8, &bmd, 8)) return 0;
        return bmd;
    }

    private static readonly nint[] _openFiles = new nint[64];
    private const long OldFileMs = 3000;

    private static nint _reply;
    private static long _replySince;
    private static bool _replyChoice;
    private const long ReplyWaitMs = 400, ReplySettleMs = 150;

    private const int MaxBubbles = 400, StuckMs = 1000, StaleMs = 2000;
    private static (nint Node, int Tag) _stale, _listId;   // the list at the chat's opening; the list being read
    private static long _openedAt;

    /// <summary>The chat list (container + 8) and who it is: its first node and that bubble's tag (+ 0x00); default when empty.</summary>
    private static (nint Node, int Tag) ListId(out nint list)
    {
        list = 0;
        nint work = TaskRegistry.WorkOf(TaskRegistry.FindNode("itfChatDraw"));
        nint container = 0, l = 0, node = 0, bubble = 0;
        int count = 0, tag = 0;
        if (work == 0 || !TryReadRaw(work, &container, 8) || container < 0x10000 || !TryReadRaw(container + 8, &l, 8) || l < 0x10000)
            return default;
        list = l;
        if (!TryReadRaw(l, &count, 4) || count <= 0 || !TryReadRaw(l + 8, &node, 8) || node < 0x10000
            || !TryReadRaw(node + 0x18, &bubble, 8) || bubble < 0x10000 || !TryReadRaw(bubble, &tag, 4)) return default;
        return (node, tag);
    }
    private static int _stuckAt = -1;
    private static long _stuckSince;

    /// <summary>One bubble's sender and text, and what is said: the sender only on a message's first page (its later pages are
    /// the same voice going on). Null while it does not read.</summary>
    private static (string? Who, string Text, string Spoken)? Bubble(nint node)
    {
        nint bubble = 0, ctx = 0, bmd = 0;
        int* f = stackalloc int[4];                       // + 0x04 slot, + 0x08 message, + 0x0C page, + 0x10 a reply's OPTION
        if (!TryReadRaw(node + 0x18, &bubble, 8) || bubble < 0x10000 || !TryReadRaw(bubble + 4, f, 16)) return null;
        int slot = f[0], index = f[1], page = f[2], option = f[3];
        if (slot is < 0 or >= 64 || !TryReadRaw(unchecked((nint)Registry) + slot * 0x40, &ctx, 8) || ctx < 0x10000
            || !TryReadRaw(ctx + 8, &bmd, 8) || bmd < 0x10000) return null;
        uint count = 0, kind = 0, offset = 0;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || (uint)index >= count || page is < 0 or > 31) return null;
        nint entry = bmd + 0x20 + (nint)index * 8;
        if (!TryReadRaw(entry, &kind, 4) || !TryReadRaw(entry + 4, &offset, 4) || offset == 0 || offset > 0x400000) return null;
        nint record = entry + 4 + (nint)offset;
        // a message's pages from + 0x1C, a reply's options from + 0x20 (u16 count at + 0x1A); each offset self-relative. A
        // reply's option is + 0x10, not its page (+ 0x0C stays 0): "You tell me first." chosen read 0 / 1, the chat record's
        // stored pick 1 (live, chat 85, 2026-10-27) — the first option had always been said
        if (kind == 1) page = option;
        ushort pages = 0;
        if (!TryReadRaw(record + (kind == 1 ? 0x1A : 0x18), &pages, 2) || page >= pages) return null;
        nint slotAt = record + (kind == 1 ? 0x20 : 0x1C) + (nint)page * 4;
        uint rel = 0;
        if (!TryReadRaw(slotAt, &rel, 4) || rel == 0 || rel > 0x400000) return null;
        string text = DialogueReader.ReadText(slotAt + (nint)rel, ctx);
        if (text.Length == 0) return null;
        string? who = kind == 1 ? Party.Name(1) : DialogueReader.SpeakerOf(bmd, record);
        return (who, text, who is not null && (kind == 1 || page == 0) ? $"{who}: {text}" : text);
    }

    /// <summary>A bubble joins the chat's I / K rows, the cursor on it, the newest (Haru, 2026-10-25: "I K in the chats in the
    /// phone to read next/prevese message … K go down but stop at the last apeared message"); J / L step between the sender
    /// and the message ("left is the name and right is the massege but moveing with IK read the name + message").</summary>
    private static void AddRow(string? who, string text)
    {
        Said.Add(who is null ? new(text, Array.Empty<string>()) : new($"{who}: {text}", new[] { who, text }));
        MenuPanel.Set(PanelOwner, "phone chat", Said.ToList(), Said.Count - 1);
    }

    private static readonly object PanelOwner = new();
    /// <summary>The chat's bubbles as they were said, in order — the I / K rows.</summary>
    private static readonly List<Battle.PanelCursor.Row> Said = new();
}
