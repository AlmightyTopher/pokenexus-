# Phase 4 — One Emulator (mGBA): Evidence Report

Status: COMPLETE (2026-08-18)
Goal (ROADMAP): dependency manifest → retrieve approved mGBA → verify → install/extract → register → capability check → launch one configured GBA game → wait for emulator exit → return successfully.

## The path (as built)

- `src/PokeNexus.Emulators` (new project, net10.0, zero packages):
  - `MgbaAdapter` — pinned mGBA 0.10.5: retrieve from official GitHub release, SHA256-verify, extract (.7z via 7zr; zip via BCL), capability check (`--version`), launch-and-wait (`LaunchAndWaitAsync(exe, romPath, ct)` → exit code)
- `tools/EmulatorCheck` — 8 checks + real-game launch
- Registry: `%LOCALAPPDATA%\PokeNexus\emulators.json` via `JsonStore<EmulatorRegistry>` (status `Working`)

## Verification (EmulatorCheck, ALL CHECKS PASSED)

| Check | Result |
|---|---|
| mGBA installed, exe located | PASS |
| Capability: `--version` exit 0, reports `0.10.5 (26b7884b…)` | PASS |
| Cached archive SHA256 == pinned `b497a57c…` | PASS |
| Registry round-trip, status Working | PASS |
| Spawn OK: process stays alive, observed running | PASS |
| Launch → wait-for-exit plumbing: exit 0 after ~7 s | PASS |
| **Real game launch: Emerald (.gba), emulator exited cleanly (exit 0)** | PASS |

## Full-chain identification (Phase 3 + 4 linked, with a real ROM)

```
Pokemon - Emerald Version (USA, Europe).gba  (user's own ROM, No-Intro named)
  → SHA1 f3ae088181bf583e55daf962a92bb46f4f1d07b7
  → matches libretro-database DAT record EXACTLY
  → GameId pokemon-emerald
  → launched in mGBA, clean exit
```

## Decisions

1. **Pinned-version model**: `MgbaAdapter` constants (PackageId, Version, DownloadUrl, ArchiveSha256) are the "approved mGBA" manifest for this phase; registry records what was installed. (Full dependency-manifest integration is later-phase hardening, not this gate.)
2. **No official per-asset checksum published** by mGBA releases → pinned-on-first-seen from official GitHub HTTPS + recorded in adapter; re-verified on every install (mismatch → hard failure).
3. **Verification = record-level SHA256 of the archive** before extraction; exe-level trust follows from verified archive provenance.
4. **7zr (7-Zip official standalone) is a build-time tool** downloaded once to `dependencies/7zr/`; system 7-Zip used if present; BCL `ZipFile` used for .zip.
5. **ROMs live outside git** — `data/test-roms/` gitignored. Copies made from user's own `StagingRelease_USB\app\roms\gba\` (Emerald/FireRed/LeafGreen/Ruby/Sapphire, No-Intro named); NDS pack + Zelda zip also available under `data/test-roms/` for later phases.

## Gotchas hit (recorded)

- `F:\Projects\pkmn1\StagingRelease_USB\app\roms` has platform **subdirectories** (gb/gba/gbc/nds) — the flat listing misled the first copy attempt; harness ROM search now recursive.
- mGBA CLI: `--version` prints `mGBA.exe 0.10.5 (git-hash)` and exits 0; no quiet/exit-after flag exists — exit-wait proven via real process lifecycle, not CLI flags.
- mGBA releases publish only `.exe` installer + `.7z`; no `.zip` → 7zr required (BCL has no 7z support).

## Deliverables
- `src/PokeNexus.Emulators/` (MgbaAdapter; zero packages)
- `tools/EmulatorCheck/` (8 checks + real-game launch, exit 0)
- `dependencies/mgba/0.10.5/` + `dependencies/7zr/7zr.exe` (untracked, gitignored build deps)
- Registry: `%LOCALAPPDATA%\PokeNexus\emulators.json` (mGBA, Working)
- `data/test-roms/` (gitignored): gba/ 5 ROMs + Emerald extracted; nds/ DS pack; Zelda zip

## Next phase
Phase 5 — Visual engine (per ROADMAP).