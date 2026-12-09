# PokeNexus — Distribution Model

Status: DRAFT v0.1
Document version: 1

## 1. Distribution shape

One file: `PokeNexus-Setup.exe` — a **bootstrapper**, not a content-packed installer.

Bootstrapper permanent responsibilities:

- know trusted manifest endpoint(s)
- embed public verification key(s)
- retrieve deployment manifest
- verify deployment manifest signature
- interpret allowed manifest operations
- download approved artifacts
- verify artifacts
- perform installation
- launch PokeNexus

Bootstrapper explicitly must NOT:

- download arbitrary PowerShell and execute it
- accept unrestricted remote commands
- blindly trust HTTPS alone

Because the installer is a thin brain, a Setup.exe downloaded months ago can still install the current approved product state via the signed manifest.

## 2. Bootstrapper self-upgrade

```
bootstrapper v1 → signed manifest says minimum v3 → retrieve signed bootstrapper v3
→ verify → hand off → continue installation
```

## 3. Hosting

Initial release hosting: GitHub Releases (immutable release assets). Manifest endpoint must be a location we control; GitHub Pages or raw release asset both to be evaluated in Phase 0 research.

## 4. Release pipeline (production)

```
clean checkout → build → tests → package → code sign → timestamp
→ verify signature → publish immutable release
```

Never publish unsigned production binaries as final public releases. Private signing keys never enter source control.

## 5. Versioning

Semantic `MAJOR.MINOR.PATCH` for the app. Independent schema versions (settings, catalog, deployment manifest, dependency manifest, knowledge) tracked separately — they do not move together.

## 6. Phase 1 target

Prove the loop: install 0.1.0 → run → persist dummy state → update check finds 0.1.1 → download → restart/apply → run 0.1.1 → dummy state survives. The Phase 1 proof plan lives in `docs/ROADMAP.md` and research evidence in `knowledge/velopack/` and `knowledge/deployment/`.