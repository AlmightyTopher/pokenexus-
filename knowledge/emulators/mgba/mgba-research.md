# mGBA — releases, CLI, config (Phase 4 target emulator)

## Summary
mGBA 0.10.5 (2025-03-09) is current. License: **MPL-2.0** (verified via GitHub API 2026-08-17). Windows portable builds available as .7z — suitable for portable/managed install (no installer needed).

## Facts
- **Claim:** Latest release + Windows assets.
  - `mGBA-0.10.5-win64.7z` (13.5 MB, portable) and win64-installer.exe (15.8 MB). Win32 variants exist.
  - Source: https://github.com/mgba-emu/mgba/releases (API-verified 2026-08-17).
- **Claim:** CLI syntax (Linux man page, matches Windows build):
  - `mgba [-123456dfg] [-b biosfile] [-C option=value] [-c cheatfile] [-l loglevel] [-p patchfile] [-s n] [-t statefile] file`
  - `-f` = fullscreen; `-C` = config override; ROM path = positional arg.
  - Source: https://man.archlinux.org/man/mgba.6.en; mGBA docs. Verification: 2026-08-17 (source review; on-machine test in Phase 4).
- **Claim:** Fullscreen flag `-f` works for launching directly into gameplay.
  - Exact behavior: starts emulation fullscreen. Expected CLI args: `mGBA.exe -f "path\to\rom.gba"`.
  - KNOWN BAD (from issue tracker): `--help` / `--version` produce NO console output on Windows (built `-mwindows`); looks like silent failure. mgba-emu/mgba#3798 (open). → **Capability tests must NOT rely on `--help`/`--version` output.** Use config-file probing + process-start checks instead.
  - KNOWN BAD: multiple ROM args open linked windows; undocumented (mgba-emu/mgba#3797). → Always pass exactly one ROM.
- **Claim:** Config system: `-C option=value` overrides; config file lookup (portable: `mGBA.ini` beside exe; Windows user dirs otherwise — verify in Phase 4).
  - Source: mGBA docs (mgba.io); behavior to verify locally in Phase 4.
- **Claim:** Saves: battery saves written beside ROM by default; save directory configurable (`-C sav.type`/paths) — verify exact keys in Phase 4.

## Adapter notes (for MgbaAdapter design)
- Install layout: portable .7z extraction → registry entry with exe path + version.
- Version discovery: cannot rely on `--version` output on Windows (KNOWN BAD above). Alternative: file version resource via `FileVersionInfo` — verify in Phase 4.
- Health check: process starts with a test ROM/config, exits cleanly — never destructive to user data.
- Launch: `mGBA.exe -f <rom>`; wait for exit; PokeNexus restores state (Phase 4 gate).

## Status
- KNOWN GOOD: latest version, license, release assets, positional ROM arg, `-f` fullscreen flag.
- KNOWN BAD: `--help`/`--version` silent on Windows (#3798); undocumented multi-ROM windows (#3797).
- UNKNOWN / REQUIRES TESTING (Phase 4): portable config file location on Windows, save path behavior, FileVersionInfo reliability, exit-code behavior, fullscreen-exit behavior.