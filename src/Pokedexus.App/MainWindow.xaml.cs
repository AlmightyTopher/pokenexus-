using System.Reflection;
using System.Windows;
using Velopack;

namespace Pokedexus.App;

public partial class MainWindow : Window
{
    private readonly StateStore _state;

    public MainWindow()
    {
        InitializeComponent();
        _state = StateStore.Load();
        _state.Version = Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "?";
        _state.LaunchCount++;
        _state.Save();
        VersionText.Text = $"Version: {_state.Version}";
        LaunchCountText.Text = $"Launches (persisted): {_state.LaunchCount}";
    }

    private async void CheckButton_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Checking...";
        try
        {
            var mgr = new UpdateManager(FeedBox.Text);
            var update = await mgr.CheckForUpdatesAsync();
            StatusText.Text = update is null
                ? "No update available."
                : $"Update available: {update.TargetFullRelease.Version}";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Check failed: {ex.Message}";
        }
    }

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        StatusText.Text = "Downloading...";
        try
        {
            var mgr = new UpdateManager(FeedBox.Text);
            var update = await mgr.CheckForUpdatesAsync();
            if (update is null)
            {
                StatusText.Text = "No update available.";
                return;
            }
            await mgr.DownloadUpdatesAsync(update, progress => StatusText.Text = $"Downloading... {progress * 100:F0}%");
            StatusText.Text = "Applying update and restarting...";
            mgr.ApplyUpdatesAndExit(update);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Update failed: {ex.Message}";
        }
    }
}