# Pokedexus — Research Log

Status: ACTIVE — Phase 0
Format: one entry per research session; detailed findings live in `knowledge/`.

Research discipline (per directive §54): every research task answers — what do we know? how? what version? what evidence? what have others tried? what failed? what remains unknown? what is the cheapest deterministic test?

---

## 2026-08-17 — Session 1 (Phase 0 kickoff) — COMPLETE

**Scope:** authoritative research for Phase 1 design + Phase 4/5 seeds.

| Topic | Status | Evidence location |
|---|---|---|
| .NET 10 LTS self-contained Windows deployment | done | knowledge/deployment/dotnet10-selfcontained.md |
| WPF | done (baseline) | knowledge/deployment/dotnet10-selfcontained.md |
| WebView2 Evergreen deployment | done | knowledge/webview2/evergreen-deployment.md |
| Velopack install/update lifecycle | done | knowledge/velopack/velopack-lifecycle.md |
| GitHub Releases (hosting) | done (concept) | knowledge/deployment/dotnet10-selfcontained.md (feed via URL; deep-dive Phase 2) |
| signed manifests / modern signature approach | done | knowledge/security/manifest-signing-dotnet.md |
| mGBA | done | knowledge/emulators/mgba/mgba-research.md |
| melonDS | done | knowledge/emulators/melonds/melonds-research.md |
| Azahar | done | knowledge/emulators/azahar/azahar-research.md |
| Libretro Database | done | knowledge/providers/libretro-database/libretro-database-research.md |
| Libretro Thumbnails | done | knowledge/providers/libretro-thumbnails/libretro-thumbnails-research.md |
| PokéAPI | done | knowledge/providers/pokeapi/pokeapi-research.md |
| Viscose-carousel | done | knowledge/architecture/viscose-research.md |

**Environment record (reproducibility):**
- OS: Windows NT 10.0.26200 (Windows 11)
- Git: 2.55.0.windows.3
- dotnet SDK: 8.0.424 only (**.NET 10 SDK NOT installed locally** — required for Phase 1; install or note as blocker)
- Working root: D:\Pokedexus (git repo, branch main, no commits yet)

**Known-good / known-bad:** `knowledge/known-good/known-good.md` (12 entries), `knowledge/known-bad/known-bad.md` (7 entries).
**Compatibility matrix:** `knowledge/compatibility/matrix.json` (11 entries).
**Detailed session log:** `knowledge/research-log/2026-08-17.md`.