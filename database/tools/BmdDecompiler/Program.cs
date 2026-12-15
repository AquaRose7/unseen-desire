using System;
using System.IO;
using System.Reflection;
using AtlusScriptLibrary.MessageScriptLanguage;
using AtlusScriptLibrary.Common.Libraries;
using AtlusScriptLibrary.Common.Text.Encodings;

// Resolve AtlusScriptLibrary's siblings from the BfEmulator mod folder
// (same trick BfDecompiler uses).
const string BfEmuDir = @"D:\H I O\persona 5 royal mods\Mods\reloaded.universal.fileemulationframework.bf";
AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
{
    var name = new AssemblyName(e.Name).Name;
    var candidate = Path.Combine(BfEmuDir, name + ".dll");
    if (File.Exists(candidate))
        return Assembly.LoadFrom(candidate);
    return null;
};

if (args.Length < 1)
{
    Console.WriteLine("Usage: BmdDecompiler <input.bmd> [output.msg]");
    return 1;
}

string inputPath = args[0];
string outputPath = args.Length > 1 ? args[1] : Path.ChangeExtension(inputPath, ".msg");

// Resolve P5R encoding first (this copy of the tool lives in the P5R Access
// project); fall back to P4 names so the tool still works on old test files.
AtlusEncoding? encoding = null;
foreach (var name in new[] { "Persona5RoyalEFIGS", "Persona5Royal", "P5R", "Persona5", "P5", "P4G", "Persona4Golden", "P4", "Persona4" })
{
    var prop = typeof(AtlusEncoding).GetProperty(name, BindingFlags.Public | BindingFlags.Static);
    if (prop != null)
    {
        encoding = prop.GetValue(null) as AtlusEncoding;
        if (encoding != null) { Console.WriteLine($"  encoding: AtlusEncoding.{name}"); break; }
    }
}
if (encoding == null) { Console.WriteLine("  no P4G/Persona4 encoding found"); return 3; }

Console.WriteLine($"Loading {inputPath} ...");

// If the file starts with the BMD magic directly (extracted from a P4G .arc
// container, which strips the 8-byte file-level prefix), reattach a synthetic
// prefix so AtlusScriptLibrary's BinaryModel reader can parse it. Same trick
// the BF-side tool uses.
byte[] rawBytes = File.ReadAllBytes(inputPath);
if (rawBytes.Length >= 4 && rawBytes[0] == 'M' && rawBytes[1] == 'S' && rawBytes[2] == 'G' && rawBytes[3] == '1')
{
    Console.WriteLine($"  bare MSG1 detected — prepending 8-byte file header");
    var withHdr = new byte[rawBytes.Length + 8];
    BitConverter.GetBytes((uint)0).CopyTo(withHdr, 0);
    BitConverter.GetBytes((uint)(rawBytes.Length + 8)).CopyTo(withHdr, 4);
    Array.Copy(rawBytes, 0, withHdr, 8, rawBytes.Length);
    rawBytes = withHdr;
}
using var ms = new MemoryStream(rawBytes);
var script = MessageScript.FromStream(ms, FormatVersion.Detect, encoding);
Console.WriteLine($"  dialogs: {script.Dialogs.Count}");
Console.WriteLine($"  version: {script.FormatVersion}");

Library? library = null;
foreach (var libName in new[] { "Persona5Royal", "P5R", "Persona5", "Persona4Golden", "P4G", "Persona4" })
{
    try
    {
        library = LibraryLookup.GetLibrary(libName);
        if (library != null) { Console.WriteLine($"  using library: {libName}"); break; }
    }
    catch { }
}

Console.WriteLine($"Decompiling to {outputPath} ...");
using var sw = new StreamWriter(outputPath);

// AtlusScriptLibrary's MessageScriptDecompiler null-derefs in WriteHeaderComment
// when no input-file metadata is wired up. Skip its high-level Decompile() and
// dump each dialog directly. We just want the readable strings (item names +
// descriptions) — fancy AST features are unnecessary for asset extraction.
foreach (var dialog in script.Dialogs)
{
    sw.WriteLine($"[{dialog.Kind} {dialog.Name}]");
    if (dialog is MessageDialog md)
    {
        for (int pageIdx = 0; pageIdx < md.Pages.Count; pageIdx++)
        {
            var page = md.Pages[pageIdx];
            sw.WriteLine($"  page {pageIdx}:");
            foreach (var token in page.Tokens)
            {
                // StringToken has .Value; other tokens (functions, codes) we print as their ToString
                sw.WriteLine($"    {token}");
            }
        }
    }
    else if (dialog is SelectionDialog sd)
    {
        for (int optIdx = 0; optIdx < sd.Options.Count; optIdx++)
        {
            var opt = sd.Options[optIdx];
            sw.WriteLine($"  option {optIdx}:");
            foreach (var token in opt.Tokens)
                sw.WriteLine($"    {token}");
        }
    }
    sw.WriteLine();
}
sw.Flush();

var fi = new FileInfo(outputPath);
Console.WriteLine($"Wrote {fi.Length:N0} bytes to {outputPath}");
return 0;
