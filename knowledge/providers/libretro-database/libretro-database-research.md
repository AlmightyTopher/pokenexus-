# Libretro Database — format, coverage, licensing (ROM identification)

## Summary
Primary identification provider candidate. Repo: github.com/libretro/libretro-database. License: **CC BY-SA 4.0** (verified via GitHub API 2026-08-17). Contains clrmamepro `.dat` sources + compiled `.rdb` files used by RetroArch.

## Facts
- **Claim:** Two artifact layers:
  - `.dat` files (clrmamepro format) — source of truth, split into `dat/` (libretro-maintained) and `metadat/` (No-Intro, Redump, TOSEC, etc. bulk imports).
  - `.rdb` files (compiled) — amalgamated from .dats with precedence: `dat/` overrides `metadat/`.
  - Source: repo README (verified 2026-08-17).
- **Claim:** Coverage for our platforms (deterministically verified via GitHub API contents listing 2026-08-17):
  - `Nintendo - Game Boy.rdb`, `Nintendo - Game Boy Color.rdb`, `Nintendo - Game Boy Advance.rdb`, `Nintendo - Nintendo DS.rdb`, `Nintendo - Nintendo 3DS.rdb` — ALL PRESENT. (Also DSi, e-Reader, Pokemon Mini.)
  - GB/GBC/GBA/3DS sourced from No-Intro; DS presence confirmed in rdb listing.
- **Claim:** Hash identifiers used in records: `rom.crc`, `rom.md5`, `rom.sha1`, plus `rom.serial`, `name`, region/serial metadata. RDB is a read-only small DB ("libretrodb") — format documented in RetroArch libretro-db/README.md.
  - Exact record schema (field names) to be confirmed by inspecting an actual .rdb (cheap deterministic test: run RetroArch's c_converter or parse one file — Phase 3).
- **Claim:** Update mechanism: repo is git; periodic No-Intro/Redump imports; rdb compile via libretro-super `libretro-build-database.sh` / `c_converter`. For PokeNexus: git-based sync or raw-file download of the 5 rdb files, with our manifest pinning expected hashes of the rdb files.
- **Claim:** License CC BY-SA 4.0 (share-alike). Implication: derived database artifacts must carry attribution + same license; a *separate* compiled/parsed representation derived from it inherits BY-SA obligations. Record in IP review.

## Known risks
- RDB files are binary (libretrodb format) — need either a parser (reimplement read-only format — it's small) or bundled c_converter. Phase 3 decision point: parse `.rdb` directly vs. parse `.dat` (plain text clrmamepro, trivially parseable, but larger + region/revision richer).
- CC BY-SA 4.0: our identity layer is our own data (fine); provider mapping data derived from the database must carry attribution.
- RetroArch compatibility of newer versions: rdb schema could change; pin versions.

## Status
- KNOWN GOOD: repo, license, coverage for all 5 platforms, hash fields (crc/md5/sha1), update path (git/raw).
- UNKNOWN / REQUIRES TESTING (Phase 3): exact rdb binary format fields; dat-vs-rdb parse decision; Pokémon title coverage/region entries quality (e.g. "Pokemon - Emerald Version" entries with regional variants).
## Phase 3 verified operational facts (2026-08-17)
- DAT fetch URL: raw.githubusercontent.com/libretro/libretro-database/master/metadat/no-intro/<name>.dat (repo dir is literally named 'metadat' - typo in upstream). GBA DAT: 'Nintendo - Game Boy Advance.dat', 1,014,501 bytes, version stamp 2026.08.01, 3,692 game entries.
- clrmamepro format details (parser-proof): 'game (' block opens, 'name "..."' on its OWN line, rom line = 'rom ( name "..." size N crc X md5 Y sha1 Z serial "..." )' - serial field may follow sha1; block closes with ')' alone. Handle non-XML; regex/line parsing is correct; XML parsing is wrong.
- Provider pattern (verified): SHA1-only index; name mapping is whole-token + marker-gated ('POKEMON'/'POCKET' token required) + ordered specific-first (ULTRA SUN before SUN, BLACK 2 before BLACK, OMEGA RUBY before RUBY) + spinoff negative filter (MYSTERY/PINBALL/BOX/CAMPAIGN/MANAPHY/RANGER/TROZEI). Single-letter keys can only match as whole tokens.
- 23 GBA DAT titles map to canonical ids (all mainline GBA Pokemon across regions/revisions, incl. JP 'Pocket Monsters' naming and (Rev N) revisions).
- Implementation: src/PokeNexus.Providers/Libretro/; harness: tools/IdentificationCheck (14 checks).
