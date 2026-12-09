using System.Diagnostics;
using System.IO;
using System.Windows;
using Velopack;

namespace PokeNexus.App;

public partial class App : Application
{
    public static UiTestOptions? UiTest { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Emulators (especially Ryujinx) refuse to run elevated. PokeNexus needs
        // no admin rights. If it was started elevated (e.g. launched by the admin
        // installer, or "Run as administrator"), relaunch at a normal user token.
        if (IsElevated())
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
                try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{exe}\"") { UseShellExecute = true }); } catch { }
            Shutdown();
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(StartupLogPath)!);
        File.AppendAllText(StartupLogPath, $"{DateTime.UtcNow:O} args=[{string.Join(" | ", e.Args)}]{Environment.NewLine}");
        VelopackApp.Build().Run();
        if (e.Args.Length >= 2 && e.Args[0] == "--apply-update")
        {
            _ = ApplyUpdateAsync(e.Args[1]);
            return;
        }
        UiTest = ParseUiTestArgs(e.Args);
        base.OnStartup(e);
    }

    private static UiTestOptions? ParseUiTestArgs(string[] args)
    {
        if (!args.Contains("--uitest")) return null;
        var outPath = Path.Combine(Path.GetTempPath(), "pokenexus-uitest-evidence.json");
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i] == "--out") outPath = args[i + 1];
        return new UiTestOptions(outPath);
    }

    private static bool IsElevated()
    {
        try
        {
            using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(id)
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    private static string StartupLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PokeNexus", "startup.log");

    public sealed record UiTestOptions(string OutPath);

    private async Task ApplyUpdateAsync(string feedPath)
    {
        try
        {
            var mgr = new UpdateManager(feedPath);
            var update = await mgr.CheckForUpdatesAsync();
            if (update is null) Shutdown(0);
            await mgr.DownloadUpdatesAsync(update!);
            mgr.ApplyUpdatesAndExit(update!);
        }
        catch (Exception ex)
        {
            File.AppendAllText(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PokeNexus", "update-error.log"),
                $"{DateTime.UtcNow:O} {ex}{Environment.NewLine}");
            Shutdown(1);
        }
    }
}