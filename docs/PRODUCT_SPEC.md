# PokeNexus — Product Specification

Status: DRAFT v0.1 (derived from Ground-Zero Master Build Directive, 2026-08-17)
Owner: maintainer team
Document version: 1

---

## 1. Mission

PokeNexus is a polished Pokémon game environment and launcher for Windows 10/11 x64.
It makes the emulation layer disappear for normal users:

> "I want to play Pokémon Emerald."

not:

> "I need to launch mGBA with the correct CLI arguments and ROM path."

## 2. User journey (target)

1. User receives one installer.
2. User installs PokeNexus.
3. PokeNexus determines what it needs.
4. PokeNexus securely retrieves current approved dependencies from authoritative sources.
5. User points PokeNexus at legally owned game backups.
6. PokeNexus identifies those games.
7. PokeNexus retrieves metadata/artwork through configured providers.
8. PokeNexus determines which emulators are required.
9. PokeNexus securely retrieves and configures only those emulators.
10. PokeNexus presents games in a Viscose-inspired carousel.
11. User selects a Pokémon game.
12. PokeNexus launches it with the appropriate emulator.
13. When the emulator closes, PokeNexus restores the previous selection/state.
14. PokeNexus detects, notifies, downloads, installs, and recovers from updates.
15. PokeNexus repairs dependency failures while preserving user data.
16. Normal gameplay continues offline once required resources are local.

## 3. Architecture boundaries

- **Native core** owns truth: catalog/state, ROM scanner, dependencies, emulator adapters, updater, repair, launcher, persistence.
- **Visual engine** owns presentation: carousel/WebGL, transitions, metadata display.
- A **stable game identifier** (e.g. `pokemon-emerald`) is the primary identity crossing the boundary. No part of the app may invent independent identities for the same game.

## 4. Target technology baseline

| Concern | Choice |
|---|---|
| OS | Windows 10/11 x64 |
| Native app | .NET 10 LTS, WPF |
| Web rendering | WebView2 Evergreen |
| Carousel | React / Three.js / WebGL, conceptually derived from Viscose-carousel |
| Installer/updater | Velopack |
| Initial release hosting | GitHub Releases |
| Source control | Git |

Verify current versions against authoritative docs before locking (never trust remembered versions).

## 5. Visual concept

A dedicated Pokémon console, not a Windows admin app. Normal-use screen: simple, dark, clean, game-focused, controller-friendly.

Carousel (from Viscose): smooth circular ring, neighbor interactions, viscous/connected appearance, fluid transition, focus snapping, mouse drag, touch. Navigation state must be **deterministic**.

Input contract — exactly one focused game, always visually central:

| Input | Action |
|---|---|
| Controller LEFT | exactly one previous game |
| Controller RIGHT | exactly one next game |
| Controller A | launch |
| Controller B | back |
| Keyboard Left/A | previous |
| Keyboard Right/D | next |
| Keyboard Enter/Space | launch |
| Keyboard Escape | back |
| Pointer drag/wheel | fluid carousel interaction |
| Pointer click off-center | focus |
| Pointer click centered | launch |

## 6. Initial platforms

| Platform | Emulator |
|---|---|
| GB | mGBA |
| GBC | mGBA |
| GBA | mGBA |
| NDS | melonDS |
| 3DS | Azahar |

No Switch support in the initial architecture.

## 7. Content policy

PokeNexus ships logic, identity, trust roots, provider definitions, bootstrap logic, presentation, launcher behavior, repair logic, update logic. It does **not** ship a giant content warehouse; externally maintained resources are retrieved when appropriate. Commercial Pokémon ROMs are never distributed; users provide their own legally obtained backups, left in their chosen location (no unnecessary copying/moving).

## 8. Provider strategy (initial)

| Concern | Primary candidate |
|---|---|
| ROM/game identification | Libretro Database (hash formats, CRC/MD5/SHA1, No-Intro-derived records, region/revision handling, licensing, update mechanism) |
| Artwork | Libretro Thumbnails (GB, GBC, GBA, NDS, 3DS sets) |
| Pokémon species/data | PokéAPI (identities, species, generations, types, sprites where appropriate, Who's That Pokémon data) — cache appropriately |
| Future (research only) | ScreenScraper, IGDB, others — document auth, rate limits, licensing, commercial restrictions, caching restrictions, availability risks |

Provider abstraction via interfaces (`IRomIdentificationProvider`, `IGameMetadataProvider`, `IArtworkProvider`, `IPokemonDataProvider`, `IEmulatorReleaseProvider`) with replaceable implementations. PokeNexus asks "I need artwork for pokemon-emerald", never "call this GitHub URL" from twenty classes.

## 9. Fallback strategy

Every external provider eventually fails:

- Artwork: local cache → preferred provider → approved fallback → generic platform placeholder.
- Identification: hash database → secondary identifier (if approved) → ROM/header inspection → user-assisted identification.
- Pokémon data: local cache → PokéAPI → reduced feature availability.

A provider outage must never prevent an already configured game from launching.

## 10. Deployment brain

- `PokeNexus-Setup.exe` = small bootstrap installer containing as little mutable installation knowledge as possible.
- Bootstrapper responsibilities: know trusted manifest endpoints, embed public verification keys, retrieve signed deployment manifest, verify signature, interpret allowed manifest operations, download/verify approved artifacts, install, launch PokeNexus.
- Explicitly NOT: downloading arbitrary PowerShell to execute, accepting unrestricted remote commands, blind HTTPS trust.

## 11. Signed deployment manifest

Structured, signed manifest eventually describing: current PokeNexus version, download source, package hash/signature, minimum bootstrapper version, WebView2 behavior, supported platforms, emulator definitions (approved versions, official + fallback sources, expected hashes), known blocked versions, compatibility constraints, provider definitions, schema versions, migration requirements, emergency disable rules, release channels. Schema must not be prematurely locked — it follows research.

Security model:
- Private signing key stays under maintainer control; public verification key embedded in bootstrapper/PokeNexus.
- Download → verify signature → validate schema → validate expiration/version → act.
- Artifacts need independent verification: trusted publisher signature AND/OR SHA-256 pinned by signed manifest.
- **Hash mismatch is a security failure. Never automatically "accept the new hash."**

## 12. Self-healing dependencies

Dependency states: `Working`, `UpdateAvailable`, `Degraded`, `Repairable`, `Unverified`, `Blocked`, `Unavailable`.

Recovery order: verified expected state → primary trusted source → approved fallback → locally cached verified artifact → last-known-good installed version → safe repair → preserve working pieces → explain to user.

Never replace a working dependency with an unverified one.

## 13. Transactional dependency updates

Download candidate → verify → install beside current version → run health/capability checks → confirm expected behavior → mark candidate active → retain previous known-good version temporarily. On failure: reject candidate, keep current, record evidence. Never "delete working emulator → download replacement → hope."

## 14. Capability testing

Adapters verify what PokeNexus actually needs (executable exists, binary starts, version parseable, expected CLI works, config location available, test launch args accepted, writable paths function). No destructive tests against user data. Version numbers alone are never trusted.

## 15. Emulator adapters

Each emulator gets a dedicated adapter owning: installation layout, portable behavior, executable discovery, version discovery, configuration paths, save paths, CLI syntax, fullscreen behavior, ROM launching, known quirks, health checks, repair, upgrade. Initial: `MgbaAdapter`, `MelonDsAdapter`, `AzaharAdapter`. Emulator-specific behavior never leaks across the app.

## 16. Canonical game identity

Small owned identity layer; external databases do not decide the product library:

```json
{ "id": "pokemon-emerald", "platform": "GBA", "providerMappings": {} }
```

External providers fill display metadata, artwork, regions, database records, descriptions — not core identity.

## 17. Game timeline

Primary browsing = one chronological Pokémon timeline (older ← history → newer). System selection is not mandatory; system is a property of the focused game. Header indicators: GB, GBC, GBA, DS, 3DS — focused game activates its platform indicator.

## 18. Personality system

Classic Game Boy / early Pokémon-inspired communication layer for: facts, setup progress, friendly status, update notifications, repair notifications, successful configuration, missing game prompts, Who's That Pokémon. No native Windows message boxes for normal product communication (catastrophic fallback only). Trade-dress/copyright/trademark concerns documented for public-distribution review.

Facts: reputable sources, own concise wording, `FactProvider` / `FactCache` / `FactSelectionService` / `GameBoyDialogPresenter`. Every fact traceable to source evidence; no scraping of copyrighted prose.

Who's That Pokémon: modular (eligible set → secure/random selection → silhouette → reveal → metadata). Modes: all supported, owned generations, chosen generations. Never interrupts gameplay; degrades to verified cache or quietly disables.

## 19. Installation & updates

- One file: `PokeNexus-Setup.exe` bootstrapper; contacts trusted endpoints, retrieves current signed deployment recipe, so an installer downloaded months ago still installs the current approved state.
- Bootstrapper self-upgrade: `v1 → manifest requires v3 → retrieve signed v3 → verify → hand off`.
- App updates: Velopack baseline. Start → UI usable → background check → notify → user approves → download/verify → app continues usable → update ready → request restart → save state → ensure no active game session → restart → apply → migrate if required → health check → restore UI state. Never force update during active gameplay.

## 20. Data location & save safety

- App binaries: disposable/replaceable. Persistent user data elsewhere (Windows conventions; research and implement).
- Saves are more valuable than the app: never delete automatically, never silently overwrite, back up before risky migration, preserve across update/reinstall/uninstall-by-default. Versioned automatic backups later. No unnecessary save manipulation in early phases.

## 21. Offline requirement

If ROM + emulator + configuration exist, no internet is required to launch. Online systems only for updates, dependency acquisition, metadata/artwork refresh, optional content.

## 22. Visual fallback & safe mode

- WebGL/WebView failure must not block game selection, launch, settings, repair, diagnostics. A fallback/simple interface path is mandatory; no "GPU issue → black screen → impossible to repair."
- `PokeNexus.exe --safe-mode` (eventually): disable fancy WebGL, optional online work, controller automation; validate installation/catalog/emulator registry; repair WebView cache; reset visual settings; open logs; restore config backup. Repair must not require the broken component.

## 23. Diagnostics

Default: no telemetry, local logs. Eventually `Create Support Bundle`: sanitized versions (PokeNexus, OS, dependencies), provider status, renderer capability, logs, config summary. Never ROM contents, save contents, secrets, unnecessary personal data.

## 24. Versioning

Semantic `MAJOR.MINOR.PATCH` for the app, plus independent schema/data versions: `applicationVersion`, `settingsSchemaVersion`, `catalogSchemaVersion`, `deploymentManifestSchemaVersion`, `dependencyManifestVersion`, `knowledgeSchemaVersion`. They do not move together. Structured data gets schema versions with backup→migrate→validate→promote; migrations require tests; unknown fields/data are never silently destroyed.

## 25. Distribution definition (Definition of Distributable)

PokeNexus is not distributable until this works on a clean Windows machine with no dev tools:

Setup.exe → installs → bootstrapper retrieves current deployment instructions → components install → user points at legally owned ROM → identified → only required emulator retrieved/verified/configured → metadata/artwork resolve or fall back → game launches → runs → emulator closes → PokeNexus restores → update discovered → approved → installs after restart → user data survives → internet disappears → game still launches.

## 26. Failure acceptance tests (target)

Manifest server down / primary endpoint down / signature invalid / manifest malformed / artifact URL gone / hash mismatch / emulator version removed / new version incompatible / provider rate-limited / artwork down / PokéAPI down / internet down / disk full / file locked / antivirus interference / WebGL unavailable / WebView2 unavailable or corrupt / ROM moved / external drive missing / emulator manually deleted / config corrupt / update interrupted / migration failure / app crash.

Philosophy: protect known-good state, degrade gracefully, repair automatically when provably safe, ask the user only when required, never bypass security to make an error disappear.

## 27. Non-goals (initial)

- No Switch support.
- No carousel in Phase 1.
- No giant bundled metadata/content warehouse.
- No telemetry by default.
- No paid-API dependence at runtime.