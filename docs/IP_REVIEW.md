# Pokedexus — IP Review (Third-Party & Intellectual Property)

Status: OPEN — living document, updated as integrations land
Purpose: track every third-party component, its license, and public-distribution caveats. Do not assume runtime downloading eliminates licensing/IP obligations.

## Tracked items

| Item | License (verified 2026-08-17) | Integration role | Caveats / open questions |
|---|---|---|---|
| Viscose-carousel (Yousuf-developer) | MIT (source code only) | visual concept source (Phase 5) | PP Neue Montreal is commercial (Pangram Pangram) — dev-only, MUST NOT ship; public/ samples NOT MIT; replace with Satoshi or licensed font |
| mGBA | MPL-2.0 (GitHub API) | GB/GBC/GBA emulator (Phase 4) | portable .7z distribution; license text bundling; --help silent on Windows (#3798) |
| melonDS | GPL-3.0 (GitHub API) | NDS emulator | GPL if bundled/modified; separate-process launch keeps Pokedexus independent; license text bundling |
| Azahar | GPL-2.0 (GitHub API) | 3DS emulator | same as melonDS class of concerns; date-based versioning (opaque strings in manifest) |
| Libretro Database | CC BY-SA 4.0 (GitHub API) | ROM identification | share-alike on derived artifacts; attribution required; record separately from artwork |
| Libretro Thumbnails | NO CLEAR LICENSE (issue #6: "not to package") | artwork | on-demand download + cache + placeholder only; do NOT bundle; screenshots "fair game" per maintainers but not cleared |
| PokéAPI | BSD-3 API; sprites CC0 collection ONLY — images © The Pokémon Company | Pokémon species/facts | sprites not freely usable; fan-made sprites (dex>650) are Smogon project; caching mandated by fair-use policy |
| Pokémon franchise | Nintendo/Game Freak/Creatures IP | product theme | trade-dress: Game Boy-style dialogue, "Pokémon" name, sprites/art — needs legal review before public distribution |
| Fonts | Satoshi (free commercial) candidate | UI | PP Neue Montreal rejected for shipping; no unlicensed font bundling |
| Sample artwork | TBD | carousel demo | replace all unlicensed samples with own/generated assets |
| Ed25519 in .NET | n/a (NOT available) | manifest signing | use ECDSA P-256 (BCL-only, no BouncyCastle) |

## Standing rules

1. Every external library records: purpose, license, reason selected, version, replacement cost (`docs/PRODUCT_SPEC.md` §55; enforced via knowledge base).
2. Anything not explicitly licensed for our distribution model is excluded or replaced.
3. "Retrieved at runtime" ≠ "no obligations." Downloaded artwork/data still carries its license.
4. Flag unresolved public-distribution questions here as they arise.

## Open questions (queue)

- Can Pokedexus ship without bundling any Pokémon-named assets, relying on provider retrieval? What remains in branding?
- Does the personality system's Game Boy trade-dress need avoidance measures (original chiptune-style dialog box, not cloned assets)?
- Libretro Thumbnails has NO usable license — acceptable to download-on-demand with placeholder fallback? Needs documented decision + legal review note.
- Azahar/melonDS GPL: bundle-as-separate-process vs. embed — architecture decision has license consequences (current stance: separate-process launch).
- PokéAPI sprites are © The Pokémon Company — Who's That Pokémon silhouettes must be self-generated or legally cleared.

Evidence and deep dives live in `knowledge/licensing/` and `knowledge/ip-review/`.