# Phase 5 — Visual Engine (WebView2 Bridge + Carousel + Automated UI Gate): Evidence Report

Status: COMPLETE (2026-08-19)
Goal (ROADMAP): inspect Viscose (license, shaders, ring behavior, dependencies, fonts, sample assets, architecture); retain/reimplement only what is needed; replace excluded/unlicensed content; prove one game appears, focuses, launches, returns, restores focus.

## The path (as built)

- WPF shell (`src/PokeNexus.App`, net10.0-windows) hosts a WebView2 (Evergreen) control loading `web/PokeNexus.UI` — a React + Three.js "Viscose"-style carousel — over virtual host `pokenexus.ui`.
- `UiBridge.cs` — C#↔JS bridge; camelCase `{type, payload}` both directions.
- `MainWindow.xaml.cs` — WebView2 host + `HandleMessageAsync`; DevTools Protocol (`Runtime.consoleAPICalled` / `Runtime.exceptionThrown`) used for JS debugging (WebView2 SDK 1.0.2903.40 has no `ConsoleMessage` event).
- `UiTestGate.cs` — automated gate driving the bridge to prove the full launch/close flow.
- UI (`web/PokeNexus.UI/src/`): `App.jsx`, `Carousel.jsx`, `bridge.js`, `ring/atlas.js`, `ring/params.js`, `ring/utils.js`, `shaders/planeShaders.js`; fonts Satoshi (OTF), CSS in `styles.css`.

## Verification (`tools\UiCheck` → ALL 8 STEPS PASS)

| Step | Result |
|---|---|
| ui-ready | PASS |
| first-front | PASS (`firstFront 0`) |
| target-launchable | PASS |
| focus-target | PASS (`targetIndex 8` — Pokémon Emerald) |
| launch-echo | PASS |
| emulator-window | PASS |
| emulator-close | PASS (`emulatorExit 0`) |
| foreground-restored | PASS |

Evidence JSON: `%TEMP%\pokenexus-uitest-evidence.json`.

## Bridge message contract (verified)

- JS→C# (`GetProperty("type")`): `ready{count}`, `front{index}`, `launch{index}`.
- C#→JS (camelCase `{type, payload}`; JS reads `e.data`): `init{payload:{games:[{id,name,platform,launchable}]}}`, `focus{payload:{index}}`, `launch{payload:{index}}`, `returned{payload:{exitCode}}`.
- `ready` handshake: C# re-posts `init` when `ready.count != GamePayloads.Count`.

## Bugs fixed (root cause → fix)

All in `src/PokeNexus.App` + `web/PokeNexus.UI`.

1. **JS→C# dropped every message** — `bridge.js` posted a JSON *string*; C# `GetProperty("type")` on a string root threw and was silently swallowed. Fix: post the object.
2. **C#→JS PascalCase vs camelCase (black screen)** — `HostMessage(string Type, object Payload)` serialized `{Type, Payload}`; `App.jsx` read `msg.type`/`msg.games`. Fix: serialize `new { type, payload }` with `JsonNamingPolicy.CamelCase`.
3. **Carousel crashed on empty games at mount** — effect deps `[]` built the ring once with `games=[]`; `buildAtlas([])` painted `games[0]` (undefined). Fix: `buildAtlas` handles empty input; effect deps `[games]`; announce `ready` before early return.
4. **`focus()` ignored during entry + font-load re-spin** — `interactive` false until entry completes; `fonts.ready` `replay()` re-spun the ring. Fix: start entry at mount; suppress `onFront` during entry; emit `onFront(shown)` on completion.
5. **Launch deadlocked when target already front** — `pendingLaunch` ref only fired on `front` change. Fix: `launchReq` state + effect `[launchReq, front, onLaunch]`.

Latent (surfaced by rename): `App.xaml.cs` wrote `startup.log` to `%LOCALAPPDATA%\PokeNexus\` without creating the dir → `DirectoryNotFoundException`. Fix: `Directory.CreateDirectory` first.

## Decisions

1. **Virtual host mapping** `pokenexus.ui` → `web/PokeNexus.UI/dist` (built by the App's `BuildUI` target, which runs `vite build`).
2. **Fonts**: Satoshi Medium/Regular (self-hosted, no network at runtime).
3. **Debug instrumentation removed after the gate went green**; re-add the DevTools-Protocol wiring if the gate regresses (see `docs/HANDOFF.md` Gotchas).

## Deliverables

- `src/PokeNexus.App/` — `UiBridge.cs`, `UiTestGate.cs`, WebView2 host in `MainWindow.xaml.cs`.
- `web/PokeNexus.UI/` — React + Three.js carousel (`src/`), Vite build to `dist/`.
- `tools/UiCheck/` — automated 8-step UI gate, exit 0 on `ALL CHECKS PASSED`.

## Next phase

Phase 6 — Input (per ROADMAP).
