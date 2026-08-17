# Azahar — releases, CLI, config (3DS target)

## Summary
Azahar is the active Citra successor (merge of PabloMK7's Citra fork + Lime3DS). License: **GPL-2.0** (verified via GitHub API 2026-08-17). Version scheme is date-based: stable series 2125.x, RC series 2126.0. Latest stable: 2125.1.3 (2026-06-29); 2126.0 RC5 latest overall.

## Facts
- **Claim:** Project identity: open-source 3DS emulator based on Citra; mission = de-facto platform for Citra continuation.
  - Source: https://azahar-emu.org/ + repo README (verified 2026-08-17).
- **Claim:** Windows distribution: installer AND zip (MSVC and MSYS2 builds).
  - `azahar-windows-msvc-2125.1.3.zip` (39.1 MB), `azahar-windows-msvc-2125.1.3-installer.exe` (29.1 MB). MSYS2 variants also published.
  - Portable zip is the natural fit for managed install.
  - Source: https://github.com/azahar-emu/azahar/releases (verified 2026-08-17).
- **Claim:** Versioning is date-based (YYMM-based: "2125.1" = 2025 series); NOT semantic versioning. Our deployment manifest must treat Azahar versions as opaque strings with pinned SHA-256 + explicit "approved version" entries, not semver comparisons.
- **Claim:** License GPL-2.0 — same distribution considerations as melonDS (separate-process launch).

## Open questions (Phase 7 research)
- CLI ROM launching syntax (`azahar.exe <rom>`? fullscreen flag?) — Azahar wiki is the primary source; NOT yet researched in depth.
- Config/save locations on Windows (Qt-based; user dirs).
- 3DS system files (firmware) requirement — users must provide their own; launcher messaging needed (this affects UX design, not just adapter).

## Status
- KNOWN GOOD: project identity, license, release assets, date-based versioning.
- UNKNOWN / REQUIRES TESTING (Phase 7): CLI details, config paths, firmware handling, fullscreen behavior.