using System.Diagnostics;
using System.IO;
using Microsoft.Web.WebView2.Core;
using PokeNexus.Emulators;

namespace PokeNexus.App;

public enum PreflightState { Pass, Repaired, Blocked, Fail }

public sealed record PreflightItem(string Name, PreflightState State, string Detail)
{
    public bool Blocking => State == PreflightState.Blocked;
}

public static class Preflight
{
    private static readonly string[] RomExtensions =
        [".gba", ".gb", ".gbc", ".nds", ".3ds", ".cia", ".cci", ".cxi", ".nsp", ".xci"];

    public static IReadOnlyList<PreflightItem> Run()
    {
        var root = Path.GetFullPath(AppContext.BaseDirectory);
        var deps = Path.Combine(root, "dependencies");
        var items = new List<PreflightItem>();

        // WebView2 Runtime — bundled Evergreen Standalone Installer provides offline repair.
        items.Add(CheckWebView2(deps));

        // UI build.
        var ui = Path.Combine(root, "ui");
        items.Add(new PreflightItem(
            "Interface (ui)",
            File.Exists(Path.Combine(ui, "index.html")) ? PreflightState.Pass : PreflightState.Blocked,
            ui));

        // ROM identification databases.
        var datDir = Path.Combine(root, "data", "dat");
        var dats = Directory.Exists(datDir) ? Directory.EnumerateFiles(datDir, "*.dat").Count() : 0;
        items.Add(new PreflightItem("ROM database (DAT)", dats > 0 ? PreflightState.Pass : PreflightState.Fail, $"{dats} file(s)"));

        // Emulators (recursive exe search matches the launch path).
        items.Add(Emulator("mGBA", deps, "mGBA.exe"));
        items.Add(Emulator("melonDS", deps, "melonDS.exe"));
        items.Add(Emulator("Azahar (3DS)", deps, "azahar.exe"));
        items.Add(Emulator("Ryujinx (Switch)", deps, "Ryujinx.exe"));

        // Switch keys + firmware, resolved where Ryujinx will actually read them
        // (the portable folder beside Ryujinx.exe, not only the legacy sibling).
        var ryuExe = FindExe(deps, "Ryujinx.exe");
        var sys = SwitchAdapter.PortableSystemDir(ryuExe, deps);
        var keys = sys is not null
            && File.Exists(Path.Combine(sys, "prod.keys"))
            && File.Exists(Path.Combine(sys, "title.keys"));
        items.Add(new PreflightItem("Switch keys", keys ? PreflightState.Pass : PreflightState.Fail, keys ? "prod.keys + title.keys" : "missing"));
        var fwDir = sys is not null ? Path.Combine(sys, "Contents", "registered") : null;
        var fw = fwDir is not null && Directory.Exists(fwDir) ? Directory.EnumerateFiles(fwDir).Count() : 0;
        items.Add(new PreflightItem("Switch firmware", fw > 0 ? PreflightState.Pass : PreflightState.Fail, $"{fw} NCA file(s)"));

        // 3DS keys (Azahar portable user/sysdata).
        var azUser = FindAzaharUserDir(deps);
        var aes = azUser is not null && File.Exists(Path.Combine(azUser, "sysdata", "aes_keys.txt"));
        var boot9 = azUser is not null && File.Exists(Path.Combine(azUser, "sysdata", "boot9.bin"));
        items.Add(new PreflightItem("3DS keys", aes && boot9 ? PreflightState.Pass : PreflightState.Fail, aes && boot9 ? "aes_keys.txt + boot9.bin" : "missing"));

        // Game ROMs.
        var roms = CountRoms(Path.Combine(root, "data", "roms"));
        items.Add(new PreflightItem("Game ROMs", roms > 0 ? PreflightState.Pass : PreflightState.Fail, $"{roms} file(s)"));

        return items;
    }

    private static PreflightItem CheckWebView2(string deps)
    {
        var version = DetectWebView2();
        if (!string.IsNullOrEmpty(version))
            return new PreflightItem("WebView2 Runtime", PreflightState.Pass, version);

        var installer = Path.Combine(deps, "webview2", "MicrosoftEdgeWebView2RuntimeInstallerX64.exe");
        if (!File.Exists(installer))
            return new PreflightItem(
                "WebView2 Runtime", PreflightState.Blocked,
                "not installed and the bundled installer is missing");

        Logger.Info("preflight", "WebView2 missing; running bundled standalone installer (silent, per-user)");
        int exit;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(installer, "/silent /install") { UseShellExecute = false })!;
            p.WaitForExit();
            exit = p.ExitCode;
        }
        catch (Exception ex)
        {
            Logger.Error("preflight", "WebView2 installer failed to start", ex);
            return new PreflightItem(
                "WebView2 Runtime", PreflightState.Blocked,
                $"installer failed to start: {ex.Message}");
        }

        version = DetectWebView2();
        if (!string.IsNullOrEmpty(version))
        {
            Logger.Info("preflight", $"WebView2 repaired -> {version}");
            return new PreflightItem("WebView2 Runtime", PreflightState.Repaired, $"installed {version}");
        }

        Logger.Error("preflight", $"WebView2 installer exited {exit} but runtime still not detected");
        return new PreflightItem(
            "WebView2 Runtime", PreflightState.Blocked,
            $"bundled installer exited {exit} but WebView2 is still unavailable — log: %LOCALAPPDATA%\\PokeNexus\\logs\\pokenexus.log");
    }

    private static string? DetectWebView2()
    {
        try { return CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch { return null; }
    }

    private static PreflightItem Emulator(string name, string deps, string exe)
    {
        var path = FindExe(deps, exe);
        return new PreflightItem(name, path is not null ? PreflightState.Pass : PreflightState.Fail, path ?? "not found");
    }

    private static string? FindExe(string deps, string exe)
        => Directory.Exists(deps)
            ? Directory.EnumerateFiles(deps, exe, SearchOption.AllDirectories).FirstOrDefault()
            : null;

    private static string? FindAzaharUserDir(string deps)
        => FindExe(deps, "azahar.exe") is { } exe
            ? Path.Combine(Path.GetDirectoryName(exe)!, "user")
            : null;

    private static int CountRoms(string root)
    {
        if (!Directory.Exists(root)) return 0;
        var n = 0;
        foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            if (RomExtensions.Contains(Path.GetExtension(f).ToLowerInvariant())) n++;
        return n;
    }
}
