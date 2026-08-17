namespace Pokedexus.Core;

public sealed record Game(GameId Id, string DisplayName, GamePlatform Platform);

public sealed class GameCatalog
{
    public const int CurrentSchemaVersion = 1;

    public List<Game> Games { get; set; } = [];

    public IReadOnlyList<Game> InTimelineOrder() => Games;
}