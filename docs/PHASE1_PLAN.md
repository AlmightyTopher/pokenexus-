# Phase 1 — Distribution vertical slice (0.1.0 → 0.1.1)

Goal (smallest possible proof of the distribution/update loop):
- Build a real installable Windows app with Velopack (self-contained .NET 10).
- App persists dummy state (version + a counter file in %LOCALAPPDATA%\Pokedexus).
- Ship 0.1.0 → apply 0.1.1 from a LOCAL feed → counter persists → restart applies update.
- Prove the signed-manifest ECDSA P-256 flow (sign manifest, verify in app) at minimum scope.

Exit gate (from directive): installer installs app; update loop works; dummy state survives across update; no regressions in existing features (none yet).

## Prerequisites (blocked on approval)
- Install .NET 10 SDK locally (only 8.0.424 present). Recommended: `winget install Microsoft.DotNet.SDK.10` or dotnet-install script. Verify: `dotnet --list-sdks` shows 10.0.x.
- `dotnet tool install -g vpk` (Velopack CLI). Verify: `vpk --version`.

## Work breakdown
1. **Scaffold minimal app** — `src/Pokedexus.App` WPF, net10.0-windows, single window showing:
   - current version, counter value, feed URL, check-update button, update+restart button.
   - State file: `%LOCALAPPDATA%\Pokedexus\state.json` (version + counter). NO real features yet.
2. **Velopack integration** — add `Velopack` NuGet; hook `UpdateManager` with local feed path; `ApplyUpdatesAndExit` path.
3. **Pack 0.1.0** — `vpk pack --packId com.pokedexus.app --packVersion 0.1.0 --packDir <publish> --mainExe Pokedexus.App.exe` → local feed dir (empty dummy dir for feed, e.g. `tools/feed/`).
4. **Install 0.1.0** — run Setup.exe (local machine). Verify app launches, state persists.
5. **Pack 0.1.1** — bump version (counter increment visible), repack into same feed dir.
6. **Update proof** — app detects 0.1.1, updates, restarts; counter value survived; version shown = 0.1.1.
7. **Manifest proof (minimal)** — small standalone tool `tools/SignManifest/`: ECDSA P-256 keygen (maintainer), sign manifest JSON, verify round-trip; wire into the 0.1.1 flow as the first real call (app verifies manifest signature before trusting feed URL/artifacts).
8. **Cleanup/verify** — uninstall path works; fresh-install from 0.1.1 full nupkg; document exact commands + evidence into knowledge/velopack/ and knowledge/deployment/.

## Explicitly NOT in scope (ponytail)
- No delta packages (full nupkg only).
- No GitHub Releases hosting yet (local feed dir proves the loop).
- No WebView2, no React, no emulators.
- No custom IUpdateSource (later if needed).

## Deliverable
- `docs/PHASE1_REPORT.md`: evidence log (commands, outputs, state-file dumps, version strings), knowledge entries updated, blockers/learnings.