# Maintainer Knowledge Base

**Not shipped to end users.** This is the engineering brain: integration-relevant knowledge so future humans/AIs do not repeatedly rediscover facts and dead ends.

## Quality contract (per directive §19)

Entries record: Claim · Exact behavior · Relevant versions · Working command/example · Expected output · Configuration affected · Source · Source type · Verification date · Our local verification · Known caveats · Known failures · Rollback implications.

Source preference: official docs → official source → release notes → issue tracker → maintained reference implementations → reliable technical discussions → community reports only when necessary.

Every integration technique: KNOWN GOOD / KNOWN BAD / UNKNOWN (REQUIRES TESTING) — never promote "seems plausible" to verified.

## Index

| Directory | Contents |
|---|---|
| architecture/ | Viscose, overall design research |
| deployment/ | .NET 10 self-contained, WPF, GitHub Releases, install layout |
| updater/ | update engine research, restart flows |
| security/ | signed manifests, signature approaches, threat notes |
| providers/libretro-database/ | DAT/RDB format, hashes, licensing |
| providers/libretro-thumbnails/ | repo structure, naming, licensing |
| providers/pokeapi/ | API, license, limits, caching |
| emulators/mgba/ | mGBA releases/CLI/config/quirks |
| emulators/melonds/ | melonDS releases/CLI/config/quirks |
| emulators/azahar/ | Azahar releases/CLI/config/quirks |
| webview2/ | Evergreen deployment, local hosting, message bridge |
| velopack/ | Velopack lifecycle, release flow, gotchas |
| rom-identification/ | hash identification techniques |
| artwork/ | artwork retrieval/fallback research |
| licensing/ | license facts per component |
| ip-review/ | IP/trademark analysis notes |
| compatibility/ | compatibility matrix (machine + human readable) |
| known-good/ | verified working recipes |
| known-bad/ | verified dead ends / failures |
| research-log/ | per-session research capture |

## Relationship to manifest

```
KNOWLEDGE BASE (huge, historical) → produces → SIGNED MANIFEST (small, current) → consumed by → END-USER APP
```

The manifest contains the small current decision; the knowledge base contains the reason.