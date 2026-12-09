# PokeNexus USB Release + Incremental Update

This document describes the release format and the reusable procedure for updating any
PokeNexus USB drive without recreating it and without touching games or user data.

## Release identity

- Product: `PokeNexus`
- USB volume label: `POKENEXUS`
- Layout:

```
<USB>\
  PokeNexus-Setup.exe
  BETA_TESTER_GUIDE.txt
  payload\
    PokeNexus\                 app, ui, data\dat, dependencies
      data\roms\               user-owned ROM library (preserved)
      dependencies\...\user\   emulator portable state (preserved)
      PokeNexus.exe.WebView2\  browser profile (preserved)
    release\
      release-manifest.json
      SHA256SUMS.txt
      BETA_READY.txt
      README.txt
      update-history.json
      deployment-state.json
      .update\                 journal, rollback copies, temporary staging
  logs\                        installer + update + rollback logs (preserved)
```

The manifest is the authority for what the release owns. Everything else on the USB
(ROMs, saves, emulator configs/keys/firmware, WebView2 profile, logs, unknown files)
belongs to the user and is never copied, replaced, or removed by the updater.

## Preserved paths (never managed by a release)

- `data/roms/**` and every `*.sav`, `*.srm`, `*.dsv`, `*.state`, `*.ss?`
- `PokeNexus.exe.WebView2/**`
- `dependencies/azahar/**/user/**`
- `dependencies/ryujinx/portable/**` and `dependencies/ryujinx/publish/portable/**`
- `dependencies/ryujinx/publish/Logs/**`
- mGBA `config.ini`, `qt.ini`, `nointro.dat`, `nointro.sqlite3`, `saves/**`,
  `cheats/**`, `palettes/**`, `screenshots/**`
- melonDS `melonDS.toml`, `rtc.bin`, `wfcsettings.bin`, `saves/**`, `savestates/**`,
  `firmware/**`
- `logs/**`, `*.log`, `*.dmp`

## Build and stage a release

```powershell
# Build app + UI + installer into artifacts\release\<version>, manifest, gates
pwsh tools\Build-BetaRelease.ps1

# Build and deploy incrementally to a connected USB
pwsh tools\Build-BetaRelease.ps1 -Deploy -Drive I:

# Show the delta without writing
pwsh tools\Build-BetaRelease.ps1 -Deploy -Drive I: -PlanOnly
```

The release version comes from `src\PokeNexus.App\PokeNexus.App.csproj`; the installer
project must declare the same version. Bump both for a new build.

The mandatory `tools\UiCheck` gate must run at normal user integrity. If the shell is
elevated, PokeNexus relaunches itself and the gate cannot collect evidence. Use:

```powershell
pwsh tools\Run-PokeNexusUiGate.ps1
```

`Build-BetaRelease.ps1` writes `BETA_READY.txt` only after the release harness passes.

## Update an existing USB

```powershell
# Detect the POKENEXUS volume and apply the latest staged release
pwsh tools\Update-PokeNexusUsb.ps1

# Choose a specific drive or package
pwsh tools\Update-PokeNexusUsb.ps1 -Drive I:
pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Package artifacts\release\0.4.0-beta2

# Read-only delta report
pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -PlanOnly
```

Behavior:

1. Resolves the target by volume label `POKENEXUS` and release metadata, not a fixed
   drive letter. Multiple PokeNexus USBs require `-Drive`.
2. Refuses to run while PokeNexus or an emulator is running.
3. Hashes existing release files and copies only new/changed files.
4. Copies through a temporary file, verifies SHA-256, backs up the old file, then
   overwrites in place. It never deletes the destination first (safe on exFAT).
5. Verifies every release file after copying.
6. Captures a before/after inventory of ROMs, saves, Azahar user data, Ryujinx
   portable data, and the WebView2 profile. Any change aborts and rolls back.
7. Writes the manifest, checksums, readiness marker, history, and deployment state
   last, through the same journaled path.
8. Reports old release files that are no longer owned as `ORPHAN (kept)` and does
   not delete them.

A second run with no changes copies 0 bytes and makes no transaction.

### Interrupted updates and resume

An interruption leaves `payload\release\.update\journal.json`. Re-run with:

```powershell
pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Resume
```

The updater re-verifies every file, skips what is already correct, and continues.
A stale lock (dead process) is detected and cleared. If the journal belongs to a
different package, roll back first.

### Rollback

Every replaced file is copied to
`payload\release\.update\rollback\<transaction>\files\<relative path>` before the
overwrite. Newly created files are recorded so rollback removes them.

```powershell
# Undo the most recent transaction
pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Rollback last

# Undo a specific transaction
pwsh tools\Update-PokeNexusUsb.ps1 -Drive I: -Rollback pn-20261026T203341Z-9795
```

Rollback restores the previous application files and release metadata. It never
touches preserved user data. Logs are written to `<USB>\logs\rollback-<txn>.log`.

The rollback store is retained; prune old `rollback\<txn>` directories manually only
after the new release has been accepted.

## Validation

```powershell
# Full release validation (staging or USB)
pwsh tools\Test-PokeNexusBeta.ps1 -ReleaseRoot artifacts\release\0.4.0-beta2 -Mode Staging -ExpectedVersion 0.4.0-beta2
pwsh tools\Test-PokeNexusBeta.ps1 -ReleaseRoot I:\ -Mode Usb -ExpectedVersion 0.4.0-beta2 -TestInstaller -TestInstallerGui -StrictPreservation

# Safe disposable tests (no real USB writes)
pwsh tools\Test-PokeNexusUsbUpdate.ps1          # delta, no-op, rollback, resume
pwsh tools\Test-PokeNexusInstallerUpgrade.ps1   # existing-install upgrade, data preserved

# Prove the deployed USB app renders its interface (profile redirected to %TEMP%)
pwsh tools\Test-PokeNexusUsbApp.ps1 -Drive I:
```

`-StrictPreservation` enforces exact counts/bytes for emulator state, the WebView2
profile, and save-file hashes. Use it immediately after deployment. Without it, ROM
inventory stays strict but runtime state is only required to be present, because
playing games legitimately changes saves and profiles.

## Multiple USB drives and skipped releases

The updater is version-agnostic. Each USB's `release-manifest.json` records its
installed version and content fingerprint. A drive that skips several releases is
updated directly from the current package: unchanged files are skipped by hash and
only the real delta is copied. No USB is recreated from scratch.

Fresh USB creation (writing a new 90 GB ROM library) is a separate provisioning
operation, not this updater.

## Updating a computer installation

Refreshing the USB does not update PCs. Users run `PokeNexus-Setup.exe` on the PC.
The installer detects an existing `PokeNexus.exe`, enters update mode, replaces
application files, and preserves ROMs, saves, emulator portable state, and keys.
`Test-PokeNexusInstallerUpgrade.ps1` proves this on a disposable fixture.

## Troubleshooting

- **"Close PokeNexus/emulators before updating"** - close the app and every emulator.
- **Not enough free space** - the updater needs roughly 2x the delta plus 64 MB.
- **Access denied on one file (exFAT)** - a scanner/editor held the file during a
  replace. Close the holder, then force a volume remount:
  `mountvol I: /p` followed by `mountvol I: \\?\Volume{...}\` (get the GUID with
  `mountvol I: /L`). No data is deleted.
- **Unfinished transaction** - use `-Resume`, or `-Rollback <txn>` to return to the
  previous release.
- **UI gate fails only when run from this shell** - the shell is elevated; use
  `tools\Run-PokeNexusUiGate.ps1` or a normal terminal.

## Not covered by automation

- Human gameplay, audio, and controller checks (`BETA_TEST_CHECKLIST.md`), which stay
  `UNVERIFIED` until a person performs them.
- A full first-time ROM scan on a USB is I/O-bound (it hashes the library once per
  machine); the app caches results in `%LOCALAPPDATA%\PokeNexus\romscan.json`.
