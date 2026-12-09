using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PokeNexus.App;

// Non-blocking controller-onboarding overlay. It is NOT a modal dialog: it sits as
// a small translucent ribbon toward the bottom of the screen so the carousel and
// the rest of PokeNexus stay fully usable while the user calibrates. Only the
// buttons are interactive; completing (I've set my controller) or Cancel calls back
// so the caller can proceed (e.g. launch the requested game).
public sealed class ControllerSetupWindow : Window
{
    private readonly string _emu;
    private readonly string _menu;
    private readonly Func<Task<int>> _launchEmulatorSetup;
    private readonly Action<string> _onDone;   // "Complete" / "Canceled"
    private readonly TextBlock _status;
    private readonly System.Windows.Controls.Button _confirmBtn;
    private bool _done;

    public ControllerSetupWindow(string emulator, string menu, Func<Task<int>> launchEmulatorSetup, Action<string> onDone)
    {
        _emu = emulator;
        _menu = menu;
        _launchEmulatorSetup = launchEmulatorSetup;
        _onDone = onDone;

        // Non-modal, translucent, borderless, floats above the app.
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;

        var panel = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(235, 20, 20, 24)),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Opacity = 0.94,
        };

        var body = new StackPanel { MaxWidth = 460 };

        var title = new TextBlock
        {
            Text = $"Controller setup — {_emu}",
            Foreground = Brushes.White,
            FontWeight = FontWeights.SemiBold,
            FontSize = 14,
            Margin = new Thickness(0, 0, 0, 6),
        };
        var intro = new TextBlock
        {
            Text = $"Set up your controller once so you can play. Controller settings for {_emu}:  {_menu}  " +
                   $"Close {_emu} when you are finished and PokeNexus continues automatically; or click \"I've set my controller\" any time.",
            Foreground = Brushes.LightGray,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };

        _status = new TextBlock
        {
            Text = "",
            Foreground = Brushes.Gold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };

        var tests = MakeButton("Test / Calibrate Controller in Windows", () => OpenWindowsGameControllers());
        var openBtn = MakeButton($"Open {_emu} Setup", async () => await OpenEmulatorSetupAsync());
        _confirmBtn = MakeButton("I've set my controller", () => Finish("Complete"));
        var cancelBtn = MakeButton("Cancel", () => Finish("Canceled"));

        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var b in new[] { openBtn, tests, _confirmBtn, cancelBtn }) { row.Children.Add(b); }

        body.Children.Add(title);
        body.Children.Add(intro);
        body.Children.Add(_status);
        body.Children.Add(row);
        panel.Child = body;
        Content = panel;
    }

    private Button MakeButton(string text, Action handler)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(10, 5, 10, 5),
            Margin = new Thickness(0, 0, 8, 0),
            Background = new SolidColorBrush(Color.FromArgb(48, 90, 200, 120)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
        };
        b.Click += (_, _) => handler();
        return b;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // Keep it out of the way: bottom-center, above the taskbar.
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + ((wa.Width - ActualWidth) / 2);
        Top = wa.Top + wa.Height - ActualHeight - 16;
    }

    private void OpenWindowsGameControllers()
    {
        try { Process.Start(new ProcessStartInfo("control.exe", "joy.cpl") { UseShellExecute = true }); }
        catch (Exception ex) { _status.Text = "Could not open the Windows controller panel: " + ex.Message; }
    }

    private async Task OpenEmulatorSetupAsync()
    {
        _status.Text = $"Opening {_emu} (windowed, no game). Configure your controller there, then close {_emu} and PokeNexus continues automatically.";
        try
        {
            var rc = await _launchEmulatorSetup();
            if (_done) return; // user already confirmed or canceled while it was open
            if (rc == 0)
            {
                // The user finished configuring and closed the emulator normally,
                // so the setup UI must not keep sitting there looking stuck.
                _status.Text = $"{_emu} closed. Controller setup marked complete.";
                Finish("Complete");
            }
            else
            {
                _status.Text = $"{_emu} closed (exit {rc}). If your controller works now, click \"I've set my controller\".";
            }
        }
        catch (Exception ex)
        {
            _status.Text = $"Could not open {_emu}: {ex.Message}";
        }
    }

    // Fires the caller callback and closes exactly once, so a late auto-complete
    // after the user already canceled (or vice versa) cannot double-report.
    private void Finish(string outcome)
    {
        if (_done) return;
        _done = true;
        _onDone(outcome);
        Close();
    }
}
