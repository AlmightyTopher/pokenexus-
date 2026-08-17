# Phase 2 — Core Data Model: Evidence Report

Status: COMPLETE (2026-08-17)
Goal (ROADMAP): minimal core data model — canonical game ID, platform, ROM association, application state, provider definitions, dependency states, emulator registry. No giant metadata database.

## Exit gate
All data-model primitives exist in `src/Pokedexus.Core`, serialization/validation/migration proven by `tools/DataModelCheck` (18/18 checks), evidence committed.

## What was built (all BCL-only, zero packages)

| Concern | Type | Notes |
|---|---|---|
| Canonical game ID | `GameId` (readonly record struct + `JsonConverter`) | lowercase kebab (`pokemon-emerald`); rejects case/space/double-dash/trailing-dash; `TryCreate`/`Create` |
| Platform | `GamePlatform` enum | GameBoy, GameBoyColor, GameBoyAdvance, NintendoDS, Nintendo3DS; serialized as stable strings |
| Catalog | `Game` + `GameCatalog` | list order = timeline order; `SeedCatalog.Seed()` = 28 hand-maintained mainline titles, GB → 3DS |
| ROM association | `RomAssociation` | GameId + user-owned RomPath + SourceHash + IdentifiedBy + IdentifiedAtUtc |
| App state | `Settings` + `AppState` | feed URL, last known version, Library of associations |
| Dependency states | `DependencyStatus` enum | Working, UpdateAvailable, Degraded, Repairable, Unverified, Blocked, Unavailable (ARCHITECTURE §60 exact set) |
| Emulator registry | `EmulatorDefinition` + `EmulatorRegistry` | Platform → package id, expected version, launch template, status |
| Provider definitions | 5 interfaces | IRomIdentificationProvider, IGameMetadataProvider, IArtworkProvider, IPokemonDataProvider, IEmulatorReleaseProvider (PROVIDERS.md/ARCHITECTURE.md signatures) |
| Persistence | `JsonStore<T>` + `PersistedDocument<T>` | schema-versioned JSON; backup → migrate → validate → promote; unknown top-level fields preserved; future schemas refused |

## Verification (DataModelCheck, assert-based, no test framework)

- GameId: rejects `Pokemon Emerald`, `pokemon--emerald`, `pokemon-emerald-`; accepts canonical kebab; throws on invalid
- Catalog round trip (3 games, platform enum as stable string, schema version persisted)
- Unknown top-level field survives save/load (JsonExtensionData round trip)
- v0 → v1 migration: schema promoted, byte backup created (`catalog.json.bak-*`), data intact
- Future schema (99 > 1) refused with InvalidDataException — no silent downgrade
- AppState round trip (settings + ROM association), load-time validation rejects invalid state
- Emulator registry lookup by platform, status enum round trip, absent platform → null
- All 18 checks PASS (exit 0)

## Design decisions (and why)

1. **Models are pure data; the store owns versioning.** `SchemaVersion` lives only on `PersistedDocument<T>`, not on model classes — one version authority, no drift.
2. **Unknown data never silently destroyed:** unknown top-level fields round-trip through save/load; every migration writes a byte backup of the original before touching it (spec §202).
3. **Future schema versions are refused** — a newer app writing v2 must never be read by an older app pretending nothing happened.
4. **Catalog timeline = list order** — no redundant sort keys (KISS); Seed() is the hand-maintained source, not a database.
5. **ROM path stays user-owned** — association stores the path + hash; no copying, no ownership transfer (ARCHITECTURE §55).
6. **Provider interfaces carry the identity rule** — they take/return `GameId`, never free-form strings (PRODUCT_SPEC §43).

## Known gaps (deferred deliberately)

- Migration functions are no-op placeholders (first real migration lands when a schema actually changes)
- Per-model (nested) unknown-field preservation not implemented — covered by backup files (recoverable, not silently destroyed)
- Providers have no implementations yet (Phase 3: libretro-rdb identification; Phase 4: emulator releases)
- Manifest schema still not locked (Phase 2 scope was the data model, not the manifest)

## Next phase
Phase 3 — One ROM identification path: file → hash → provider/database lookup → canonical identity, with one test artifact.