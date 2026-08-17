# Pokedexus — Architecture

Status: DRAFT v0.1
Document version: 1

---

## 1. Top-level boundary

```
                   POKEDXUS
                       |
         +-------------+-------------+
         |                           |
     NATIVE CORE                 VISUAL ENGINE
         |                           |
     owns truth                 owns presentation
         |                           |
   catalog/state                 carousel/WebGL
   ROM scanner                   transitions
   dependencies                  metadata display
   emulator adapters             presentation
   updater
   repair
   launcher
   persistence
```

The core owns truth. The visual layer owns presentation.

**Identity rule:** a stable game identifier (e.g. `pokemon-emerald`) is the single identity crossing the boundary. No component invents its own identity for the same game.

## 2. Native core (truth owner)

WPF / .NET 10. Suggested project split (do not multiply without justification):

| Project | Responsibility |
|---|---|
| `Pokedexus.Core` | Canonical game identity, catalog/state, persistence, migrations, provider interfaces, dependency model, launcher orchestration, updater engine, repair engine, security (manifest verification) |
| `Pokedexus.Emulators` | `MgbaAdapter`, `MelonDsAdapter`, `AzaharAdapter`; emulator registry; capability testing; transactional install/update of emulators |
| `Pokedexus.Providers` | Libretro ROM identification, Libretro artwork, PokéAPI; caching; fallback chains; provider registry |
| `Pokedexus.App` | WPF shell: window, WebView2 host, safe-mode CLI, diagnostics, simple fallback UI |
| `Pokedexus.Bootstrap` | Bootstrapper (own self-contained app): manifest retrieval/verification, artifact download/verify, install, handoff |

## 3. Visual engine (presentation owner)

WebView2 Evergreen hosting local static frontend (`web/Pokedexus.UI`: React/Three.js, Viscose-derived carousel). Communication via a defined C# ↔ JS message bridge (to be designed in Phase 5; research recorded in `knowledge/webview2/`). The bridge carries deterministic navigation state; input (controller/keyboard/pointer) maps to one navigation state, never per-mechanism state.

Visual fallback: a simple native path (list + launch) must exist so GPU/WebView failures never strand the user (see spec §22).

## 4. Identity & catalog

- Owned identity layer: `{ id, platform, providerMappings }` — small, hand-maintained.
- Catalog = list of known canonical games (timeline-ordered).
- ROM association: user file/folder → hash → identification provider → canonical id → persisted association (path stays user-owned).
- External databases fill metadata/artwork; they never decide identity.

## 5. Dependency model

- Dependency states: `Working | UpdateAvailable | Degraded | Repairable | Unverified | Blocked | Unavailable`.
- Recovery order: verified expected state → primary source → approved fallback → cached verified artifact → last-known-good install → safe repair → preserve pieces → explain.
- Updates are transactional: candidate verified/installed beside current → capability checks → promote candidate; previous known-good retained temporarily; failure rejects candidate and keeps current.
- Every emulator integration has a dedicated adapter (install layout, portable behavior, exe discovery, version discovery, config/save paths, CLI, fullscreen, ROM launching, quirks, health checks, repair, upgrade). Version numbers never trusted alone; capability tests required.

## 6. Deployment & update

- `Pokedexus-Setup.exe` bootstrapper: embedded public keys + trusted manifest endpoints only; retrieves signed deployment manifest; verifies; downloads/verifies artifacts; installs; launches.
- Signed deployment manifest = small current decision set (approved versions, sources, hashes, compat, schema versions, blocked versions, channels).
- Maintainer knowledge base = large historical reasoning corpus; manifest is *produced from* it, never shipped with it.
- Velopack for installed-app updates; updates never forced during gameplay; persistent state preserved; `applicationVersion` independent of schema versions.

## 7. Persistence & data locations

- App install: replaceable (Velopack-managed).
- User data: outside install dir, per Windows conventions (research target: `%LOCALAPPDATA%` for app data/cache/logs; saves under user data with protection).
- ROMs: user-owned, untouched, left in place.
- Saves: protected; never auto-deleted/overwritten; backup before risky migrations; preserved across update/reinstall/uninstall.
- Cache: regeneratable.
- Logs: disposable support data.
- Persistent structured data carries schema versions; migrations: detect → backup → migrate → validate → promote; unknown data preserved.

## 8. Security model (summary; full: `docs/SECURITY_MODEL.md`)

- Trust roots: embedded public verification keys.
- Manifest: download → verify signature → validate schema → validate expiry/version → act.
- Artifacts: SHA-256 pinned by signed manifest (and/or publisher signature); mismatch = security failure, never auto-accepted.
- Bootstrapper never executes arbitrary remote content (no remote PowerShell, no unrestricted remote commands, HTTPS alone is never sufficient trust).
- Release pipeline: clean checkout → build → tests → package → code sign → timestamp → verify → publish immutable release. Private keys never enter source control.

## 9. Failure behavior

- Provider failure → cache → fallback provider → placeholder → degrade gracefully; never blocks launch of configured games.
- Update interruption/corruption → keep last-known-good; repair only when provably safe.
- WebGL/WebView2 failure → simple UI fallback.
- Safe mode (`--safe-mode`) exists to repair startup problems without the broken component.

## 10. Interface sketch (not frozen)

```csharp
interface IRomIdentificationProvider    // hash → canonical id candidates
interface IGameMetadataProvider         // canonical id → display metadata
interface IArtworkProvider              // canonical id → artwork (cache-first)
interface IPokemonDataProvider          // species/facts (cache-first)
interface IEmulatorReleaseProvider      // approved emulator artifacts
```

Implementations: `LibretroRomIdentificationProvider`, `LibretroArtworkProvider`, `PokeApiPokemonProvider`, etc. Replaceable by configuration.

## 11. Deferred (researched later, not designed now)

- Carousel internals (Phase 5)
- Personality dialogue engine (Phase 8)
- Who's That Pokémon (Phase 8)
- Controller automation (Phase 6)
- Support bundle (post-baseline)
- Automatic save versioned backups (post-baseline)