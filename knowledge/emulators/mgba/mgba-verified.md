# mGBA — emulator integration facts (Phase 4 verified, 2026-08-18)

## Summary
mGBA 0.10.5 (latest stable at verification) is the Phase-4 approved GBA emulator. Official source: github.com/mgba-emu/mgba releases. Pinned via SHA256; no official per-asset checksums published (pin-on-first-seen from official HTTPS).

## Verified facts
- Latest release 0.10.5 (2025-09-03); assets: `mGBA-0.10.5-win64-installer.exe` (16,612,388 B) and `mGBA-0.10.5-win64.7z` (14,156,919 B). NO .zip asset.
- Archive SHA256 (pinned): b497a57c7d9093834dadc64f33a90f7c411439c21fdb8a0143255a45ea37563a
- `--version` prints `mGBA.exe 0.10.5 (26b7884bc25a5933960f3cdcd98bac1ae14d42e2)`, exit 0. ROM is the positional CLI arg.
- No auto-exit flag; wait-for-exit proven by process lifecycle (spawn → CloseMainWindow → WaitForExit → exit code 0).
- Extraction needs 7-Zip: 7zr.exe standalone from https://www.7-zip.org/a/7zr.exe (official), or system 7z.exe.
- 7z layout: `mGBA-0.10.5-win64\mGBA.exe` inside extract root.

## Implementation
- `src/Pokedexus.Emulators/MgbaAdapter.cs`: PackageId com.pokedexus.emulator.mgba, constants = approved manifest, `EnsureInstalledAsync` (download→verify→extract), `GetVersionAsync`, `LaunchAndWaitAsync`.
- Registry entry: EmulatorRegistry, platform GameBoyAdvance, status Working, at %LOCALAPPDATA%\Pokedexus\emulators.json.
- Harness: tools/EmulatorCheck (8 checks + real-game launch).
