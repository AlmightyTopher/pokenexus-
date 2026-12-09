# Phase 1 — Distribution Vertical Slice: Evidence Report

Status: COMPLETE (2026-08-17)
Goal: prove installer + update loop + state persistence + manifest signing, end to end, with the smallest possible real app.

## Exit gates (from directive)

| Gate | Result | Evidence |
|---|---|---|
| Installer installs app | PASS | `com.pokenexus.app-win-Setup.exe --silent` installed to `%LOCALAPPDATA%\com.pokenexus.app` (per-user default), 0.1.0 and fresh 0.1.1 both verified |
| Update loop works | PASS | installed 0.1.0 → checked HTTP feed → downloaded 0.1.1 (delta + full fallback) → swapped → auto-restart → `sq.version` = 0.1.1 at ~10s |
| Dummy state survives update | PASS | `%LOCALAPPDATA%\PokeNexus\state.json` LaunchCount continued 8→9→10→11 across update + fresh install; uninstall did NOT touch it |
| No regressions | PASS | nothing else exists yet; app launches cleanly every time |

## What was built

- `src/PokeNexus.App` — WPF app, net10.0-windows, self-contained win-x64. Shows version + persisted launch count + feed path + update buttons. Headless mode: `PokeNexus.App.exe --apply-update <feed-url>` (check → download → apply → restart, no window). Logs received args to `startup.log`, errors to `update-error.log`.
- `tools/SignManifest` — ECDSA P-256 keygen / sign / verify CLI (BCL only, no packages).

## Evidence log

### Environment
- .NET SDK 10.0.400 installed via winget (`Microsoft.DotNet.SDK.10`); 8.0.424 also present.
- NuGet source `nuget.org` added (machine had none — vpk install failed until added).
- `vpk` 1.2.0 installed as global tool (`dotnet tool install -g vpk`).

### Pack
```
vpk pack --packId com.pokenexus.app --packVersion 0.1.0 --packDir <publish> --mainExe PokeNexus.App.exe --outputDir D:\PokeNexus\feed
```
Outputs: `{id}-{ver}-full.nupkg`, `-delta.nupkg`, `-win-Portable.zip`, `-win-Setup.exe`, `releases.win.json`, `assets.win.json`.
- Feed channel is RID-derived: `releases.win.json` (NOT `releases.stable.json`).
- Repacking an existing version fails: "There is a release in channel win which is equal or greater to the current version" — clear feed or bump version.

### Install / uninstall
- Silent install: `Setup.exe --silent` → root `%LOCALAPPDATA%\com.pokenexus.app` with `PokeNexus.App.exe` (stub), `Update.exe`, `current\`, `packages\`.
- Registered uninstall: HKCU\...\Uninstall, `Update.exe --uninstall --silent` — clean, leaves user data (`%LOCALAPPDATA%\PokeNexus\`) untouched.

### Launch architecture (important)
- Root `PokeNexus.App.exe` is a Velopack **proxy stub**: it delegates to `Update.exe start -- <args>` which launches `current\PokeNexus.App.exe`; the stub exits with code 0. **Do not judge app liveness by the stub's exit code.**
- Installer launches app once with `--veloapp-install`; update choreography: old app relaunched as `--veloapp-obsolete`, after swap the new app restarts as `--veloapp-updated`.

### Update proof (0.1.0 → 0.1.1)
```
PokeNexus.App.exe --apply-update http://127.0.0.1:8190
```
Log: `Downloading release file 'releases.win.json' from 'http://127.0.0.1:8190/releases.win.json?arch=x64&os=win&rid=win-x64&id=com.pokenexus.app&localVersion=0.1.0'` → delta found → full fallback → `sq.version` became 0.1.1 → restarted as `--veloapp-updated`.

### Failures encountered (recorded for reuse)
1. **Local directory feed fails on Windows**: `UpdateManager("D:\...\feed")` → download .partial → `FileNotFoundException` at `ZipPackage` ("Failed to extract new Update.exe"). Velopack's SimpleFileSource copy is unreliable for local dirs on this setup. **Fix: serve the feed over plain HTTP** (python http.server in dev; any static host in prod).
2. **Port conflict masquerade**: `python -m http.server 8090` silently failed to bind (another process held 8090) — the "200 OK" came from a Vite dev server, and Velopack choked parsing its HTML as JSON (`JsonException: '<' is an invalid start of a value`). Fix: use a distinct port (8190) and verify response content, not just status.
3. **Installed build predates feature**: first update attempts launched an installed 0.1.0 built before `--apply-update` existed → looked like an arg bug. Reinstall after code changes.

### Manifest signing proof
```
SignManifest keygen <dir>          → private.pem (PKCS8) + public.pem (SPKI), P-256
SignManifest sign  <priv> <manifest.json> <out.sig.json>   → wrapped { Manifest, Signature, SigningKeyId }
SignManifest verify <pub> <sig.json>                       → "SIGNATURE OK" (0) / "SIGNATURE INVALID" (1)
```
- Round trip: SIGNATURE OK. Tampered manifest: SIGNATURE INVALID, exit 1. Verified on manifest-draft-v0.json.
- Private key is maintainer-owned; the dev keys used here live in temp only (not committed).

## State now
- Installed: 0.1.1 (fresh install). state.json: Version 0.1.1, LaunchCount 11.
- Feed: D:\PokeNexus\feed (local; also served by python http.server during tests — server stopped).
- Startup log at %LOCALAPPDATA%\PokeNexus\startup.log shows the full arg choreography.

## Deliverables
- docs/PHASE1_REPORT.md (this file)
- knowledge/velopack/velopack-phase1-verified.md (operational knowledge, next file)
- knowledge/known-good/, known-bad updated

## Next phases
- Phase 2: GitHub Releases hosting for the feed (vpk deploy GitHub, auth) + signed manifest pipeline wired into the update flow (verify manifest before trusting feed).
- Phase 3: ROM identification (libretro rdb) — parse decision pending.