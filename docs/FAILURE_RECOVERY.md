# Pokedexus — Dependency Model & Failure Recovery

Status: DRAFT v0.1
Document version: 1

## 1. Dependency model

Every external dependency is modeled with:

- identity (what it is, which adapter/consumer needs it)
- state (Working / UpdateAvailable / Degraded / Repairable / Unverified / Blocked / Unavailable)
- expected state (version, hash, source) — from the signed deployment manifest
- verification method (capability tests; never version numbers alone)

Dependencies include: emulators (mGBA, melonDS, Azahar), WebView2 runtime, providers' local data (libretro database, thumbnails, PokéAPI cache), the app itself.

## 2. Recovery ladder

1. Use verified expected state.
2. Try primary trusted source.
3. Try approved fallback source.
4. Use locally cached verified artifact if valid.
5. Continue using last-known-good installed version.
6. Attempt safe repair.
7. If safe recovery is impossible, preserve working pieces.
8. Explain the problem to the user.

Never replace a working dependency with an unverified one.

## 3. Transactional updates

See `docs/UPDATE_MODEL.md` §2. Candidate installed beside current, capability-checked, then promoted; previous known-good retained temporarily; failure → reject candidate, keep current, record evidence.

## 4. Capability testing

Adapters verify what Pokedexus actually needs:

- executable exists
- binary starts
- reported version is parseable
- expected CLI behavior works
- required config location is available
- test launch arguments are accepted
- required writable paths function

Never perform destructive tests against user data.

## 5. Expected external drift

Every external dependency will eventually: move URLs, release new versions, remove old versions, change packaging, change CLI arguments, change config formats, break compatibility, disappear temporarily. The recovery ladder is the response.

## 6. Failure acceptance tests (target set)

Manifest server down · primary endpoint down · signature invalid · manifest malformed · artifact URL gone · artifact hash mismatch · emulator version removed upstream · new emulator version incompatible · provider rate limited · artwork provider down · PokéAPI down · internet unavailable · disk full · file locked · antivirus interference · WebGL unavailable · WebView2 unavailable/corrupt · ROM moved · external drive missing · emulator manually deleted · config corrupt · update interrupted · migration failure · application crash.

Philosophy: protect known-good state · degrade gracefully · repair automatically when provably safe · ask user only when required · never bypass security to make an error disappear.