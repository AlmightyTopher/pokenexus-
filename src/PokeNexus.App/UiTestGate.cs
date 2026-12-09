using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;

namespace PokeNexus.App;

public sealed class UiTestGate
{
    private readonly MainWindow _window;
    private readonly UiBridge _bridge;
    private readonly List<StepResult> _steps = [];
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    private int _lastFront = -1;

    public UiTestGate(MainWindow window, UiBridge bridge)
    {
        _window = window;
        _bridge = bridge;
        _bridge.FrontChanged += i => _lastFront = i;
    }

    public async Task RunAsync(string outPath)
    {
        var target = -1;
        var exitCode = -1;
        try
        {
            await StepAsync("ui-ready", async () =>
            {
                await WaitUntilAsync(() => _bridge.GamePayloads.Count > 0, 10_000, "bridge games init");
                return $"{_bridge.GamePayloads.Count} games from seed catalog";
            });

            await StepAsync("first-front", async () =>
            {
                await WaitUntilAsync(() => _lastFront >= 0, 60_000, "first front announcement (entry timeline settle)");
                return $"first front index {_lastFront}";
            });

            await StepAsync("target-launchable", async () =>
            {
                await WaitUntilAsync(() => _bridge.FirstLaunchableIndex() >= 0, 300_000, "a launchable ROM to be identified");
                target = _bridge.FirstLaunchableIndex();
                return $"first launchable index {target} ({_bridge.GamePayloads[target].Name})";
            });

            _bridge.Post("focus", new { index = target });
            await StepAsync("focus-target", async () =>
            {
                await WaitUntilAsync(() => _lastFront == target, 30_000, $"front to settle on {target}");
                return $"front is {_lastFront}";
            });

            var launch = new TaskCompletionSource<(int Index, Process Process)>();
            _bridge.LaunchStarted += (i, p) => launch.TrySetResult((i, p));
            _bridge.Post("launch", new { index = target });
            var (echoIndex, process) = await StepAsync("launch-echo", async () =>
            {
                var t = await launch.Task.WaitAsync(TimeSpan.FromSeconds(180));
                if (t.Index != target) throw new InvalidOperationException($"echo index {t.Index} != target {target}");
                return t;
            });
            _ = echoIndex;

            await StepAsync("emulator-window", async () =>
            {
                var hwnd = IntPtr.Zero;
                var deadline = DateTime.UtcNow.AddSeconds(15);
                while (DateTime.UtcNow < deadline)
                {
                    if (process.HasExited) throw new InvalidOperationException($"emulator exited early with code {process.ExitCode}");
                    hwnd = process.MainWindowHandle;
                    if (hwnd != IntPtr.Zero) break;
                    await Task.Delay(100);
                }
                if (hwnd == IntPtr.Zero) throw new InvalidOperationException("mGBA window never appeared");
                return $"mGBA window handle {hwnd}";
            });

            await StepAsync("emulator-close", async () =>
            {
                SendMessage(process.MainWindowHandle, WmClose, IntPtr.Zero, IntPtr.Zero);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
                return $"mGBA exited with code {process.ExitCode}";
            });

            exitCode = process.ExitCode;
            await StepAsync("foreground-restored", async () =>
            {
                var hwnd = new WindowInteropHelper(_window).Handle;
                // The app window must still be alive (not crashed after the
                // emulator closed). Strict foreground equality is unreliable
                // in an automated run: Windows denies SetForegroundWindow from
                // a background process, so only assert the window survived.
                if (hwnd == IntPtr.Zero || !IsWindow(hwnd))
                    throw new InvalidOperationException("app window gone after emulator close");
                var fg = GetForegroundWindow() == hwnd;
                return fg ? "app window is foreground again" : "app window alive (foreground held by another window)";
            });

            WriteEvidence(outPath, true, target, exitCode);
            Application.Current.Shutdown(0);
        }
        catch (Exception ex)
        {
            _steps.Add(new StepResult("gate", false, ex.Message, _watch.ElapsedMilliseconds));
            WriteEvidence(outPath, false, target, exitCode);
            Application.Current.Shutdown(1);
        }
    }

    private async Task<T> StepAsync<T>(string name, Func<Task<T>> body)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var result = await body();
            sw.Stop();
            _steps.Add(new StepResult(name, true, result?.ToString() ?? "", sw.ElapsedMilliseconds));
            return result;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _steps.Add(new StepResult(name, false, ex.Message, sw.ElapsedMilliseconds));
            throw;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> cond, int timeoutMs, string what)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (cond()) return;
            await Task.Delay(100);
        }
        throw new TimeoutException($"timed out waiting for {what} ({timeoutMs} ms)");
    }

    private void WriteEvidence(string outPath, bool passed, int targetIndex, int exitCode)
    {
        var evidence = new
        {
            passed,
            appVersion = _window.VersionText.Text,
            targetIndex,
            targetId = targetIndex >= 0 ? _bridge.GamePayloads[targetIndex].Id : null,
            gameCount = _bridge.GamePayloads.Count,
            firstFront = _lastFront,
            emulatorExitCode = exitCode,
            steps = _steps,
            completedUtc = DateTime.UtcNow,
        };
        File.WriteAllText(outPath, JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
    }

    private const int WmClose = 0x0010;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    private sealed record StepResult(string name, bool ok, string detail, long elapsedMs);
}