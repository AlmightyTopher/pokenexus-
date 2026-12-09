namespace PokeNexus.Core;

// User-facing feature toggles. Persisted inside the app's existing state document
// so adding a flag never needs a new store. Every flag defaults to on.
public sealed class AppSettings
{
    public bool Music { get; set; } = true;
    public bool WhosThatPokemon { get; set; } = true;
    public bool UpdateNotices { get; set; } = true;
    public bool Notices { get; set; } = true;
    public bool ControllerPrompt { get; set; } = true;
    public bool RestoreLastGame { get; set; } = true;
    public bool Intro { get; set; } = true;

    public static AppSettings FactoryDefaults() => new();

    // Applies a toggle by its wire key. Returns false for an unknown key, leaving
    // the settings untouched.
    public bool TrySet(string key, bool value)
    {
        switch (key)
        {
            case "music": Music = value; return true;
            case "wtp": WhosThatPokemon = value; return true;
            case "updateNotices": UpdateNotices = value; return true;
            case "notices": Notices = value; return true;
            case "controllerPrompt": ControllerPrompt = value; return true;
            case "restoreLastGame": RestoreLastGame = value; return true;
            case "intro": Intro = value; return true;
            default: return false;
        }
    }
}
