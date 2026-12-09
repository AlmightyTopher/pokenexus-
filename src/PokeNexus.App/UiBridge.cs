using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Wpf;
using PokeNexus.Core;
using PokeNexus.Emulators;
using PokeNexus.Providers.Libretro;

namespace PokeNexus.App;

public sealed class UiBridge
{
    private static readonly string[] RomExtensions =
        [".gba", ".gb", ".gbc", ".nds", ".3ds", ".cia", ".cci", ".cxi", ".nsp", ".xci"];

    private readonly MainWindow _window;
    private readonly WebView2 _web;
    private readonly StateStore _state;
    private readonly string _repoRoot;
    private readonly MgbaAdapter _mgba = new();
    private readonly MelonDsAdapter _melonds = new();
    private readonly AzaharAdapter _azahar = new();
    private readonly SwitchAdapter _switch = new();
    private readonly LaunchGate _launchGate = new();
    private LibretroRomIdentificationProvider _identify = null!;
    private readonly Dictionary<string, string> _romByGameId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _updateByGameId = new(StringComparer.Ordinal);
    private Game[] _games = [];

    public event Action<int>? Ready;
    public event Action<int>? FrontChanged;
    public event Action<int, Process>? LaunchStarted;

    public IReadOnlyList<GamePayload> GamePayloads { get; private set; } = [];
    public Process? CurrentEmulator { get; private set; }

    public UiBridge(MainWindow window, WebView2 web, StateStore state)
    {
        _window = window;
        _web = web;
        _state = state;
        _repoRoot = Path.GetFullPath(AppContext.BaseDirectory);
    }

    public Task InitializeAsync()
    {
        var datDir = Path.Combine(_repoRoot, "data", "dat");
        if (!Directory.Exists(datDir))
            throw new DirectoryNotFoundException($"DAT directory not found: {datDir}");
        var entries = new List<DatEntry>();
        foreach (var dat in Directory.EnumerateFiles(datDir, "*.dat"))
            entries.AddRange(DatParser.Parse(dat));
        _identify = new LibretroRomIdentificationProvider(entries);

        _games = SeedCatalog.Seed().Games.ToArray();
        RefreshPayloads();
        return Task.CompletedTask;
    }

    // Runs the (slow) ROM scan off the UI thread and rebuilds the payloads so
    // the launchable flags update once identification finishes.
    public Task ScanRomsAsync()
        => Task.Run(() =>
        {
            ScanRoms();
            RefreshPayloads();
        });

    private void RefreshPayloads()
        => GamePayloads = _games.Select(g =>
        {
            var (year, summary) = GameMetadataTable.Get(g.Id);
            return new GamePayload(
                g.Id.Value, g.DisplayName, PlatformKey(g.Platform), _romByGameId.ContainsKey(g.Id.Value), year, summary,
                _updateByGameId.ContainsKey(g.Id.Value));
        }).ToArray();

    private void ScanRoms()
    {
        var root = Path.Combine(_repoRoot, "data", "roms");
        if (!Directory.Exists(root)) return;

        var cache = LoadScanCache();
        var dirty = false;

        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (!RomExtensions.Contains(ext)) continue;

        var info = new FileInfo(file);

        // Track Switch updates (cheap filename match, independent of the cache).
        if (ext is ".nsp" or ".xci")
        {
            var upd = SwitchRomMapper.MatchUpdate(Path.GetFileName(file));
            if (upd is not null && !_updateByGameId.ContainsKey(upd.Value.Value))
                _updateByGameId[upd.Value.Value] = file;
        }

        if (cache.TryGetValue(file, out var cached)
                && cached.Size == info.Length && cached.Mtime == info.LastWriteTimeUtc.Ticks)
            {
                if (cached.GameId is not null && !_romByGameId.ContainsKey(cached.GameId))
                    _romByGameId[cached.GameId] = file;
                continue;
            }

            try
            {
                GameId? matched;
                if (ext is ".nsp" or ".xci")
                {
                    matched = SwitchRomMapper.Match(Path.GetFileName(file));
                }
                else if (ext is ".3ds" or ".cia" or ".cci" or ".cxi")
                {
                    var name = Path.GetFileName(file);
                    // Title ID present → only base games (00040000...) are
                    // playable; updates/DLC/demos are skipped rather than bound
                    // to the base title.
                    matched = ThreeDsTitleIdMap.HasTitleId(name)
                        ? ThreeDsTitleIdMap.BaseGame(name)
                        : IdentifyBySha1OrName(file);
                }
                else
                {
                    matched = IdentifyBySha1OrName(file);
                }

                cache[file] = new CachedRom(matched?.Value, info.Length, info.LastWriteTimeUtc.Ticks);
                dirty = true;

                if (matched is null) continue;
                if (!_romByGameId.ContainsKey(matched.Value.Value)) _romByGameId[matched.Value.Value] = file;
            }
            catch (IOException)
            {
                // ponytail: unreadable ROM is skipped; gate will surface missing launchable games
            }
        }

        if (dirty) SaveScanCache(cache);
    }

    private sealed record CachedRom(string? GameId, long Size, long Mtime);

    private static string ScanCachePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PokeNexus", "romscan.json");

    private static Dictionary<string, CachedRom> LoadScanCache()
    {
        try
        {
            if (!File.Exists(ScanCachePath)) return new(StringComparer.OrdinalIgnoreCase);
            return JsonSerializer.Deserialize<Dictionary<string, CachedRom>>(File.ReadAllText(ScanCachePath))
                ?? new(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static void SaveScanCache(Dictionary<string, CachedRom> cache)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScanCachePath)!);
            File.WriteAllText(ScanCachePath, JsonSerializer.Serialize(cache));
        }
        catch
        {
            // cache write is best-effort; a failed write just means a rescan next launch
        }
    }

    private GameId? IdentifyBySha1OrName(string file)
    {
        var sha1 = FileHash.Sha1OfFile(file);
        var ids = _identify.IdentifyAsync(file, sha1, CancellationToken.None).GetAwaiter().GetResult();
        if (ids.Count > 0) return ids[0];
        // Decrypted/trimmed/repacked dumps (scene tags, region variants) don't
        // hash-match the No-Intro DATs but are still playable — fall back to the
        // canonical name.
        return LibretroRomIdentificationProvider.Map(StripDiacritics(Path.GetFileNameWithoutExtension(file)).Replace("-", " "));
    }

    public int FirstLaunchableIndex()
    {
        for (var i = 0; i < _games.Length; i++)
            if (_romByGameId.ContainsKey(_games[i].Id.Value)) return i;
        return -1;
    }

    public string? RomPathFor(int index)
        => index >= 0 && index < _games.Length && _romByGameId.TryGetValue(_games[index].Id.Value, out var p) ? p : null;

    public void Post(string type, object payload)
    {
        var json = JsonSerializer.Serialize(
            new { type, payload },
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        _web.CoreWebView2?.PostWebMessageAsJson(json);
    }

    public void PostInit()
    {
        Post("init", new { games = GamePayloads, settings = SettingsPayload() });
    }

    // Toggle state mirrored to the UI. Keys match AppSettings.TrySet.
    private object SettingsPayload() => new
    {
        music = _state.Features.Music,
        wtp = _state.Features.WhosThatPokemon,
        updateNotices = _state.Features.UpdateNotices,
        notices = _state.Features.Notices,
        controllerPrompt = _state.Features.ControllerPrompt,
        restoreLastGame = _state.Features.RestoreLastGame,
        intro = _state.Features.Intro,
    };

    public async Task HandleMessageAsync(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var type = doc.RootElement.GetProperty("type").GetString() ?? "";
        var index = doc.RootElement.TryGetProperty("index", out var idx) ? idx.GetInt32() : -1;
        switch (type)
        {
            case "ready":
                if (doc.RootElement.TryGetProperty("count", out var c) && c.GetInt32() != GamePayloads.Count)
                    PostInit();
                Ready?.Invoke(index);
                break;
            case "front":
                FrontChanged?.Invoke(index);
                break;
            case "launch":
                // Duplicate messages (key repeat, held gamepad A, rapid clicks)
                // must not start a second emulator while one launch is in flight.
                if (_launchGate.TryEnter())
                {
                    try { await LaunchAsync(index); }
                    finally { _launchGate.Exit(); }
                }
                break;
            case "reconfigure":
                if (index >= 0) await ReconfigureControllerAsync(index);
                break;
            case "open":
                OpenExternal(doc.RootElement);
                break;
            case "setSetting":
            {
                var key = doc.RootElement.TryGetProperty("key", out var k) ? k.GetString() : null;
                if (key is null) break;
                if (!doc.RootElement.TryGetProperty("value", out var v)
                    || (v.ValueKind != JsonValueKind.True && v.ValueKind != JsonValueKind.False)) break;
                if (_state.Features.TrySet(key, v.GetBoolean()))
                {
                    _state.Save();
                    Post("settings", SettingsPayload());
                }
                break;
            }
            case "resetSettings":
                ResetSettings();
                break;
            case "exit":
                Application.Current.Shutdown();
                break;
        }
    }

    // PokeNexus-only factory reset. Restores defaults (with a state backup) and
    // drops the regeneratable caches the app owns. ROMs, emulators, keys, firmware
    // and emulator saves are never touched.
    private void ResetSettings()
    {
        _state.ResetToFactory();
        foreach (var cache in new[] { ScanCachePath, CiaCachePath })
        {
            try { if (File.Exists(cache)) File.Delete(cache); } catch { /* best effort */ }
        }
        Post("settings", SettingsPayload());
        Post("resetLocal", new { });
        Post("notice", new { message = "PokeNexus settings were reset to defaults." });
    }

    // Opens an http(s) link (an emulator release page, say) in the user's default
    // browser. Non-web schemes are refused so the UI cannot launch arbitrary targets.
    private static void OpenExternal(JsonElement root)
    {
        if (!root.TryGetProperty("url", out var u)) return;
        var url = u.GetString();
        if (string.IsNullOrWhiteSpace(url)) return;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Logger.Warn("open", $"could not open {uri}: {ex.Message}");
        }
    }

    public async Task LaunchAsync(int index)
    {
        var romPath = RomPathFor(index);
        if (romPath is null)
        {
            Post("returned", new { exitCode = -1 });
            return;
        }

        var platform = _games[index].Platform;
        var depsRoot = Path.Combine(_repoRoot, "dependencies");
        var ct = CancellationToken.None;

        string? exePath;
        try
        {
            exePath = platform switch
            {
                GamePlatform.NintendoDS => await _melonds.EnsureInstalledAsync(depsRoot, ct),
                GamePlatform.Nintendo3DS => await _azahar.EnsureInstalledAsync(depsRoot, ct),
                GamePlatform.Switch => await ResolveSwitchAsync(depsRoot),
                _ => await _mgba.EnsureInstalledAsync(depsRoot, ct),
            };
        }
        catch (Exception ex)
        {
            Logger.Error("launch", "emulator unavailable", ex);
            Post("notice", new { message = $"Emulator unavailable: {ex.Message}" });
            Post("returned", new { exitCode = -2 });
            return;
        }

        if (exePath is null)
        {
            Post("returned", new { exitCode = -2 });
            return;
        }

        var (emuName, setupMenu) = EmulatorFor(platform);
        // The onboarding prompt is interactive. Automated runs (the --uitest gate)
        // must never block on it, otherwise launch verification times out.
        if (App.UiTest is null && _state.Features.ControllerPrompt && !_state.ControllerSetupComplete(emuName))
        {
            var outcome = await ShowControllerSetupAsync(emuName, setupMenu, () => LaunchEmulatorForSetupAsync(platform));
            if (outcome == "Complete")
            {
                _state.SetControllerSetupState(emuName, "Complete");
            }
            else
            {
                if (!string.Equals(outcome, "Canceled", StringComparison.OrdinalIgnoreCase))
                    _state.SetControllerSetupState(emuName, "InProgress");
                Post("returned", new { exitCode = -3 });
                return;
            }
        }

        // After setup is Complete the normal (full screen) launch proceeds.
        var fsFlag = platform == GamePlatform.Switch ? "--fullscreen" : "-f";
        var launchRom = romPath;
        if (platform == GamePlatform.Nintendo3DS && Path.GetExtension(romPath).Equals(".cia", StringComparison.OrdinalIgnoreCase))
            launchRom = await InstallCiaAsync(exePath, romPath);
        // WorkingDirectory is the emulator's own folder: Ryujinx resolves its
        // portable data relative to the running image, and this keeps any
        // relative asset/log lookup inside the emulator's own directory.
        var psi = new ProcessStartInfo(exePath, $"{fsFlag} \"{launchRom}\"")
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
        };
        var process = Process.Start(psi)!;
        CurrentEmulator = process;
        LaunchStarted?.Invoke(index, process);
        await process.WaitForExitAsync();
        var exitCode = process.ExitCode;
        Post("returned", new { exitCode });
        CurrentEmulator = null;
        RestoreForeground();
    }

    // .cia ROMs are installable archives, not direct-load. Install them
    // headlessly (-i) then launch the freshly installed title's .app file.
    // The installed .app path is cached so an encrypted CIA is only decrypted
    // on first launch.
    private static readonly Dictionary<string, string> CiaCache = LoadCiaCache();

    private static string CiaCachePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PokeNexus", "ciainstall.json");

    private static Dictionary<string, string> LoadCiaCache()
    {
        try
        {
            if (File.Exists(CiaCachePath))
                return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(CiaCachePath))
                    ?? new(StringComparer.OrdinalIgnoreCase);
        }
        catch { }
        return new(StringComparer.OrdinalIgnoreCase);
    }

    private static void SaveCiaCache()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CiaCachePath)!);
            File.WriteAllText(CiaCachePath, JsonSerializer.Serialize(CiaCache));
        }
        catch { }
    }

    private static async Task<string> InstallCiaAsync(string azaharExe, string ciaPath)
    {
        if (CiaCache.TryGetValue(ciaPath, out var cached) && File.Exists(cached))
            return cached;

        try
        {
            var install = Process.Start(new ProcessStartInfo(azaharExe, $"-i \"{ciaPath}\"") { UseShellExecute = false })!;
            await install.WaitForExitAsync();

            var exeDir = Path.GetDirectoryName(azaharExe)!;
            var titleDir = Path.Combine(exeDir, "user", "sdmc", "Nintendo 3DS",
                "00000000000000000000000000000000", "00000000000000000000000000000000", "title");
            if (Directory.Exists(titleDir))
            {
                var app = Directory.EnumerateFiles(titleDir, "*.app", SearchOption.AllDirectories)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();
                if (app is not null)
                {
                    CiaCache[ciaPath] = app;
                    SaveCiaCache();
                    return app;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error("launch", "CIA install failed", ex);
        }
        return ciaPath;
    }

    private Task<string?> ResolveSwitchAsync(string depsRoot)
    {
        var exe = _switch.FindExe(depsRoot);
        if (exe is null)
        {
            Post("notice", new { message = "Switch emulator (Ryujinx) not installed. Drop a build in dependencies/ryujinx/." });
            return Task.FromResult<string?>(null);
        }

        // Make sure the keys/firmware sit where this Ryujinx instance reads them
        // (<exeDir>\portable) before launching; an old split bundle gets linked.
        var portable = _switch.EnsurePortableLayout(exe, depsRoot);
        if (_switch.KeysDir(depsRoot, exe) is null)
        {
            Post("notice", new { message = "Switch keys missing. Add prod.keys/title.keys (dumped from your own Switch) to dependencies/ryujinx/portable/system/." });
            return Task.FromResult<string?>(null);
        }
        if (!SwitchAdapter.HasFirmware(portable))
        {
            Post("notice", new { message = "Switch firmware missing from the bundled Ryujinx data folder (dependencies/ryujinx/portable/system/Contents/registered)." });
            return Task.FromResult<string?>(null);
        }
        return Task.FromResult<string?>(exe);
    }

    // Launches the emulator for controller setup: windowed, no game, using its
    // normal portable-data directory. Waits until the user closes it.
    private async Task<int> LaunchEmulatorForSetupAsync(GamePlatform platform)
    {
        var depsRoot = Path.Combine(_repoRoot, "dependencies");
        var ct = CancellationToken.None;
        string exePath;
        try
        {
            exePath = platform switch
            {
                GamePlatform.NintendoDS => await _melonds.EnsureInstalledAsync(depsRoot, ct),
                GamePlatform.Nintendo3DS => await _azahar.EnsureInstalledAsync(depsRoot, ct),
                GamePlatform.Switch => await ResolveSwitchAsync(depsRoot)
                    ?? throw new InvalidOperationException("Ryujinx is not installed"),
                _ => await _mgba.EnsureInstalledAsync(depsRoot, ct),
            };
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Emulator unavailable: {ex.Message}", ex);
        }

        var psi = new ProcessStartInfo(exePath) // windowed, no ROM
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
        };
        var proc = Process.Start(psi)!;
        await proc.WaitForExitAsync();
        return proc.ExitCode;
    }

    // Shows the non-blocking controller-setup ribbon and waits for the user to
    // confirm ("Complete") or cancel ("Canceled") before returning.
    private async Task<string> ShowControllerSetupAsync(string emuName, string setupMenu, Func<Task<int>> launchSetup)
    {
        var tcs = new TaskCompletionSource<string>();
        var win = new ControllerSetupWindow(emuName, setupMenu, launchSetup, r => tcs.TrySetResult(r));
        win.Show();
        return await tcs.Task;
    }

    // Accessible "Configure / Reconfigure Controller" action. Opens the same
    // onboarding workflow for the selected game's emulator. Complete is kept
    // after a successful reconfiguration; Cancel changes nothing.
    public async Task ReconfigureControllerAsync(int index)
    {
        if (index < 0 || index >= _games.Length) return;
        var (emuName, setupMenu) = EmulatorFor(_games[index].Platform);
        var outcome = await ShowControllerSetupAsync(emuName, setupMenu, () => LaunchEmulatorForSetupAsync(_games[index].Platform));
        if (outcome == "Complete") _state.SetControllerSetupState(emuName, "Complete");
        else if (outcome != "Canceled") _state.SetControllerSetupState(emuName, "InProgress");
    }

    private void RestoreForeground()
    {
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (GetForegroundWindow() != hwnd)
        {
            SetForegroundWindow(hwnd);
            _window.Activate();
        }
    }

    private static string StripDiacritics(string s)
        => new string(s.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray());

    private static string PlatformKey(GamePlatform p) => p switch
    {
        GamePlatform.GameBoy => "gameboy",
        GamePlatform.GameBoyColor => "gameboy-color",
        GamePlatform.GameBoyAdvance => "gameboy-advance",
        GamePlatform.NintendoDS => "nintendo-ds",
        GamePlatform.Nintendo3DS => "nintendo-3ds",
        GamePlatform.Switch => "nintendo-switch",
        _ => "unknown",
    };

    // Maps a platform to the emulator name (used as the per-machine setup key)
    // and the path to its controller settings, for the first-launch prompt.
    private static (string Name, string Menu) EmulatorFor(GamePlatform p) => p switch
    {
        GamePlatform.GameBoy or GamePlatform.GameBoyColor or GamePlatform.GameBoyAdvance =>
            ("mGBA", "Settings > Input"),
        GamePlatform.NintendoDS => ("melonDS", "Config > Input and hotkeys"),
        GamePlatform.Nintendo3DS => ("Azahar", "Emulation > Configure > Controls"),
        GamePlatform.Switch => ("Ryujinx", "Options > Settings > Input"),
        _ => ("Emulator", "the emulator's input settings"),
    };

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public sealed record GamePayload(string Id, string Name, string Platform, bool Launchable, int Year, string Summary, bool HasUpdate);
}