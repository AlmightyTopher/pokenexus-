using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using PokeNexus.Emulators;

namespace PokeNexus.App;

public partial class MainWindow : Window
{
    private readonly StateStore _state;
    private UiBridge? _bridge;

    public MainWindow()
    {
        InitializeComponent();
        _state = StateStore.Load();
        _state.Version = Assembly.GetEntryAssembly()?
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "?";
        _state.LaunchCount++;
        _state.Save();
        VersionText.Text = $"v{_state.Version}";
        // Esc closes the launcher (handled here, not only in JS, so it works
        // regardless of whether the WebView2 content currently has focus).
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == System.Windows.Input.Key.K
                     && System.Windows.Input.Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Control)
            {
                var idx = _state.LastSelectedIndex;
                if (_bridge is not null && idx >= 0 && idx < _bridge.GamePayloads.Count)
                {
                    _ = _bridge.ReconfigureControllerAsync(idx);
                    e.Handled = true;
                }
            }
        };
        RunPreflight();
        _ = InitializeWebViewAsync();
    }

    // First-run (and every-run) system check: verifies the runtime, emulators,
    // keys, firmware, and ROMs are all present, and reports anything missing.
    private void RunPreflight()
    {
        var results = Preflight.Run();
        var repaired = results.Where(i => i.State == PreflightState.Repaired).ToList();
        var problems = results.Where(i => i.State is PreflightState.Blocked or PreflightState.Fail).ToList();
        if (repaired.Count == 0 && problems.Count == 0) return;

        var lines = new List<string>();
        foreach (var i in repaired) lines.Add($"- {i.Name}: repaired ({i.Detail})");
        foreach (var i in problems) lines.Add($"- {i.Name}: {i.Detail}");

        var blocking = problems.Any(i => i.Blocking);
        // Never open a modal dialog during the automated gate; it would deadlock it.
        if (App.UiTest is null)
        MessageBox.Show(
            "PokeNexus system check:\n\n" + string.Join("\n", lines) + "\n\n" +
            (blocking
                ? "A required component could not be repaired, so the launcher cannot start."
                : "The launcher will still start, but some games may not run."),
            "PokeNexus - System Check",
            MessageBoxButton.OK,
            blocking ? MessageBoxImage.Error : MessageBoxImage.Warning);
        if (blocking)
        {
            Application.Current.Shutdown();
        }
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(
                null, null,
                new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
            await WebView.EnsureCoreWebView2Async(env);

            if (Environment.GetEnvironmentVariable("POKENEXUS_DIAG") == "1")
                _ = AttachDiagnosticsAsync();

            var uiRoot = Path.Combine(AppContext.BaseDirectory, "ui");
            if (!Directory.Exists(uiRoot) || !File.Exists(Path.Combine(uiRoot, "index.html")))
                throw new FileNotFoundException($"UI build not found (expected index.html in {uiRoot}).");

            WebView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                "pokenexus.ui", uiRoot, CoreWebView2HostResourceAccessKind.Allow);
            WebView.CoreWebView2.WebMessageReceived += (_, e) => _ = HandleMessageAsync(e);

            _bridge = new UiBridge(this, WebView, _state);

            // Navigate first so the page (dark shell + hint) appears immediately,
            // then do the slow ROM scan, then post init once with correct flags.
            var tcs = new TaskCompletionSource();
            WebView.CoreWebView2.NavigationCompleted += (_, _) => tcs.TrySetResult();
            WebView.CoreWebView2.Navigate("https://pokenexus.ui/index.html");
            await tcs.Task.WaitAsync(TimeSpan.FromSeconds(30));

            await _bridge.InitializeAsync();
            await Task.Delay(500);
            _bridge.PostInit();

            // Post the catalog immediately above; the ROM scan runs in the
            // background and re-posts once the launchable flags are known.
            _ = ScanRomsInBackgroundAsync();

            // Remember the selected game, and (interactive only) restore it once
            // the entry timeline has settled.
            _bridge.FrontChanged += i =>
            {
                if (i < 0) return;
                _state.LastSelectedIndex = i;
                _state.Save();
            };
            if (App.UiTest is null && _state.Features.RestoreLastGame)
            {
                var last = _state.LastSelectedIndex;
                var restored = false;
                _bridge.FrontChanged += i =>
                {
                    if (i >= 0 && !restored && last > 0 && last < _bridge.GamePayloads.Count)
                    {
                        restored = true;
                        _bridge.Post("focus", new { index = last });
                    }
                };
            }

            if (App.UiTest is not null)
                _ = new UiTestGate(this, _bridge).RunAsync(App.UiTest.OutPath);
            else
                _ = CheckForUpdatesAsync();
        }
        catch (Exception ex)
        {
            Logger.Error("ui", "UI init failed", ex);
            VersionText.Text = $"UI failed: {ex.Message}";
            if (App.UiTest is not null) Application.Current.Shutdown(1);
        }
    }

    private async Task ScanRomsInBackgroundAsync()
    {
        await _bridge!.ScanRomsAsync();
        _bridge.PostInit();
    }

    private async Task HandleMessageAsync(CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_bridge is null) return;
        try
        {
            await _bridge.HandleMessageAsync(e.WebMessageAsJson);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"bridge error: {ex}");
        }
    }

    // Check the pinned emulators for newer GitHub releases (rate-limited to once
    // a day). A newer tag posts a `notice` toast; failures are silent.
    private async Task CheckForUpdatesAsync()
    {
        try
        {
            if (!_state.Features.UpdateNotices) return;
            if (DateTime.UtcNow - _state.LastUpdateCheckUtc < TimeSpan.FromHours(24)) return;
            _state.LastUpdateCheckUtc = DateTime.UtcNow;
            _state.Save();

            var checks = new (string Name, string Installed, string Repo, Task<string?> Latest)[]
            {
                ("mGBA", MgbaAdapter.Version, MgbaAdapter.Repo, new MgbaAdapter().CheckForUpdateAsync(CancellationToken.None)),
                ("melonDS", MelonDsAdapter.Version, MelonDsAdapter.Repo, new MelonDsAdapter().CheckForUpdateAsync(CancellationToken.None)),
                ("Azahar", AzaharAdapter.Version, AzaharAdapter.Repo, new AzaharAdapter().CheckForUpdateAsync(CancellationToken.None)),
            };
            foreach (var c in checks)
            {
                var latest = await c.Latest;
                if (latest is not null && latest.TrimStart('v') != c.Installed.TrimStart('v'))
                    _bridge?.Post("notice", new
                    {
                        message = $"{c.Name} {latest} is available (installed {c.Installed}).",
                        actionLabel = "View update",
                        actionUrl = $"https://github.com/{c.Repo}/releases/latest",
                    });
            }
        }
        catch (Exception ex)
        {
            Logger.Warn("update", $"update check failed: {ex.Message}");
        }
    }

    // Diagnostic: WebView2 SDK 1.0.2903.40 has no ConsoleMessage event, so JS is
    // debugged via the DevTools Protocol. Set POKENEXUS_DIAG=1 to dump console +
    // exceptions to %TEMP%\pokenexus-devtools.log and a rendered frame to
    // %TEMP%\pokenexus-render.png.
    private async Task AttachDiagnosticsAsync()
    {
        try
        {
            var core = WebView.CoreWebView2;
            var logPath = Path.Combine(Path.GetTempPath(), "pokenexus-devtools.log");
            File.WriteAllText(logPath, "PokeNexus diagnostics\n");
            void Log(string line) => File.AppendAllText(logPath, line + Environment.NewLine);

            core.GetDevToolsProtocolEventReceiver("Runtime.consoleAPICalled").DevToolsProtocolEventReceived += (s, e) =>
                Log("CONSOLE " + e.ParameterObjectAsJson);
            core.GetDevToolsProtocolEventReceiver("Runtime.exceptionThrown").DevToolsProtocolEventReceived += (s, e) =>
                Log("EXCEPTION " + e.ParameterObjectAsJson);

            await core.CallDevToolsProtocolMethodAsync("Runtime.enable", "{}");

            var eval = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                "{\"expression\":\"(()=>{const c=document.createElement('canvas');const gl=c.getContext('webgl2')||c.getContext('webgl');return gl? gl.getParameter(gl.MAX_VERTEX_UNIFORM_VECTORS)+'/'+gl.getParameter(gl.MAX_FRAGMENT_UNIFORM_VECTORS):'no-webgl';})()\",\"returnByValue\":true}");
            Log("WEBGL LIMITS " + eval);

            await Task.Delay(12000);

            await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate", "{\"expression\":\"console.log('PING-CONSOLE-TEST')\"}");

            var state = await core.CallDevToolsProtocolMethodAsync("Runtime.evaluate",
                "{\"expression\":\"(()=>{const p=window.__px;if(!p)return 'no __px';const u=p.uniforms;const m=p.renderer.info.memory;const s=p.state;return JSON.stringify({count:p.params.count,imageCount:p.imageCount,shown:p.getShown(),state:{progress:s.progress,launch:s.launch,spread:s.spread,spin:s.spin,shift:s.shift},uCount:u.uCount.value,uTextured:u.uTextured.value,uSize:u.uSize.value.toArray(),uRadius:u.uRadius.value,uPos0:u.uPos.value[0].toArray(),uPos1:u.uPos.value[1].toArray(),uScale0:u.uScale.value[0].toArray(),uScale1:u.uScale.value[1].toArray(),uBlend:u.uBlend.value,canvas:p.renderer.domElement.width+'x'+p.renderer.domElement.height,programs:p.renderer.info.programs.length,frames:p.renderer.info.render.frame,textures:m.textures,geometries:m.geometries});})()\",\"returnByValue\":true}");
            Log("STATE " + state);

            var shot = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{\"format\":\"png\"}");
            using var doc = JsonDocument.Parse(shot);
            var data = doc.RootElement.GetProperty("data").GetString();
            if (data is not null)
                File.WriteAllBytes(Path.Combine(Path.GetTempPath(), "pokenexus-render.png"), Convert.FromBase64String(data));
            Log("SCREENSHOT saved");
        }
        catch (Exception ex)
        {
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "pokenexus-devtools.log"), "DIAG FAILED: " + ex + Environment.NewLine);
        }
    }
}