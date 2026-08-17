# Libretro Thumbnails — structure, licensing (artwork)

## Summary
Artwork provider candidate. Per-console repositories under github.com/libretro-thumbnails/. **No clear license for the images** — critical IP risk, documented below.

## Facts
- **Claim:** Repository organization: one repo per system (e.g. `libretro-thumbnails/Nintendo_-_Game_Boy`, `..._Game_Boy_Advance`, `..._Nintendo_3DS`, `..._Nintendo_DS`, `..._Game_Boy_Color` — all verified present via GitHub API 2026-08-17).
- **Claim:** Layout/naming convention:
  - `thumbnails/Playlist Name/Named_Type/Game Name.png` where Named_Type ∈ {Named_Boxarts, Named_Logos, Named_Snaps, Named_Titles}.
  - PNG only (repo + server). Filenames sanitized: chars `&*/:`<>?\|"` → `_`.
  - Game-name matching is fuzzy in RetroArch ("flexible name matching algorithm") — our matching must be explicit (we control names via canonical ids, mapping to exact filenames).
  - Source: repo README + https://docs.libretro.com/guides/roms-playlists-thumbnails/
- **Claim:** A thumbnail server exists (docs reference it); direct raw.githubusercontent fetch per-file is the deterministic alternative.
- **Claim (LICENSE — critical):** The thumbnails repo has NO applicable license for the artwork:
  - Issue libretro-thumbnails#6 (2017, RobLoach): "we don't own the rights to the original arts… best to avoid packaging the thumbnails until a clear license is figured out… box arts and flyers… dark grey area… not to package… thumbnail on demand is the best solution."
  - Conclusion: **do not bundle**; on-demand download with a caching layer is the sanctioned pattern. Screenshots (Named_Snaps) considered "fair game" by maintainers but not cleared — treat all artwork as at-risk.
  - Impact: artwork falls back gracefully (placeholder) when unavailable; never assert ownership; document in IP review; consider the NC-licensed alternatives or user-supplied artwork later.

## Adapter notes (LibretroArtworkProvider)
- Resolution chain: local cache → libretro thumbnails raw fetch → generic platform placeholder (spec §10).
- Cache key: canonical game id → mapped game-name filename; cache under regeneratable app cache dir.

## Status
- KNOWN GOOD: repo structure, naming rules, per-platform repos exist.
- KNOWN BAD: no artwork license; bundling is explicitly discouraged by maintainers.
- UNKNOWN / REQUIRES TESTING: thumbnail server endpoint stability; exact name variants per title (Phase 3/5 sampling).