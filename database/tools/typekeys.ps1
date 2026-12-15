# typekeys.ps1 "<text>" — bring P5R to the front (PadDriver front) and type the text as real key presses (letters, digits,
# space; "<" = Backspace, ">" = Enter). Only when Haru is away (it takes the front window).
param([string]$Text = "Ren")
$pd = "C:\Program Files (x86)\Steam\steamapps\common\P5R\Persona 5 Royal Access\database\tools\PadDriver\bin\Release\net9.0-windows\PadDriver.exe"
& $pd front | Out-Null
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class T {
  [StructLayout(LayoutKind.Sequential)] public struct KI { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
  [StructLayout(LayoutKind.Explicit, Size = 40)] public struct IN { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KI ki; }
  [DllImport("user32.dll")] public static extern uint SendInput(uint n, IN[] i, int size);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
  public static void Key(ushort vk, bool shift) {
    int sz = Marshal.SizeOf(typeof(IN));
    if (shift) SendInput(1, new[] { new IN { type = 1, ki = new KI { vk = 0x10, scan = 0x2A } } }, sz);
    ushort scan = (ushort)MapVirtualKey(vk, 0);
    SendInput(1, new[] { new IN { type = 1, ki = new KI { vk = vk, scan = scan } } }, sz);
    System.Threading.Thread.Sleep(90);
    SendInput(1, new[] { new IN { type = 1, ki = new KI { vk = vk, scan = scan, flags = 2 } } }, sz);
    if (shift) SendInput(1, new[] { new IN { type = 1, ki = new KI { vk = 0x10, scan = 0x2A, flags = 2 } } }, sz);
    System.Threading.Thread.Sleep(160);
  }
}
"@
foreach ($c in $Text.ToCharArray()) {
  if ($c -eq '<') { [T]::Key(0x08, $false); continue }
  if ($c -eq '>') { [T]::Key(0x0D, $false); continue }
  if ($c -eq ' ') { [T]::Key(0x20, $false); continue }
  $up = [char]::IsUpper($c)
  [T]::Key([uint16][char]::ToUpper($c), $up)
}
