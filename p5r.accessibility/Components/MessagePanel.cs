using p5r.accessibility.Native;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// The game's SYSTEM MESSAGE PANEL — the red "!" box with an optional Yes / No. One mechanism
/// serves a large share of the game's confirmations and notices: "Exit the Config menu without
/// saving your changes?", "End the game?", "Return to the title screen?", every "restore
/// default settings?" prompt, "Press a key to assign", item / skill-card / Persona notices…
/// (all in the system message file behind static 0x142851A48, and its siblings).
///
/// It is NOT the story-dialogue path: none of DialogueReader's hooks fire for it. Each screen
/// that can raise one owns a task named <c>MSG_PNL_PROC</c> (several exist at once; the idle
/// ones sit in state 0). Layout from the handler <c>FUN_140D027A0</c> and its input function
/// <c>FUN_140D035E0</c>, every field then confirmed live (RE_FINDINGS §16):
///
///   work + 0x00  ushort flags      bit 0 = open requested, bit 1 = result ready
///   work + 0x03  byte   STATE      0 idle, 1 opening animation, **2 = taking input**, 3 closing
///   work + 0x04  short  cursor     **0 = Yes, 1 = No** (measured by one deliberate move)
///   work + 0x08  short  default cursor
///   work + 0x0A  sbyte  message-window SLOT → ctx = *(image + 0x2952E78 + slot * 0x40)
///   work + 0x0B  byte   KIND       0 = notice (any confirm closes it), 1 = Yes / No question
///   work + 0x0C  short  MESSAGE INDEX in that context's message file
///
/// The text is then read with the dialogue reader's own arithmetic (bmd = *(ctx + 8), entry =
/// bmd + (index + 4) * 8, record = entry + *(u32*)(entry + 4) + 4, page count at record + 0x18,
/// self-relative page offsets from record + 0x1C) — verified on message 25,
/// "system_config_cancel".
///
/// Speech starts at STATE 1 (opening) as well as 2 (input). ⚠ Gating on 2 alone silenced the
/// "Connection with device lost. Check connection." box (message `system_device_missing`): a
/// controller disconnect FREEZES the game's logic with that panel half-way through its opening
/// animation, so it never reaches state 2 (measured 2026-09-25: timer frozen at 6.25 of 12). The
/// handler FUN_140D027A0 writes slot, kind, message index and cursor BEFORE it sets state 1, so
/// state 1 is safe to read. The question and the highlighted answer go in ONE utterance.
///
/// ⚠ Yes / No are baked sprites, so those two words are authored. A NAME the game splices in is a
/// message variable (F2 44, the string at ctx + 0x1D8 + n*8): the message's own context is passed to
/// the decoder, so "Do you wish to release Pixie?" keeps its name (it said "release ?" until
/// 2026-09-27, BATTLE_PLAN §3c).
/// </summary>
internal unsafe class MessagePanel
{
    private const string TaskName = "MSG_PNL_PROC";
    private const int ContextRegistryOffset = 0x2952E78;    // + slot * 0x40 (NOT * 8)
    private const int OpeningState = 1, InputState = 2;

    private readonly Thread _thread;
    private readonly nint[] _nodes = new nint[16];
    private (nint work, int message) _spoken;
    private int _spokenCursor = -1;

    internal MessagePanel()
    {
        _thread = new Thread(Poll) { IsBackground = true, Name = "P5RAccess.MessagePanel" };
        _thread.Start();
    }

    private void Poll()
    {
        byte* head = stackalloc byte[0x10];         // allocated once: this loop never returns

        while (true)
        {
            Thread.Sleep(40);
            try
            {
                if (!GameHasFocus()) continue;

                // Fresh every poll, and ALL of them: several panels are registered at once and
                // only the one opening or taking input is on screen.
                int found = TaskRegistry.FindNodes(TaskName, _nodes);
                nint active = 0;
                for (int i = 0; i < found && active == 0; i++)
                {
                    nint work = TaskRegistry.WorkOf(_nodes[i]);
                    if (work != 0 && TryReadRaw(work, head, 0x10) && head[3] is OpeningState or InputState) active = work;
                }

                if (active == 0) { _spoken = default; _spokenCursor = -1; continue; }

                int cursor = *(short*)(head + 0x04);
                int slot = (sbyte)head[0x0A];
                bool question = head[0x0B] == 1;
                int message = *(short*)(head + 0x0C);

                if (_spoken != (active, message))
                {
                    string? text = ReadMessage(slot, message);
                    if (text is null) continue;                 // retry next poll; stay silent

                    _spoken = (active, message);
                    _spokenCursor = cursor;
                    Speech.SayAsync(question ? $"{text} {Answer(cursor)}" : text);
                }
                else if (question && cursor != _spokenCursor)
                {
                    _spokenCursor = cursor;
                    Speech.SayAsync(Answer(cursor));
                }
            }
            catch (Exception ex)
            {
                LogError($"[MsgPanel] poll failed: {ex.GetType().Name}: {ex.Message}");
                Thread.Sleep(1000);
            }
        }
    }

    private static string Answer(int cursor) => cursor == 0 ? ScreenWords.Get("camp.yes", "Yes") : cursor == 1 ? ScreenWords.Get("camp.no", "No") : "";

    /// <summary>How many messages the file behind a message-window slot holds, or -1.</summary>
    internal static int MessageCount(int slot)
    {
        if ((uint)slot >= 0x40) return -1;
        nint ctx = 0, bmd = 0;
        uint count = 0;
        if (!TryReadRaw(BaseAddress + ContextRegistryOffset + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return -1;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return -1;
        return TryReadRaw(bmd + 0x18, &count, 4) ? (int)count : -1;
    }

    /// <summary>Message <paramref name="index"/> of the file behind a message-window slot, all
    /// pages joined. Every hop guarded; null on any doubt. Shared with <see cref="NotifyWindow"/>.</summary>
    internal static string? ReadMessage(int slot, int index)
    {
        if ((uint)slot >= 0x40 || index < 0) return null;

        nint ctx = 0, bmd = 0;
        if (!TryReadRaw(BaseAddress + ContextRegistryOffset + (nint)slot * 0x40, &ctx, 8) || ctx < 0x10000) return null;
        if (!TryReadRaw(ctx + 0x08, &bmd, 8) || bmd < 0x10000) return null;
        return ReadMessageAt(bmd, index, ctx);
    }

    /// <summary>Message <paramref name="index"/> of a loaded (relocated) BMD at <paramref name="bmd"/> —
    /// for message files the game keeps behind a static rather than in a message window
    /// (cmmHelp.bmd: Confidant texts). <paramref name="context"/> = the message context whose
    /// variables fill the F2 44 names, when there is one; <paramref name="variables"/> fills them without one.</summary>
    internal static string? ReadMessageAt(nint bmd, int index, nint context = 0, Func<int, string?>? variables = null)
    {
        if (bmd < 0x10000 || index < 0) return null;
        uint count = 0;
        if (!TryReadRaw(bmd + 0x18, &count, 4) || (uint)index >= count) return null;   // the game's own bound

        nint entry = bmd + (nint)(index + 4) * 8;
        uint kind = 0, offset = 0;
        if (!TryReadRaw(entry, &kind, 4) || !TryReadRaw(entry + 4, &offset, 4)) return null;
        if (kind != 0 || offset == 0 || offset > 0x400000) return null;              // 0 = a message, 1 = a selection

        return ReadRecord(entry + (nint)offset + 4, context, variables: variables);
    }

    /// <summary>A record's pages one by one (the difficulty list's rows: its description, then its details); empty when none read.</summary>
    internal static List<string> ReadPages(nint record)
    {
        var list = new List<string>();
        short pages = 0;
        if (record < 0x10000 || !TryReadRaw(record + 0x18, &pages, 2) || pages <= 0 || pages > 16) return list;
        for (int i = 0; i < pages; i++)
        {
            nint pageSlot = record + 0x1C + (nint)i * 4;
            uint rel = 0;
            if (!TryReadRaw(pageSlot, &rel, 4) || rel == 0 || rel > 0x400000) continue;
            string page = DialogueReader.ReadText(pageSlot + (nint)rel, 0, false, null);
            if (page.Length > 0) list.Add(page);
        }
        return list;
    }

    /// <summary>All pages of a message RECORD (the pointer a message context holds at +0x30),
    /// joined — the phone's chat bubbles are read this way. Null when it does not look right.</summary>
    internal static string? ReadRecord(nint record, nint context = 0, bool lineBreaksEndSentences = false, Func<int, string?>? variables = null)
    {
        if (record < 0x10000) return null;
        short pages = 0;
        if (!TryReadRaw(record + 0x18, &pages, 2) || pages <= 0 || pages > 16) return null;

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < pages; i++)
        {
            nint pageSlot = record + 0x1C + (nint)i * 4;
            uint rel = 0;
            if (!TryReadRaw(pageSlot, &rel, 4) || rel == 0 || rel > 0x400000) continue;
            string page = DialogueReader.ReadText(pageSlot + (nint)rel, context, lineBreaksEndSentences, variables);
            if (page.Length == 0) continue;
            if (sb.Length > 0) sb.Append(' ');
            sb.Append(page);
        }
        return sb.Length > 0 ? sb.ToString() : null;
    }
}
