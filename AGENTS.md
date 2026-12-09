# PokeNexus — Project Operating Notes

## Identity
- Product name: **PokeNexus** (NOT "Pokedexus" — that was a typo, corrected 2026-08-19).
- Pokémon game environment + launcher for Windows 10/11 x64. WPF shell (net10.0-windows) hosting a WebView2 frontend (React + Three.js "Viscose"-style carousel in `web/PokeNexus.UI`). Identifies ROMs via Libretro DAT, retrieves/configures emulators, launches, restores state. Ships no ROMs; users supply their own backups.

## Build & verify
- Full UI gate (builds app + UI, runs the emulator launch/close flow end-to-end): `dotnet run --project tools\UiCheck`
- UI gate must run non-elevated (PokeNexus relaunches itself when elevated): `pwsh tools\Run-PokeNexusUiGate.ps1`
- USB release: `pwsh tools\Build-BetaRelease.ps1 -Deploy -Drive I:`; incremental updater `tools\Update-PokeNexusUsb.ps1`; procedure + rollback in `docs\USB_UPDATE.md`.
- Other harnesses: `tools\DataModelCheck`, `tools\EmulatorCheck`, `tools\IdentificationCheck`, `tools\SignManifest`.
- No `.sln`; build per project (`dotnet build src\PokeNexus.App`).

## Current state
- Phases 0-4 complete; Phase 5 (WebView2 bridge + carousel + automated UI gate) complete and verified.
- Full session detail, decisions, bug history, and next steps: **`docs/HANDOFF.md`** — read it first.

## Hard rules
- All app-managed state/config paths are RELATIVE to the app folder (no absolute paths — an absolute `F:`/`f:` path once broke the old app's JSON).
- The historical checklist (`pkmn1_build_checklist.md`) is a reference only, never a build spec.

## Gotchas
- WebView2 SDK 1.0.2903.40 has NO `ConsoleMessage` event; debug JS via DevTools Protocol (`Runtime.consoleAPICalled` / `Runtime.exceptionThrown`).
- Bridge message contract is camelCase both ways: JS→C# `{type, index/count}`; C#→JS `{type, payload}`.
- User data folder: `%LOCALAPPDATA%\PokeNexus`.
