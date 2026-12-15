using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using p5r.accessibility.Configuration;
using Reloaded.Memory.SigScan.ReloadedII.Interfaces;
using Reloaded.Mod.Interfaces;

namespace p5r.accessibility;

// Carried over from P4G Access — every helper here encodes a crash signature or
// perf lesson that cost real debugging time there. Do not "simplify" them away.
internal class Utils
{
    // ── RPM-based guarded reads (P4G's menu-heaviness fix) ───────────────────────
    // VirtualQuery walks the process VAD tree under a lock the game's allocator
    // holds at its busiest screens (~5ms PER CALL stalls measured in P4G).
    // ReadProcessMemory validates + copies in one step with no VAD walk. Use THESE
    // on any per-frame/per-poll path, never VirtualQuery.
    [DllImport("kernel32.dll", EntryPoint = "ReadProcessMemory")]
    private static extern unsafe bool Rpm(nint h, nint addr, void* buf, nint size, out nint read);
    [DllImport("kernel32.dll", EntryPoint = "GetCurrentProcess")]
    private static extern nint SelfProc();

    /// <summary>Copy <paramref name="size"/> bytes from <paramref name="addr"/> into
    /// <paramref name="dst"/> — false (nothing copied) on any unreadable page. No VAD walk.</summary>
    internal static unsafe bool TryReadRaw(nint addr, void* dst, int size)
        => addr >= 0x10000 && (ulong)addr <= 0x00007FFFFFFFFFFFUL
           && Rpm(SelfProc(), addr, dst, size, out nint got) && got == (nint)size;

    /// <summary>Printable-ASCII C-string read via RPM (page-boundary aware: reads to the
    /// end of each readable page, stops cleanly at the first unreadable one).</summary>
    internal static unsafe string ReadCStringRpm(nint p, int maxLen)
    {
        if (p == 0 || maxLen <= 0) return "";
        if (maxLen > 256) maxLen = 256;
        byte* buf = stackalloc byte[256];
        var sb = new StringBuilder(Math.Min(maxLen, 64));
        int total = 0;
        while (total < maxLen)
        {
            int chunk = Math.Min(maxLen - total, 0x1000 - (int)((ulong)(p + total) & 0xFFF));
            if (!TryReadRaw(p + total, buf, chunk)) break;
            for (int i = 0; i < chunk; i++)
            {
                byte b = buf[i];
                if (b == 0) return sb.ToString();
                if (b >= 0x20 && b < 0x7F) sb.Append((char)b);
            }
            total += chunk;
        }
        return sb.ToString();
    }

    private static ILogger _logger = null!;
    private static Config _config = null!;
    internal static Config Config => _config;
    private static IStartupScanner? _startupScanner;
    internal static nint BaseAddress { get; private set; }

    /// <summary>This mod's own folder (set in Mod.cs). Bundled data files live here in a
    /// release; the dev tree falls back to the project's database folder.</summary>
    internal static string ModDir { get; set; } = "";

    /// <summary>The game files the navigation reads are there (<see cref="Config.ExtractedDataRoot"/>): false = the installer's
    /// extraction is missing, and the scanner, the Palace maps, cover and loot are silent (said once at the title).</summary>
    internal static bool GameDataReady { get => _gameDataReady; set => _gameDataReady = value; }
    private static volatile bool _gameDataReady;   // written by the extraction's thread (review, 2026-10-29)

    /// <summary>The mod's config names its own data folder (a developer's full extraction): nothing is extracted beside it.</summary>
    internal static bool GameDataCustom { get; set; }

    /// <summary>
    /// Resolve a bundled data file. RELEASE: it sits flat in the mod folder. DEV:
    /// the project's <c>database\</c> folder (optionally a sub-folder such as "sounds").
    /// Returns the first path that exists; otherwise the mod-folder path so callers
    /// log a clean "missing" message.
    /// </summary>
    internal static string DataPath(string fileName, string dbSubdir = "")
    {
        if (!string.IsNullOrEmpty(ModDir))
        {
            var m = System.IO.Path.Combine(ModDir, fileName);
            if (System.IO.File.Exists(m)) return m;
        }
        var cwd = Environment.CurrentDirectory;   // the game dir when running under Reloaded
        foreach (var b in new[]
                 {
                     System.IO.Path.Combine(cwd, "Persona 5 Royal Access", "database", dbSubdir),
                     System.IO.Path.Combine(cwd, "database", dbSubdir),
                 })
        {
            var p = System.IO.Path.Combine(b, fileName);
            if (System.IO.File.Exists(p)) return p;
        }
        return System.IO.Path.Combine(ModDir ?? "", fileName);
    }

    /// <summary>
    /// A GAME table (the place / check / NPC names, MYPTABLE.BIN): not shipped - extracted from the player's game into GameData, the
    /// game's LANGUAGE in its own folder (Native.GameDataFiles.LanguageFolder: GameData\FR\FIELD\FTD ...), then BASE's FIELD\FTD. The
    /// dev tree's English copies (database\gamedata, for the tools) only when no extraction has it - never ahead of the game's language
    /// (2026-12-10: a French game read English names from them).
    /// </summary>
    internal static string GameTablePath(string fileName)
    {
        if (_config?.ExtractedDataRoot is { Length: > 0 } data)
        {
            string lang = Native.GameDataFiles.LanguageFolder(data);
            foreach (var p in new[]
                     {
                         System.IO.Path.Combine(lang, "FIELD", "FTD", fileName),
                         System.IO.Path.Combine(lang, "INIT", fileName),
                         System.IO.Path.Combine(data, "BASE", "FIELD", "FTD", fileName),
                     })
                if (System.IO.File.Exists(p)) return p;
        }
        return DataPath(fileName, "gamedata");
    }

    internal static bool Initialise(ILogger logger, Config config, IModLoader modLoader)
    {
        _logger = logger;
        _config = config;
        using var thisProcess = Process.GetCurrentProcess();
        BaseAddress = thisProcess.MainModule!.BaseAddress;

        var startupScannerController = modLoader.GetController<IStartupScanner>();
        if (startupScannerController == null || !startupScannerController.TryGetTarget(out _startupScanner))
        {
            LogError($"Unable to get controller for Reloaded SigScan Library, stuff won't work :(");
            return false;
        }

        return true;
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", SetLastError = true)] private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

    /// <summary>
    /// True when the foreground (focused) window belongs to OUR process (the game).
    /// Background key-poll threads MUST early-return when this is false so the mod's
    /// hotkeys + speech/audio don't fire while the user is alt-tabbed to another app.
    /// (Also: P5R pauses fully when unfocused — see RE_FINDINGS.md.)
    /// </summary>
    // Asked by about a hundred poll threads, several times a second each (~2,500 calls a second, three system calls each):
    // the answer is kept FocusCacheMs (full review, 2026-10-26). A focus change is heard a few ms later at most.
    private static long _focusAt = long.MinValue / 2;
    private static int _focus;
    private const long FocusCacheMs = 20;

    internal static bool GameHasFocus()
    {
        long now = Environment.TickCount64;
        if (now - Volatile.Read(ref _focusAt) < FocusCacheMs) return Volatile.Read(ref _focus) == 1;
        nint hwnd = GetForegroundWindow();
        bool focused = false;
        if (hwnd != 0)
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            focused = pid == GetCurrentProcessId();
        }
        Volatile.Write(ref _focus, focused ? 1 : 0);
        Volatile.Write(ref _focusAt, now);
        return focused;
    }

    // Reloaded's logger writes to its console window SYNCHRONOUSLY, and one write took up to ~180 ms
    // now and then (measured 2026-09-26). Any thread that logged before speaking made the player
    // wait for it — heard as lag. Ordinary lines therefore go to ONE background writer (order kept);
    // errors stay synchronous so they reach the log even if the game dies right after.
    private static readonly System.Collections.Concurrent.BlockingCollection<string> _logQueue = new();
    private static Thread? _logWriter;

    private static void Enqueue(string line)
    {
        if (_logWriter == null)
        {
            lock (_logQueue)
            {
                if (_logWriter == null)
                {
                    _logWriter = new Thread(() =>
                    {
                        foreach (string l in _logQueue.GetConsumingEnumerable())
                            try { _logger.WriteLine(l); } catch { }
                    }) { IsBackground = true, Name = "P5RAccess.Log" };
                    _logWriter.Start();
                }
            }
        }
        _logQueue.Add(line);
    }

    internal static void LogDebug(string message)
    {
        if (_config.DebugEnabled)
            Enqueue($"[Unseen Desire] {message}");
    }

    internal static void Log(string message)
    {
        Enqueue($"[Unseen Desire] {message}");
    }

    internal static void LogError(string message, Exception e)
    {
        _logger.WriteLine($"[Unseen Desire] {message}: {e.Message}", Color.Red);
    }

    internal static void LogError(string message)
    {
        _logger.WriteLine($"[Unseen Desire] {message}", Color.Red);
    }

    internal static void SigScan(string pattern, string name, Action<nint> action)
    {
        _startupScanner!.AddMainModuleScan(pattern, result =>
        {
            if (!result.Found)
            {
                LogError($"Unable to find {name}, stuff won't work :(");
                return;
            }

            LogDebug($"Found {name} at 0x{result.Offset + BaseAddress:X}");

            action(result.Offset + BaseAddress);
        });
    }

    // Pushes the value of an xmm register to the stack, saving it so it can be restored with PopXmm
    public static string PushXmm(int xmmNum)
    {
        return // Save an xmm register
            $"sub rsp, 16\n" + // allocate space on stack
            $"movdqu dqword [rsp], xmm{xmmNum}\n";
    }

    // Pushes all xmm registers (0-15) to the stack, saving them to be restored with PopXmm
    public static string PushXmm()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < 16; i++)
        {
            sb.Append(PushXmm(i));
        }

        return sb.ToString();
    }

    // Pops the value of an xmm register to the stack, restoring it after being saved with PushXmm
    public static string PopXmm(int xmmNum)
    {
        return //Pop back the value from stack to xmm
            $"movdqu xmm{xmmNum}, dqword [rsp]\n" +
            $"add rsp, 16\n"; // re-align the stack
    }

    // Pops all xmm registers (0-7) from the stack, restoring them after being saved with PushXmm
    public static string PopXmm()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 7; i >= 0; i--)
        {
            sb.Append(PopXmm(i));
        }

        return sb.ToString();
    }

    /// <summary>
    /// Gets the address of a global from something that references it
    /// </summary>
    /// <param name="ptrAddress">The address to the pointer to the global (like in a mov instruction or something)</param>
    /// <returns>The address of the global</returns>
    internal static unsafe nuint GetGlobalAddress(nint ptrAddress)
    {
        return (nuint)((*(int*)ptrAddress) + ptrAddress + 4);
    }

    /// <summary>
    /// Gets the length of a null terminated string
    /// </summary>
    /// <param name="stringPtr">The pointer to the string</param>
    /// <param name="maxLength">The maximum possible length of the string</param>
    /// <returns>The length of the string</returns>
    public static unsafe int GetStringLength(byte* stringPtr, int maxLength)
    {
        for (int i = 0; i < maxLength; i++)
        {
            if (stringPtr[i] == 0)
                return i;
        }

        return maxLength;
    }
}
