# PokeNexus — Provider Strategy

Status: DRAFT v0.1
Document version: 1

## 1. Abstraction

Provider-specific code never scatters through the app. Interfaces:

```csharp
IRomIdentificationProvider    // hash → canonical id candidates
IGameMetadataProvider         // canonical id → display metadata
IArtworkProvider              // canonical id → artwork (cache-first)
IPokemonDataProvider          // species/facts (cache-first)
IEmulatorReleaseProvider      // approved emulator artifacts
```

PokeNexus asks "I need artwork for pokemon-emerald." Not "call this GitHub URL" from twenty classes.

## 2. Initial providers

| Domain | Provider | Status |
|---|---|---|
| ROM identification | Libretro Database | candidate — research (hash formats, CRC/MD5/SHA1, No-Intro records, region/revision, licensing, update mechanism) |
| Artwork | Libretro Thumbnails (GB/GBC/GBA/NDS/3DS) | candidate — research (structure, naming, licensing — NOT assumed equal to database licensing) |
| Pokémon data | PokéAPI | candidate — research (license, limits, caching) |
| Emulator releases | per-emulator official sources | Phase 4+ |

## 3. Optional future providers (research only, not required)

- ScreenScraper
- IGDB
- other reputable maintained gaming metadata databases

Document for each: advantages, authentication requirements, rate limits, licensing, commercial restrictions, caching restrictions, availability risks.

## 4. Fallback chains (mandatory design)

- Artwork: current local cache → preferred provider → approved fallback → generic platform placeholder.
- Identification: hash database → secondary identifier (if approved) → ROM/header inspection → user-assisted identification.
- Pokémon data: local cache → PokéAPI → reduced feature availability.

A provider outage never prevents an already configured game from launching. Optional systems never take down core gameplay (artwork, metadata, facts, Who's That Pokémon, update checking, internet, remote providers).

## 5. Caching

Appropriate caching for all remote data (see `knowledge/providers/*` for per-provider cache policy research). Cache is regeneratable, never the source of truth.