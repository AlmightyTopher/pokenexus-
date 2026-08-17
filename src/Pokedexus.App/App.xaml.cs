using System.IO;
using System.Windows;
using Velopack;

namespace Pokedexus.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        File.AppendAllText(StartupLogPath, $"{DateTime.UtcNow:O} args=[{string.Join(" | ", e.Args)}]{Environment.NewLine}");
        VelopackApp.Build().Run();
        if (e.Args.Length >= 2 && e.Args[0] == "--apply-update")
        {
            _ = ApplyUpdateAsync(e.Args[1]);
            return;
        }
        base.OnStartup(e);
    }

    private static string StartupLogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Pokedexus", "startup.log");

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
                    "Pokedexus", "update-error.log"),
                $"{DateTime.UtcNow:O} {ex}{Environment.NewLine}");
            Shutdown(1);
        }
    }
}