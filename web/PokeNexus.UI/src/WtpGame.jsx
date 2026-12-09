import { useCallback, useEffect, useRef, useState } from "react";

const SPRITE_BASE =
  "https://raw.githubusercontent.com/PokeAPI/sprites/master/sprites/pokemon";
const PAUSE_AT = 7.0;
const TTS_AT = 10;
const BOARD_KEY = "pokenexus-wtp-board";

// The Pokémon belongs in the left-center explosion area of the intro card
// (percentages of the video, so it stays aligned at any resolution).
const REVEAL_REGION = { left: "13%", top: "19%", width: "28%", height: "44%" };

function prettify(name) {
  return name
    .split("-")
    .map((p) => (p ? p[0].toUpperCase() + p.slice(1) : p))
    .join(" ");
}

function speakName(text) {
  try {
    const u = new SpeechSynthesisUtterance(text);
    u.pitch = 0.9;
    u.rate = 0.85;
    window.speechSynthesis.speak(u);
  } catch {
    /* best-effort */
  }
}

let buzzCtx = null;
function playBuzz() {
  try {
    if (!buzzCtx) buzzCtx = new (window.AudioContext || window.webkitAudioContext)();
    if (buzzCtx.state === "suspended") buzzCtx.resume();
    const t = buzzCtx.currentTime;
    const osc = buzzCtx.createOscillator();
    const gain = buzzCtx.createGain();
    osc.type = "square";
    osc.frequency.value = 120;
    gain.gain.setValueAtTime(0.2, t);
    gain.gain.exponentialRampToValueAtTime(0.001, t + 0.3);
    osc.connect(gain).connect(buzzCtx.destination);
    osc.start();
    osc.stop(t + 0.3);
  } catch {
    /* best-effort */
  }
}

function loadBoard() {
  try {
    const v = JSON.parse(localStorage.getItem(BOARD_KEY) || "[]");
    return Array.isArray(v) ? v : [];
  } catch {
    return [];
  }
}

function saveBoard(board) {
  localStorage.setItem(BOARD_KEY, JSON.stringify(board));
}

export default function WtpGame({ gameId, onClose }) {
  const [phase, setPhase] = useState("LOADING"); // LOADING | INTRO | WAITING_FOR_GUESS | REVEALING | STOPPED
  const [pokemon, setPokemon] = useState(null);
  const [options, setOptions] = useState([]);
  const [wrongPicks, setWrongPicks] = useState([]);
  const [revealed, setRevealed] = useState(false);
  const [right, setRight] = useState(0);
  const [wrong, setWrong] = useState(0);
  const [name, setName] = useState("");
  const [saved, setSaved] = useState(false);
  const [board, setBoard] = useState(loadBoard);

  const videoRef = useRef(null);
  const poolRef = useRef([]);
  const ttsFiredRef = useRef(false);
  const phaseRef = useRef("LOADING");

  useEffect(() => {
    phaseRef.current = phase;
  }, [phase]);

  // Load species + game mapping, pick a random Pokémon from the selected game.
  useEffect(() => {
    Promise.all([
      fetch("/wtp_species.json").then((r) => r.json()),
      fetch("/wtp_game_species.json")
        .then((r) => r.json())
        .catch(() => ({ games: {} })),
    ])
      .then(([sp, gm]) => {
        const full = sp.species || [];
        const ids = gm.games?.[gameId] || [];
        const pool = ids.length >= 4 ? full.filter((s) => ids.includes(s.id)) : full;
        poolRef.current = pool.length ? pool : full;
        pickRandom();
      })
      .catch(() => setPhase("STOPPED"));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const pickRandom = useCallback(() => {
    const pool = poolRef.current;
    if (!pool || pool.length < 4) return;
    const correct = pool[Math.floor(Math.random() * pool.length)];
    const used = new Set([correct.id]);
    const wrongPool = [];
    while (wrongPool.length < 3) {
      const w = pool[Math.floor(Math.random() * pool.length)];
      if (used.has(w.id)) continue;
      used.add(w.id);
      wrongPool.push(w);
    }
    setPokemon(correct);
    setOptions([correct, ...wrongPool].sort(() => Math.random() - 0.5));
    setWrongPicks([]);
    setRevealed(false);
    ttsFiredRef.current = false;
    const v = videoRef.current;
    if (v) {
      v.currentTime = 0;
      v.play().catch(() => {});
    }
    setPhase("INTRO");
  }, []);

  const onTimeUpdate = () => {
    const v = videoRef.current;
    if (!v) return;
    if (phaseRef.current === "INTRO" && v.currentTime >= PAUSE_AT) {
      v.pause();
      setPhase("WAITING_FOR_GUESS");
    } else if (
      phaseRef.current === "REVEALING" &&
      v.currentTime >= TTS_AT &&
      !ttsFiredRef.current
    ) {
      ttsFiredRef.current = true;
      if (pokemon) speakName(`${prettify(pokemon.name)}!`);
      setTimeout(() => {
        if (phaseRef.current === "REVEALING") pickRandom();
      }, 1800);
    }
  };

  const pickOption = useCallback(
    (i) => {
      if (phaseRef.current !== "WAITING_FOR_GUESS" || !pokemon) return;
      const o = options[i];
      if (!o || wrongPicks.includes(i)) return;
      if (o.id === pokemon.id) {
        setRight((n) => n + 1);
        setRevealed(true);
        setPhase("REVEALING");
        const v = videoRef.current;
        if (v) {
          v.currentTime = PAUSE_AT;
          v.play().catch(() => {});
        }
      } else {
        setWrong((n) => n + 1);
        setWrongPicks((p) => [...p, i]);
        playBuzz();
      }
    },
    [pokemon, options, wrongPicks],
  );

  const stop = useCallback(() => {
    videoRef.current?.pause();
    setSaved(false);
    setName("");
    setPhase("STOPPED");
  }, []);

  const saveScore = useCallback(() => {
    if (!name.trim()) return;
    const entry = {
      name: name.trim(),
      right,
      wrong,
      date: new Date().toISOString(),
    };
    const next = [...board, entry].sort((a, b) => b.right - a.right);
    setBoard(next);
    saveBoard(next);
    setSaved(true);
  }, [name, right, wrong, board]);

  const restart = useCallback(() => {
    setRight(0);
    setWrong(0);
    pickRandom();
  }, [pickRandom]);

  // Esc closes the game.
  useEffect(() => {
    const onKey = (e) => {
      if (e.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  const spriteUrl = pokemon ? `${SPRITE_BASE}/${pokemon.id}.png` : "";

  return (
    <div className="wtp-overlay">
      <div className="wtp-video-wrap">
        <video
          ref={videoRef}
          className="wtp-video"
          src="/wtp/wtp.mp4"
          playsInline
          onTimeUpdate={onTimeUpdate}
        />

        {phase !== "STOPPED" && pokemon && (
          <>
            {!revealed && (
              <img
                className="wtp-pokemon wtp-silhouette"
                src={spriteUrl}
                alt=""
                style={REVEAL_REGION}
              />
            )}
            {/* The color sprite only exists after the reveal, so an unrevealed
                Pokémon can never flash in full color between rounds. */}
            {revealed && (
              <img
                className="wtp-pokemon wtp-color"
                src={spriteUrl}
                alt=""
                style={REVEAL_REGION}
              />
            )}
          </>
        )}

        {revealed && phase !== "STOPPED" && pokemon && (
          <div className="wtp-answer-bubble">
            <span className="wtp-answer-name">{prettify(pokemon.name)}!</span>
          </div>
        )}

        {phase === "WAITING_FOR_GUESS" && (
          <div className="wtp-options">
            {options.map((o, i) => (
              <button
                key={o.id}
                className={"wtp-option" + (wrongPicks.includes(i) ? " wrong" : "")}
                onClick={() => pickOption(i)}
              >
                {prettify(o.name)}
              </button>
            ))}
          </div>
        )}

        {phase !== "STOPPED" && (
          <div className="wtp-score">
            RIGHT {right} · WRONG {wrong}
          </div>
        )}

        {phase === "STOPPED" ? (
          <div className="wtp-stopped">
            <div className="wtp-stopped-title">SCOREBOARD</div>
            <div className="wtp-stopped-stats">
              RIGHT {right} · WRONG {wrong}
            </div>

            {!saved && (
              <div className="wtp-save">
                <input
                  className="wtp-save-input"
                  type="text"
                  placeholder="Your name"
                  value={name}
                  onChange={(e) => setName(e.target.value)}
                />
                <button className="wtp-save-btn" onClick={saveScore}>
                  SAVE SCORE
                </button>
              </div>
            )}

            {board.length > 0 && (
              <div className="wtp-board">
                {board.map((e, i) => (
                  <div key={i} className="wtp-board-row">
                    <span>{e.name}</span>
                    <span>
                      {e.right} right · {e.wrong} wrong
                    </span>
                  </div>
                ))}
              </div>
            )}

            <div className="wtp-stopped-actions">
              <button className="wtp-option" onClick={restart}>
                PLAY AGAIN
              </button>
              <button className="wtp-option" onClick={onClose}>
                CLOSE
              </button>
            </div>
          </div>
        ) : (
          <button className="wtp-stop" onClick={stop}>
            STOP
          </button>
        )}
      </div>
    </div>
  );
}
