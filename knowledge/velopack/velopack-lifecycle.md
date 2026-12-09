# Velopack — install/update lifecycle

## Summary
Velopack is the baseline installer/updater for PokeNexus (MIT license). Latest: 1.2.110-ge826545 (2026-07-16); stable 1.2.0 (2026-06-03).

## Facts
- **Claim:** `vpk pack` produces a complete release set.
  - Outputs: `{AppId}-{ver}-full.nupkg`, optional `-delta.nupkg`, `{AppId}-Portable.zip`, `{AppId}-Setup.exe`, `releases.{channel}.json` (release feed), `assets.{channel}.json` (deploy helper).
  - Required args: `--packId`, `--packVersion` (semver2, NO 4-part versions), `--packDir`, `--mainExe`.
  - Source: https://docs.velopack.io/packaging/overview (official)
  - Verification date: 2026-08-17 (via search of docs + release page).
- **Claim:** UpdateManager reads `releases.{channel}.json` from a URL or path.
  - `new UpdateManager("https://host/updates")` → requests `releases.{channel}.json` (channel auto).
  - Built-in sources: SimpleWebSource (static HTTP(S)/file), VelopackFlowSource (hosted service), or custom `IUpdateSource` implementation.
  - Source: https://docs.velopack.io/integrating/update-sources
- **Claim:** Feed hashes are SHA1 and are download-integrity checks, NOT security.
  - Maintainer statement (velopack#105): "the hash in the releases.json is not a security measure"; MITM/compromised-host scenarios require signing the feed or a custom IUpdateSource verifying signatures.
  - **Implication for PokeNexus:** Velopack handles mechanics; our OWN signed deployment manifest (ECDSA P-256, see knowledge/security/) is the security layer. Optionally later: custom IUpdateSource + BCL signature verify (no BouncyCastle needed with ECDSA).
- **Claim:** Code signing on Windows goes through `signtool.exe`, invoked by vpk; Azure Trusted Signing supported (`--azureTrustedSignFile`); classic cert path: pass sign params minus the 'sign' command.
  - Source: https://docs.velopack.io/packaging/signing

## Known risks / gotchas
- releases.json must mirror actual remote files (manual edits risky — use vpk deploy commands).
- Delta packages optional; full packages always work — start with full only.
- Windows SmartScreen/UAC behavior for unsigned Setup.exe: expected; production requires code signing.
- Antivirus false positives on update paths: reported in velopack#105 discussion (DeepGuard slows full updates 30-50s). Test with common AV.

## Phase 1 proof plan implications
- Local feed via `SimpleWebSource` file path (`new UpdateManager("C:\\path")`) — no hosting needed to prove 0.1.0 → 0.1.1 loop.
- `vpk pack` channel default = "stable" → feed `releases.stable.json`.

## Status
- KNOWN GOOD (documented): pack flow, feed format, UpdateManager sources.
- UNKNOWN / REQUIRES TESTING: exact vpk CLI version behavior on this machine (install `dotnet tool install -g vpk`), delta package behavior, restart-and-apply UX details (`UpdateManager.ApplyUpdatesAndExit`), install-directory layout (user profile vs Program Files) on clean machine.