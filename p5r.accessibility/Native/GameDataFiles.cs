using System.Text.Json;
using CriFsV2Lib;
using CriFsV2Lib.Definitions;
using CriFsV2Lib.Definitions.Structs;
using CriFsV2Lib.Utilities.Parsing;

namespace p5r.accessibility.Native;

/// <summary>
/// THE GAME DATA the navigation reads (the scanner, the Palace maps, cover, loot, Mementos — the release picture §1.1), extracted
/// from the player's OWN game (CPK\BASE.CPK and EVERY language CPK beside it - EN.CPK, FR.CPK ... JP, KR, SC, TC: Steam installs the one
/// of the game's language, 2026-12-10, <see cref="GameLanguage"/>) into the mod's GameData folder, each language in its own folder
/// (GameData\FR\FIELD\FTD ...; readers take <see cref="LanguageFolder(string)"/>): nothing of the game is shipped. ONE list,
/// shared by the mod (a manual install extracts on its first start) and the installer (it extracts at install; the file is
/// linked into installer\P5RAccessInstaller). Only these folders, by directory and extension (2,809 files, ~764 MB, byte for
/// byte the full extraction's). P5R's compressed entries are encrypted: CriFs's P5R decryption (a null decryptor is a hard
/// crash).
/// READY = the stamp (extracted.json: these rules and the CPKs' sizes and times) says it is this game's — a folder alone is not:
/// an extraction cut short, or one the game's update made old, is extracted again (review, 2026-10-29). It is written into
/// GameData.tmp and renamed GameData only when complete. A GameData that is a LINK (the developer's, to a full extraction) is
/// ready when it has the files, and is never extracted into, replaced or deleted.
/// Plain C# 10 (the mod's language version).
/// </summary>
public static class GameDataFiles
{
    public const string Folder = "GameData";
    public const string StampFile = "extracted.json";
    public const int RulesVersion = 3;   // 2: + EN\INIT\MYPTABLE.BIN; 3: every language CPK, not EN alone
    public const long ApproxBytes = 800L * 1024 * 1024;

    /// <summary>A rule's CPK "*" = every language CPK present (<see cref="GameLanguage.Codes"/>).</summary>
    private const string AnyLanguage = "*";

    /// <summary>(CPK, its directory inside, the extension or file name, null = every file).</summary>
    private static readonly (string Cpk, string Dir, string? Ext)[] Rules =
    {
        ("BASE", "FIELD/DATA", ".FBN"),
        ("BASE", "FIELD/KF_EVENT/DATA", ".FBN"),
        ("BASE", "FIELD/KF_EVENT/HIT", ".HTB"),
        ("BASE", "FIELD/HIT", ".HTB"),
        ("BASE", "FIELD/OBJECT_HIT", ".HTB"),
        ("BASE", "FIELD/OBJECT", ".OBL"),
        ("BASE", "FIELD/FTD", null),
        ("BASE", "FIELD/PANEL/ROADMAP", ".DDS"),
        ("BASE", "FIELD/PANEL/ROADMAP", ".BIN"),
        (AnyLanguage, "FIELD/FTD", null),
        (AnyLanguage, "FIELD/PANEL/ROADMAP", ".TBL"),
        (AnyLanguage, "INIT", "MYPTABLE.BIN"),          // the Thieves Den's names
    };

    /// <summary>The language CPKs beside the game (normally the one Steam installed), as codes, in <see cref="GameLanguage.Codes"/>' order.</summary>
    public static string[] LanguageCpksIn(string gameDir)
        => GameLanguage.Codes.Where(c => File.Exists(Path.Combine(gameDir, "CPK", c + ".CPK"))).ToArray();

    public static string StampOf(string gameDir)
    {
        string[] languages = LanguageCpksIn(gameDir);
        var parts = new[] { "BASE" }.Concat(languages).Select(c => new FileInfo(Path.Combine(gameDir, "CPK", c + ".CPK")))
                                    .Select(f => f.Exists ? $"{f.Name}:{f.Length}:{f.LastWriteTimeUtc.Ticks}" : $"{f.Name}:missing");
        return $"v{StampVersion(languages)}|" + string.Join("|", parts);
    }

    /// <summary>An English-only game is extracted by these rules exactly as by version 2's (the same files, the same GameData\EN layout):
    /// it keeps version 2's stamp, so the installers players already have (version 2 compiled in; an installer is never downloaded
    /// again) and this mod agree, and neither extracts it again at each update (review, 2026-12-11).</summary>
    public static int StampVersion(string[] languages) => languages.Length == 1 && languages[0] == "EN" ? 2 : RulesVersion;   // lang: id

    /// <summary>The extracted data of the game's language: &lt;root&gt;\&lt;code&gt; when it is there, else the first language folder present
    /// (English first); &lt;root&gt;\EN when none is.</summary>
    public static string LanguageFolder(string root, string code)
    {
        string own = Path.Combine(root, code);
        if (Directory.Exists(own)) return own;
        foreach (string c in GameLanguage.Codes)
            if (Directory.Exists(Path.Combine(root, c))) return Path.Combine(root, c);
        return Path.Combine(root, "EN");
    }

    public static string LanguageFolder(string root) => LanguageFolder(root, GameLanguage.Code);

    /// <summary>The folder is a link (a junction or a symbolic link).</summary>
    public static bool IsLink(string dir)
    {
        try { return Directory.Exists(dir) && new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint); }
        catch (Exception) { return false; }
    }

    /// <summary>The mod's GameData was extracted from this game by these rules (the stamp) — or is a developer's link with files.</summary>
    public static bool Ready(string modDir, string gameDir)
    {
        string own = Path.Combine(modDir, Folder);
        if (IsLink(own)) return Directory.Exists(Path.Combine(own, "BASE", "FIELD", "DATA"));
        try
        {
            string p = Path.Combine(own, StampFile);
            return File.Exists(p) && JsonDocument.Parse(File.ReadAllText(p)).RootElement.GetProperty("stamp").GetString() == StampOf(gameDir);
        }
        catch (Exception) { return false; }
    }

    /// <summary>Extracts every wanted file into &lt;modDir&gt;\GameData.tmp, then makes it &lt;modDir&gt;\GameData; <paramref name="progress"/>
    /// (what, percent) as it goes. Throws when a CPK is missing or the GameData is a link.</summary>
    public static int Extract(string modDir, string gameDir, Action<string>? log, Action<string, int>? progress, CancellationToken ct)
    {
        string own = Path.Combine(modDir, Folder), tmp = own + ".tmp";
        if (IsLink(own)) throw new InvalidOperationException($"{own} is a link to another folder: it is left as it is.");
        string[] languages = LanguageCpksIn(gameDir);
        if (!File.Exists(Path.Combine(gameDir, "CPK", "BASE.CPK")))
            throw new FileNotFoundException($"The game's BASE.CPK was not found in {Path.Combine(gameDir, "CPK")}. Check the game's files in Steam.");
        if (languages.Length == 0)
            throw new FileNotFoundException($"No language file of the game (EN.CPK, FR.CPK, JP.CPK ...) was found in {Path.Combine(gameDir, "CPK")}. Check the game's files in Steam.");
        if (Directory.Exists(tmp)) Directory.Delete(tmp, recursive: true);   // an extraction cut short before
        var decrypt = CriFsLib.Instance.GetKnownDecryptionFunction(KnownDecryptionFunction.P5R);
        int written = 0;
        foreach (var cpk in new[] { "BASE" }.Concat(languages))
        {
            string path = Path.Combine(gameDir, "CPK", cpk + ".CPK");
            log?.Invoke($"Reading the game's {cpk}.CPK ...");   // lang: id (the log; the installer's window is English)
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            CpkFile[] files = CpkHelper.GetFilesFromStream(fs);
            var wanted = files.Where(f => Wanted(cpk, f.Directory ?? "", f.FileName ?? "")).ToArray();
            for (int i = 0; i < wanted.Length; i++)
            {
                ct.ThrowIfCancellationRequested();
                var f = wanted[i];
                string rel = Path.Combine(cpk, (f.Directory ?? "").Replace('/', '\\'), f.FileName ?? "");
                string dest = Path.Combine(tmp, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                var local = f;
                using (var rental = CpkHelper.ExtractFile(in local, fs, decrypt))
                    File.WriteAllBytes(dest, rental.Span.ToArray());
                written++;
                progress?.Invoke($"Extracting the game data from {cpk}.CPK", (i + 1) * 100 / Math.Max(1, wanted.Length));   // lang: id (the log; the installer's window is English)
            }
        }
        File.WriteAllText(Path.Combine(tmp, StampFile), JsonSerializer.Serialize(new { stamp = StampOf(gameDir), files = written }));
        if (Directory.Exists(own)) Directory.Delete(own, recursive: true);   // an old or partial one (a link was refused above)
        Directory.Move(tmp, own);
        return written;
    }

    /// <summary>A CPK's file is extracted: a rule of that CPK, or a language rule ("*") when the CPK is one of the nine languages.</summary>
    internal static bool Wanted(string cpk, string dir, string name)
    {
        dir = dir.Replace('\\', '/').Trim('/');
        bool language = Array.IndexOf(GameLanguage.Codes, cpk) >= 0;
        foreach (var r in Rules)
            if ((r.Cpk == cpk || (r.Cpk == AnyLanguage && language)) && string.Equals(dir, r.Dir, StringComparison.OrdinalIgnoreCase)
                && (r.Ext == null || name.EndsWith(r.Ext, StringComparison.OrdinalIgnoreCase)))
                return true;
        return false;
    }
}
