using System.IO;
using System.Text.Json;

namespace Pokedexus.App;

public sealed class StateStore
{
    private static readonly string StatePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Pokedexus", "state.json");

    public string Version { get; set; } = "";
    public int LaunchCount { get; set; }

    public static StateStore Load()
    {
        try
        {
            if (File.Exists(StatePath))
            {
                var s = JsonSerializer.Deserialize<StateStore>(File.ReadAllText(StatePath));
                if (s is not null) return s;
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