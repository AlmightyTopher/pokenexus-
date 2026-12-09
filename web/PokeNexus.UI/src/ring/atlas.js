import * as THREE from "three";
import { hash01 } from "./utils";

// Art is drawn contain-fit into a square cell; the shader maps only the art's
// sub-rect so each card takes its art's native aspect. No text is drawn over
// the art — the front game's name lives in the React overlay.
export const CELL_W = 512;
export const CELL_H = 512;

function hsl(h, s, l) {
  return `hsl(${h} ${s}% ${l}%)`;
}

function paintCard(ctx, game, art) {
  const w = CELL_W;
  const h = CELL_H;
  const r = hash01(game.id);

  const hueA = Math.floor(r * 360);
  const hueB = (hueA + 34 + Math.floor(r * 60)) % 360;
  const dark = r > 0.5;

  const grad = ctx.createLinearGradient(0, 0, w * (0.4 + r * 0.6), h);
  grad.addColorStop(0, hsl(hueA, 42, dark ? 22 : 34));
  grad.addColorStop(1, hsl(hueB, 48, dark ? 13 : 24));
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, w, h);

  const glow = ctx.createRadialGradient(
    w * (0.2 + r * 0.5),
    h * (0.15 + r * 0.35),
    20,
    w * 0.5,
    h * 0.5,
    w * 0.75,
  );
  glow.addColorStop(0, hsl(hueB, 60, 62));
  glow.addColorStop(1, "rgba(0,0,0,0)");
  ctx.fillStyle = glow;
  ctx.fillRect(0, 0, w, h);

  if (art) {
    const scale = Math.min(w / art.width, h / art.height);
    const dw = art.width * scale;
    const dh = art.height * scale;
    ctx.drawImage(art, (w - dw) / 2, (h - dh) / 2, dw, dh);
  }
}

export function buildAtlas(games) {
  const count = games.length;
  const empty = () => ({
    texture: new THREE.CanvasTexture(document.createElement("canvas")),
    grid: [1, 1],
    count: 0,
    aspects: new Float32Array(0),
    subs: new Float32Array(0),
    paint: () => {},
  });
  if (count === 0) return empty();

  const cols = Math.ceil(Math.sqrt(count));
  const rows = Math.ceil(count / cols);

  const canvas = document.createElement("canvas");
  canvas.width = cols * CELL_W;
  canvas.height = rows * CELL_H;
  const ctx = canvas.getContext("2d");

  // Per-cell art aspect (w/h) and its sub-rect within the square cell (0..1).
  // Defaults (square, full cell) hold until the art loads and for placeholder
  // games without art.
  const aspects = new Float32Array(count).fill(1.0);
  const subs = new Float32Array(count * 4);
  for (let i = 0; i < count; i++) {
    subs[i * 4 + 0] = 0;
    subs[i * 4 + 1] = 0;
    subs[i * 4 + 2] = 1;
    subs[i * 4 + 3] = 1;
  }

  const boxArt = new Map();
  const paint = () => {
    ctx.clearRect(0, 0, canvas.width, canvas.height);
    for (let i = 0; i < count; i++) {
      const c = i % cols;
      const r = Math.floor(i / cols);
      ctx.save();
      ctx.translate(c * CELL_W, r * CELL_H);
      paintCard(ctx, games[i], boxArt.get(games[i].id) ?? null);
      ctx.restore();
    }
    texture.needsUpdate = true;
  };

  const texture = new THREE.CanvasTexture(canvas);
  texture.flipY = false;
  texture.colorSpace = THREE.NoColorSpace;
  texture.generateMipmaps = false;
  texture.minFilter = THREE.LinearFilter;
  texture.magFilter = THREE.LinearFilter;

  paint();

  for (let i = 0; i < count; i++) {
    const g = games[i];
    const srcs = [`/boxart/${g.id}.jpg`, `/boxart/${g.id}.png`];
    let idx = 0;
    const img = new Image();
    img.onload = () => {
      boxArt.set(g.id, img);
      const scale = Math.min(CELL_W / img.width, CELL_H / img.height);
      const dw = img.width * scale;
      const dh = img.height * scale;
      const dx = (CELL_W - dw) / 2;
      const dy = (CELL_H - dh) / 2;
      aspects[i] = img.width / img.height;
      subs[i * 4 + 0] = dx / CELL_W;
      subs[i * 4 + 1] = dy / CELL_H;
      subs[i * 4 + 2] = dw / CELL_W;
      subs[i * 4 + 3] = dh / CELL_H;
      paint();
    };
    img.onerror = () => {
      idx += 1;
      if (idx < srcs.length) img.src = srcs[idx];
      else boxArt.set(g.id, null);
    };
    img.src = srcs[0];
  }

  return {
    texture,
    grid: [cols, rows],
    count,
    aspects,
    subs,
    paint,
  };
}
