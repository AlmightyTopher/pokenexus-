# Third-Party Notices

Status: Phase 0 research complete (2026-08-17) — licenses verified via GitHub API / official sources. This file is the single register of third-party software, data, and visual concepts used by or retrieved by PokeNexus.

Full legal/licensing analysis: `docs/IP_REVIEW.md` and `knowledge/licensing/`.

| Component | Source | License | Used for | Version (verified) | Notice |
|---|---|---|---|---|---|
| .NET runtime | Microsoft | MIT | native app runtime | 10.0.x LTS (10.0.11, 2026-08-11) | via self-contained deployment; see knowledge/deployment/ |
| WPF | Microsoft | MIT | native UI | part of .NET 10 | |
| WebView2 Runtime | Microsoft | proprietary (redistributable per Evergreen terms) | web rendering | Evergreen | bootstrapper `MicrosoftEdgeWebview2Setup.exe /silent /install`; see knowledge/webview2/ |
| Velopack | Velopack project | MIT | installer/updater | 1.2.x (1.2.110-ge826545 latest) | feed hashes SHA1 integrity-only; security via our signed manifest; see knowledge/velopack/ |
| React | Meta | MIT | frontend | 19 (via Viscose reference) | see knowledge/architecture/viscose-research.md |
| Three.js | three.js authors | MIT | WebGL carousel | r185 (via Viscose reference) | |
| Viscose-carousel | Yousuf-developer | MIT (source code ONLY) | visual concept | main @ 2026-08-15 | PP Neue Montreal font + public/ assets NOT covered by MIT — replace; see knowledge/architecture/viscose-research.md |
| mGBA | mGBA project | MPL-2.0 | GB/GBC/GBA emulation | 0.10.5 (2025-03-09) | portable win64.7z; retrieved at runtime initially; --help silent on Windows (#3798) |
| melonDS | melonDS project | GPL-3.0 | NDS emulation | 1.1 (2025-11-18) | separate-process launch keeps us independent; license text bundling if distributed |
| Azahar | Azahar project | GPL-2.0 | 3DS emulation | 2125.1.3 stable (2026-06-29) | date-based versions; same GPL considerations as melonDS |
| Libretro Database | libretro | CC BY-SA 4.0 | ROM identification | master (git) | rdb files verified for GB/GBC/GBA/DS/3DS |
| Libretro Thumbnails | libretro-thumbnails | NO CLEAR LICENSE (images) | artwork | per-console repos | do NOT bundle; on-demand download + cache only; see knowledge/providers/libretro-thumbnails/ |
| PokéAPI | PokéAPI project | BSD-3 (API) + data as listed | Pokémon species data | v2 static | fair-use caching required; sprites © The Pokémon Company (collection CC0 only) |

This table was populated from verified sources on 2026-08-17; nothing here is a legal opinion.