# Phase 7 — Library Expansion + Switch: Evidence Report

Status: COMPLETE (2026-08-20)
Goal (ROADMAP): GB → GBC → GBA (mGBA), then DS (melonDS), then 3DS (Azahar); each emulator its own integration with evidence. Plus Switch NSP added to scope (user directive).

## The path (as built)

- **Emulators** (`src/PokeNexus.Emulators/`, zero packages):
  - `MgbaAdapter` (0.10.5) — GB/GBC/GBA; `.7z` via 7zr.
  - `MelonDsAdapter` (1.1, zip) — NDS; GPL-3.0, separate-process.
  - `AzaharAdapter` (2126.0, zip) — 3DS; GPL-2.0, separate-process; keys/firmware user-supplied.
  - `SwitchAdapter` — provisioned Ryujinx (no trusted source → no pinned download); `prod.keys`/`title.keys` user-supplied; `FindExe` + `KeysDir` detection.
  - `Downloader` (retry: 3 attempts, 1s/2s backoff) and `ReleaseChecker` (GitHub latest-release tag) shared helpers.
- **Identification** (`src/PokeNexus.Providers/`): multi-DAT Libretro No-Intro (GB, GBC, GBA, NDS, 3DS); `FileHash.Sha1OfFile` streams (fixes >2 GB `ReadAllBytes` failure). Switch identified by title-ID + filename (`SwitchRomMapper`), 3DS by title-ID (`ThreeDsTitleIdMap`) + name fallback.
- **Platform wiring** (`src/PokeNexus.App/`): `Switch` in `GamePlatform`; 38-game `SeedCatalog` (Gen I–IX incl. Let's Go ×2 + Legends: Z-A); per-platform `LaunchAsync` routing; `notice` bridge message for missing emulator/keys; `GameMetadataTable` (year + summary); `Logger` (1 MB rotation); last-game restore; `CheckForUpdatesAsync` (24 h rate-limited).
- **UI** (`web/PokeNexus.UI/`): box art (28/35 from user's own set + Libretro Thumbnails), focus detail panel (full cover + title + year + synopsis), controller/gamepad navigation.

## Verification

- `tools\UiCheck` → **ALL 8 STEPS PASS** at 38 games (ui-ready, first-front, target-launchable, focus-target, launch-echo, emulator-window, emulator-close, foreground-restored); mGBA launches and closes, exit 0.
- melonDS 1.1 + Azahar 2126.0 downloaded, SHA256-verified (from GitHub release `digest`), extracted, and **spawn-verified** with a ROM argument.
- ROM identification verified by direct SHA1-vs-DAT check: GB/GBC/GBA/NDS fully matched; decrypted 3DS `.3ds`/`.cci` matched; `.cia`/encrypted + `SoulSilver.nds` (dump variant) identified by filename fallback.

## Bugs fixed this phase

1. `chase()` signature mismatch → `Math.pow(NaN,NaN)` poisoned plane positions (black carousel).
2. Tailwind classes used but not installed → WebGL container collapsed to 150 px.
3. `body { color: #0a0a0a }` → overlay text invisible.
4. `FileHash.Sha1OfFile` used `File.ReadAllBytes` → >2 GB ROMs silently skipped.
5. Synchronous ROM hash (~57 s for 23 GB) blocked UI navigation → moved scan off the init path + cached to `romscan.json`.
6. `MAX_PLANES`/`MAX_LINKS` 32 → 64 (38-game catalog overflowed shader arrays).
7. Canvas texture `flipY` double-flip → box art/titles upside down.

## Deliverables

- `src/PokeNexus.Emulators/` — 4 adapters + Downloader + ReleaseChecker.
- `src/PokeNexus.Providers/` — multi-DAT identification + streaming hash.
- `src/PokeNexus.App/` — platform routing, Switch/3DS title-ID mappers, metadata table, logger, update check, last-game restore.
- `web/PokeNexus.UI/` — box art, detail panel, controller support.
- `data/dat/` — GB, GBC, NDS, 3DS No-Intro DATs.

## Remaining (user-supplied)

- Switch: Ryujinx build + `prod.keys`/`title.keys`.
- 3DS encrypted titles: `aes_keys.txt` + boot9.
