# PokéAPI — API, limits, licensing (Pokémon species/data)

## Summary
PokéAPI (pokeapi.co) is the Pokémon species/data provider candidate. Free, GET-only, no auth, no rate limiting since static hosting (Nov 2018) — but strict fair-use policy with IP bans.

## Facts
- **Claim:** API characteristics:
  - Consumption-only (HTTP GET); no authentication required; rate limiting removed (static hosting since Nov 2018); paginated lists (default 20/page; `limit`/`offset` params).
  - Fair use policy: locally cache resources; be nice; report vulnerabilities. Non-compliance → permanent IP ban.
  - Source: https://pokeapi.co/docs/v2 (verified 2026-08-17).
- **Claim:** Sprites repo (PokeAPI/sprites) — CC0 collection license BUT:
  - "All image contents within are Copyright The Pokémon Company." The CC0 covers the repo's *collection*, NOT the images; maintainers are "not re-licensing any image."
  - Sprites > National Dex 650 are fan-made (Smogon sprite project), not official.
  - Source: PokeAPI/sprites LICENCE.txt + issue #38 (verified 2026-08-17).
  - **Implication:** sprites for Who's That Pokémon / species art = The Pokémon Company copyright. Safe uses are limited; document in IP review; prefer local silhouettes we generate ourselves or restrict to fan-made-only content with permission. Treat as a legal-review item, not a technical one.
- **Claim:** Official .NET wrapper exists (PokeApiNet by mtrdp) — candidate dependency for Phase 8; evaluate license/status then (reuse gate: check before writing our own client).
- **Claim:** API data endpoints relevant later: /pokemon, /pokemon-species, /generation, /type, /evolution-chain; name-based lookups.

## Caching design (draft)
- Cache everything locally on first fetch (explicitly required by fair-use policy); cache dir = regeneratable app cache.
- Facts should be authored by us from reputable sources (spec §27); PokéAPI supplies structured species data.

## Status
- KNOWN GOOD: API model, no-auth GET, fair-use caching requirement, sprite licensing reality.
- UNKNOWN / REQUIRES TESTING (Phase 8): endpoint stability/response size, PokeApiNet wrapper license/quality, offline cache refresh behavior.