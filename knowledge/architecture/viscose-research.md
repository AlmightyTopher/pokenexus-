# Viscose-carousel — architecture, license, assets (visual concept)

## Summary
Viscose-carousel (github.com/Yousuf-developer/Viscose-carousel) is our visual concept source. MIT for source code; **NOT** for fonts/sample assets. Repo is very fresh (created 2026-08-15) — treat as a young reference, not a stable dependency.

## Facts
- **Claim:** Tech stack: Next.js 16 (App Router), React 19, Three.js r185, GSAP, Tailwind v4.
  - Source: repo README (verified 2026-08-17).
- **Claim:** License: MIT for source code; badge + LICENSE file; GitHub license detection reports NOASSERTION (likely due to asset exclusions). **Not** for anything in `public/`.
  - **Critical:** PP Neue Montreal typeface is a commercial font (Pangram Pangram), included for local dev/evaluation ONLY; must not ship — replace with Satoshi (free commercial use, already included) or another licensed font.
  - Sample artwork in public/ is NOT covered by the MIT license — must be replaced with our own or licensed assets.
  - Source: repo README IMPORTANT block (verified 2026-08-17).
- **Claim:** Visual characteristics we must retain (spec §5): smooth circular carousel ring, viscous/connected neighbor interactions, fluid transition, focus snapping, mouse drag, touch support.
- **Claim:** Related reference: supahfunk/webgl-carousel (MIT) — recreation of alcre.co.kr carousel (Eum Ray), react-three-fiber + GSAP; useful secondary reference for the ring mechanics.

## Integration approach (Phase 5)
- Do NOT copy the repo wholesale. Extract concept: ring layout math + shader approach; reimplement in our own frontend (`web/Pokedexus.UI`, React + Three.js), with our own deterministic navigation state (spec §5 contract).
- Fonts: Satoshi (free commercial) or other licensed font; document in IP review.
- Sample assets: our own generated/test images; never ship their public/ content.
- Keep the WebGL layer optional behind the visual fallback (spec §34).

## Status
- KNOWN GOOD: stack, MIT-for-source, font/asset exclusions, concept list.
- UNKNOWN / REQUIRES TESTING (Phase 5): exact shader/ring behavior details; whether we use GSAP or plain rAF (keep dependencies minimal); WebView2 performance of the shader on low-end GPUs (fallback trigger).