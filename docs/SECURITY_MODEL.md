# Pokedexus — Security Model

Status: DRAFT v0.1
Document version: 1

## 1. Principles

- **Trust is rooted locally.** The only things we ship that assert trust: embedded public verification keys + pinned trusted manifest endpoint(s).
- **HTTPS is transport, not trust.** HTTPS alone never justifies acting on content.
- **A hash mismatch is a security failure.** Never automatically "accept the new hash."
- **No remote execution.** The bootstrapper interprets a *signed manifest's allowed operations*; it never executes arbitrary remote content (no remote PowerShell, no unrestricted remote commands).

## 2. Signed deployment manifest flow

```
download manifest
→ verify signature (embedded public key)
→ validate schema (schema version)
→ validate expiration/version if applicable
→ only then act
```

Key custody: private signing key stays under maintainer control; public key embedded in bootstrapper and Pokedexus.

## 3. Artifact verification

Artifacts described by the manifest require independent verification, preferring:

- trusted publisher signature when available
- AND/OR SHA-256 pinned by the signed manifest

## 4. Release security

- Production releases: code-signed, timestamped, signature verified before publish.
- Immutable release assets (no force-updating published artifacts).
- Secrets/private keys never in source control; signing happens in a controlled pipeline.

## 5. Bootstrapper upgrade

Bootstrapper upgrades are themselves signed artifacts verified by the current bootstrapper before handoff.

## 6. Scope notes

- Detailed mechanism selection (signature algorithm, manifest JSON schema, key storage) is Phase 0/1 research output — see `knowledge/security/` and `knowledge/deployment/`.
- Threat model expansion (update-downgrade attacks, MITM, compromised manifest endpoint, key compromise rotation plan) documented in `knowledge/security/` as findings land.
- Security controls are never bypassed to make an error disappear.