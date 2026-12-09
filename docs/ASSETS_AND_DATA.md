# PokeNexus — Assets & External Data

How the app gets its data, and where each piece must live for a clean install.
The app ships lean; several categories are pulled in at runtime or supplied by
the user.

## 1. Bundled with the app (`web/PokeNexus.UI/public/` → `dist/` → app `ui/`)

These are checked into the repo and ship with the UI. No runtime download needed.

| Path | What | Source / license |
|---|---|---|
| `boxart/*.jpg` / `*.png` | 28 game covers | user's own files (`F:\Projects\pkmn1\...\boxart`) + Libretro Thumbnails (`libretro-thumbnails`, No-Intro set) |
| `oak.png` | Professor Oak portrait | user's own file |
| `pokerap.mp3` | background music | user's own file (`F:\Projects\pkmn1\...\app\audio\pokerap.mp3`) |
| `wtp/wtp.mp4` | "Who's That Pokémon?" intro video | YouTube `vu_zg45ONA0` (Nintendo/TPC) — personal use only; do not redistribute |
| `wtp_species.json` | 1025 Pokémon species (id + name) | generated from PokéAPI `pokemon-species` |
| `wtp_game_species.json` | game → regional-Pokédex species map | generated from PokéAPI `version`/`version-group`/`pokedex` |
| `fonts/*.otf` | Satoshi typeface | free commercial |

## 2. Fetched at runtime

- **Pokémon sprites** — `https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon/{id}.png`
  (96×96 transparent PNG; loaded by the browser and cached). Offline → the
  WTP silhouette falls back to a placeholder.
- **Emulators** — downloaded + SHA256-verified on first launch, extracted to
  `dependencies/`:
  - mGBA 0.10.5 → `dependencies/mgba/`
  - melonDS 1.1 → `dependencies/melonds/`
  - Azahar 2126.0 → `dependencies/azahar/`

## 3. User-supplied (must be provided at/after install)

| Path | What |
|---|---|
| `data/test-roms/` | the ROMs (gitignored; currently hard-linked from `D:\freefind-downloads\pokemon`) |
| `dependencies/ryujinx/` | a Switch emulator (Ryujinx) build — no trusted download exists, so it's user-provisioned |
| `dependencies/ryujinx/portable/system/prod.keys` (+ `title.keys`) | Switch keys, dumped from the user's own console |
| Azahar user dir `aes_keys.txt` + `boot9` | 3DS keys/firmware for encrypted games |

## 4. Committed reference data

- `data/dat/*.dat` — Libretro No-Intro DATs (GB, GBC, GBA, NDS, 3DS), CC BY-SA 4.0.

## 5. App-managed state (generated at runtime, not shipped)

- `%LOCALAPPDATA%\PokeNexus\` — `state.json`, `romscan.json` (scan cache),
  `emulators.json`, `logs\pokenexus.log`.
- localStorage (WebView2 profile) — music toggle, WTP high scores/board,
  first-run flag, per-platform controls flag.

## Install checklist (clean machine)

1. Ship the built `ui/` (includes everything in §1).
2. Ship/point the ROMs at §3's `data/test-roms/`.
3. First launch downloads the emulators (§2) into `dependencies/`.
4. For Switch/3DS, the user drops in the emulator + keys (§3).
