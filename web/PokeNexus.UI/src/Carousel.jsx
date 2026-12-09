// Ring carousel, ported from Viscose (MIT). See THIRD_PARTY_NOTICES.md.
// Cuts vs the reference: loader counter (art is procedural, nothing to wait
// for), splitText heading, project list column, cursor tag, meta goo lockups
// (replaced by a plain React label), dev panel.
// Retained: ring geometry and entry timeline, snap/drag/wheel/click-pick,
// hover melt with lean and side-push, honey threads, glass lip, and the
// shader untouched.

import { useEffect, useRef, useImperativeHandle, forwardRef } from "react";
import * as THREE from "three";
import gsap from "gsap";

import {
  vertexShader,
  fragmentShader,
  MAX_PLANES,
  MAX_LINKS,
} from "./shaders/planeShaders";
import { buildAtlas } from "./ring/atlas";
import { defaultParams } from "./ring/params";
import {
  TAU,
  HALF_PI,
  DEG,
  chase,
  clamp01,
  easeInOutCubic,
  easeOutCubic,
  signedOffset,
  smoothstep,
} from "./ring/utils";

// The fan starts fractionally into the spread so the seed reads first.
const FAN_START = 0.06;

const blankTexture = () => {
  const t = new THREE.DataTexture(new Uint8Array([255, 255, 255, 255]), 1, 1);
  t.needsUpdate = true;
  return t;
};

const Carousel = forwardRef(function Carousel(
  { games, onReady, onFront, onLaunch },
  ref,
) {
  const containerRef = useRef(null);
  // Set from inside the effect, where `focus` lives. The imperative handle
  // is only ever called after mount, so this is populated by then.
  const api = useRef({});

  useImperativeHandle(ref, () => api.current);

  useEffect(() => {
    const container = containerRef.current;
    // Async work (atlas decode, fonts) can land after cleanup under
    // StrictMode's double mount. Everything deferred checks this.
    let disposed = false;

    // The host sends games after the page is listening; until then there is
    // nothing to draw. Announce readiness (with the current count) so the
    // host re-posts init, then build only when games arrive (deps: [games]).
    onReady(games.length);
    if (games.length === 0) return;

    const params = defaultParams();
    params.count = games.length;
    // progress: the seed is born at screen centre
    // launch:   the seed travels out to its place on the ring
    // spread:   the rest peel off it and the ring draws
    // spin:     whole-ring rotation, radians
    // shift:    the ring moves off centre and resizes
    const state = { progress: 0, launch: 0, spread: 0, spin: 0, shift: 0 };

    // Browsers cap the number of live WebGL contexts (~16 in Chrome). If that
    // is hit, this throws and the rest of the effect never runs. Fail loudly.
    let renderer;
    try {
      renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
    } catch (err) {
      console.error("[ring] could not create a WebGL context:", err);
      return;
    }
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    container.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    const camera = new THREE.OrthographicCamera(-1, 1, 1, -1, -100, 100);

    const uniforms = {
      uResolution: { value: new THREE.Vector2(1, 1) },
      uSize: { value: new THREE.Vector2(150, 100) },
      uRadius: { value: params.radius },
      uCount: { value: params.count },
      uPos: {
        value: Array.from({ length: MAX_PLANES }, () => new THREE.Vector2()),
      },
      uRot: { value: new Float32Array(MAX_PLANES) },
      uScale: {
        value: Array.from(
          { length: MAX_PLANES },
          () => new THREE.Vector4(0, 0, 1, 0),
        ),
      },
      uSizeA: {
        value: Array.from(
          { length: MAX_PLANES },
          () => new THREE.Vector2(150, 100),
        ),
      },
      uSub: {
        value: Array.from(
          { length: MAX_PLANES },
          () => new THREE.Vector4(0, 0, 1, 1),
        ),
      },
      uLinkCount: { value: 0 },
      uLinkA: {
        value: Array.from({ length: MAX_LINKS }, () => new THREE.Vector2()),
      },
      uLinkB: {
        value: Array.from({ length: MAX_LINKS }, () => new THREE.Vector2()),
      },
      uLinkPar: {
        value: Array.from({ length: MAX_LINKS }, () => new THREE.Vector4()),
      },
      uK: { value: params.goo },
      uWobble: { value: params.wobble },
      uTime: { value: 0 },
      uColor: { value: new THREE.Color("#0a0a0a") },
      uAtlas: { value: blankTexture() },
      uGrid: { value: new THREE.Vector2(1, 1) },
      uBlend: { value: params.blend },
      uTextured: { value: 0 },
      uBandTop: { value: 0 },
      uBandBottom: { value: 0 },
      uGlass: { value: new THREE.Vector4() },
      uFringe: { value: 0 },
      uSheen: { value: 0 },
      uMouse: { value: new THREE.Vector4() },
      uMelt: { value: new THREE.Vector4() },
      uTagTex: {
        value: new THREE.DataTexture(new Uint8Array([0, 0, 0, 0]), 1, 1),
      },
      uTag: { value: new THREE.Vector4() },
      uTagP: { value: new THREE.Vector4() },
      uTagQ: { value: new THREE.Vector4() },
      uPage: { value: new THREE.Color("#fafafa") },
    };

    const mesh = new THREE.Mesh(
      new THREE.PlaneGeometry(1, 1),
      new THREE.ShaderMaterial({
        vertexShader,
        fragmentShader,
        uniforms,
        transparent: true,
        depthWrite: false,
      }),
    );
    mesh.renderOrder = 10;
    scene.add(mesh);

    /* ---------------------------------------------------------------- art */
    let firstIn = false; // the seed's own cell is on the texture
    let readySent = false;

    const atlas = buildAtlas(games);

    uniforms.uAtlas.value.dispose();
    atlas.texture.anisotropy = renderer.capabilities.getMaxAnisotropy();
    uniforms.uAtlas.value = atlas.texture;
    uniforms.uGrid.value.set(atlas.grid[0], atlas.grid[1]);
    const imageCount = atlas.count;
    firstIn = true;

    // The art carries the game name, so repaint once the real font lands.
    document.fonts?.ready.then(() => {
      if (!disposed) atlas.paint();
    });

    /* --------------------------------------------------------------- size */
    let viewW = 1;
    let viewH = 1;
    const bounds = { left: 0, top: 0 };

    let fit = 1;
    let planeK = 1;
    let radiusK = 1;
    let narrowNow = false;
    let tightNow = false;

    const refit = () => {
      const byW = viewW / Math.max(1, params.refWidth);
      const byH = viewH / Math.max(1, params.refHeight);
      const s =
        byW * (1 - params.fitHeight) + Math.min(byW, byH) * params.fitHeight;
      fit = Math.min(params.maxScale, Math.max(params.minScale, s));

      const narrow = viewW <= params.narrowAt;
      const tight = viewW <= params.tightAt;
      narrowNow = narrow;
      tightNow = tight;
      planeK = narrow ? params.narrowPlane : 1;
      radiusK =
        (narrow ? params.narrowRadius : 1) * (tight ? params.tightRadius : 1);
    };

    const resize = () => {
      viewW = container.clientWidth;
      viewH = container.clientHeight;
      refit();
      renderer.setSize(viewW, viewH);
      camera.left = -viewW / 2;
      camera.right = viewW / 2;
      camera.top = viewH / 2;
      camera.bottom = -viewH / 2;
      camera.updateProjectionMatrix();
      mesh.scale.set(viewW, viewH, 1);
      uniforms.uResolution.value.set(viewW, viewH);

      const rect = renderer.domElement.getBoundingClientRect();
      bounds.left = rect.left;
      bounds.top = rect.top;
    };

    resize();
    window.addEventListener("resize", resize);

    /* ------------------------------------------------------- spin & input */
    const ringCentre = { x: 0, y: 0 };
    // Which way "front" is: from the ring's centre toward the middle of the
    // screen. Once the ring is off centre that is no longer 3 o'clock.
    let frontAngle = 0;
    let interactive = false;
    let spinVel = 0;
    let dragging = false;
    let dragPrevAngle = 0;
    let dragPrevTime = 0;

    let settling = false;
    let snapTo = 0;
    let snapCap = 0;

    let picking = false;

    let pointerTravel = 0;
    let travelX = 0;
    let travelY = 0;

    const pointerAngle = (e) => {
      const dx = e.clientX - bounds.left - ringCentre.x;
      const dy = e.clientY - bounds.top - ringCentre.y;
      return Math.atan2(-dy, dx);
    };

    const stopPick = () => {
      if (!picking) return;
      gsap.killTweensOf(state);
      picking = false;
    };

    // Turn the ring until plane i faces front. A tween rather than a target
    // handed to the snap: the snap is a run-in for a throw that is nearly
    // spent and is shaped so it can only slow down, but a pick starts from a
    // standstill and has to accelerate.
    const pick = (i) => {
      if (!interactive) return;
      const slot = TAU / Math.round(params.count);
      const sIdx = signedOffset(i);
      const base = frontAngle - params.seed * DEG - restSeq[sIdx - minOff];
      const target = base + Math.round((state.spin - base) / TAU) * TAU;

      const slots = Math.abs(target - state.spin) / slot;
      if (slots < 0.01) return;

      spinVel = 0;
      settling = false;
      picking = true;
      gsap.killTweensOf(state);
      gsap.to(state, {
        spin: target,
        duration: params.pickTime * Math.sqrt(Math.max(1, slots)),
        ease: params.pickEase,
        onComplete: () => {
          picking = false;
        },
      });
    };

    // Focus the game at index g: find the plane that wears that atlas cell
    // and turn it to front. The cell-to-plane map is static (cells are dealt
    // by ring slot), so this is a plain lookup.
    function focus(g) {
      if (!interactive || g < 0 || g >= imageCount) return;
      const count = Math.round(params.count);
      for (let p = 0; p < count; p++) {
        const o = signedOffset(p);
        const cell = (((-o % imageCount) + imageCount) % imageCount);
        if (cell === g) {
          pick(p);
          return;
        }
      }
    }
    api.current.focus = focus;

    /* ------------------------------------------------------------ pointer */
    const pointer = { x: 0, y: 0, inside: false, seeded: false };
    const cursor = { x: 0, y: 0, amt: 0, wake: 0 };

    let coarse = false;
    let held = false;
    let holdTimer = 0;

    const endHold = () => {
      clearTimeout(holdTimer);
      holdTimer = 0;
      held = false;
    };

    const beginHold = () => {
      clearTimeout(holdTimer);
      holdTimer = setTimeout(() => {
        held = true;
      }, params.touchHold * 1000);
    };

    const engaged = () => (coarse ? held : pointer.inside);

    const trackPointer = (e) => {
      coarse = e.pointerType === "touch";
      pointer.x = e.clientX - bounds.left - viewW * 0.5;
      pointer.y = viewH * 0.5 - (e.clientY - bounds.top);
      pointer.inside = true;
      if (!pointer.seeded) {
        pointer.seeded = true;
        cursor.x = pointer.x;
        cursor.y = pointer.y;
      }
    };

    const onPointerLeave = () => {
      pointer.inside = false;
    };

    const onWheel = (e) => {
      if (!interactive) return;
      e.preventDefault();
      const d = Math.abs(e.deltaX) > Math.abs(e.deltaY) ? e.deltaX : e.deltaY;
      stopPick();
      settling = false;
      spinVel += d * params.scrollSpeed;
      spinVel = Math.max(-params.maxSpeed, Math.min(params.maxSpeed, spinVel));
    };

    const onPointerDown = (e) => {
      pointerTravel = 0;
      travelX = e.clientX;
      travelY = e.clientY;
      trackPointer(e);
      if (!interactive) return;
      stopPick();
      if (coarse) beginHold();
      dragging = true;
      settling = false;
      spinVel = 0;
      dragPrevAngle = pointerAngle(e);
      dragPrevTime = performance.now();
      renderer.domElement.setPointerCapture?.(e.pointerId);
    };

    const onPointerMove = (e) => {
      trackPointer(e);
      pointerTravel +=
        Math.abs(e.clientX - travelX) + Math.abs(e.clientY - travelY);
      travelX = e.clientX;
      travelY = e.clientY;
      if (coarse && !held && pointerTravel > params.touchSlop) endHold();

      if (!dragging) return;

      const a = pointerAngle(e);
      let delta = a - dragPrevAngle;
      if (delta > Math.PI) delta -= TAU;
      if (delta < -Math.PI) delta += TAU;

      const turn = delta * params.dragSpeed;
      state.spin += turn;

      const now = performance.now();
      spinVel = turn / (Math.max(8, now - dragPrevTime) / 1000);
      dragPrevAngle = a;
      dragPrevTime = now;
    };

    const onPointerUp = (e) => {
      trackPointer(e);
      endHold();
      if (!dragging) return;
      dragging = false;
      renderer.domElement.releasePointerCapture?.(e.pointerId);
    };

    // Which plane is under a screen point, decided from the last laid-out
    // transforms rather than the hover value (which only updates on a render
    // frame and lags the pointer). When cards overlap, the one nearest the
    // front wins — what the user sees on top.
    const planeAt = (x, y) => {
      const count = Math.round(params.count);
      let best = -1;
      let bestOff = Infinity;
      for (let i = 0; i < count; i++) {
        const sc = uniforms.uScale.value[i];
        if (sc.x <= 0.0001 || sc.y <= 0.0001) continue;
        const pos = uniforms.uPos.value[i];
        const sizeA = uniforms.uSizeA.value[i];
        const rot = uniforms.uRot.value[i];
        const cr = Math.cos(rot);
        const sr = Math.sin(rot);
        const qx = x - pos.x;
        const qy = y - pos.y;
        const sw = swellOf(i);
        if (
          Math.abs(qx * cr + qy * sr) <= sizeA.x * 0.5 * sc.x * sw &&
          Math.abs(-qx * sr + qy * cr) <= sizeA.y * 0.5 * sc.y * sw
        ) {
          const off = Math.abs(signedOffset(i));
          if (off < bestOff) {
            bestOff = off;
            best = i;
          }
        }
      }
      return best;
    };

    // A drag ends in a click too, so only a near-stationary press counts. The
    // hit is resolved at click time from the true pointer position, so a plain
    // click selects even if no frame has run since pointerdown.
    let over = -1;
    const onClick = (e) => {
      if (!interactive || pointerTravel >= 5) return;
      if (typeof e?.clientX !== "number") return;
      const px = e.clientX - bounds.left - viewW * 0.5;
      const py = viewH * 0.5 - (e.clientY - bounds.top);
      const hit = planeAt(px, py);
      if (hit < 0) return;
      const cell = (((-signedOffset(hit) % imageCount) + imageCount) % imageCount);
      if (cell === shown) onLaunch(shown);
      else pick(hit);
    };

    const onKeyDown = (e) => {
      if (!interactive) return;
      const count = Math.round(params.count);
      if (e.key === "ArrowRight" || e.key === "ArrowDown") {
        e.preventDefault();
        focus((shown + 1) % count);
      } else if (e.key === "ArrowLeft" || e.key === "ArrowUp") {
        e.preventDefault();
        focus((shown - 1 + count) % count);
      } else if (e.key === "Enter") {
        e.preventDefault();
        if (shown >= 0) onLaunch(shown);
      }
    };

    container.addEventListener("wheel", onWheel, { passive: false });
    container.addEventListener("pointerdown", onPointerDown);
    container.addEventListener("pointermove", onPointerMove);
    container.addEventListener("pointerup", onPointerUp);
    container.addEventListener("pointercancel", onPointerUp);
    container.addEventListener("pointerleave", onPointerLeave);
    container.addEventListener("click", onClick);
    window.addEventListener("keydown", onKeyDown);

    // ---- gamepad: D-pad / left stick to step, A (button 0) to launch ----
    let gpPrev = new Array(17).fill(false);
    let gpStickCooldown = 0;
    const pollGamepad = (dt) => {
      if (!interactive || !navigator.getGamepads) return;
      const pad = navigator.getGamepads()[0];
      if (!pad) {
        gpPrev = new Array(17).fill(false);
        return;
      }
      gpStickCooldown = Math.max(0, gpStickCooldown - dt);
      const count = Math.round(params.count);
      const edge = (i) => !!pad.buttons[i]?.pressed && !gpPrev[i];

      if (edge(14)) focus((shown - 1 + count) % count);
      if (edge(15)) focus((shown + 1) % count);
      if (edge(0) && shown >= 0) onLaunch(shown);

      const x = pad.axes[0] ?? 0;
      if (gpStickCooldown <= 0 && Math.abs(x) > 0.5) {
        gpStickCooldown = 0.3;
        if (x < 0) focus((shown - 1 + count) % count);
        else focus((shown + 1) % count);
      }
      gpPrev = pad.buttons.map((b) => b.pressed);
    };

    const updatePointer = (dt) => {
      const live = params.hover && engaged() && pointer.seeded && interactive;
      cursor.amt += ((live ? 1 : 0) - cursor.amt) * chase(dt, 0.12);

      const k = chase(dt, params.lag);
      cursor.x += (pointer.x - cursor.x) * k;
      cursor.y += (pointer.y - cursor.y) * k;

      const trail = Math.hypot(pointer.x - cursor.x, pointer.y - cursor.y);
      cursor.wake = Math.max(
        cursor.wake * Math.pow(0.94, dt * 60),
        clamp01(trail / (Math.max(dt, 0.001) * 2600)),
      );

      uniforms.uMouse.value.set(
        cursor.x,
        cursor.y,
        cursor.amt,
        params.melt * fit,
      );
      uniforms.uMelt.value.set(
        params.meltReach * fit,
        params.wave * fit * cursor.wake * cursor.amt,
        params.waveFreq,
        params.waveSpeed,
      );
    };

    /* ------------------------------------------------------- the carousel */
    const travel = new Float32Array(MAX_PLANES);
    const restSeq = new Float32Array(MAX_PLANES);
    const hByOff = new Float32Array(MAX_PLANES);
    let minOff = 0;
    let maxOff = 0;
    const order = [];
    const rest = Array.from({ length: MAX_PLANES }, () => new THREE.Vector2());

    const hoverF = new Float32Array(MAX_PLANES);
    const leanX = new Float32Array(MAX_PLANES);
    const leanY = new Float32Array(MAX_PLANES);
    const webF = new Float32Array(MAX_LINKS);
    const sideF = new Float32Array(MAX_PLANES);
    const focusPos = new THREE.Vector2();

    const swellOf = (i) =>
      Math.max(
        0.05,
        1 + params.swell * hoverF[i] - params.sideScale * sideF[i],
      );

    let shown = -1;

    const layout = (dt) => {
      const count = Math.round(params.count);
      uniforms.uCount.value = count;

      const step = TAU / count;
      const spread = clamp01(state.spread);

      // ---- derived geometry ------------------------------------------------
      // Each card's tangent (travel) extent is its HEIGHT = width / aspect:
      // the ring curves vertically at the front, so neighbours sit above and
      // below and a portrait card's tall side is what consumes ring distance.
      // The radius closes the ring around the sum of all card heights plus a
      // uniform gap, and angular spacing is made variable so every pair keeps
      // that same gap.
      let sumH = 0;
      for (let c = 0; c < imageCount; c++) {
        sumH += 1.0 / (atlas.aspects[c] || 1.0);
      }
      const cardFraction = 0.26; // selected card width / refWidth
      const gapRatio = 0.05; // clear gap as a fraction of card width
      const ringRadiusRef =
        (params.planeSize * (sumH + count * gapRatio)) / TAU;
      const endScaleDerived =
        (cardFraction * params.refWidth) / params.planeSize;
      const posXDerived =
        -(2 * ringRadiusRef * endScaleDerived) / params.refWidth;

      const endScale = narrowNow ? params.narrowEndScale : endScaleDerived;
      const posX = tightNow
        ? params.tightPosX
        : narrowNow
          ? params.narrowPosX
          : posXDerived;

      const shift = clamp01(state.shift);
      const g = (1 + (endScale - 1) * shift) * fit;
      const cx = posX * viewW * 0.5 * shift;
      const cy = params.posY * viewH * 0.5 * shift;

      ringCentre.x = viewW * 0.5 + cx;
      ringCentre.y = viewH * 0.5 - cy;
      frontAngle = cx !== 0 || cy !== 0 ? Math.atan2(-cy, -cx) : 0;

      const W = params.planeSize * planeK * g;
      const avgH = W * (sumH / count);
      uniforms.uSize.value.set(W, avgH);
      uniforms.uRadius.value = params.radius * planeK * g;

      const sepExtent = params.radial ? avgH : W;
      const faceEdge = params.radial ? W : avgH;

      const R = ringRadiusRef * radiusK * g;
      const desiredGap = gapRatio * W;
      const finalSep = Math.max(1, desiredGap);

      const maxN = Math.max(1, Math.abs(signedOffset(count - 1)));
      const dur = Math.max(0.1, 1 - FAN_START - params.stagger);

      const imgOff = Math.round(params.imageOffset);
      const cellOf = (slot) =>
        imageCount > 0
          ? (((imgOff - slot) % imageCount) + imageCount) % imageCount
          : 0;

      // ---- sequential closed-ring layout ----------------------------------
      // Cards are laid out in order around the ring (not mirrored about the
      // seed). Each side's intervals are sized to its own cards' half-heights
      // plus the uniform gap, and the wrap-around pair (maxOff -> minOff)
      // closes the loop, so the ring sums to exactly TAU.
      minOff = 0;
      maxOff = 0;
      for (let i = 0; i < count; i++) {
        const o = signedOffset(i);
        if (o < minOff) minOff = o;
        if (o > maxOff) maxOff = o;
      }
      for (let o = minOff; o <= maxOff; o++) {
        const cell = cellOf(o);
        hByOff[o - minOff] = W / (atlas.aspects[cell] || 1.0);
      }
      let acc = 0;
      for (let o = 1; o <= maxOff; o++) {
        acc +=
          ((hByOff[o - 1 - minOff] + hByOff[o - minOff]) * 0.5 + desiredGap) /
          R;
        restSeq[o - minOff] = acc;
      }
      acc = 0;
      for (let o = -1; o >= minOff; o--) {
        acc +=
          ((hByOff[o + 1 - minOff] + hByOff[o - minOff]) * 0.5 + desiredGap) /
          R;
        restSeq[o - minOff] = -acc;
      }
      restSeq[0 - minOff] = 0;

      for (let n = 1; n <= maxN; n++) {
        const start = FAN_START + ((n - 1) / maxN) * params.stagger;
        const t = clamp01((spread - start) / dur);
        travel[n] = t * t * (3 - 2 * t);
      }

      const seedAngle = params.seed * DEG;
      const launch = easeInOutCubic(clamp01(state.launch));
      const Rnow = R * launch;

      order.length = 0;

      const track = cursor.amt > 0.001;
      const reach = Math.max(1, params.reach * W);
      const sideReach = Math.max(1, params.sideReach * W);
      const kRise = chase(dt, params.grab);
      const kFall = chase(dt, params.release);

      let frontI = -1;
      let frontD = 1e9;
      let frontCell = 0;

      for (let c = 0; c < imageCount; c++) {
        const o = c * 4;
        uniforms.uSub.value[c].set(
          atlas.subs[o], atlas.subs[o + 1], atlas.subs[o + 2], atlas.subs[o + 3],
        );
      }

      const probe = pointer.inside && pointer.seeded && interactive;
      let overI = -1;
      const focusI = track ? over : -1;

      for (let i = 0; i < count; i++) {
        const sIdx = signedOffset(i);
        const n = Math.abs(sIdx);
        const u = i === 0 ? clamp01(state.progress) : travel[n];
        const cell = cellOf(sIdx);
        uniforms.uSizeA.value[i].set(W, W / (atlas.aspects[cell] || 1.0));

        const angle = seedAngle + restSeq[sIdx - minOff] * u + state.spin;
        const px = Math.cos(angle) * Rnow + cx;
        const py = Math.sin(angle) * Rnow + cy;
        rest[i].set(px, py);

        const da = angle - frontAngle;
        const toFront = Math.abs(Math.atan2(Math.sin(da), Math.cos(da)));
        if (toFront < frontD) {
          frontD = toFront;
          frontI = i;
          frontCell = cell;
        }

        let f = 0;
        let toX = 0;
        let toY = 0;
        if (track) {
          const dx = cursor.x - px;
          const dy = cursor.y - py;
          const dist = Math.hypot(dx, dy);
          f = smoothstep(reach, reach * 0.22, dist) * cursor.amt * u;
          if (f > 0.0001 && dist > 0.0001) {
            const lean = (params.pull * fit * f) / dist;
            toX = dx * lean;
            toY = dy * lean;
          }
        }

        const k = f > hoverF[i] ? kRise : kFall;
        hoverF[i] += (f - hoverF[i]) * k;
        leanX[i] += (toX - leanX[i]) * k;
        leanY[i] += (toY - leanY[i]) * k;

        let sf = 0;
        if (focusI >= 0 && i !== focusI) {
          const d = Math.hypot(focusPos.x - px, focusPos.y - py);
          sf = smoothstep(sideReach, sideReach * 0.2, d) * u;
        }
        sideF[i] += (sf - sideF[i]) * (sf > sideF[i] ? kRise : kFall);

        let pushX = 0;
        let pushY = 0;
        if (sideF[i] > 0.0001) {
          const dx = px - focusPos.x;
          const dy = py - focusPos.y;
          const dist = Math.hypot(dx, dy);
          if (dist > 0.0001) {
            const away = (params.sidePush * fit * sideF[i]) / dist;
            pushX = dx * away;
            pushY = dy * away;
          }
        }

        uniforms.uPos.value[i].set(
          px + leanX[i] + pushX,
          py + leanY[i] + pushY,
        );
        uniforms.uRot.value[i] =
          (params.radial ? angle : angle + HALF_PI) * launch;

        const sx =
          i === 0
            ? easeOutCubic(clamp01(u / 0.7))
            : easeOutCubic(clamp01(u / 0.34));
        const sy =
          i === 0
            ? easeOutCubic(clamp01((u - 0.18) / 0.74))
            : easeOutCubic(clamp01((u - 0.06) / 0.36));
        const sw = swellOf(i);
        uniforms.uScale.value[i].set(
          sx * sw,
          sy * sw,
          1 - params.sideDim * sideF[i],
          cell,
        );

        if (probe && overI < 0) {
          const rot = uniforms.uRot.value[i];
          const qx = cursor.x - (px + leanX[i] + pushX);
          const qy = cursor.y - (py + leanY[i] + pushY);
          const cr = Math.cos(rot);
          const sr = Math.sin(rot);
          if (
            Math.abs(qx * cr + qy * sr) <= W * 0.5 * sx * sw &&
            Math.abs(-qx * sr + qy * cr) <=
            uniforms.uSizeA.value[i].y * 0.5 * sy * sw
          ) {
            overI = i;
          }
        }

        order.push(i);
      }

      for (let i = count; i < MAX_PLANES; i++) {
        uniforms.uScale.value[i].set(0, 0, 1, 0);
        hoverF[i] = 0;
        leanX[i] = 0;
        leanY[i] = 0;
        sideF[i] = 0;
      }

      over = overI;
      if (over >= 0) focusPos.copy(rest[over]);

      // The label names whatever cell the front plane is wearing, read off
      // the same deal the shader was handed rather than recomputed — so the
      // highlight cannot disagree with the art.
      if (frontI >= 0 && imageCount > 0 && frontCell !== shown) {
        shown = frontCell;
        if (interactive) onFront(shown);
      }

      /* ---- honey ---- */
      order.sort((a, b) => signedOffset(a) - signedOffset(b));

      const edgeHalf = faceEdge * 0.5 * params.thread;
      const closed = spread > 0.995 && count > 2;
      const linkCount = Math.min(closed ? count : count - 1, MAX_LINKS);

      for (let l = 0; l < linkCount; l++) {
        const ia = order[l];
        const ib = order[(l + 1) % count];

        const ca = uniforms.uPos.value[ia];
        const cb = uniforms.uPos.value[ib];
        const scA = uniforms.uScale.value[ia];
        const scB = uniforms.uScale.value[ib];

        const shrinkA = (params.radial ? scA.y : scA.x) / swellOf(ia);
        const shrinkB = (params.radial ? scB.y : scB.x) / swellOf(ib);
        const sep =
          rest[ia].distanceTo(rest[ib]) - sepExtent * 0.5 * (shrinkA + shrinkB);

        const v = clamp01(sep / finalSep);

        let fl = 0;
        if (track && params.web > 0.0001) {
          const mx = (ca.x + cb.x) * 0.5;
          const my = (ca.y + cb.y) * 0.5;
          const webReach = Math.max(1, params.webReach * W);
          const d = Math.hypot(cursor.x - mx, cursor.y - my);
          fl = smoothstep(webReach, webReach * 0.15, d) * cursor.amt;
        }
        webF[l] += (fl - webF[l]) * (fl > webF[l] ? kRise : kFall);

        const w = Math.max(Math.pow(1 - v, params.thin), params.web * webF[l]);
        const rEnd = edgeHalf * w - params.dissolve;
        const rMid = rEnd * (1 - (1 - params.pinch) * smoothstep(0, 0.7, v));

        uniforms.uLinkA.value[l].copy(ca);
        uniforms.uLinkB.value[l].copy(cb);
        uniforms.uLinkPar.value[l].set(
          rEnd,
          rMid,
          params.sag * g * Math.pow(v, 1.5),
          Math.min(
            params.fillet * g * smoothstep(0, 0.35, v),
            Math.max(rMid, 0) * 1.5,
          ),
        );
      }
      for (let l = linkCount; l < MAX_LINKS; l++) {
        uniforms.uLinkPar.value[l].set(-100, -100, 0, 0);
      }
      uniforms.uLinkCount.value = linkCount;

      uniforms.uK.value = params.goo * planeK * fit;
      uniforms.uWobble.value =
        params.wobble * fit * (1 - smoothstep(0.2, 0.95, state.progress));

      uniforms.uTextured.value = params.textured && firstIn ? 1 : 0;
      uniforms.uBlend.value = Math.max(0.5, params.blend * planeK * g);

      const on = params.glass;
      uniforms.uBandTop.value = on ? params.bandTop * viewH : 0;
      uniforms.uBandBottom.value = on ? params.bandBottom * viewH : 0;
      uniforms.uGlass.value.set(
        params.refract,
        params.squeeze,
        params.ripple,
        params.rippleFreq,
      );
      uniforms.uFringe.value = on ? params.fringe : 0;
      uniforms.uSheen.value = on ? params.sheen : 0;
    };

    /* ------------------------------------------------------- entry timeline */
    const build = () => {
      interactive = false;
      spinVel = 0;
      dragging = false;
      settling = false;
      stopPick();

      const tl = gsap.timeline({
        delay: 0.25,
        onComplete: () => {
          interactive = true;
          onFront(shown);
        },
      });

      tl.fromTo(
        state,
        { progress: 0, launch: 0, spread: 0, spin: 0, shift: 0 },
        { progress: 1, duration: 1.2, ease: "power2.out" },
      );

      tl.to(state, {
        launch: 1,
        duration: params.launchTime,
        ease: "power2.inOut",
      });

      const spreadStart = tl.duration() - 0.15;
      tl.to(
        state,
        { spread: 1, duration: params.spreadTime, ease: params.spreadEase },
        spreadStart,
      );

      const stageStart = spreadStart + params.stageAt * params.spreadTime;
      tl.to(
        state,
        {
          spin: params.spinTurns * TAU,
          duration: params.spinTime,
          ease: params.spinEase,
        },
        stageStart + params.spinDelay,
      );
      tl.to(
        state,
        { shift: 1, duration: params.moveTime, ease: params.moveEase },
        stageStart + params.moveDelay,
      );

      return tl;
    };

    let tl = null;
    const replay = () => {
      tl?.kill();
      tl = build();
    };

    if (!readySent) {
      readySent = true;
      onReady(games.length);
    }

    // Entry starts immediately. The atlas repaint (fonts.ready, above) swaps
    // in the real typeface without re-running the entry and re-spinning the
    // ring out from under a programmatic focus.
    replay();

    /* ---------------------------------------------------------------- loop */
    const start = performance.now();
    let prevT = start;

    renderer.setAnimationLoop(() => {
      const now = performance.now();
      const dt = Math.min(0.05, (now - prevT) / 1000);
      prevT = now;
      uniforms.uTime.value = (now - start) * 0.001;

      if (interactive && !dragging && !picking) {
        state.spin += spinVel * dt;
        spinVel *= Math.pow(params.damping, dt * 60);

        let off = 0;

        if (params.snap) {
          const slot = TAU / Math.round(params.count);
          const decay = Math.max(0.01, -Math.log(params.damping) * 60);

          const engage = Math.max(params.snapFrom, decay * slot * 0.5);
          const rate = 4.8 / Math.max(0.05, params.snapTime);

          if (!settling && Math.abs(spinVel) < engage) {
            const coast = state.spin + spinVel / decay;
            const phase = params.seed * DEG - frontAngle;
            let m = ((-(coast + phase)) % TAU + TAU) % TAU;
            if (m > TAU / 2) m -= TAU;
            let best = 0;
            let bestD = Infinity;
            for (let o = minOff; o <= maxOff; o++) {
              // Angular distance. restSeq grows past +-pi for slots on the ring's
              // far side while m is wrapped into (-pi, pi], so a raw subtraction
              // mis-matches those slots (X/Y sit there) by a whole step and the
              // ring settles on the neighbour.
              const diff = restSeq[o - minOff] - m;
              const d = Math.abs(
                diff > TAU / 2 ? diff - TAU : diff < -TAU / 2 ? diff + TAU : diff,
              );
              if (d < bestD) { bestD = d; best = restSeq[o - minOff]; }
            }
            snapTo = -phase - best;
            snapTo += Math.round((coast - snapTo) / TAU) * TAU;
            snapCap = Math.max(Math.abs(spinVel), slot * 0.5 * rate);
            settling = true;
          }

          if (settling) {
            off = snapTo - state.spin;
            const aim = Math.max(-snapCap, Math.min(snapCap, off * rate));
            spinVel += (aim - spinVel) * clamp01(rate * dt);
          }
        } else {
          settling = false;
        }

        if (Math.abs(spinVel) < 0.0015 && Math.abs(off) < 0.0008) {
          spinVel = 0;
          state.spin += off;
        }
      }

      updatePointer(dt);
      layout(dt);
      pollGamepad(dt);

      renderer.render(scene, camera);
    });

    return () => {
      disposed = true;
      renderer.setAnimationLoop(null);

      window.removeEventListener("resize", resize);
      window.removeEventListener("keydown", onKeyDown);
      container.removeEventListener("wheel", onWheel);
      container.removeEventListener("pointerdown", onPointerDown);
      container.removeEventListener("pointermove", onPointerMove);
      container.removeEventListener("pointerup", onPointerUp);
      container.removeEventListener("pointercancel", onPointerUp);
      container.removeEventListener("pointerleave", onPointerLeave);
      container.removeEventListener("click", onClick);

      tl?.kill();
      gsap.killTweensOf(state);

      mesh.geometry.dispose();
      mesh.material.dispose();
      uniforms.uAtlas.value?.dispose();
      uniforms.uTagTex.value?.dispose();

      renderer.dispose();
      renderer.forceContextLoss();
      renderer.domElement.remove();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [games]);

  return <div ref={containerRef} className="carousel" />;
});

export default Carousel;