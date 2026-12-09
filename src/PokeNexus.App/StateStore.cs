using System.IO;
using System.Text.Json;
using PokeNexus.Core;

namespace PokeNexus.App;

public sealed class StateStore
{
    private static readonly string StatePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PokeNexus", "state.json");

    public string Version { get; set; } = "";
    public int LaunchCount { get; set; }
    public int LastSelectedIndex { get; set; } = -1;
    public DateTime LastUpdateCheckUtc { get; set; } = DateTime.MinValue;

    // Per-emulator controller-setup state (NotStarted / InProgress / Complete),
    // keyed by emulator name: mGBA, melonDS, Azahar, Ryujinx.
    public Dictionary<string, string> ControllerSetup { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Legacy field from earlier beta builds (a HashSet of "done" emulator names).
    // Retained only so old state.json files load; migrated into ControllerSetup.
    public HashSet<string> ControllerSetupDone { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // User-facing feature toggles (see AppSettings).
    public AppSettings Features { get; set; } = new();

    // PokeNexus-only factory reset: backs the state file up first, then restores
    // defaults. ROMs, emulators, keys, firmware and emulator saves are never touched
    // (regeneratable caches are dropped by the caller, which owns their paths).
    public void ResetToFactory()
    {
        try
        {
            if (File.Exists(StatePath))
                File.Copy(StatePath, $"{StatePath}.bak-{DateTime.UtcNow:yyyyMMddHHmmss}", overwrite: true);
        }
        catch
        {
            // Backup is best-effort; the reset still proceeds.
        }

        Version = "";
        LaunchCount = 0;
        LastSelectedIndex = -1;
        LastUpdateCheckUtc = DateTime.MinValue;
        ControllerSetup = new(StringComparer.OrdinalIgnoreCase);
        ControllerSetupDone = new(StringComparer.OrdinalIgnoreCase);
        Features = AppSettings.FactoryDefaults();
        Save();
    }

    public string ControllerSetupState(string emulator)
        => ControllerSetup.TryGetValue(emulator, out var s) ? s : "NotStarted";

    public bool ControllerSetupComplete(string emulator)
        => string.Equals(ControllerSetupState(emulator), "Complete", StringComparison.OrdinalIgnoreCase);

    public void SetControllerSetupState(string emulator, string state)
    {
        ControllerSetup[emulator] = state;
        Save();
    }

    public static StateStore Load()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                var text = File.ReadAllText(StatePath);
                var s = JsonSerializer.Deserialize<StateStore>(text);
                if (s is not null)
                {
                    // Backward compat: a legacy "done" entry means Complete.
                    foreach (var name in s.ControllerSetupDone)
                        s.ControllerSetup[name] = "Complete";
                    s.ControllerSetupDone.Clear();
                    return s;
                }
            }
        }
        catch (Exception)
        {
        }
        return new StateStore();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}