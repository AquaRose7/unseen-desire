# Press one key by virtual-key + scancode (for keys PadDriver does not know yet, e.g. Numpad 1),
# after PadDriver has put the game in front. Usage: powershell -File sendkey.ps1 0x61 0x4F
param([string]$Vk = "0x61", [string]$Scan = "0x4F")
$pd = Join-Path $PSScriptRoot "PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
& $pd front | Out-Null
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class K {
  [StructLayout(LayoutKind.Sequential)] public struct KI { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Explicit, Size = 40)] public struct IN { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KI ki; }
  [DllImport("user32.dll")] public static extern uint SendInput(uint n, IN[] i, int size);
  public static void Press(ushort vk, ushort scan) {
    var d = new IN { type = 1, ki = new KI { vk = vk, scan = scan } };
    var u = new IN { type = 1, ki = new KI { vk = vk, scan = scan, flags = 2 } };
    SendInput(1, new[] { d }, Marshal.SizeOf(typeof(IN)));
    System.Threading.Thread.Sleep(120);
    SendInput(1, new[] { u }, Marshal.SizeOf(typeof(IN)));
  }
}
"@
[K]::Press([Convert]::ToUInt16($Vk, 16), [Convert]::ToUInt16($Scan, 16))
