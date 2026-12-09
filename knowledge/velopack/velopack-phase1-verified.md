# Velopack — Phase 1 verified operational knowledge (2026-08-17)

Verified on this machine (win-x64, .NET 10.0.400, vpk 1.2.0, Velopack NuGet 1.2.0). Supersedes uncertainty in velopack-lifecycle.md.

## Commands that work
```
# install tooling (needs nuget.org source registered)
dotnet tool install -g vpk

# pack (must bump --packVersion or clear feed first)
vpk pack --packId com.pokenexus.app --packVersion 0.1.0 --packDir <publish-dir> --mainExe PokeNexus.App.exe --outputDir D:\PokeNexus\feed

# silent install / uninstall
Setup.exe --silent
"<root>\Update.exe" --uninstall --silent     # root = %LOCALAPPDATA%\com.pokenexus.app (per-user)
```
- Feed artifacts: `{id}-{ver}-full.nupkg`, `-delta.nupkg` (auto, when same channel), `-win-Portable.zip`, `-win-Setup.exe`, `releases.win.json`, `assets.win.json`, `RELEASES`.
- Feed channel is RID-derived (`win`), NOT "stable" — UpdateManager requests `releases.win.json` by default on Windows.

## App integration (verified pattern)
- `VelopackApp.Build().Run()` FIRST in `App.OnStartup`, before `base.OnStartup`.
- Headless update: `new UpdateManager(feedUrl)` → `CheckForUpdatesAsync()` → `DownloadUpdatesAsync(update)` → `ApplyUpdatesAndExit(update)` (process exits; Update.exe swaps and restarts the app).
- UpdateManager is NOT IDisposable in 1.2.0 (no `using`).

## Launch/update choreography (verified)
- Root exe in install dir is a proxy stub → `Update.exe start -- <args>` → launches `current\PokeNexus.App.exe`; stub exits 0 immediately. App liveness must be checked on the `current\` process.
- Installer first-run launch arg: `--veloapp-install <ver>`.
- Update apply: old app relaunched as `--veloapp-obsolete <oldver>`, then after swap the new app restarts as `--veloapp-updated <newver>`.
- `sq.version` (XML) in `current\` reports installed version — reliable check.
- Logs: `%LOCALAPPDATA%\velopack\velopack_com.pokenexus.app.log`.

## Gotchas (all hit in Phase 1)
- **Local directory feed path is unreliable on Windows**: download → `.partial` → `FileNotFoundException` at `ZipPackage` ("Failed to extract new Update.exe"). Use a plain HTTP(S) feed (any static host). SimpleWebSource appends `?arch=&os=&rid=&id=&localVersion=` — static hosts must tolerate query strings (they do).
- Port conflicts: verify the HTTP response CONTENT (not just 200) before trusting a dev feed server — an HTML page parses as a Velopack JSON error (`JsonException: '<' is an invalid start of a value`).
- Repacking the same version fails: "release ... equal or greater to the current version" — clear the feed dir or bump.
- AV interference is reported by maintainers for update paths; not observed locally (2026-08-17).

## Current recommendation
- HTTP feed for all update testing; keep feed dir + artifacts gitignored (build outputs).
- In-app feed URL must be configurable (Phase 2 will point at GitHub Releases).