// Ported from Viscose (MIT) — https://github.com/wtetsu/viscose
// https://github.com/anthropics/viscose/blob/main/LICENSE
export const TAU = Math.PI * 2;
export const HALF_PI = Math.PI / 2;
export const DEG = Math.PI / 180;

export const clamp01 = (v) => (v < 0 ? 0 : v > 1 ? 1 : v);
export const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);

export const easeOutCubic = (t) => 1 - Math.pow(1 - t, 3);
export const easeInOutCubic = (t) =>
  t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2;

// Per-frame relaxation that is frame-rate independent: returns the 0..1 factor
// to chase a target by `rate` per second, not per frame.
export function chase(dt, rate) {
  return clamp01(1 - Math.pow(1 - rate, dt * 60));
}

// Alternating signs around the seed: 0, +1, -1, +2, -2 ...
export function signedOffset(i) {
  const h = Math.floor(i / 2);
  return i % 2 === 0 ? h : -h - 1;
}

export function smoothstep(edge0, edge1, x) {
  const t = clamp01((x - edge0) / (edge1 - edge0));
  return t * t * (3 - 2 * t);
}

// Deterministic hash for procedural art, so a card looks the same on every
// mount. String in, 0..1 out.
export function hash01(str) {
  let h = 2166136261 >>> 0;
  for (let i = 0; i < str.length; i++) {
    h ^= str.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  return (h >>> 0) / 4294967296;
}