using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace PokeNexus.Emulators;

public sealed class AzaharAdapter
{
    public const string PackageId = "com.pokenexus.emulator.azahar";
    public const string Version = "2126.0";
    public const string Repo = "azahar-emu/azahar";
    public const string DownloadUrl = "https://github.com/azahar-emu/azahar/releases/download/2126.0/azahar-windows-msvc-2126.0.zip";
    public const string ArchiveSha256 = "bacf010b89c8b0ec38164a9aa11bdfce98f47c99e8364c93a4a97240ba86e3ed";

    public async Task<string?> CheckForUpdateAsync(CancellationToken ct)
        => await ReleaseChecker.LatestVersionAsync(Repo, ct);

    // 3DS games may be encrypted; Azahar needs user-supplied AES keys/firmware
    // (aes_keys.txt + boot9, from the user's own console) to decrypt and run them.
    public async Task<string> EnsureInstalledAsync(string depsRoot, CancellationToken ct)
    {
        var archivePath = Path.Combine(depsRoot, "azahar", $"azahar-windows-msvc-{Version}.zip");
        var extractDir = Path.Combine(depsRoot, "azahar", Version);
        var exePath = Directory.Exists(extractDir) ? FindExe(extractDir) : null;

        if (exePath is null || !File.Exists(archivePath) || !Sha256Matches(archivePath, ArchiveSha256))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);
            await Downloader.DownloadAsync(DownloadUrl, archivePath, ct);
        }

        if (!Sha256Matches(archivePath, ArchiveSha256))
            throw new InvalidDataException($"Azahar archive hash mismatch: {archivePath}");

        if (exePath is null)
        {
            Directory.CreateDirectory(extractDir);
            ZipFile.ExtractToDirectory(archivePath, extractDir);
            exePath = FindExe(extractDir)
                ?? throw new InvalidDataException("azahar.exe not found after extraction.");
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
        => Directory.EnumerateFiles(extractDir, "azahar.exe", SearchOption.AllDirectories).FirstOrDefault();

    private static bool Sha256Matches(string path, string expected)
        => !File.Exists(path) || string.Equals(
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))), expected, StringComparison.Ordinal);
}
