using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace PokeNexus.Emulators;

public sealed class MelonDsAdapter
{
    public const string PackageId = "com.pokenexus.emulator.melonds";
    public const string Version = "1.1";
    public const string Repo = "melonDS-emu/melonDS";
    public const string DownloadUrl = "https://github.com/melonDS-emu/melonDS/releases/download/1.1/melonDS-1.1-windows-x86_64.zip";
    public const string ArchiveSha256 = "9f3f8a244103be20b5b657af5b0ed1b2a66bb20a7181476a6d294c9a53d4f8c8";

    public async Task<string?> CheckForUpdateAsync(CancellationToken ct)
        => await ReleaseChecker.LatestVersionAsync(Repo, ct);

    public async Task<string> EnsureInstalledAsync(string depsRoot, CancellationToken ct)
    {
        var archivePath = Path.Combine(depsRoot, "melonds", $"melonDS-{Version}-windows-x86_64.zip");
        var extractDir = Path.Combine(depsRoot, "melonds", Version);
        var exePath = Directory.Exists(extractDir) ? FindExe(extractDir) : null;

        if (exePath is null || !File.Exists(archivePath) || !Sha256Matches(archivePath, ArchiveSha256))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
            await Downloader.DownloadAsync(DownloadUrl, archivePath, ct);
        }

        if (!Sha256Matches(archivePath, ArchiveSha256))
            throw new InvalidDataException($"melonDS archive hash mismatch: {archivePath}");

        if (exePath is null)
        {
            Directory.CreateDirectory(extractDir);
            ZipFile.ExtractToDirectory(archivePath, extractDir);
            exePath = FindExe(extractDir)
                ?? throw new InvalidDataException("melonDS.exe not found after extraction.");
        }

        return exePath;
    }

    public async Task<int> LaunchAndWaitAsync(string exePath, string? romPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(exePath, romPath is null ? "" : $"\"{romPath}\"") { UseShellExecute = false };
        using var p = Process.Start(psi)!;
        await p.WaitForExitAsync(ct);
        return p.ExitCode;
    }

    private static string? FindExe(string extractDir)
        => Directory.EnumerateFiles(extractDir, "melonDS.exe", SearchOption.AllDirectories).FirstOrDefault();

    private static bool Sha256Matches(string path, string expected)
        => !File.Exists(path) || string.Equals(
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))), expected, StringComparison.Ordinal);
}
