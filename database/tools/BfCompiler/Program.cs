using System;
using System.IO;
using System.Reflection;
using AtlusScriptLibrary.Common.Libraries;
using AtlusScriptLibrary.Common.Logging;
using AtlusScriptLibrary.Common.Text.Encodings;
using AtlusScriptLibrary.FlowScriptLanguage;
using AtlusScriptLibrary.FlowScriptLanguage.Compiler;

// Compile a FlowScript (.flow, with its import("x.msg")) into a P5R .BF — the game's own format for its tutorials
// (Version 3, big-endian; the mod tutorial, RE_FINDINGS §81). BfDecompiler's twin: the same AtlusScriptLibrary, loaded
// from the installed BF emulator.
const string BfEmuDir = @"D:\H I O\persona 5 royal mods\Mods\reloaded.universal.fileemulationframework.bf";
AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
{
    var candidate = Path.Combine(BfEmuDir, new AssemblyName(e.Name).Name + ".dll");
    return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
};

// --encoding <table stem> (2026-12-10, all the game's languages): the font table of the script's language, read from the repo's
// database\charsets (the mod's own tables); without it P5R_EFIGS, as before.
var positional = new System.Collections.Generic.List<string>();
string encodingName = "P5R_EFIGS";
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--encoding" && i + 1 < args.Length) encodingName = args[++i];
    else positional.Add(args[i]);
}
if (positional.Count < 2)
{
    Console.WriteLine("Usage: BfCompiler <input.flow> <output.bf> [--encoding <table stem>]");
    return 1;
}
AtlusEncoding.SetCharsetDirectory(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "charsets")));
return Run(positional[0], positional[1], AtlusEncoding.Create(encodingName));

static int Run(string input, string output, AtlusEncoding encoding)
{
    var compiler = new FlowScriptCompiler(FormatVersion.Version3BigEndian)
    {
        Library = LibraryLookup.GetLibrary("P5R"),
        Encoding = encoding,
        EnableProcedureTracing = false,   // on by default: a PUTS on every entry and exit
    };
    compiler.AddListener(new ConsoleLogListener(true, LogLevel.Warning | LogLevel.Error | LogLevel.Fatal));
    using var source = File.OpenRead(Path.GetFullPath(input));
    if (!compiler.TryCompile(source, out FlowScript script))
    {
        Console.WriteLine("Compile FAILED.");
        return 2;
    }
    script.ToFile(output);
    Console.WriteLine($"Wrote {new FileInfo(output).Length:N0} bytes to {output}");
    return 0;
}
