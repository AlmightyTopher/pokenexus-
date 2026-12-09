using System.Diagnostics;

namespace PokeNexus.Emulators;

public sealed class SwitchAdapter
{
    public const string PackageId = "com.pokenexus.emulator.switch";

    // No pinned download: Ryujinx and its primary forks are unavailable from a
    // trusted source right now. The emulator is user-provisioned under
    // dependencies/ryujinx/ (drop in a Ryujinx build), and the prod.keys/title.keys
    // must be dumped from the user's own Switch. Launching surfaces a clear
    // notice when either piece is missing.
    public string? FindExe(string depsRoot)
        => Directory.EnumerateFiles(Path.Combine(depsRoot, "ryujinx"), "Ryujinx.exe", SearchOption.AllDirectories)
            .FirstOrDefault();

    // Ryujinx reads its portable state (system/prod.keys, system/Contents/registered
    // firmware NCAs) from a "portable" folder sitting next to Ryujinx.exe. The
    // exe-relative root is therefore the only one Ryujinx actually uses.
    public static string? PortableRoot(string? exePath, string depsRoot)
    {
        var exeDir = string.IsNullOrEmpty(exePath) ? null : Path.GetDirectoryName(exePath);
        if (!string.IsNullOrEmpty(exeDir))
        {
            var expected = Path.Combine(exeDir, "portable");
            if (Directory.Exists(expected)) return expected;
        }
        // Older bundles placed the portable state beside publish/ instead of
        // beside the exe; accept it as a fallback so validation still resolves.
        var legacy = Path.Combine(depsRoot, "ryujinx", "portable");
        return Directory.Exists(legacy) ? legacy : null;
    }

    public static string? PortableSystemDir(string? exePath, string depsRoot)
    {
        var root = PortableRoot(exePath, depsRoot);
        return root is null ? null : Path.Combine(root, "system");
    }

    // Ensures the data Ryujinx reads (<exeDir>\portable) is present. If a build
    // was bundled with the legacy split layout (data in <depsRoot>\ryujinx\portable,
    // exe in publish\), link the exe-relative path to it. No copy, stays portable,
    // and never touches %APPDATA%.
    public string? EnsurePortableLayout(string exePath, string depsRoot)
    {
        var exeDir = Path.GetDirectoryName(exePath);
        if (string.IsNullOrEmpty(exeDir)) return null;
        var expected = Path.Combine(exeDir, "portable");
        if (Directory.Exists(expected)) return expected;

        var legacy = Path.Combine(depsRoot, "ryujinx", "portable");
        if (!Directory.Exists(legacy)) return null;

        try
        {
            var psi = new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{expected}\" \"{legacy}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var p = Process.Start(psi)!;
            p.WaitForExit();
        }
        catch
        {
            // Fall through: Directory.Exists below decides whether it worked.
        }
        return Directory.Exists(expected) ? expected : null;
    }

    public static bool HasFirmware(string? portableRoot)
    {
        if (portableRoot is null) return false;
        var registered = Path.Combine(portableRoot, "system", "Contents", "registered");
        return Directory.Exists(registered) && Directory.EnumerateFiles(registered).Any();
    }

    public string? KeysDir(string depsRoot, string? exePath = null)
    {
        var system = PortableSystemDir(exePath, depsRoot);
        if (system is not null && File.Exists(Path.Combine(system, "prod.keys"))) return system;

        var appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Ryujinx", "system");
        return File.Exists(Path.Combine(appData, "prod.keys")) ? appData : null;
    }

    public async Task<int> LaunchAndWaitAsync(string exePath, string? romPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exePath, romPath is null ? "" : $"\"{romPath}\"")
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
        };
        using var p = Process.Start(psi)!;
        await p.WaitForExitAsync(ct);
        return p.ExitCode;
    }
}
