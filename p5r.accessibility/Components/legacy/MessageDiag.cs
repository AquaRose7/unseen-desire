using Reloaded.Hooks.Definitions;
using Reloaded.Hooks.Definitions.X64;
using static p5r.accessibility.Utils;

namespace p5r.accessibility.Components;

/// <summary>
/// TEMP DIAGNOSTIC — the dialogue-pipeline probe (RE_FINDINGS.md §3b/§3c).
///
/// PASS 1 (2026-08-06) hooked <c>MessageFile_Open</c> @ image+0x1672070 and PROVED hooks
/// work on P5R: 60 opens logged in one session, every magic a correct big-endian
/// <c>MSG1</c>, no crash, no perf complaint. But it reached the message context through
/// the slot registry (image+0x2952E80 + slot*0x40) and got <c>dialogTable = 0</c> every
/// time — that indirection was wrong or premature.
///
/// PASS 2 (this file) hooks the context CONSTRUCTOR @ image+0x16697D0 instead, which
/// RETURNS the 0x618-byte context — no registry guesswork. From it we read:
///   ctx+0x08 = the (already byte-swapped) BMD buffer
///   ctx+0x10 = the dialog table    [ = bmd + n*8 + *(u32*)(bmd + n*8), n = *(u32*)(bmd+0x18) + 5 ]
/// and dump the BMD header + the head of the dialog table so the layout can be decoded
/// offline against our extracted .BMD files.
///
/// Still speaks nothing and changes nothing. Delete once the dialogue reader exists.
/// </summary>
internal unsafe class MessageDiag
{
    // Image-base-relative so a rebase can't break us, even though P5R has ASLR off.
    private const int MessageContextCtorOffset = 0x16697D0;

    [Function(CallingConventions.Microsoft)]
    private delegate nint MessageContextCtor(nint bmdBuffer);

    // Rooted so the GC can never collect the detour or its delegate (P4G crash rule).
    private readonly IHook<MessageContextCtor>? _hook;
    private readonly MessageContextCtor _detour;

    private int _count;
    // Boot alone opens ~40 message files before gameplay, so a small cap never
    // reaches the actual conversation. Keep it generous; lines are compact.
    private const int MaxLogged = 400;

    internal MessageDiag(IReloadedHooks hooks)
    {
        _detour = Detour;
        nint target = BaseAddress + MessageContextCtorOffset;
        _hook = hooks.CreateHook(_detour, target).Activate();
        Log($"[MsgDiag] Hook installed on MessageContext_Ctor @ 0x{target:X} (base 0x{BaseAddress:X}).");
    }

    private nint Detour(nint bmdBuffer)
    {
        nint ctx = _hook!.OriginalFunction(bmdBuffer);

        // Best-effort observation — a bad read must never reach the game.
        try
        {
            if (_count < MaxLogged)
            {
                _count++;
                nint bmd = 0, dialogTable = 0;
                if (ctx != 0)
                {
                    TryReadRaw(ctx + 0x08, &bmd, 8);
                    TryReadRaw(ctx + 0x10, &dialogTable, 8);
                }

                // Header words of the (swapped) BMD: fileSize@0x04, magic@0x08,
                // and the count at 0x18 that indexes the segment table.
                uint magic = 0, hdr18 = 0, hdr10 = 0, hdr1c = 0;
                if (bmd != 0)
                {
                    TryReadRaw(bmd + 0x08, &magic, 4);
                    TryReadRaw(bmd + 0x10, &hdr10, 4);
                    TryReadRaw(bmd + 0x18, &hdr18, 4);
                    TryReadRaw(bmd + 0x1C, &hdr1c, 4);
                }

                // BMD layout, decoded offline against our extracted files (2026-08-06):
                //   +0x04 fileSize, +0x18 dialogCount, +0x28 dialog header array of
                //   {u32 type, u32 offset}, offset RELATIVE TO +0x20, and each dialog
                //   struct opens with a 24-byte NUL-padded ASCII name.
                // In memory the u32s are already byte-swapped to native, so read directly.
                // On DISK the dialog name sits at bmd + 0x20 + off (verified exactly on
                // DATCOOPERATE.BMD: 'characoop_Reiji_00'). IN MEMORY it reads shifted, so
                // the loader relocates/prefixes something. Rather than guess, MEASURE:
                // scan a window around the computed pointer for the first NUL-terminated
                // printable run and report its delta. Once the delta is known (and stable)
                // the reader can address names directly.
                string first = "";
                if (bmd != 0 && hdr18 > 0 && hdr18 < 5000)
                {
                    uint type = 0, off = 0;
                    TryReadRaw(bmd + 0x28, &type, 4);
                    TryReadRaw(bmd + 0x2C, &off, 4);
                    if (off != 0)
                    {
                        nint dlg = bmd + 0x20 + (nint)off;
                        first = $" type={type} off=0x{off:X} {ScanName(dlg)}";
                    }
                }

                Log($"[MsgDiag] #{_count} bmd=0x{bmd:X} magic=0x{magic:X8} size={hdr10} " +
                    $"dialogs={hdr18} spk=0x{dialogTable:X}{first}");
            }
        }
        catch (Exception ex)
        {
            LogError($"[MsgDiag] observation failed: {ex.GetType().Name}: {ex.Message}");
        }

        return ctx;
    }

    /// <summary>
    /// Measure where the dialog name actually starts relative to the computed pointer.
    /// Scans [-0x40, +0x80] for the first NUL-terminated run of >= 6 printable chars and
    /// reports its signed delta, so ONE session tells us the real in-memory layout
    /// instead of another round of guess-and-test.
    /// </summary>
    private static string ScanName(nint dlg)
    {
        const int Back = 0x40, Fwd = 0x80, Span = Back + Fwd;
        byte* buf = stackalloc byte[Span];
        if (!TryReadRaw(dlg - Back, buf, Span)) return "name=<unreadable>";

        int runStart = -1;
        for (int i = 0; i < Span; i++)
        {
            bool printable = buf[i] >= 0x20 && buf[i] < 0x7F;
            if (printable)
            {
                if (runStart < 0) runStart = i;
            }
            else
            {
                if (runStart >= 0 && i - runStart >= 6 && buf[i] == 0)
                {
                    var sb = new System.Text.StringBuilder(i - runStart);
                    for (int j = runStart; j < i; j++) sb.Append((char)buf[j]);
                    return $"nameDelta={runStart - Back} name='{sb}'";
                }
                runStart = -1;
            }
        }
        return "name=<none in window>";
    }

    /// <summary>Fixed-width NUL-padded ASCII field (the BMD dialog name). Also reveals
    /// whether the in-place byte swap mangled strings — a swapped name reads scrambled
    /// in 4-char groups.</summary>
    private static string ReadFixedAscii(nint addr, int len)
    {
        byte* buf = stackalloc byte[64];
        if (len > 64) len = 64;
        if (!TryReadRaw(addr, buf, len)) return "<unreadable>";
        var sb = new System.Text.StringBuilder(len);
        for (int i = 0; i < len; i++)
        {
            if (buf[i] == 0) break;
            sb.Append(buf[i] >= 0x20 && buf[i] < 0x7F ? (char)buf[i] : '.');
        }
        return sb.ToString();
    }

    /// <summary>Printable run from a region, skipping the format's control codes —
    /// just enough to recognise a real line of dialogue in the log.</summary>
    private static string ReadPrintable(nint addr, int len)
    {
        byte* buf = stackalloc byte[128];
        if (len > 128) len = 128;
        if (!TryReadRaw(addr, buf, len)) return "<unreadable>";
        var sb = new System.Text.StringBuilder(len);
        for (int i = 0; i < len; i++)
            if (buf[i] >= 0x20 && buf[i] < 0x7F) sb.Append((char)buf[i]);
        return sb.ToString();
    }

    private static string HexDump(nint addr, int len)
    {
        byte* buf = stackalloc byte[64];
        if (len > 64) len = 64;
        if (!TryReadRaw(addr, buf, len)) return "<unreadable>";
        var sb = new System.Text.StringBuilder(len * 3 + len + 4);
        for (int i = 0; i < len; i++) sb.Append(buf[i].ToString("X2")).Append(' ');
        sb.Append(" | ");
        for (int i = 0; i < len; i++)
            sb.Append(buf[i] >= 0x20 && buf[i] < 0x7F ? (char)buf[i] : '.');
        return sb.ToString();
    }
}
