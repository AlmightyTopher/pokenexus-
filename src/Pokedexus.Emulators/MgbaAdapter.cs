using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Pokedexus.Emulators;

public sealed record EmulatorInstallation(string Version, string ExePath, string ArchiveSha256, DateTimeOffset InstalledAtUtc);

public sealed class MgbaAdapter
{
    public const string PackageId = "com.pokedexus.emulator.mgba";
    public const string Version = "0.10.5";
    public const string DownloadUrl = "https://github.com/mgba-emu/mgba/releases/download/0.10.5/mGBA-0.10.5-win64.7z";
    public const string ArchiveSha256 = "b497a57c7d9093834dadc64f33a90f7c411439c21fdb8a0143255a45ea37563a";

    private const string SevenZipUrl = "https://www.7-zip.org/a/7zr.exe";
    private static readonly string[] SevenZipCandidates =
        ["7zr.exe", @"C:\Program Files\7-Zip\7z.exe", @"C:\Program Files (x86)\7-Zip\7z.exe"];

    public async Task<string> EnsureInstalledAsync(string depsRoot, CancellationToken ct)
    {
        var archivePath = Path.Combine(depsRoot, "mgba", $"mGBA-{Version}-win64.7z");
        var extractDir = Path.Combine(depsRoot, "mgba", Version);
        var exePath = Directory.Exists(extractDir)
            ? FindExe(extractDir)
            : null;

        if (exePath is null || !File.Exists(archivePath) || !Sha256Matches(archivePath, ArchiveSha256))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("pokedexus-dev");
            ct.ThrowIfCancellationRequested();
            await using (var stream = await client.GetStreamAsync(DownloadUrl, ct))
            await using (var file = File.Create(archivePath))
                await stream.CopyToAsync(file, ct);
        }

        if (!Sha256Matches(archivePath, ArchiveSha256))
            throw new InvalidDataException($"mGBA archive hash mismatch: {archivePath}");

        if (exePath is null)
        {
            var sevenZip = SevenZipCandidates.FirstOrDefault(File.Exists)
                ?? await DownloadSevenZipAsync(Path.Combine(depsRoot, "7zr", "7zr.exe"), ct);
            Directory.CreateDirectory(extractDir);
            var psi = new ProcessStartInfo(sevenZip, $"x \"{archivePath}\" -o\"{extractDir}\" -y")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var p = Process.Start(psi)!;
            await p.WaitForExitAsync(ct);
            if (p.ExitCode != 0)
                throw new InvalidOperationException($"Extraction failed with code {p.ExitCode}: {await p.StandardError.ReadToEndAsync(ct)}");
            exePath = FindExe(extractDir)
                ?? throw new InvalidDataException("mGBA.exe not found after extraction.");
        }

        return exePath;
    }

    public async Task<(string Output, int ExitCode)> GetVersionAsync(string exePath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exePath, "--version")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var p = Process.Start(psi)!;
        var output = await p.StandardOutput.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        return (output, p.ExitCode);
    }

    public async Task<int> LaunchAndWaitAsync(string exePath, string? romPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exePath, romPath is null ? "" : $"\"{romPath}\"")
        {
            UseShellExecute = false,
        };
        using var p = Process.Start(psi)!;
        await p.WaitForExitAsync(ct);
        return p.ExitCode;
    }

    public static EmulatorInstallation Snapshot(string exePath)
        => new(Version, exePath, ArchiveSha256, DateTimeOffset.UtcNow);

    private static string? FindExe(string extractDir)
        => Directory.EnumerateFiles(extractDir, "mGBA.exe", SearchOption.AllDirectories).FirstOrDefault();

    private static bool Sha256Matches(string path, string expected)
        => !File.Exists(path) || string.Equals(
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))), expected, StringComparison.Ordinal);

    private static async Task<string> DownloadSevenZipAsync(string sevenZipPath, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(sevenZipPath)!);
        using var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("pokedexus-dev");
        await using var stream = await client.GetStreamAsync(SevenZipUrl, ct);
        await using var file = File.Create(sevenZipPath);
        await stream.CopyToAsync(file, ct);
        return sevenZipPath;
    }
}