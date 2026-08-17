# melonDS — releases, CLI, config (NDS target)

## Summary
melonDS 1.1 (2025-11-18) is current. License: **GPL-3.0** (verified via GitHub API 2026-08-17). Windows portable zip available (18.6 MB x86_64).

## Facts
- **Claim:** Latest release + assets.
  - `melonDS-1.1-windows-x86_64.zip` (18.6 MB); aarch64 variant exists.
  - Source: https://github.com/melonDS-emu/melonDS/releases (verified 2026-08-17); downloads page melonds.kuribo64.net.
- **Claim:** CLI:
  - Usage: `melonDS.exe [options] nds gba` — NDS ROM positional; optional GBA (Slot-2).
  - `-f, --fullscreen` start fullscreen; `-b, --boot` firmware boot (default "auto": boot if NDS ROM given); `-a/--archive-file` load file inside archive.
  - `--help` opens a Qt pop-up window (does not print to console) — source: melonDS board thread (2021; community-reported, verify in Phase 7).
  - Launch example: `melonDS.exe -f "C:\roms\SomeDSGame.nds"` (community-verified example).
- **Claim:** License GPL-3.0 — implications: if we bundle/modify melonDS binaries, GPL obligations apply; separate-process launch (no embedding, no linking) keeps Pokedexus itself independent. Document in IP review.

## Adapter notes (MelonDsAdapter, Phase 7)
- Portable zip layout; config likely written to user dirs or portable dir (verify in Phase 7).
- Version discovery via file version resource (verify).
- Save behavior: saves next to ROM / configurable (verify).

## Status
- KNOWN GOOD: version, license, release assets, CLI basics (from source + board).
- UNKNOWN / REQUIRES TESTING (Phase 7): config file locations on Windows, fullscreen-exit behavior, version resource, per-game quirks.