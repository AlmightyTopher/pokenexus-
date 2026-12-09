# PokeNexus — Update Model

Status: DRAFT v0.1
Document version: 1

## 1. Installed-app updates (Velopack baseline)

```
program starts
→ normal UI becomes usable
→ background update check
→ update available → notify user
→ user approves
→ download/verify
→ user continues using app
→ update ready → request restart
→ save state
→ ensure emulator not actively playing
→ restart
→ apply update
→ migrate state if required
→ health check
→ restore previous UI state
```

**Never force an update during an active game session.**

## 2. Dependency updates (transactional)

```
download candidate version → verify → install beside current version
→ run health/capability checks → confirm expected behavior
→ mark candidate active → retain previous known-good version temporarily
```

On verification/test failure: reject candidate, keep current version, record evidence.

Never: delete working emulator → download replacement → hope.

## 3. Dependency state machine

`Working → UpdateAvailable → Degraded → Repairable → Unverified → Blocked → Unavailable`

Recovery order: verified expected state → primary trusted source → approved fallback source → locally cached verified artifact → last-known-good installed version → safe repair → preserve working pieces → explain to user.

## 4. Update safety

- Last-known-good state is never removed/overwritten before the replacement is verified.
- User data (ROMs, saves, config, associations, user files) is never destroyed by any update path.
- Interrupted updates recover to known-good state; repair must not require the broken component.

## 5. Bootstrapper updates

Signed manifest declares `minimumBootstrapperVersion`; current bootstrapper retrieves signed newer bootstrapper, verifies, hands off, continues.

## 6. Research

Velopack lifecycle evidence and known failure modes: `knowledge/velopack/`, `knowledge/updater/`. Manifest schema: `manifests/schemas/` (not yet locked).