namespace PokeNexus.Core;

public sealed record RomAssociation(
    GameId GameId,
    string RomPath,
    string SourceHash,
    string IdentifiedBy,
    DateTimeOffset IdentifiedAtUtc);