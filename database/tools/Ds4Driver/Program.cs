// A VIRTUAL PLAYSTATION PAD for testing what the mod does with a pad the game reads through DirectInput (RE_FINDINGS §113; PadDriver is the Xbox one). ViGEmBus presents a DualShock 4;
// with a product id it can claim to be another pad: 0CE6 is the DualSense's, which is not in the game's list, so the game opens it with no row of buttons.
// Plug it BEFORE the game starts: the game only polls a pad it enumerated.
//   Ds4Driver.exe serve [productIdHex]     keep it plugged (a background command)
//   Ds4Driver.exe l2+triangle:300          held together for the ms; l2 / r2 first, let go last
//   Ds4Driver.exe ls=128,0:800             the left stick held at x,y (bytes, 128 the centre, y 0 is up); also rs=x,y; dpad=up / down / left / right
//   Ds4Driver.exe quit                     unplug and stop
using System.IO.Pipes;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;

internal static class Program
{
    private const string PipeName = "Ds4Driver";

    private static readonly Dictionary<string, DualShock4Button> Buttons = new()
    {
        ["cross"] = DualShock4Button.Cross, ["circle"] = DualShock4Button.Circle, ["square"] = DualShock4Button.Square, ["triangle"] = DualShock4Button.Triangle,
        ["l1"] = DualShock4Button.ShoulderLeft, ["r1"] = DualShock4Button.ShoulderRight, ["l3"] = DualShock4Button.ThumbLeft, ["r3"] = DualShock4Button.ThumbRight,
        ["options"] = DualShock4Button.Options, ["share"] = DualShock4Button.Share,
    };

    private static int Main(string[] args)
    {
        if (args.Length >= 1 && args[0] == "serve") return Serve(args.Length > 1 ? Convert.ToUInt16(args[1], 16) : (ushort)0x05C4);
        var client = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
        try { client.Connect(1500); }
        catch (TimeoutException) { Console.WriteLine("no server: Ds4Driver serve first"); return 2; }
        var writer = new StreamWriter(client) { AutoFlush = true };
        var reader = new StreamReader(client);
        foreach (string token in args)
        {
            writer.WriteLine(token);
            Console.WriteLine(reader.ReadLine());
        }
        return 0;
    }

    private static int Serve(ushort product)
    {
        using var vigem = new ViGEmClient();
        var pad = vigem.CreateDualShock4Controller(0x054C, product);
        pad.Connect();
        Console.WriteLine($"plugged: VID 054C PID {product:X4}");
        while (true)
        {
            // a client that goes away breaks the pipe under the reader and the writer: the next client gets a new one, the pad stays plugged
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, 1);
                server.WaitForConnection();
                var reader = new StreamReader(server);
                var writer = new StreamWriter(server) { AutoFlush = true };
                string? token;
                while ((token = reader.ReadLine()) != null)
                {
                    if (token == "quit") { writer.WriteLine("unplugging"); pad.Disconnect(); return 0; }
                    try { writer.WriteLine(Press(pad, token)); }
                    catch (Exception e) when (e is not IOException) { writer.WriteLine($"{token}: {e.GetType().Name} {e.Message}"); }
                }
            }
            catch (IOException) { }
        }
    }

    private static string Press(IDualShock4Controller pad, string token)
    {
        var parts = token.Split(':');
        int ms = parts.Length > 1 ? int.Parse(parts[1]) : 200;
        var names = parts[0].Split('+');
        bool Trig(string n) => n is "l2" or "r2";
        void Trigger(string n, bool on)
        {
            pad.SetButtonState(n == "l2" ? DualShock4Button.TriggerLeft : DualShock4Button.TriggerRight, on);
            pad.SetSliderValue(n == "l2" ? DualShock4Slider.LeftTrigger : DualShock4Slider.RightTrigger, on ? (byte)255 : (byte)0);
        }
        void Rest(string n, bool on)
        {
            if (n.StartsWith("ls=") || n.StartsWith("rs="))
            {
                var xy = n[3..].Split(',');
                byte x = on ? byte.Parse(xy[0]) : (byte)128, y = on ? byte.Parse(xy[1]) : (byte)128;
                pad.SetAxisValue(n[0] == 'l' ? DualShock4Axis.LeftThumbX : DualShock4Axis.RightThumbX, x);
                pad.SetAxisValue(n[0] == 'l' ? DualShock4Axis.LeftThumbY : DualShock4Axis.RightThumbY, y);
            }
            else if (n.StartsWith("dpad="))
                pad.SetDPadDirection(!on ? DualShock4DPadDirection.None : n[5..] switch
                {
                    "up" => DualShock4DPadDirection.North, "down" => DualShock4DPadDirection.South, "left" => DualShock4DPadDirection.West, "right" => DualShock4DPadDirection.East,
                    _ => throw new ArgumentException(n),
                });
            else pad.SetButtonState(Buttons[n], on);
        }
        foreach (var n in names.Where(Trig)) Trigger(n, true);
        if (names.Any(Trig)) Thread.Sleep(80);
        foreach (var n in names.Where(n => !Trig(n))) Rest(n, true);
        Thread.Sleep(ms);
        foreach (var n in names.Where(n => !Trig(n))) Rest(n, false);
        if (names.Any(Trig)) Thread.Sleep(80);
        foreach (var n in names.Where(Trig)) Trigger(n, false);
        Thread.Sleep(100);
        return $"{token}: done";
    }
}
