# Core data model — Phase 2 verified (2026-08-17)

All in `src/Pokedexus.Core`, net10.0, zero packages. Proof harness: `tools/DataModelCheck` (18 asserts, exit 0).

## The identity rule, concretely
- `GameId` = lowercase kebab string (`pokemon-emerald`). Every cross-boundary reference uses `GameId`, never free strings. Rejects uppercase, spaces, double dash, trailing dash.
- `GamePlatform`: GameBoy | GameBoyColor | GameBoyAdvance | NintendoDS | Nintendo3DS — serialized as enum-name strings.

## Persistence contract (JsonStore<T>)
- File shape: `{ "SchemaVersion": N, "Data": {...}, <unknown top-level fields> }`.
- Load rules: future schema → refuse; older schema → backup `.bak-<utc>`, migrate, promote, save; then validate.
- Unknown top-level fields round-trip (JsonExtensionData). Nested unknown fields: NOT preserved — original bytes always in backup (recoverable path, never silent destruction).
- Save is atomic (temp file + move).
- Version constants: `GameCatalog.CurrentSchemaVersion`, `AppState.CurrentSchemaVersion` — bump only with a real schema change + migration function.

## Where things live
- `Identity.cs` — GameId + GamePlatform (+ JSON converter)
- `Catalog.cs` — Game, GameCatalog (list order = timeline order)
- `SeedCatalog.cs` — 28 mainline titles, GB→3DS, hand-maintained
- `RomAssociation.cs` — user-owned ROM binding (path + hash + provider + timestamp)
- `AppState.cs` — Settings (feed URL, last known version) + Library
- `EmulatorRegistry.cs` — DependencyStatus (7 states) + EmulatorDefinition per platform
- `Providers.cs` — 5 interfaces + result records
- `Persistence.cs` — PersistedDocument<T>, JsonStore<T>, LoadResult<T>

## Gotchas hit
- STJ `JsonExtensionData` does NOT round-trip if Save constructs a fresh document — the store must carry the loaded unknown fields into the next Save (explicit `LoadResult.UnknownFields` parameter). Probe confirmed: same doc instance → fields survive.
- Double schema versioning (model + wrapper) was a smell — removed from models; wrapper owns it.
- `GameId` validation loop must check trailing dash AFTER the loop (`value[^1] == '-'`); checking inside the loop with `IndexOf` catches the first dash, not the last.

## Provider interface shapes (fixed)
```csharp
IRomIdentificationProvider.IdentifyAsync(romPath, sha1, ct) -> IReadOnlyList<GameId>
IGameMetadataProvider.GetAsync(GameId, ct) -> GameMetadata?
IArtworkProvider.GetAsync(GameId, ct) -> Artwork?          // cache-first
IPokemonDataProvider.GetSpeciesAsync(speciesName, ct) -> PokemonSpecies?
IEmulatorReleaseProvider.GetApprovedAsync(EmulatorDefinition, ct) -> EmulatorRelease?
```