namespace PokeNexus.Core;

public enum DependencyStatus
{
    Working,
    UpdateAvailable,
    Degraded,
    Repairable,
    Unverified,
    Blocked,
    Unavailable,
}

public sealed record EmulatorDefinition(
    GamePlatform Platform,
    string PackageId,
    string ExpectedVersion,
    string LaunchTemplate,
    DependencyStatus Status);

public sealed class EmulatorRegistry
{
    public List<EmulatorDefinition> Emulators { get; set; } = [];

    public EmulatorDefinition? For(GamePlatform platform)
        => Emulators.FirstOrDefault(e => e.Platform == platform);
}