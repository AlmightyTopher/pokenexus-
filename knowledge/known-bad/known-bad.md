# Known-Bad (verified dead ends / failures)

Rules: only failures with evidence. These save future sessions from retesting.

| # | What failed | Evidence | Implication for PokeNexus |
|---|---|---|---|
| 1 | Ed25519 in .NET BCL (through .NET 10) — NOT available | dotnet/runtime#14741, #63174 open; onix-labs empirical check vs 10.0.1 | Use ECDSA P-256 for manifest signatures; no BouncyCastle needed |
| 2 | mGBA `--help` / `--version` on Windows — silent (built -mwindows), looks like crash | mgba-emu/mgba#3798 (open) | Capability tests must not rely on CLI output; use FileVersionInfo/config probing |
| 3 | mGBA multi-ROM args — opens linked windows, undocumented | mgba-emu/mgba#3797 (open) | Always pass exactly one ROM path |
| 4 | Velopack releases.json hashes — SHA1, integrity-only, NOT security | velopack#105 maintainer statement | Security comes from our signed manifest (SHA-256 pinning), not the feed |
| 5 | libretro-thumbnails bundling — no artwork license; maintainers say "not to package" | libretro-thumbnails#6 | Never bundle; on-demand download + cache + placeholder fallback |
| 6 | PokéAPI sprites — collection is CC0 but every image is © The Pokémon Company | PokeAPI/sprites LICENCE.txt + issue #38 | Don't treat sprites as freely usable; IP review item; silhouette approach needs own assets or legal clearance |
| 7 | Velopack 4-part versions — unsupported (semver2 only) | docs.velopack.io packaging/overview | Use strict semver2 for app versions |