using System.Runtime.InteropServices;

namespace p5r.accessibility.Components;

/// <summary>
/// Text onto the Windows CLIPBOARD (the mod menu's About: the website and the Discord invite - copied, not opened: a browser would take the game
/// out of focus, and P5R pauses). The Win32 calls, from any thread (no WinForms, no STA needed).
/// </summary>
internal static class ClipboardText
{
    private const uint CfUnicodeText = 13, GmemMoveable = 0x0002;

    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetClipboardData(uint format, nint data);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalAlloc(uint flags, nuint bytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalLock(nint mem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(nint mem);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint GlobalFree(nint mem);

    /// <summary>True when the text is on the clipboard.</summary>
    internal static bool Set(string text)
    {
        // another program may hold the clipboard for a moment: a few tries
        for (int tries = 0; tries < 5; tries++)
        {
            if (OpenClipboard(0)) break;
            if (tries == 4) return false;
            Thread.Sleep(20);
        }
        try
        {
            EmptyClipboard();
            int bytes = (text.Length + 1) * 2;
            nint mem = GlobalAlloc(GmemMoveable, (nuint)bytes);
            if (mem == 0) return false;
            nint at = GlobalLock(mem);
            if (at == 0) { GlobalFree(mem); return false; }
            Marshal.Copy((text + "\0").ToCharArray(), 0, at, text.Length + 1);
            GlobalUnlock(mem);
            if (SetClipboardData(CfUnicodeText, mem) == 0) { GlobalFree(mem); return false; }
            return true;   // the clipboard owns the memory now
        }
        finally { CloseClipboard(); }
    }
}
