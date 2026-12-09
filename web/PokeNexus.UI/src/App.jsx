import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Carousel from "./Carousel.jsx";
import WtpGame from "./WtpGame.jsx";
import Settings from "./Settings.jsx";
import { send, onHostMessage } from "./bridge.js";

function Stars({ count = 70 }) {
  const stars = useMemo(
    () =>
      Array.from({ length: count }, () => ({
        x: Math.random() * 100,
        y: Math.random() * 100,
        size: Math.random() * 2 + 1,
        delay: Math.random() * 5,
        duration: Math.random() * 3 + 2,
      })),
    [count],
  );
  return (
    <div className="stars">
      {stars.map((s, i) => (
        <span
          key={i}
          className="star"
          style={{
            left: `${s.x}%`,
            top: `${s.y}%`,
            width: s.size,
            height: s.size,
            animationDelay: `${s.delay}s`,
            animationDuration: `${s.duration}s`,
          }}
        />
      ))}
    </div>
  );
}

// Game Boy-style typewriter: retypes the text whenever it changes, so the
// dialogue box "reads" the synopsis like the original handheld. Calls onDone
// once the line finishes typing.
function Typewriter({ text, speed = 16, onDone }) {
  const [shown, setShown] = useState("");
  useEffect(() => {
    setShown("");
    if (!text) {
      onDone?.();
      return;
    }
    let i = 0;
    const id = setInterval(() => {
      i += 1;
      setShown(text.slice(0, i));
      if (i >= text.length) {
        clearInterval(id);
        onDone?.();
      }
    }, speed);
    return () => clearInterval(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [text, speed]);
  return <span>{shown}</span>;
}

const INTRO_TEXT =
  "Hello there! Welcome to the world of POKÉMON! My name is OAK — people call me the POKÉMON PROFESSOR. Scroll through your library and I'll tell you about each game.";
const WELCOME_TEXT =
  "Welcome back! Good to see you again. Pick a game and I'll tell you all about it.";

const JOURNEY_TEXT = "Your Pokémon journey begins…";

const CONTROL_HINTS = {
  gameboy: "First time on GAME BOY! Arrows to move · Z = A · X = B · Enter = Start · Esc to exit.",
  "gameboy-color": "First time on GAME BOY COLOR! Arrows to move · Z = A · X = B · Enter = Start · Esc to exit.",
  "gameboy-advance": "First time on GAME BOY ADVANCE! Arrows to move · Z = A · X = B · Enter = Start · Esc to exit.",
  "nintendo-ds": "First time on DS! Arrows to move · Z = A · X = B · Enter = Start · Esc to exit.",
  "nintendo-3ds": "First time on 3DS! Configure your controls in the emulator, then Esc to exit.",
  "nintendo-switch": "First time on SWITCH! Configure your controls in the emulator, then Esc to exit.",
};

export default function App() {
  const [games, setGames] = useState(null);
  const [front, setFront] = useState(-1);
  const [returned, setReturned] = useState(null);
  const [notice, setNotice] = useState(null);
  const [phase, setPhase] = useState("intro");
  const [introDone, setIntroDone] = useState(false);
  const [launching, setLaunching] = useState(false);
  const [launchMessage, setLaunchMessage] = useState(JOURNEY_TEXT);
  const [wtpActive, setWtpActive] = useState(false);
  const [settings, setSettings] = useState(null);
  const [settingsOpen, setSettingsOpen] = useState(false);
  const [musicOn, setMusicOn] = useState(true);
  const audioRef = useRef(null);
  const carouselRef = useRef(null);
  // Set while a launch is in flight (from the click/keypress until the host
  // reports "returned"), so repeat input cannot queue a second launch.
  const launchGuard = useRef(false);
  const fg = games && front >= 0 ? games[front] : null;

  // Toggle state lives in the host's state file, mirrored here.
  useEffect(() => {
    if (settings && typeof settings.music === "boolean") setMusicOn(settings.music);
  }, [settings]);

  // Background music. Pauses while a game launches or WTP is open, resumes on
  // return. Autoplay may be blocked until first input.
  useEffect(() => {
    const audio = audioRef.current;
    if (!audio) return;
    if (musicOn && !launching && !wtpActive) audio.play().catch(() => {});
    else audio.pause();
  }, [musicOn, launching, wtpActive]);

  const toggleMusic = useCallback(() => {
    const next = !musicOn;
    setMusicOn(next);
    send("setSetting", { key: "music", value: next });
  }, [musicOn]);

  // Esc exits the launcher (unless a panel is open); W opens Who's That Pokémon.
  useEffect(() => {
    const onKey = (e) => {
      if (e.key === "Escape") {
        if (settingsOpen) setSettingsOpen(false);
        else if (!wtpActive) send("exit");
      } else if ((e.key === "w" || e.key === "W") && (settings?.wtp ?? true)) {
        setWtpActive(true);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [wtpActive, settingsOpen, settings]);

  // First run shows Oak's intro; after that a "welcome back". The flag is
  // persisted in localStorage so it only plays the intro once. With the intro
  // toggle off (or after a factory reset) the carousel goes straight to browse.
  useEffect(() => {
    if (!settings) return;
    if (!settings.intro) {
      setIntroDone(true);
      setPhase("browse");
      return;
    }
    if (localStorage.getItem("pokenexus-visited")) {
      setPhase("welcome");
    } else {
      localStorage.setItem("pokenexus-visited", "1");
      setPhase("intro");
    }
  }, [settings]);

  // Once the intro/welcome line finishes typing AND a game is focused, switch
  // to browsing (reading off titles + synopses).
  useEffect(() => {
    if (introDone && fg) setPhase("browse");
  }, [introDone, fg]);

  const onFront = useCallback((index) => {
    setFront(index);
    send("front", { index });
  }, []);

  const onLaunch = useCallback((index) => {
    if (launchGuard.current) return; // a launch is already being processed
    launchGuard.current = true;
    const plat = games?.[index]?.platform;
    const key = plat ? `pokenexus-controls-${plat}` : null;
    let msg = JOURNEY_TEXT;
    if (key && !localStorage.getItem(key)) {
      localStorage.setItem(key, "1");
      msg = CONTROL_HINTS[plat] ?? msg;
    }
    setLaunchMessage(msg);
    setLaunching(true);
    // Wait for the message to grow and fade out before the emulator opens.
    setTimeout(() => send("launch", { index }), 1500);
  }, [games]);

  const onReady = useCallback((count) => {
    send("ready", { count });
  }, []);

  const [launchReq, setLaunchReq] = useState(null);

  useEffect(() => {
    return onHostMessage((msg) => {
      const p = msg.payload;
      if (msg.type === "init" && Array.isArray(p?.games)) {
        setGames(p.games);
        if (p.settings) setSettings(p.settings);
      } else if (msg.type === "settings") {
        setSettings(p);
      } else if (msg.type === "resetLocal") {
        for (const key of Object.keys(localStorage)) {
          if (key.startsWith("pokenexus-")) localStorage.removeItem(key);
        }
        setNotice(null);
      } else if (msg.type === "focus" && typeof p?.index === "number") {
        carouselRef.current?.focus(p.index);
      } else if (msg.type === "launch" && typeof p?.index === "number") {
        // Host-initiated launch, same as Enter: fires once that game is front
        // (which it usually already is after the preceding focus).
        setLaunchReq(p.index);
        carouselRef.current?.focus(p.index);
      } else if (msg.type === "returned") {
        setReturned(p.exitCode);
        setLaunching(false);
        launchGuard.current = false; // launch finished; allow the next one
      } else if (msg.type === "notice") {
        setNotice({
          message: p?.message ?? "notice",
          actionLabel: p?.actionLabel,
          actionUrl: p?.actionUrl,
        });
      }
    });
  }, []);

  useEffect(() => {
    if (launchReq === null) return;
    if (front === launchReq) {
      const index = launchReq;
      setLaunchReq(null);
      onLaunch(index);
    } else if (front >= 0) {
      setLaunchReq(null); // superseded by user navigation
    }
  }, [launchReq, front, onLaunch]);

  return (
    <>
      <Stars />
      <audio ref={audioRef} src="/pokerap.mp3" loop preload="auto" />
      <Carousel
        ref={carouselRef}
        games={games ?? []}
        onReady={onReady}
        onFront={onFront}
        onLaunch={onLaunch}
      />

      <div className="detail">
        <img className="detail-art" src="/oak.png" alt="Professor Oak" />
        <div className="gb-box">
          {launching ? (
            <div className="gb-text launch-grow">{launchMessage}</div>
          ) : phase === "intro" ? (
            <>
              <div className="gb-title">PROFESSOR OAK</div>
              <div className="gb-text">
                <Typewriter text={INTRO_TEXT} onDone={() => setIntroDone(true)} />
              </div>
              <span className="gb-arrow">▼</span>
            </>
          ) : phase === "welcome" ? (
            <>
              <div className="gb-title">PROFESSOR OAK</div>
              <div className="gb-text">
                <Typewriter text={WELCOME_TEXT} onDone={() => setIntroDone(true)} />
              </div>
              <span className="gb-arrow">▼</span>
            </>
          ) : phase === "browse" && fg ? (
            <>
              <div className="gb-title">{fg.name}</div>
              <div className="gb-sub">
                {fg.year > 0 ? `${fg.year} · ` : ""}{fg.platform}
              </div>
              <div className="gb-text">
                {fg.summary ? <Typewriter text={fg.summary} /> : ""}
              </div>
              <span className="gb-arrow">▼</span>
            </>
          ) : null}
        </div>
        {phase === "browse" && fg && (
          <span className="detail-status">
            {fg.launchable ? "ready to play — press Enter" : "no ROM found"}
            {fg.hasUpdate ? " · update available (install via Ryujinx)" : ""}
          </span>
        )}
      </div>

      {returned !== null && (
        <div className="toast">Returned (exit {returned})</div>
      )}

      {notice && (settings?.notices ?? true) && (
        <div className="notice-card" role="status">
          <span className="notice-text">{notice.message}</span>
          {notice.actionUrl && (
            <button
              className="notice-action"
              onClick={() => send("open", { url: notice.actionUrl })}
            >
              {notice.actionLabel ?? "Open"}
            </button>
          )}
          <button
            className="notice-close"
            onClick={() => setNotice(null)}
            aria-label="Dismiss"
          >
            ✕
          </button>
        </div>
      )}

      {launching && <div className="launch-fade" />}

      {wtpActive && (
        <WtpGame gameId={fg?.id} onClose={() => setWtpActive(false)} />
      )}

      {!wtpActive && (settings?.wtp ?? true) && (
        <button className="wtp-open" onClick={() => setWtpActive(true)}>
          WHO'S THAT POKÉMON?
        </button>
      )}

      {!wtpActive && !settingsOpen && (
        <button className="settings-open" onClick={() => setSettingsOpen(true)}>
          SETTINGS
        </button>
      )}

      {settingsOpen && (
        <Settings
          settings={settings}
          onSet={(key, value) => send("setSetting", { key, value })}
          onReset={() => send("resetSettings")}
          onClose={() => setSettingsOpen(false)}
        />
      )}

      <button className="music-toggle" onClick={toggleMusic}>
        {musicOn ? "♫ POKERAP ON" : "♫ POKERAP OFF"}
      </button>

      <div className="hint">scroll or drag · click to select · enter to play · W to play who's that</div>
    </>
  );
}