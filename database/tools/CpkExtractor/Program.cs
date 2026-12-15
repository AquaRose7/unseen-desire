using System;
using System.IO;
using System.Linq;
using CriFsV2Lib;
using CriFsV2Lib.Definitions;
using CriFsV2Lib.Definitions.Structs;
using CriFsV2Lib.Utilities.Parsing;

if (args.Length < 1)
{
    Console.WriteLine("Usage: CpkExtractor <input.cpk> [output_dir] [pattern]");
    Console.WriteLine("  pattern: optional case-insensitive substring filter for paths");
    Console.WriteLine();
    Console.WriteLine("Special: --list <input.cpk> [pattern]");
    Console.WriteLine("  list files only (no extraction)");
    return 1;
}

bool listOnly = false;
int argIdx = 0;
if (args[0] == "--list")
{
    listOnly = true;
    argIdx = 1;
    if (args.Length < 2)
    {
        Console.WriteLine("--list needs a CPK path.");
        return 1;
    }
}

string cpkPath = args[argIdx];
string outDir = !listOnly && args.Length > argIdx + 1 ? args[argIdx + 1] : Path.ChangeExtension(cpkPath, "_extracted");
string? pattern = (listOnly ? (args.Length > 2 ? args[2] : null) : (args.Length > argIdx + 2 ? args[argIdx + 2] : null))?.ToLowerInvariant();

if (!File.Exists(cpkPath))
{
    Console.WriteLine($"CPK not found: {cpkPath}");
    return 2;
}

Console.WriteLine($"CPK:     {cpkPath}");
if (!listOnly) Console.WriteLine($"Output:  {outDir}");
if (pattern != null) Console.WriteLine($"Filter:  '{pattern}'");

// P5R's CRILAYLA-compressed entries are encrypted; extracting them without this
// crashes CriLayla.Decompress with an AccessViolation (measured 2026-08-05).
InPlaceDecryptionFunction P5RDecrypt =
    CriFsLib.Instance.GetKnownDecryptionFunction(KnownDecryptionFunction.P5R);

using var fs = new FileStream(cpkPath, FileMode.Open, FileAccess.Read, FileShare.Read);
Console.WriteLine("Reading CPK directory...");
CpkFile[] files = CpkHelper.GetFilesFromStream(fs);
Console.WriteLine($"  {files.Length:N0} entries");

long total = 0, written = 0, skipped = 0;
foreach (var f in files)
{
    string dir = f.Directory ?? "";
    string name = f.FileName ?? "";
    string rel = Path.Combine(dir, name).Replace('/', Path.DirectorySeparatorChar);

    if (pattern != null && !rel.ToLowerInvariant().Contains(pattern))
    {
        skipped++;
        continue;
    }

    if (listOnly)
    {
        Console.WriteLine($"  {f.FileSize,12:N0}  {rel}");
        total++;
        continue;
    }

    string outPath = Path.Combine(outDir, rel);
    Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);

    var localFile = f;
    using var rental = CpkHelper.ExtractFile(ref localFile, fs, P5RDecrypt);
    File.WriteAllBytes(outPath, rental.Span.ToArray());

    written++;
    total += f.FileSize;
    if (written % 100 == 0 || written < 20)
        Console.WriteLine($"  [{written}/{files.Length - skipped}] {rel} ({f.FileSize:N0} bytes)");
}

Console.WriteLine();
if (listOnly)
    Console.WriteLine($"Listed {total:N0} entries.");
else
    Console.WriteLine($"Extracted {written:N0} files, {total:N0} bytes total. Skipped {skipped:N0}.");
return 0;
