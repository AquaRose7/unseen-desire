using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Win32;

namespace P5RAccessInstaller;

/// <summary>
/// What Reloaded II and the mod need from Windows: Microsoft's .NET 9 Desktop Runtime (x64; the mod and Reloaded's launcher are
/// .NET 9) and the Visual C++ runtime (x64). Missing ones are downloaded from Microsoft and installed quietly — once for the
/// whole PC, behind Windows' own permission prompt. The download goes into a fresh folder of its own, and it runs with that
/// permission only when Windows confirms it is signed by Microsoft (WinVerifyTrust + the signer's name): a file swapped between
/// the download and the prompt is refused (review, 2026-10-29). Deleted afterwards.
/// </summary>
public static class Runtimes
{
    const string DesktopRuntimeUrl = "https://aka.ms/dotnet/9.0/windowsdesktop-runtime-win-x64.exe";
    const string VcRuntimeUrl = "https://aka.ms/vs/17/release/vc_redist.x64.exe";

    public static bool HasDesktopRuntime9()
    {
        string shared = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "shared");
        bool Has(string fw) => Directory.Exists(Path.Combine(shared, fw))
                               && Directory.GetDirectories(Path.Combine(shared, fw)).Any(d => Path.GetFileName(d).StartsWith("9.", StringComparison.Ordinal));
        return Has("Microsoft.NETCore.App") && Has("Microsoft.WindowsDesktop.App");
    }

    public static bool HasVcRuntime()
    {
        try
        {
            using var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)
                                     .OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\X64");
            return k?.GetValue("Installed") is int i && i == 1;
        }
        catch (Exception) { return false; }
    }

    public static async Task EnsureAsync(HttpClient http, IUserInteraction ui, CancellationToken ct)
    {
        if (!HasDesktopRuntime9())
            await InstallAsync(http, ui, DesktopRuntimeUrl, "Microsoft .NET 9 Desktop Runtime", "about 60 MB", ct);
        if (!HasVcRuntime())
            await InstallAsync(http, ui, VcRuntimeUrl, "Microsoft Visual C++ Runtime", "about 25 MB", ct);
    }

    static async Task InstallAsync(HttpClient http, IUserInteraction ui, string url, string name, string size, CancellationToken ct)
    {
        ui.Log($"{name} is missing: downloading it from Microsoft ({size}). Windows will ask for permission to install it.");
        string dir = Path.Combine(Path.GetTempPath(), "UnseenDesire-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string exe = Path.Combine(dir, Path.GetFileName(new Uri(url).AbsolutePath));
        try
        {
            using (var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                r.EnsureSuccessStatusCode();
                await using var o = File.Create(exe);
                await r.Content.CopyToAsync(o, ct);
            }
            if (!SignedByMicrosoft(exe)) throw new InvalidOperationException($"{name}'s download is not signed by Microsoft, so it was not run.");
            using var p = Process.Start(new ProcessStartInfo(exe, "/install /quiet /norestart") { UseShellExecute = true, Verb = "runas" })
                          ?? throw new InvalidOperationException($"{name}'s installer did not start.");
            await p.WaitForExitAsync(ct);
            // 0 = done, 3010 = done (a restart later), 1638 = a newer one is already there
            if (p.ExitCode is not (0 or 3010 or 1638)) throw new InvalidOperationException($"{name} did not install (code {p.ExitCode}).");
            ui.Log($"{name} installed.");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (Exception) { }
        }
    }

    // ── Authenticode: WinVerifyTrust (the file's signature is valid and trusted) + the signer is Microsoft ──

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WinTrustFileInfo
    {
        public uint StructSize;
        public string FilePath;
        public IntPtr File;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WinTrustData
    {
        public uint StructSize;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;            // 2 = WTD_UI_NONE
        public uint RevocationChecks;    // 0 = WTD_REVOKE_NONE
        public uint UnionChoice;         // 1 = WTD_CHOICE_FILE
        public IntPtr FileInfo;
        public uint StateAction;         // 0 = WTD_STATEACTION_IGNORE
        public IntPtr StateData;
        public string? UrlReference;
        public uint ProvFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }

    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)]
    static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid action, ref WinTrustData data);

    static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

    static bool SignedByMicrosoft(string path)
    {
        var file = new WinTrustFileInfo { StructSize = (uint)Marshal.SizeOf<WinTrustFileInfo>(), FilePath = path };
        IntPtr pFile = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(file, pFile, false);
            var data = new WinTrustData { StructSize = (uint)Marshal.SizeOf<WinTrustData>(), UiChoice = 2, UnionChoice = 1, FileInfo = pFile };
            if (WinVerifyTrust(IntPtr.Zero, GenericVerifyV2, ref data) != 0) return false;
#pragma warning disable SYSLIB0057   // the signer's certificate of a signed file: no replacement API for this
            using var cert = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            return cert.Subject.Contains("O=Microsoft Corporation", StringComparison.Ordinal);
        }
        catch (Exception) { return false; }
        finally
        {
            Marshal.DestroyStructure<WinTrustFileInfo>(pFile);
            Marshal.FreeHGlobal(pFile);
        }
    }
}
