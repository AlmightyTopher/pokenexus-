# Phase 3 — One ROM Identification Path: Evidence Report

Status: COMPLETE (2026-08-17)
Goal (ROADMAP): one test artifact: file → hash → provider/database lookup → canonical identity. Evidence captured. No library-wide expansion.

## The path (as built)

```
user ROM file ──SHA1──> LibretroRomIdentificationProvider ──index──> GameId (canonical)
                          │
                          └─ index built from real libretro-database GBA DAT
```

- `src/PokeNexus.Providers` (new project, net10.0, zero packages):
  - `Libretro/DatParser.cs` — clrmamepro DAT parser (regex, line-based)
  - `Libretro/LibretroRomIdentificationProvider.cs` — `IRomIdentificationProvider` impl; SHA1 → GameId index; canonical-name mapping table (token-based, Pokémon-marker-gated, spinoff-filtered)
  - `Libretro/FileHash.cs` — SHA-1 of file (BCL)
- Test artifact committed: `data/dat/Nintendo - Game Boy Advance.dat` (1,014,501 bytes, version 2026.08.01, libretro-database `metadat/no-intro/`, CC BY-SA 4.0)

## Verification (IdentificationCheck harness, 14/14 PASS)

| Check | Result |
|---|---|
| DAT parsed | 3,692 entries (real No-Intro GBA set) |
| Emerald (USA, Europe) entry present | SHA1 f3ae088181bf583e55daf962a92bb46f4f1d07b7 |
| Provider index | 23 SHA1 → GameId entries (all genuine mainline GBA Pokémon titles across regions/revisions) |
| Emerald (USA) SHA1 → pokemon-emerald | PASS |
| FireRed (USA) SHA1 → pokemon-fire-red | PASS |
| Pocket Monsters - Emerald (Japan) SHA1 → pokemon-emerald | PASS (JP naming handled) |
| Unknown SHA1 → no identity | PASS |
| Non-Pokémon titles (xniq, Zoids) not falsely mapped | PASS (single-letter X/Y token rule) |
| Pokémon spinoffs (Mystery Dungeon, Pinball, Box, Manaphy promos) excluded | PASS (negative filter) |
| SHA-1 correctness vs known vector (`hello world` = 2aae6c35…) | PASS |
| Random ROM file → hash computed → empty identity result | PASS (hash-then-lookup composes) |

## Decisions

1. **DAT format is clrmamepro, not XML** (Phase 0 research said "Redump-style DAT" — corrected in knowledge). Parser is line/regex-based; robust to `serial` extra fields.
2. **Identity mapping is token-based, gated on the Pokémon marker** (`POKEMON`/`POCKET` token in title), ordered specific-first (ULTRA SUN before SUN, BLACK 2 before BLACK, OMEGA RUBY before RUBY…), with a spinoff negative filter. Single-letter keys (X, Y) can never substring-match because matching is whole-token.
3. **Indexed by SHA1 only** — the No-Intro identity primitive; CRC/MD5 parsed but unused (YAGNI).
4. **Provider is DAT-agnostic** — same code handles GB/GBC/NDS/3DS DATs (Phase 7) with zero changes; mapping table already covers all 28 catalog titles.
5. **One test artifact discipline** — only the GBA DAT is downloaded/committed; no other databases.

## Known limitation (honest)

No real ROM exists on this machine, so the final link (a genuine ROM's bytes → hash → identity) was proven in halves: (a) SHA-1 implementation verified against an independent known vector and against a real random file, (b) hash→identity lookup verified against the DAT's real recorded hashes. `IdentifyAsync(romPath, "", ct)` (hash-then-lookup composition) is exercised end-to-end with a non-matching file. **Full-chain run with a real ROM is one command** — drop any Pokémon ROM into `data/test-roms/` and run `dotnet run --project tools/IdentificationCheck`.

## Gotchas hit (recorded)

- `File.WriteAllText(path, text, Encoding.UTF8)` writes a BOM → file SHA1 differs from the string's SHA1. Use the no-encoding overload for hash vectors.
- libretro-database repo layout changed: DATs now under `metadat/no-intro/` (typo dir name in the repo), not `metadata/nointro`.
- DAT `game` blocks put `name` on its own line after `game (`; rom lines carry `serial` after `sha1` — regex must not require the closing paren immediately after sha1.

## Deliverables
- `src/PokeNexus.Providers/` (parser, provider, hash)
- `data/dat/Nintendo - Game Boy Advance.dat` (test artifact, CC BY-SA 4.0)
- `tools/IdentificationCheck/` (14-assert harness, exit 0)
- `docs/PHASE3_REPORT.md` (this file); knowledge updated

## Next phase
Phase 4 — One emulator (mGBA): dependency manifest → retrieve approved mGBA → verify → install/extract → register → capability check → launch one configured GBA game → wait for exit.