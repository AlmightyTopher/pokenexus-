# Signed deployment manifest — .NET cryptography primitives

## Summary
Pokedexus signs its deployment manifest with **ECDSA P-256** using .NET BCL primitives only (no new dependencies). Ed25519 is NOT available in .NET BCL through .NET 10.

## Facts
- **Claim:** Ed25519 is unavailable in System.Security.Cryptography in all released .NET versions through .NET 10.
  - Evidence: dotnet/runtime#14741 + #63174 open; empirically verified against .NET 10.0.1 by onix-labs (issue onix-labs-dotnet#122): `typeof(RSA).Assembly.GetType("System.Security.Cryptography.Ed25519")` → null. X25519 ECDH tracked for .NET 11.
  - Alternatives: BouncyCastle (large), NSec/libsodium bindings — rejected: unnecessary dependencies when ECDSA suffices.
- **Claim:** ECDSA (P-256) fully supported in .NET BCL on Windows (CNG-backed): `ECDsa.Create(ECCurve.NamedCurves.nistP256)`, `SignData`/`VerifyData`, PEM import/export (`ImportFromPem`, `ExportSubjectPublicKeyInfoPem`).
  - Working pattern (conceptual, to be implemented+tested in Phase 1):
    - Sign: `ECDsa.Create(); key.ImportFromPem(privatePem); byte[] sig = key.SignData(utf8ManifestBytes, HashAlgorithmName.SHA256);`
    - Verify: `var pub = ECDsa.Create(); pub.ImportFromPem(publicPem); bool ok = pub.VerifyData(utf8ManifestBytes, sig, HashAlgorithmName.SHA256);`
  - Source: .NET docs (System.Security.Cryptography.ECDsa); verification date 2026-08-17; local test TBD in Phase 1.

## Manifest signing design (draft)
- Manifest = canonical UTF-8 JSON (no BOM, deterministic serialization) → SHA-256 → ECDSA P-256 signature (64 bytes).
- Wire format: `{ "manifest": {...}, "signature": "<base64>", "signingKeyId": "2026-08", "schemaVersion": 1 }` — exact schema NOT locked yet (manifests/schemas/).
- Public key embedded in bootstrapper AND in installed app (for bootstrapper-upgrade verification and app-level checks).
- Private key: maintainer-controlled, never in source control. Signing performed by maintainer tool (tools/).
- Key rotation: keyId in signed payload enables rotation without breaking old clients (verify against trusted keyId set).

## Velopack interaction
- Velopack's own feed is NOT signed (SHA1, integrity-only — see knowledge/velopack/). Our signed manifest is the trust layer that pins app/dependency artifact hashes (SHA-256) before Velopack/artifact actions run.
- Code signing (Authenticode) of Setup.exe and binaries is a separate, complementary layer (signtool via vpk; Azure Trusted Signing option).

## Status
- KNOWN GOOD (documented): Ed25519 absent; ECDSA P-256 available.
- UNKNOWN / REQUIRES TESTING: our exact wire format; deterministic JSON serialization behavior (System.Text.Json options); PEM handling across key rotation.