# .NET 10 — self-contained Windows deployment

## Summary
.NET 10 is the current LTS (released 2025-11-11; latest patch 10.0.11, 2026-08-11; support until 2028-11-10). Self-contained publish is the right mode for PokeNexus (clean machines, no runtime prerequisite).

## Facts
- **Claim:** .NET 10 LTS release schedule and support window.
  - Exact behavior: LTS releases get 3 years of free patches. .NET 10: Active support now, EOL 2028-11-10.
  - Source: https://dotnet.microsoft.com/en-us/platform/support/policy (official)
  - Verification date: 2026-08-17. Local verification: patch 10.0.11 released 2026-08-11 per table.
- **Claim:** Self-contained deployment includes the .NET runtime; target machine needs no preinstalled runtime.
  - Working command: `dotnet publish -c Release -r win-x64 --self-contained true`
  - Single-file variant: add `-p:PublishSingleFile=true`
  - Known caveat: self-contained does NOT roll forward to newer runtime patches — a new app release is required to update the bundled runtime.
  - Size can be reduced via trimming (`PublishTrimmed`) and globalization invariant mode; both need verification against our WPF app (trimming WPF is risky — verify before using).
  - Source: https://learn.microsoft.com/en-us/dotnet/core/deploying/ (official)
- **Claim:** Windows 10/11 supported for .NET 10 (x64, x86, Arm64). Windows 10 only LTSC/Enterprise editions.
  - Source: https://learn.microsoft.com/en-us/dotnet/core/install/windows
  - Note for product: our stated target is Windows 10/11 x64 home machines; Windows 10 non-LTSC is EOL anyway (support reality to be documented in product docs).

## Our environment
- Local machine: Windows NT 10.0.26200 (Win11), dotnet SDK **8.0.424 only**.
- **BLOCKER for Phase 1:** .NET 10 SDK must be installed locally (https://get.dot.net/10) before building. Installation is a normal dev-tool install, not destructive; needs user approval before proceeding.

## Integration approach
- `PokeNexus.App` (WPF, net10.0-windows) + class libraries target net10.0.
- Publish self-contained win-x64 → feed into `vpk pack --packDir`.

## Status
- KNOWN GOOD (documented): .NET 10 exists, self-contained publish flow.
- UNKNOWN / REQUIRES TESTING: trimmed WPF publish viability; single-file + Velopack interaction.