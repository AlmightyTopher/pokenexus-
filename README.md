# PokeNexus

A polished Pokémon game environment and launcher for Windows 10/11 x64.

Users pick a game from a timeline carousel; PokeNexus identifies the ROM, retrieves only the emulator needed, configures it, launches it, and restores state when the emulator closes. Users never touch emulators, CLI arguments, or metadata providers.

**Status: Phase 0 (research & foundation).** Nothing is installed/distributed yet.

## Key facts

- Native core (.NET 10 / WPF) owns truth; web visual engine (WebView2 + React/Three.js, Viscose-inspired carousel) owns presentation.
- `PokeNexus-Setup.exe` is a thin signed-manifest bootstrapper; installed app updates via Velopack.
- Users supply their own legally obtained ROM backups. PokeNexus ships no ROMs and no giant content warehouse.
- Providers (Libretro Database, Libretro Thumbnails, PokéAPI) are replaceable and cache-first; provider outages never block launching configured games.
- Saves and user data are sacred: never auto-deleted, preserved across updates/reinstalls.

## Documentation

- `docs/PRODUCT_SPEC.md` — product specification
- `docs/ARCHITECTURE.md` — architecture
- `docs/ROADMAP.md` — phased roadmap (current: Phase 0)
- `docs/DISTRIBUTION.md`, `docs/SECURITY_MODEL.md`, `docs/UPDATE_MODEL.md`, `docs/PROVIDERS.md`, `docs/DEPENDENCY_MODEL.md`, `docs/FAILURE_RECOVERY.md`
- `docs/IP_REVIEW.md`, `THIRD_PARTY_NOTICES.md`, `LICENSES.md` — IP/licensing
- `knowledge/` — maintainer engineering brain (not shipped to users)
- `docs/RESEARCH_LOG.md` — research session log

## Repo layout

```
docs/          product + engineering docs
knowledge/     maintainer knowledge base
manifests/     deployment manifest schemas + examples
src/           .NET projects (App, Core, Bootstrap, Providers, Emulators)
web/           WebView2 frontend (PokeNexus.UI)
tests/         tests
tools/         maintainer tools
```