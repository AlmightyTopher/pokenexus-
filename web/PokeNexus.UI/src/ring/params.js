// Trimmed from Viscose (MIT) — every tunable in one place.
// Every px figure is quoted at `refWidth` and scaled from there.
export function defaultParams() {
  return {
    // -- fit -------------------------------------------------------------
    refWidth: 1512,
    refHeight: 870,
    fitHeight: 0,
    minScale: 0.5,
    maxScale: 1.75,

    narrowAt: 1024,
    narrowPlane: 1.25,
    narrowRadius: 1.3,
    narrowPosX: -2.5,
    narrowEndScale: 4.22,

    tightAt: 640,
    tightRadius: 0.82,
    tightPosX: -3.5,

    // -- geometry --------------------------------------------------------
    planeSize: 72,
    ringRadius: 340,
    seed: 0,
    radial: true,
    radius: 6,
    textured: true,
    blend: 14,
    imageOffset: 0,

    // -- entry timing ----------------------------------------------------
    stagger: 0.34,
    launchTime: 1.95,
    spreadEase: "power2.out",
    spreadTime: 3.6,
    stageAt: 0.7,
    spinTurns: 1,
    spinTime: 2.6,
    spinEase: "power2.inOut",
    spinDelay: 0,
    posX: -2,
    posY: 0,
    endScale: 4.46,
    moveTime: 2.2,
    moveEase: "power2.inOut",
    moveDelay: 0.2,

    // -- scroll / drag / click --------------------------------------------
    scrollSpeed: 0.0022,
    damping: 0.94,
    maxSpeed: 12,
    dragSpeed: 1,
    snap: true,
    snapTime: 0.8,
    snapFrom: 1,
    pickTime: 0.55,
    pickEase: "power3.inOut",

    // -- glass lip ---------------------------------------------------------
    glass: true,
    bandTop: 0.08,
    bandBottom: 0.08,
    refract: 60,
    squeeze: 0.05,
    ripple: 5,
    rippleFreq: 0.02,
    fringe: 1.5,
    sheen: 0.05,

    // -- pointer -----------------------------------------------------------
    hover: true,
    touchHold: 0.16,
    touchSlop: 10,
    lag: 0.3,
    melt: 34,
    meltReach: 260,
    reach: 1.7,
    swell: 0.09,
    pull: 26,
    grab: 0.14,
    release: 0.06,
    web: 0.2,
    webReach: 1.15,
    wave: 4,
    waveFreq: 0.05,
    waveSpeed: 7,
    sideScale: 0.035,
    sidePush: 17,
    sideDim: 0.15,
    sideReach: 2.4,

    // -- cursor tag: kept inert (uTag scale 0) ----------------------------
    tagFrom: 1024,
    tagX: 64,
    tagY: -38,

    // -- honey -------------------------------------------------------------
    thread: 1.0,
    thin: 0.4,
    pinch: 0.35,
    sag: 6,
    dissolve: 2.9,
    fillet: 14,

    // -- birth --------------------------------------------------------------
    wobble: 3,
    goo: 18,
  };
}