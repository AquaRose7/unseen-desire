// PadDriver — lets Claude press buttons in P5R from outside the process.
//
// P5R reads Xbox pads through XInput (XINPUT1_4 in the import table) and the keyboard through
// DirectInput. ViGEmBus presents a virtual Xbox 360 pad that XInput cannot tell from a real one.
// Measured 2026-09-25 on the title row (RE_FINDINGS §11): every pad press and every SCANCODE
// key moved the cursor; a key sent with scancode 0 is ignored. Prefer the pad — injected keys
// land in whatever window is in front if focus leaves the game mid-sequence.
//
//   PadDriver.exe serve                       keep the pad plugged (run in the background)
//   PadDriver.exe [--hold ms] [--gap ms] token...   forwarded to the server when one runs
//   PadDriver.exe quit                        unplug + stop the server
//
//   focus          wait (up to 120 s) until P5R is the foreground window — the game pauses
//                  whenever it is unfocused, so nothing is sent before this
//   front          bring P5R to the front ourselves (AttachThreadInput + SetForegroundWindow)
//   wait:<ms>      sleep
//   sound          play beaconReach.wav (Haru hears where a sequence starts and ends)
//   a b x y start back lb rb ls rs up down left right lt rt     virtual pad buttons
//   k:<key>        keyboard by SCANCODE with a real hold: up down left right enter esc space w a s d,
//                  n m h tab c b e q f r x z, minus equals lbracket rbracket backslash backspace p o,
//                  num2 num4 num5 num6 num7 num8 num9 (see Keys below)
//   kv:<key>       keyboard by virtual-key code with a real hold (same names)
//   k0:<key>       virtual-key code with scancode 0 — exactly what keybd_event(vk, 0, ...) sent in
//                  the 2026-09-07 test that "proved" P5R ignores synthetic keys
//
// Every step prints a timestamp and whether P5R had focus when it was sent.
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

static class Program
{
    static int _hold = 120, _gap = 350;
    static readonly Stopwatch Clock = Stopwatch.StartNew();
    static ViGEmClient? _client;
    static IXbox360Controller? _pad;

    static readonly Dictionary<string, Xbox360Button> Buttons = new()
    {
        ["a"] = Xbox360Button.A, ["b"] = Xbox360Button.B, ["x"] = Xbox360Button.X, ["y"] = Xbox360Button.Y,
        ["start"] = Xbox360Button.Start, ["back"] = Xbox360Button.Back,
        ["lb"] = Xbox360Button.LeftShoulder, ["rb"] = Xbox360Button.RightShoulder,
        ["ls"] = Xbox360Button.LeftThumb, ["rs"] = Xbox360Button.RightThumb,
        ["up"] = Xbox360Button.Up, ["down"] = Xbox360Button.Down,
        ["left"] = Xbox360Button.Left, ["right"] = Xbox360Button.Right,
    };

    // name -> (scancode, extended, virtual key)
    static readonly Dictionary<string, (ushort sc, bool ext, ushort vk)> Keys = new()
    {
        ["up"] = (0x48, true, 0x26), ["down"] = (0x50, true, 0x28),
        ["left"] = (0x4B, true, 0x25), ["right"] = (0x4D, true, 0x27),
        ["enter"] = (0x1C, false, 0x0D), ["esc"] = (0x01, false, 0x1B), ["space"] = (0x39, false, 0x20),
        ["w"] = (0x11, false, 0x57), ["a"] = (0x1E, false, 0x41), ["s"] = (0x1F, false, 0x53), ["d"] = (0x20, false, 0x44),
        // the game's own keyboard keys (N phone / City, M map, H save, Tab menu, C back …)
        ["n"] = (0x31, false, 0x4E), ["m"] = (0x32, false, 0x4D), ["h"] = (0x23, false, 0x48), ["tab"] = (0x0F, false, 0x09),
        ["c"] = (0x2E, false, 0x43), ["b"] = (0x30, false, 0x42), ["e"] = (0x12, false, 0x45), ["q"] = (0x10, false, 0x51),
        ["f"] = (0x21, false, 0x46), ["r"] = (0x13, false, 0x52), ["x"] = (0x2D, false, 0x58), ["z"] = (0x2C, false, 0x5A),
        // the mod's navigation keys (scanner, route, auto-walk, wall sounds, compass camera)
        ["minus"] = (0x0C, false, 0xBD), ["equals"] = (0x0D, false, 0xBB), ["lbracket"] = (0x1A, false, 0xDB),
        ["rbracket"] = (0x1B, false, 0xDD), ["backslash"] = (0x2B, false, 0xDC), ["backspace"] = (0x0E, false, 0x08),
        ["p"] = (0x19, false, 0x50), ["o"] = (0x18, false, 0x4F),
        ["num2"] = (0x50, false, 0x62), ["num4"] = (0x4B, false, 0x64), ["num5"] = (0x4C, false, 0x65),
        ["num6"] = (0x4D, false, 0x66), ["num7"] = (0x47, false, 0x67), ["num8"] = (0x48, false, 0x68), ["num9"] = (0x49, false, 0x69),
    };

    // ⚠ Unplugging the pad raises the game's own "Connection with device lost" box
    // (PadDisconnectedDialog). So the normal mode is a SERVER that keeps the pad plugged, and
    // every ordinary invocation forwards its tokens to it. Without a server the tool runs the
    // tokens itself and unplugs at the end — only acceptable where that box does no harm.
    const string PipeName = "p5r_paddriver";
    const char Sep = '\u001F';
    static TextWriter _out = Console.Out;

    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "serve") return Serve();

        var forwarded = TryForward(args);
        if (forwarded != null) return forwarded.Value;
        if (args.Length == 1 && args[0] == "quit") { Console.WriteLine("no server running"); return 0; }

        try { return Execute(args); }
        finally
        {
            if (_pad != null)
            {
                Thread.Sleep(300);
                _pad.Disconnect();
                Log("pad unplugged");
            }
            _client?.Dispose();
        }
    }

    static int Execute(string[] args)
    {
        _hold = 120; _gap = 350;
        var steps = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--hold") _hold = int.Parse(args[++i]);
            else if (args[i] == "--gap") _gap = int.Parse(args[++i]);
            else steps.Add(args[i].ToLowerInvariant());
        }
        if (steps.Count == 0) { Log("usage: PadDriver [serve | quit | [--hold ms] [--gap ms] token...]"); return 2; }
        foreach (var s in steps)
            if (!Run(s)) return 1;
        return 0;
    }

    static int? TryForward(string[] args)
    {
        using var c = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
        try { c.Connect(150); } catch (TimeoutException) { return null; }
        var w = new StreamWriter(c) { AutoFlush = true };
        w.WriteLine(string.Join(Sep, args));
        var r = new StreamReader(c);
        string? line;
        while ((line = r.ReadLine()) != null)
        {
            if (line.StartsWith("#rc ")) return int.Parse(line[4..]);
            Console.WriteLine(line);
        }
        return 1;
    }

    static int Serve()
    {
        Pad();
        Log($"serving on pipe '{PipeName}' — the pad stays plugged until 'PadDriver quit'");
        while (true)
        {
            using var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1);
            server.WaitForConnection();
            var reader = new StreamReader(server);
            var writer = new StreamWriter(server) { AutoFlush = true };
            try
            {
                string? line = reader.ReadLine();
                if (line == null) continue;
                var a = line.Split(Sep);
                if (a.Length == 1 && a[0] == "quit")
                {
                    _pad!.Disconnect();
                    writer.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  pad unplugged, server stopping");
                    writer.WriteLine("#rc 0");
                    return 0;
                }
                _out = writer;
                int rc;
                try { rc = Execute(a); }
                catch (Exception e) { Log($"error: {e.GetType().Name}: {e.Message}"); rc = 1; }
                _out = Console.Out;
                writer.WriteLine($"#rc {rc}");
            }
            catch (IOException) { _out = Console.Out; }   // client went away mid-request
        }
    }

    static bool Run(string step)
    {
        if (step == "focus") return WaitFocus();
        if (step == "front") return BringToFront();
        if (step.StartsWith("wait:")) { Thread.Sleep(int.Parse(step[5..])); return true; }
        if (step == "sound") { PlaySound(SoundPath(), IntPtr.Zero, SND_FILENAME | SND_SYNC); Log("sound"); return true; }

        if (step.StartsWith("k:") || step.StartsWith("kv:") || step.StartsWith("k0:"))
        {
            bool byScan = step.StartsWith("k:");
            bool noScan = step.StartsWith("k0:");
            string name = step[(step.IndexOf(':') + 1)..];
            if (!Keys.TryGetValue(name, out var k)) { Log($"unknown key '{name}'"); return false; }
            if (noScan) k = (0, k.ext, k.vk);
            string f = FocusTag();
            SendKey(k, byScan, down: true);
            Thread.Sleep(_hold);
            SendKey(k, byScan, down: false);
            Log($"key {(byScan ? "scan" : noScan ? "vk-noscan" : "vk")}:{name} held {_hold} ms {f}");
            Thread.Sleep(_gap);
            return true;
        }

        // chord:lt+a:300 · chord:lt+rs=0,32767:300 · chord:ls+rs:200 — the triggers first, then the buttons and the right stick
        // (rs=x,y), held together for the ms, let go in the other order: a hand holding the trigger, then pressing (the mod's
        // controller layer, 2026-10-26)
        if (step.StartsWith("chord:"))
        {
            var parts = step[6..].Split(':');
            int ms = parts.Length > 1 ? int.Parse(parts[1]) : _hold;
            var names = parts[0].Split('+');
            var pad = Pad();
            string f = FocusTag();
            bool trig(string n) => n is "lt" or "rt";
            Xbox360Slider slider(string n) => n == "lt" ? Xbox360Slider.LeftTrigger : Xbox360Slider.RightTrigger;
            foreach (var n in names.Where(trig)) pad.SetSliderValue(slider(n), 255);
            if (names.Any(trig)) Thread.Sleep(80);
            foreach (var n in names.Where(n => !trig(n)))
            {
                if (n.StartsWith("rs="))
                {
                    var xy = n[3..].Split(',');
                    pad.SetAxisValue(Xbox360Axis.RightThumbX, short.Parse(xy[0]));
                    pad.SetAxisValue(Xbox360Axis.RightThumbY, short.Parse(xy[1]));
                }
                else if (n.StartsWith("lstick="))   // the LEFT stick held at x,y (chord:ls is its button): walking him while the mod does something
                {
                    var xy = n[7..].Split(',');
                    pad.SetAxisValue(Xbox360Axis.LeftThumbX, short.Parse(xy[0]));
                    pad.SetAxisValue(Xbox360Axis.LeftThumbY, short.Parse(xy[1]));
                }
                else if (Buttons.TryGetValue(n, out var cb)) pad.SetButtonState(cb, true);
                else { Log($"unknown chord part '{n}'"); return false; }
            }
            Thread.Sleep(ms);
            foreach (var n in names.Where(n => !trig(n)))
            {
                if (n.StartsWith("rs=")) { pad.SetAxisValue(Xbox360Axis.RightThumbX, 0); pad.SetAxisValue(Xbox360Axis.RightThumbY, 0); }
                else if (n.StartsWith("lstick=")) { pad.SetAxisValue(Xbox360Axis.LeftThumbX, 0); pad.SetAxisValue(Xbox360Axis.LeftThumbY, 0); }
                else pad.SetButtonState(Buttons[n], false);
            }
            if (names.Any(trig)) Thread.Sleep(80);
            foreach (var n in names.Where(trig)) pad.SetSliderValue(slider(n), 0);
            Log($"pad chord {parts[0]} held {ms} ms {f}");
            Thread.Sleep(_gap);
            return true;
        }

        if (step is "lt" or "rt")
        {
            var pad = Pad();
            string f = FocusTag();
            var slider = step == "lt" ? Xbox360Slider.LeftTrigger : Xbox360Slider.RightTrigger;
            pad.SetSliderValue(slider, 255);
            Thread.Sleep(_hold);
            pad.SetSliderValue(slider, 0);
            Log($"pad {step} held {_hold} ms {f}");
            Thread.Sleep(_gap);
            return true;
        }

        if (Buttons.TryGetValue(step, out var b))
        {
            var pad = Pad();
            string f = FocusTag();
            pad.SetButtonState(b, true);
            Thread.Sleep(_hold);
            pad.SetButtonState(b, false);
            Log($"pad {step} held {_hold} ms {f}");
            Thread.Sleep(_gap);
            return true;
        }

        Log($"unknown step '{step}'");
        return false;
    }

    // Plugged on first use; the game needs a moment to notice a new XInput device.
    static IXbox360Controller Pad()
    {
        if (_pad != null) return _pad;
        _client = new ViGEmClient();
        _pad = _client.CreateXbox360Controller();
        _pad.Connect();
        Log($"pad plugged (user index {SafeIndex(_pad)}), settling 1500 ms");
        Thread.Sleep(1500);
        return _pad;
    }

    static string SafeIndex(IXbox360Controller p)
    {
        try { return p.UserIndex.ToString(); } catch (Exception e) { return "? " + e.GetType().Name; }
    }

    static bool WaitFocus()
    {
        Log("waiting for P5R to be in front...");
        var until = Clock.ElapsedMilliseconds + 120_000;
        while (Clock.ElapsedMilliseconds < until)
        {
            if (GameFocused()) { Log("P5R is in front"); return true; }
            Thread.Sleep(100);
        }
        Log("gave up: P5R never came to the front");
        return false;
    }

    // Windows refuses SetForegroundWindow from a process that is not in front. Attaching our
    // input queue to the current foreground thread lifts that for the duration of the call.
    static bool BringToFront()
    {
        IntPtr game = GameWindow();
        if (game == IntPtr.Zero) { Log("front: no P5R window"); return false; }
        if (IsIconic(game)) ShowWindow(game, SW_RESTORE);
        for (int attempt = 0; attempt < 5 && !GameFocused(); attempt++)
        {
            IntPtr fg = GetForegroundWindow();
            uint fgThread = GetWindowThreadProcessId(fg, out _);
            uint me = GetCurrentThreadId();
            bool attached = fgThread != 0 && fgThread != me && AttachThreadInput(me, fgThread, true);
            BringWindowToTop(game);
            SetForegroundWindow(game);
            if (attached) AttachThreadInput(me, fgThread, false);
            Thread.Sleep(300);
        }
        bool ok = GameFocused();
        Log(ok ? "front: P5R is in front" : "front: FAILED to bring P5R to the front");
        return ok;
    }

    static IntPtr GameWindow()
    {
        foreach (var p in Process.GetProcessesByName("P5R"))
            using (p) if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle;
        return IntPtr.Zero;
    }

    static string FocusTag() => GameFocused() ? "[focused]" : "[NOT FOCUSED]";

    static bool GameFocused()
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        GetWindowThreadProcessId(fg, out uint pid);
        foreach (var p in Process.GetProcessesByName("P5R"))
            using (p) if (p.Id == pid) return true;
        return false;
    }

    static void SendKey((ushort sc, bool ext, ushort vk) k, bool byScan, bool down)
    {
        uint flags = down ? 0u : KEYEVENTF_KEYUP;
        if (k.ext) flags |= KEYEVENTF_EXTENDEDKEY;
        if (byScan) flags |= KEYEVENTF_SCANCODE;
        var ki = new KEYBDINPUT { wVk = byScan ? (ushort)0 : k.vk, wScan = k.sc, dwFlags = flags };
        var inp = new INPUT { type = 1, u = new INPUTUNION { ki = ki } };
        uint sent = SendInput(1, new[] { inp }, Marshal.SizeOf<INPUT>());
        if (sent != 1) Log($"SendInput returned {sent}, error {Marshal.GetLastWin32Error()}");
    }

    static string SoundPath()
    {
        // tools\PadDriver\bin\<cfg>\<tfm>\ -> database\sounds
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            var p = Path.Combine(dir, "sounds", "beaconReach.wav");
            if (File.Exists(p)) return p;
            dir = Path.GetDirectoryName(dir.TrimEnd('\\'));
        }
        return "";
    }

    static void Log(string m) => _out.WriteLine($"{DateTime.Now:HH:mm:ss.fff}  {m}");

    const uint KEYEVENTF_EXTENDEDKEY = 0x1, KEYEVENTF_KEYUP = 0x2, KEYEVENTF_SCANCODE = 0x8;
    const uint SND_SYNC = 0x0, SND_FILENAME = 0x20000;

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)]
    struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type; public INPUTUNION u; }

    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool PlaySound(string sound, IntPtr mod, uint flags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    const int SW_RESTORE = 9;
}
