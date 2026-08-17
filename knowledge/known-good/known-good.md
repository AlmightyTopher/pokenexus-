# Known-Good (verified recipes)

Rules: entries only with evidence (source + date + local verification). Nothing "seems plausible."

| # | What | Evidence | Verified |
|---|---|---|---|
| 1 | .NET 10 is current LTS (patch 10.0.11, 2026-08-11); support to 2028-11-10 | dotnet.microsoft.com support policy table | 2026-08-17 |
| 2 | Self-contained publish: `dotnet publish -c Release -r win-x64 --self-contained true` | learn.microsoft.com deploying docs | 2026-08-17 |
| 3 | WebView2 Evergreen preinstalled on Win11; bootstrapper `MicrosoftEdgeWebview2Setup.exe /silent /install` | learn.microsoft.com webview2 distribution | 2026-08-17 |
| 4 | Velopack pack outputs full/delta nupkg + Setup.exe + releases.{channel}.json; UpdateManager reads feed from URL or path | docs.velopack.io packaging/overview + update-sources | 2026-08-17 |
| 5 | mGBA 0.10.5 (2025-03-09), portable win64.7z, MPL-2.0; launch: `mGBA.exe -f <rom>` | GitHub API + man page | 2026-08-17 |
| 6 | melonDS 1.1 (2025-11-18), portable windows zip, GPL-3.0; launch: `melonDS.exe -f <rom>` | GitHub API + board thread | 2026-08-17 |
| 7 | Azahar 2125.1.3 stable (2026-06-29), portable windows zip, GPL-2.0, date-based versions | GitHub API | 2026-08-17 |
| 8 | libretro-database rdb exists for GB/GBC/GBA/DS/3DS; CC BY-SA 4.0; crc/md5/sha1 fields | GitHub API listing + README | 2026-08-17 |
| 9 | libretro-thumbnails per-console repos exist for all 5 platforms; naming `Playlist/Named_Type/Game.png` | GitHub API + README | 2026-08-17 |
| 10 | PokéAPI: GET-only, no auth, no rate limits, fair-use caching mandated | pokeapi.co docs | 2026-08-17 |
| 11 | ECDSA P-256 sign/verify fully supported in .NET BCL | .NET docs; Ed25519 absence confirmed | 2026-08-17 |
| 12 | Viscose-carousel: MIT for source; PP Neue Montreal + public/ assets excluded | repo README | 2026-08-17 |