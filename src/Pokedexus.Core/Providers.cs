namespace Pokedexus.Core;

public sealed record GameMetadata(GameId Id, string DisplayName, GamePlatform Platform, string? Summary);

public sealed record Artwork(string Url, string LocalCachePath);

public sealed record PokemonSpecies(string Name, int NationalDexNumber, string? FlavorText);

public sealed record EmulatorRelease(string Url, string Sha256, string Version);

public interface IRomIdentificationProvider
{
    Task<IReadOnlyList<GameId>> IdentifyAsync(string romPath, string sha1, CancellationToken ct);
}

public interface IGameMetadataProvider
{
    Task<GameMetadata?> GetAsync(GameId gameId, CancellationToken ct);
}

public interface IArtworkProvider
{
    Task<Artwork?> GetAsync(GameId gameId, CancellationToken ct);
}

public interface IPokemonDataProvider
{
    Task<PokemonSpecies?> GetSpeciesAsync(string speciesName, CancellationToken ct);
}

public interface IEmulatorReleaseProvider
{
    Task<EmulatorRelease?> GetApprovedAsync(EmulatorDefinition emulator, CancellationToken ct);
}