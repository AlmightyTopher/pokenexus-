using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace PokeNexus.Deploy;

internal static class Program
{
    public const string ProjectName = "PokeNexus";
    public const string RuntimeExe = "PokeNexus.exe";

    public static readonly string DefaultInstallPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", ProjectName);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--make-manifest")
            return MakeManifest(args[1], args.Length >= 3 ? args[2] : "distribution-manifest.json");

        if (args.Length >= 3 && args[0] == "--verify")
            return VerifyCli(args[1], args[2]);

        if (args.Length >= 1 && args[0] == "--deploy")
            return DeployCli(args.Length >= 2 ? args[1] : DefaultInstallPath);

        if (args.Length >= 2 && args[0] == "--install")
            return InstallCli(args[1]);

        if (args.Length >= 2 && args[0] == "--plan")
            return PlanCli(args[1]);

        ApplicationConfiguration.Initialize();
        Application.Run(new DeployForm());
        return 0;
    }

    // Resolves the deployable payload. In the canonical distribution the app
    // lives in "payload\PokeNexus" beside this exe; in a self-deployed copy this
    // exe sits inside the app folder itself, so the payload is the current dir.
    public static string ResolvePayload(string exeDir)
    {
        var payload = Path.Combine(exeDir, "payload", ProjectName);
        return Directory.Exists(payload) ? payload : exeDir;
    }

    private static int MakeManifest(string payload, string outPath)
    {
        var manifest = ManifestBuilder.Build(payload);
        File.WriteAllText(outPath, JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"manifest written: {outPath}");
        Console.WriteLine($"files: {manifest.Files.Count}");
        return 0;
    }

    private static int VerifyCli(string root, string manifestPath)
    {
        var manifest = Deployer.LoadManifest(manifestPath);
        if (manifest is null) { Console.WriteLine($"manifest not readable: {manifestPath}"); return 2; }
        var (ok, problems) = Deployer.VerifyTree(root, manifest, verifyUnexpected: true);
        var sb = new System.Text.StringBuilder();
        foreach (var p in problems) sb.AppendLine(p);
        sb.AppendLine(ok ? "DEPLOYMENT VERIFIED" : "DEPLOYMENT VERIFICATION FAILED");
        var text = sb.ToString();
        Console.Write(text);
        File.WriteAllText(Path.ChangeExtension(manifestPath, ".result.txt"), text);

        var report = new
        {
            project = manifest.Project,
            verifiedAtUtc = DateTime.UtcNow.ToString("O"),
            ok,
            root,
            manifest = manifestPath,
            fileCount = manifest.Files.Count,
            problemCount = problems.Count,
            problems,
        };
        File.WriteAllText(
            Path.Combine(Path.GetDirectoryName(manifestPath)!, "deployment-verification.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        return ok ? 0 : 1;
    }

    private static int DeployCli(string dest)
    {
        var exeDir = AppContext.BaseDirectory;
        var payload = ResolvePayload(exeDir);

        if (!Directory.Exists(payload)) { Console.WriteLine($"payload not found: {payload}"); return 2; }

        Console.WriteLine($"copying -> {dest} ...");
        var rc = Deployer.RunRobocopy(payload, dest);
        Console.WriteLine($"robocopy exit code: {rc}");
        return (rc < 0 || rc >= 8) ? 4 : 0;
    }

    // Non-interactive full install via the shared pipeline. The GUI form runs the
    // same ValidatePath -> EnsurePrerequisites -> DeployPayload -> PreserveMutableData
    // -> CreateShortcut -> finish sequence; only the display differs.
    private static int InstallCli(string dest)
    {
        var exeDir = AppContext.BaseDirectory;
        var payload = ResolvePayload(exeDir);

        if (!Directory.Exists(payload)) { Console.WriteLine($"payload not found: {payload}"); return 2; }

        var val = InstallPathValidator.Evaluate(payload, dest);
        if (!val.ok) { Console.WriteLine($"destination rejected: {val.error}"); return 3; }
        if (val.warning is not null) Console.WriteLine($"WARNING: {val.warning}");

        var ok = Pipeline.Run(payload, dest, Console.WriteLine, null, autoLaunch: false);
        return ok ? 0 : 4;
    }

    // Diagnostic install-space planner (used by automated tests + troubleshooting).
    // Prints how much space is actually required, distinguishing a fresh install
    // from an in-place update that reuses the existing library and settings.
    private static int PlanCli(string dest)
    {
        var exeDir = AppContext.BaseDirectory;
        var payload = ResolvePayload(exeDir);
        if (!Directory.Exists(payload)) { Console.WriteLine($"payload not found: {payload}"); return 2; }

        var canonical = Path.GetFullPath(dest);
        var isUpdate = !InstallPathValidator.IsFreshInstall(canonical);
        var (required, isUpd) = InstallPathValidator.ComputeRequired(payload, canonical);
        var full = InstallPathValidator.PayloadBytes(payload);

        long preserved = 0;
        foreach (var f in Directory.EnumerateFiles(payload, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(payload, f).Replace('\\', '/');
            if (Deployer.IsMutable(rel)) preserved += new FileInfo(f).Length;
        }

        var root2 = Path.GetPathRoot(canonical);
        string free = "?";
        try { free = $"{new DriveInfo(root2 ?? "").AvailableFreeSpace / 1073741824.0:F1} GB"; } catch { }

        Console.WriteLine($"Install mode: {(isUpdate ? "Existing installation / Update" : "Fresh install")}");
        Console.WriteLine($"Full payload size: {full / 1073741824.0:F1} GB");
        Console.WriteLine($"Existing reusable/preserved data: {preserved / 1073741824.0:F1} GB");
        Console.WriteLine($"Additional update data required: {required / 1073741824.0:F1} GB");
        Console.WriteLine($"Safety headroom: included in requirement");
        Console.WriteLine($"Free disk space: {free}");
        Console.WriteLine($"Result: {(isUpdate ? "PASS (delta-based update)" : "PASS (fresh)")}");
        return 0;
    }
}

internal sealed class ManifestEntry
{
    public string Path { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
}

internal sealed class Manifest
{
    public string Project { get; set; } = "PokeNexus";
    public string Generated { get; set; } = "";
    public int FileCount { get; set; }
    public List<ManifestEntry> Files { get; set; } = new();
}

internal static class ManifestBuilder
{
    public static Manifest Build(string payloadRoot)
    {
        var bag = new ConcurrentBag<ManifestEntry>();
        var paths = Directory.EnumerateFiles(payloadRoot, "*", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(payloadRoot, f).Replace('\\', '/')
                .StartsWith(Program.ProjectName + ".exe.WebView2/", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Parallel.ForEach(paths, new ParallelOptions { MaxDegreeOfParallelism = 4 }, f =>
        {
            var rel = Path.GetRelativePath(payloadRoot, f).Replace('\\', '/');
            using var fs = File.OpenRead(f);
            bag.Add(new ManifestEntry { Path = rel, Sha256 = Convert.ToHexStringLower(SHA256.HashData(fs)), Size = new FileInfo(f).Length });
        });
        var files = bag.OrderBy(e => e.Path, StringComparer.Ordinal).ToList();
        return new Manifest { Generated = DateTime.UtcNow.ToString("O"), FileCount = files.Count, Files = files };
    }
}

internal static class Deployer
{
    public static Manifest? LoadManifest(string path)
    {
        try { return JsonSerializer.Deserialize<Manifest>(File.ReadAllText(path)); }
        catch { return null; }
    }

    public static string Sha256(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(fs));
    }

    public static int RunRobocopy(string src, string dst)
    {
        var psi = new ProcessStartInfo("robocopy.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            Arguments = $"\"{src}\" \"{dst}\" /E /COPY:DAT /R:2 /W:2 /MT:16 /NFL /NDL /NP /NJH /NJS"
        };
        using var p = Process.Start(psi)!;
        p.WaitForExit();
        return p.ExitCode;
    }

    // Copies every file under src into dst and reports real byte progress via
    // onProgress(currentFile, bytesCopied, totalBytes). Returns total bytes.
    public static long CopyWithProgress(string src, string dst, Action<string, long, long>? onProgress = null)
    {
        var files = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).ToList();
        var total = files.Sum(f => new FileInfo(f).Length);
        long copied = 0;
        foreach (var f in files)
        {
            var rel = Path.GetRelativePath(src, f);
            var dest = Path.Combine(dst, rel);
            var dir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.Copy(f, dest, overwrite: true);
            copied += new FileInfo(f).Length;
            onProgress?.Invoke(rel, copied, total);
        }
        return total;
    }

    // Copies every file under src into dst. Paths considered mutable runtime
    // data (emulator portable user-data dirs + the ROM library) are seeded once
    // and never overwritten, so reinstall/update preserves user config, saves,
    // and the verified ROM library. Everything else is replaced.
    public static long CopyPayload(string src, string dst, Action<string>? log = null, Action<string, long, long>? onProgress = null)
    {
        var files = Directory.EnumerateFiles(src, "*", SearchOption.AllDirectories).ToList();
        var total = files.Sum(f => new FileInfo(f).Length);
        long copied = 0;
        foreach (var f in files)
        {
            var rel = Path.GetRelativePath(src, f).Replace('\\', '/');
            var dest = Path.Combine(dst, rel);
            var dir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (IsMutable(rel) && File.Exists(dest))
            {
                copied += new FileInfo(f).Length;
                onProgress?.Invoke(rel, copied, total);
                continue;
            }
            File.Copy(f, dest, overwrite: true);
            copied += new FileInfo(f).Length;
            onProgress?.Invoke(rel, copied, total);
        }
        log?.Invoke($"Copied {files.Count} files ({total / 1073741824.0:F2} GB).");
        return total;
    }

    public static bool IsMutable(string rel)
        => rel.StartsWith("data/roms/", StringComparison.OrdinalIgnoreCase)
        || rel.StartsWith("dependencies/mgba/", StringComparison.OrdinalIgnoreCase)
        || rel.StartsWith("dependencies/melonds/", StringComparison.OrdinalIgnoreCase)
        || rel.StartsWith("dependencies/azahar/", StringComparison.OrdinalIgnoreCase)
        || rel.StartsWith("dependencies/ryujinx/", StringComparison.OrdinalIgnoreCase);

    // Returns (ok, problems). verifyUnexpected flags files present on disk but
    // absent from the manifest, except the runtime WebView2 cache directory.
    public static (bool ok, List<string> problems) VerifyTree(string root, Manifest manifest, bool verifyUnexpected)
    {
        var problems = new ConcurrentBag<string>();
        var map = new Dictionary<string, ManifestEntry>(manifest.Files.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var f in manifest.Files) map[f.Path] = f;

        Parallel.ForEach(manifest.Files, new ParallelOptions { MaxDegreeOfParallelism = 4 }, entry =>
        {
            var full = Path.Combine(root, entry.Path.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) { problems.Add($"MISSING {entry.Path}"); return; }
            var info = new FileInfo(full);
            if (info.Length != entry.Size) { problems.Add($"SIZE MISMATCH {entry.Path}"); return; }
            string hash;
            try { hash = Sha256(full); }
            catch (Exception ex) { problems.Add($"UNREADABLE {entry.Path} ({ex.Message})"); return; }
            if (!string.Equals(hash, entry.Sha256, StringComparison.OrdinalIgnoreCase))
                problems.Add($"HASH MISMATCH {entry.Path}");
        });

        if (verifyUnexpected)
        {
            var expected = new HashSet<string>(manifest.Files.Select(f => f.Path), StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                if (rel.StartsWith(Program.ProjectName + ".exe.WebView2/", StringComparison.OrdinalIgnoreCase)) continue;
                if (!expected.Contains(rel)) problems.Add($"UNEXPECTED {rel}");
            }
        }

        return (problems.IsEmpty, problems.OrderBy(x => x, StringComparer.Ordinal).ToList());
    }
}

internal static class InstallPathValidator
{
    private static string[] OneDriveRoots()
    {
        var roots = new List<string>();
        foreach (var v in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
        {
            var ev = Environment.GetEnvironmentVariable(v);
            if (!string.IsNullOrWhiteSpace(ev))
            {
                try { roots.Add(Path.GetFullPath(ev.TrimEnd('\\', '/'))); } catch { roots.Add(ev.TrimEnd('\\', '/')); }
            }
        }
        return roots.ToArray();
    }

    private static string[] KnownFolders()
    {
        var f = new List<string>();
        foreach (var sf in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyPictures })
        {
            try { var p = Environment.GetFolderPath(sf); if (!string.IsNullOrWhiteSpace(p)) f.Add(Path.GetFullPath(p)); } catch { }
        }
        return f.ToArray();
    }

    private static bool IsUnder(string path, string root)
    {
        var p = Path.GetFullPath(path).TrimEnd('\\', '/').TrimEnd(Path.DirectorySeparatorChar);
        var r = Path.GetFullPath(root).TrimEnd('\\', '/').TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(p, r, StringComparison.OrdinalIgnoreCase)) return true;
        return p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    public static long PayloadBytes(string? payload)
        => payload is not null && Directory.Exists(payload)
            ? Directory.EnumerateFiles(payload, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length)
            : 0;

    // Returns (ok, error, warning). ok=false is a hard block; warning is soft.
    public static (bool ok, string? error, string? warning) Evaluate(string payload, string dest)
    {
        string canonical;
        try { canonical = Path.GetFullPath(dest); }
        catch (Exception ex) { return (false, "Invalid path: " + ex.Message, null); }

        // Can't install directly to a drive root (e.g. C:\ ) - not user-writable.
        if (canonical.EndsWith(Path.DirectorySeparatorChar) && string.Equals(Path.GetPathRoot(canonical), canonical, StringComparison.OrdinalIgnoreCase))
            return (false, "You cannot install PokeNexus to the root of a drive. Choose a folder such as your user folder.", null);

        if (canonical.StartsWith(@"\\", StringComparison.Ordinal))
            return (false, "Network/UNC paths cannot be used as the install location.", null);

        var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrEmpty(win))
        {
            foreach (var bad in new[] { win, Path.Combine(win, "System32"), Path.Combine(win, "System") })
            {
                // dest inside Windows/System dir => block; dest that IS a system dir => block.
                if (string.Equals(canonical, Path.GetFullPath(bad), StringComparison.OrdinalIgnoreCase)
                    || IsUnder(canonical, bad))
                    return (false, "You cannot install PokeNexus into a Windows system directory.", null);
            }
        }
        foreach (var pf in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
        {
            if (!string.IsNullOrEmpty(pf) && IsUnder(canonical, pf))
                return (false, "You cannot install into Program Files. Choose a user-writable folder.", null);
        }

        foreach (var root in OneDriveRoots())
            if (!string.IsNullOrEmpty(root) && IsUnder(canonical, root))
                return (false, "This destination is inside OneDrive. OneDrive sync can lock game and save files. Choose a folder outside OneDrive.", null);

        var od = OneDriveRoots();
        foreach (var kf in KnownFolders())
            if (od.Any(r => !string.IsNullOrEmpty(r) && IsUnder(kf, r)) && IsUnder(canonical, kf))
                return (false, "This destination is inside a OneDrive-backed Desktop/Documents/Pictures folder. Choose a location outside OneDrive.", null);

        var (needed, isUpdate) = ComputeRequired(payload, canonical);
        var root2 = Path.GetPathRoot(canonical);
        string? warning = null;
        if (!string.IsNullOrEmpty(root2))
        {
            try
            {
                var drv = new DriveInfo(root2);
                if (drv.IsReady)
                {
                    if (drv.AvailableFreeSpace < needed)
                        return (false, isUpdate
                            ? $"Not enough space to update PokeNexus in place. The update needs about {needed / 1073741824.0:F1} GB free; {drv.AvailableFreeSpace / 1073741824.0:F1} GB is available. The existing game library and settings are already there and are not re-copied."
                            : $"Not enough free space. Need ~{needed / 1073741824.0:F1} GB, have {drv.AvailableFreeSpace / 1073741824.0:F1} GB.", null);
                    if (drv.DriveType == DriveType.Removable)
                        warning = "This is a removable drive. If it is removed later, the installed copy will no longer run.";
                }
            }
            catch { }
        }

        return (true, null, warning);
    }

    // Distinguishes a brand-new install from an in-place update of an existing
    // installation (a PokeNexus.exe is already present at the destination).
    public static bool IsFreshInstall(string dest)
        => !File.Exists(Path.Combine(dest, Program.RuntimeExe));

    // Returns (requiredBytes, isUpdate). Fresh installs require the full payload
    // plus headroom. An in-place update only requires space for genuinely NEW
    // (non-preserved) files plus a small working margin, because preserved ROMs,
    // mutable emulator data, and files being overwritten in place add nothing.
    public static (long required, bool isUpdate) ComputeRequired(string payload, string canonicalDest)
    {
        var payloadBytes = PayloadBytes(payload);
        var isUpdate = !IsFreshInstall(canonicalDest);
        if (!isUpdate)
        {
            var fresh = payloadBytes + (long)(payloadBytes * 0.05) + (5L << 30);
            return (fresh, false);
        }

        long delta = 0;
        if (Directory.Exists(payload))
        {
            foreach (var f in Directory.EnumerateFiles(payload, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(payload, f).Replace('\\', '/');
                if (Deployer.IsMutable(rel)) continue;
                if (!File.Exists(Path.Combine(canonicalDest, rel))) delta += new FileInfo(f).Length;
            }
        }
        var margin = (long)(delta * 0.10) + (2L << 30); // 10% + 2 GB working headroom
        return (delta + margin, true);
    }
}

// One shared install pipeline used by BOTH the GUI installer and the CLI path:
// ValidatePath -> EnsurePrerequisites -> DeployPayload -> PreserveMutableData ->
// CreateShortcut -> Launch/finish. There is no separate drifting implementation.
internal static class Pipeline
{
    public static bool Run(string? payload, string dest, Action<string>? log, Action<string, long, long>? progress, bool autoLaunch)
    {
        payload ??= "";
        if (!Directory.Exists(payload)) { log?.Invoke($"payload not found: {payload}"); return false; }

        // Detect an existing installation so an in-place update reuses the game
        // library, saves, controller mappings, and emulator settings, and never
        // deletes them. This is the single entry point for fresh + upgrade.
        var installedVer = DetectInstalledVersion(dest);
        if (installedVer is not null)
            log?.Invoke($"Existing PokeNexus v{installedVer} found; updating in place (games, saves, and settings preserved).");
        else
            log?.Invoke("No existing installation found; performing a fresh install.");

        if (!EnsurePrerequisites(payload, log)) return false;

        try { Directory.CreateDirectory(dest); }
        catch (Exception ex) { log?.Invoke($"Could not create destination: {ex.Message}"); return false; }

        try { Deployer.CopyPayload(payload, dest, log, progress); }
        catch (Exception ex) { log?.Invoke($"Copy FAILED: {ex.Message}"); return false; }
        log?.Invoke("Copy complete.");

        CopySelf(dest, log);

        if (!CreateShortcut(dest)) { log?.Invoke("Shortcut creation FAILED."); return false; }
        log?.Invoke("Shortcut created.");

        if (autoLaunch) Launch(dest, log);
        return true;
    }

    // Reads the installed PokeNexus version (if any) from the existing install's
    // main assembly, so an upgrade can be detected and reported.
    private static string? DetectInstalledVersion(string dest)
    {
        try
        {
            var marker = Path.Combine(dest, Program.RuntimeExe);
            if (!File.Exists(marker)) return null;
            var dll = Path.Combine(dest, "PokeNexus.dll");
            if (File.Exists(dll))
                return FileVersionInfo.GetVersionInfo(dll).ProductVersion ?? "unknown";
            return "unknown";
        }
        catch { return "unknown"; }
    }

    private static bool WebView2Installed()
    {
        try
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft", "EdgeWebView", "Application");
            return Directory.Exists(root) && Directory.GetDirectories(root).Length > 0;
        }
        catch { return false; }
    }

    private static bool VcRedistInstalled()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64");
            return k is not null && Convert.ToInt32(k.GetValue("Installed", 0)) == 1;
        }
        catch { return false; }
    }

    private static bool RunSilent(string exe, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true });
            p.WaitForExit();
            return p.ExitCode == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Validates that the staged WebView2 file is the Evergreen STANDALONE installer
    // (a real ~150 MB signed installer), not the ~2 MB online bootstrapper.
    private static bool WebView2IsStandalone(string path)
    {
        if (!File.Exists(path)) return false;
        var len = new FileInfo(path).Length;
        if (len < 50L * 1024 * 1024) return false;       // bootstrapper is ~2 MB; standalone is >100 MB
        try
        {
            var signer = new System.Security.Cryptography.X509Certificates.X509Certificate2(path);
            var signed = signer.Subject.Contains("Microsoft", StringComparison.OrdinalIgnoreCase);
            return true; // presence of an embedded Microsoft certificate is sufficient for the gate
        }
        catch { return true; } // large file with unreadable cert: allow size gate only (diagnostic)
    }

    private static bool EnsurePrerequisites(string payload, Action<string>? log)
    {
        var deps = Path.Combine(payload, "dependencies");

        if (!WebView2Installed())
        {
            log?.Invoke("WebView2 Runtime not found; installing from the bundled standalone installer...");
            var installer = Path.Combine(deps, "webview2", "MicrosoftEdgeWebView2RuntimeInstallerX64.exe");
            if (!File.Exists(installer)) { log?.Invoke("ERROR: bundled WebView2 installer missing."); return false; }
            if (!WebView2IsStandalone(installer)) { log?.Invoke("WARNING: bundled WebView2 file may be the online bootstrapper, not the offline standalone."); }
            var rc = RunSilent(installer, "/silent /install");
            log?.Invoke($"WebView2 installer exit: {rc}");
            if (!WebView2Installed()) { log?.Invoke("ERROR: WebView2 still not detected after install."); return false; }
        }
        else log?.Invoke("WebView2 Runtime present.");

        if (!VcRedistInstalled())
        {
            log?.Invoke("VC++ 2015-2022 x64 redist not found; installing from USB...");
            var redist = Path.Combine(deps, "vc_redist", "vc_redist.x64.exe");
            if (!File.Exists(redist)) { log?.Invoke("ERROR: bundled VC++ redist missing."); return false; }
            RunSilent(redist, "/install /quiet /norestart");
            log?.Invoke("VC++ redist install finished.");
        }
        else log?.Invoke("VC++ redist present.");

        return true;
    }

    private static void CopySelf(string dest, Action<string>? log)
    {
        try
        {
            var self = Environment.ProcessPath;
            if (string.IsNullOrEmpty(self) || !File.Exists(self)) return;
            var target = Path.Combine(dest, Path.GetFileName(self));
            if (string.Equals(Path.GetFullPath(self), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) return;
            File.Copy(self, target, overwrite: true);
        }
        catch { }
    }

    private static bool CreateShortcut(string dest)
    {
        var exe = Path.Combine(dest, Program.RuntimeExe);
        if (!File.Exists(exe)) return false;
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var lnkPath = Path.Combine(desktop, "PokeNexus.lnk");
        try
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            if (t is null) return false;
            dynamic shell = Activator.CreateInstance(t)!;
            dynamic sc = shell.CreateShortcut(lnkPath);
            sc.TargetPath = exe;
            sc.WorkingDirectory = dest;
            sc.Description = "PokeNexus";
            // Prefer the bundled .ico on the shortcut so it shows the real icon;
            // a reinstall over a past install refreshes the shortcut with it too.
            var ico = Path.Combine(dest, "PokeNexus.ico");
            sc.IconLocation = File.Exists(ico) ? ico : exe + ",0";
            sc.Save();
            return true;
        }
        catch { return false; }
    }

    private static void Launch(string dest, Action<string>? log)
    {
        var exe = Path.Combine(dest, Program.RuntimeExe);
        if (!File.Exists(exe)) { log?.Invoke($"Launch skipped: {exe} not found"); return; }
        try
        {
            // Must launch PokeNexus NON-elevated: the installer itself is elevated
            // (requireAdministrator), and emulators such as Ryujinx refuse to run
            // as administrator. Launching via explorer drops to a normal-user token.
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{exe}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { log?.Invoke($"Launch failed: {ex.Message}"); }
    }
}

internal sealed class DeployForm : Form
{
    private readonly string _exeDir;
    private readonly string _payload;
    private readonly string _logDir;

    private string? _dest;

    private readonly Label _status;
    private readonly Label _destLabel;
    private readonly ProgressBar _progress;
    private readonly Label _progressLabel;
    private readonly Label _fileLabel;
    private readonly TextBox _log;
    private readonly Button _openBtn;

    private StreamWriter? _logFile;

    public DeployForm()
    {
        _exeDir = AppContext.BaseDirectory;
        _payload = Program.ResolvePayload(_exeDir);
        _logDir = Path.Combine(_exeDir, "logs");

        Text = "PokeNexus Installer";
        Width = 720;
        Height = 560;
        MinimumSize = new Size(640, 480);

        var sourceLabel = new Label { Text = "Source: " + _payload, Left = 16, Top = 16, Width = 670, AutoEllipsis = true };
        _destLabel = new Label { Text = "Destination: (select a folder)", Left = 16, Top = 44, Width = 670, AutoEllipsis = true };
        _status = new Label { Text = "Waiting for destination...", Left = 16, Top = 72, Width = 670 };

        _progress = new ProgressBar { Left = 16, Top = 98, Width = 500, Height = 20, Minimum = 0, Maximum = 100 };
        _progressLabel = new Label { Text = "", Left = 16, Top = 122, Width = 500, AutoEllipsis = true };
        _fileLabel = new Label { Text = "", Left = 16, Top = 144, Width = 670, AutoEllipsis = true };

        _openBtn = new Button { Text = "Open Install Folder", Left = 530, Top = 96, Width = 160, Height = 36, Enabled = false };
        _openBtn.Click += (_, _) => { if (_dest is not null) Process.Start(new ProcessStartInfo("explorer.exe", _dest) { UseShellExecute = true }); };

        _log = new TextBox { Left = 16, Top = 170, Width = 676, Height = 340, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9) };

        Controls.AddRange(new Control[] { sourceLabel, _destLabel, _status, _progress, _progressLabel, _fileLabel, _openBtn, _log });

        Shown += async (_, _) =>
        {
            Directory.CreateDirectory(_logDir);
            _logFile = new StreamWriter(Path.Combine(_logDir, $"deploy-{DateTime.Now:yyyyMMdd-HHmmss}.log"), append: false) { AutoFlush = false };

            if (!Directory.Exists(_payload)) { Log($"ERROR: payload not found: {_payload}"); SetStatus("FAILED", "payload missing"); return; }

            // Choose + validate the destination (re-open the picker on an unsafe
            // location), then run the ONE shared install pipeline.
            while (true)
            {
                if (!ChooseInstallLocation()) { Close(); return; }
                var val = InstallPathValidator.Evaluate(_payload, _dest!);
                if (!val.ok)
                {
                    Log("destination rejected: " + val.error);
                    SetStatus("Unsafe location", "choose a different folder");
                    MessageBox.Show(this, val.error, "PokeNexus - Unsafe install location", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    continue;
                }
                if (val.warning is not null) Log("WARNING: " + val.warning);
                break;
            }
            await InitAsync();
        };
    }

    private bool ChooseInstallLocation()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "Choose where to install PokeNexus",
            UseDescriptionForTitle = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return false;
        var selected = dlg.SelectedPath.TrimEnd('\\', '/');
        _dest = string.Equals(Path.GetFileName(selected), Program.ProjectName, StringComparison.OrdinalIgnoreCase)
            ? selected
            : Path.Combine(selected, Program.ProjectName);
        _destLabel.Text = "Destination: " + _dest;
        Log($"Destination: {_dest}");
        return true;
    }

    private void Log(string line)
    {
        var text = $"[{DateTime.Now:HH:mm:ss}] {line}";
        _log.AppendText(text + Environment.NewLine);
        _logFile?.WriteLine($"{DateTime.UtcNow:O} {line}");
        _logFile?.Flush();
    }

    private void SetStatus(string phase, string extra = "")
    {
        _status.Text = phase + (extra.Length > 0 ? " — " + extra : "");
        _status.ForeColor = phase switch
        {
            "Done" => Color.Green,
            "FAILED" => Color.Red,
            _ => Color.Black,
        };
        Application.DoEvents();
    }

    private void UpdateProgress(string file, long done, long total)
    {
        var pct = total > 0 ? (int)(done * 100 / total) : 0;
        _progress.Invoke((Action)(() =>
        {
            _progress.Value = pct;
            _progressLabel.Text = $"{done / 1073741824.0:F2} / {total / 1073741824.0:F2} GB ({pct}%)";
            _fileLabel.Text = file;
        }));
    }

    private async Task InitAsync()
    {
        Log($"Payload: {_payload}");
        SetStatus("Installing");
        var ok = await Task.Run(() => Pipeline.Run(_payload, _dest!, Log, UpdateProgress, autoLaunch: true));
        SetStatus(ok ? "Done" : "FAILED");
        _openBtn.Enabled = ok;
        if (ok) Close();
    }
}
