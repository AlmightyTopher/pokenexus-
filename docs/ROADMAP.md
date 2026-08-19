# Pokedexus — Roadmap

Status: DRAFT v0.1
Document version: 1

Gate discipline: every phase ends with verified output, evidence, documentation, and handoff state before the next phase starts. KISS/YAGNI. Never destroy last-known-good state. User data is sacred.

---

## Phase 0 — Research & foundation (COMPLETE)

**Done:** repo scaffold, git init, docs, knowledge-base structure, environment record, authoritative research (see `docs/RESEARCH_LOG.md` and `knowledge/`), exit gate met.

- .NET 10 LTS self-contained Windows deployment
- WPF
- WebView2 Evergreen deployment
- Velopack install/update lifecycle
- GitHub Releases
- signed manifest / modern signature approach
- mGBA, melonDS, Azahar (releases, docs, CLI, config)
- Libretro Database format/update strategy
- Libretro Thumbnails structure
- PokéAPI
- Viscose-carousel architecture/license

**Exit gate:** every topic has: what we need, official source, current version/date, license, integration method, known risks, working examples, known failures, open questions. Research log + knowledge files updated. Compatibility matrix seeded.

## Phase 1 — Distribution vertical slice (COMPLETE)

Smallest executable proof that the distribution/update architecture works:

```
install → run → persist dummy state → check update → download update
→ restart/apply → run updated version → confirm dummy state survived
```

Ugly UI acceptable. No carousel, no emulator, no Pokémon.

**Exit gate:** real 0.1.0 → 0.1.1 transition with persistent state survival evidence.

## Phase 2 — Core data model (COMPLETE)

Minimal: canonical game ID, platform, ROM association, application state, provider definitions, dependency states, emulator registry. No giant metadata database.

Evidence: `docs/PHASE2_REPORT.md`, `src/Pokedexus.Core/`, `tools/DataModelCheck` (18/18 checks).

## Phase 3 — One ROM identification path (CURRENT)

One test artifact: file → hash → provider/database lookup → canonical identity. Evidence captured. No library-wide expansion.

## Phase 4 — One emulator (mGBA)

Dependency manifest → retrieve approved mGBA → verify → install/extract → register → capability check → launch one configured GBA game → wait for emulator exit → return successfully. Nothing else.

## Phase 5 — Visual engine

Inspect Viscose (license, shaders, ring behavior, dependencies, fonts, sample assets, architecture). Retain/reimplement only what is needed; replace excluded/unlicensed content. Prove: one game appears, focuses, launches, returns, restores focus.

## Phase 6 — Input

Keyboard, mouse, controller. One deterministic navigation state; no per-input selection state.

## Phase 7 — Library expansion

GB → GBC → GBA (mGBA), then DS (melonDS), then 3DS (Azahar). Each emulator is its own compatibility/integration project with evidence.

## Phase 8 — Personality

Game Boy dialogue engine, verified Pokémon facts, Who's That Pokémon, idle presentation, setup/update/repair messaging. Only after core gaming works.

## Cross-cutting (ongoing)

- Maintainer knowledge base (§18–22 of directive) — every phase feeds it
- Compatibility matrix — every dependency version recorded
- IP review — updated as providers/art/emulators are integrated
- Failure acceptance tests — grown per phase (§53)
- Distribution hardening — signing, immutable releases, support bundle

## Definition of Distributable (final gate)

See `docs/PRODUCT_SPEC.md` §25. Nothing is "distributable" until the full clean-machine journey works.


