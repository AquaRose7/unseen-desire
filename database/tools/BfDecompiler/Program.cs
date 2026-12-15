using System;
using System.IO;
using System.Reflection;
using AtlusScriptLibrary.FlowScriptLanguage;
using AtlusScriptLibrary.FlowScriptLanguage.Decompiler;
using AtlusScriptLibrary.Common.Libraries;
using AtlusScriptLibrary.Common.Text.Encodings;

// Resolve AtlusScriptLibrary's dependencies at runtime from the BfEmulator
// folder. The library was built expecting its sibling DLLs next to itself.
const string BfEmuDir = @"D:\H I O\persona 5 royal mods\Mods\reloaded.universal.fileemulationframework.bf";
AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
{
    var name = new AssemblyName(e.Name).Name;
    var candidate = Path.Combine(BfEmuDir, name + ".dll");
    if (File.Exists(candidate))
        return Assembly.LoadFrom(candidate);
    return null;
};

// --encoding <table stem> (2026-12-10, all the game's languages): the font table of the file's language (P5R_EFIGS, P5R_Japanese,
// P5R_CHS, P5R_CHT, P5R_Korean), read from the repo's database\charsets - the tables the mod itself decodes with.
var positional = new System.Collections.Generic.List<string>();
string? encodingName = null;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--encoding" && i + 1 < args.Length) encodingName = args[++i];
    else positional.Add(args[i]);
}
if (positional.Count < 1)
{
    Console.WriteLine("Usage: BfDecompiler <input.bf> [output.flow] [--encoding <table stem>]");
    return 1;
}

string inputPath = positional[0];
string outputPath = positional.Count > 1 ? positional[1] : Path.ChangeExtension(inputPath, ".flow");

// AtlusEncoding's property name varies across forks (P4, P4G, Persona4, etc.).
// Probe via reflection so we don't have to hard-code one and miss.
AtlusEncoding? encoding = null;
if (encodingName != null)
{
    AtlusEncoding.SetCharsetDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "charsets")));
    encoding = AtlusEncoding.Create(encodingName);
    Console.WriteLine($"  encoding: {encodingName} (database\\charsets)");
}
foreach (var name in encoding != null ? Array.Empty<string>() : new[] { "Persona5RoyalEFIGS", "Persona5Royal", "P5R", "Persona5", "P5", "P4G", "Persona4Golden", "P4", "Persona4" })
{
    var prop = typeof(AtlusEncoding).GetProperty(name, BindingFlags.Public | BindingFlags.Static);
    if (prop != null)
    {
        encoding = prop.GetValue(null) as AtlusEncoding;
        if (encoding != null) { Console.WriteLine($"  encoding: AtlusEncoding.{name}"); break; }
    }
    var field = typeof(AtlusEncoding).GetField(name, BindingFlags.Public | BindingFlags.Static);
    if (field != null)
    {
        encoding = field.GetValue(null) as AtlusEncoding;
        if (encoding != null) { Console.WriteLine($"  encoding: AtlusEncoding.{name}"); break; }
    }
}
if (encoding == null)
{
    Console.WriteLine("  no matching AtlusEncoding property found; listing what's there:");
    foreach (var p in typeof(AtlusEncoding).GetProperties(BindingFlags.Public | BindingFlags.Static))
        Console.WriteLine($"    prop: {p.Name}: {p.PropertyType.Name}");
    foreach (var f in typeof(AtlusEncoding).GetFields(BindingFlags.Public | BindingFlags.Static))
        Console.WriteLine($"    field: {f.Name}: {f.FieldType.Name}");
    return 3;
}

Console.WriteLine($"Loading {inputPath} ...");
var script = FlowScript.FromFile(inputPath, encoding);
Console.WriteLine($"  procedures: {script.Procedures.Count}");
Console.WriteLine($"  message count: {script.MessageScript?.Dialogs.Count ?? 0}");

// Pick a P4G library so the decompiler resolves function names + message
// constants. Try common spellings.
Library? library = null;
foreach (var libName in new[] { "Persona5Royal", "P5R", "Persona5", "Persona4Golden", "P4G", "Persona4" })
{
    try
    {
        library = LibraryLookup.GetLibrary(libName);
        if (library != null)
        {
            Console.WriteLine($"  using library: {libName}");
            break;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  library lookup '{libName}' failed: {ex.Message}");
    }
}

Console.WriteLine($"Decompiling to {outputPath} ...");
var decompiler = new FlowScriptDecompiler();
decompiler.SumBits = true;
decompiler.Library = library;

if (!decompiler.TryDecompile(script, outputPath))
{
    Console.WriteLine("Decompilation FAILED.");
    return 2;
}

var fi = new FileInfo(outputPath);
Console.WriteLine($"Wrote {fi.Length:N0} bytes to {outputPath}");
return 0;
