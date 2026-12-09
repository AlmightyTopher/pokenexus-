namespace PokeNexus.Core;

public sealed record Settings(string FeedUrl, string LastKnownVersion);

public sealed class AppState
{
    public const int CurrentSchemaVersion = 1;

    public Settings Settings { get; set; } = new("https://github.com/AlmightyTopher/pokenexus-/releases/latest/download", "");

    public List<RomAssociation> Library { get; set; } = [];
}