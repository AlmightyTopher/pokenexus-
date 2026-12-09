import { useEffect, useState } from "react";

// Feature toggles plus a factory reset. The reset is PokeNexus-only: it restores
// app defaults and clears app caches/flags, never ROMs, emulators, keys or saves.
const TOGGLES = [
  { key: "music", label: "Background music" },
  { key: "wtp", label: "Who's That Pokémon?" },
  { key: "intro", label: "Intro cinematic" },
  { key: "notices", label: "Notices and toasts" },
  { key: "updateNotices", label: "Emulator update notices" },
  { key: "controllerPrompt", label: "Controller setup prompt" },
  { key: "restoreLastGame", label: "Restore last game on start" },
];

export default function Settings({ settings, onSet, onReset, onClose }) {
  const [confirmReset, setConfirmReset] = useState(false);
  const s = settings ?? {};

  useEffect(() => {
    const onKey = (e) => {
      if (e.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [onClose]);

  return (
    <div className="settings-overlay">
      <div className="settings-panel">
        <div className="settings-title">SETTINGS</div>

        <div className="settings-list">
          {TOGGLES.map((t) => (
            <label key={t.key} className="settings-row">
              <span>{t.label}</span>
              <input
                type="checkbox"
                checked={s[t.key] !== false}
                onChange={(e) => onSet(t.key, e.target.checked)}
              />
            </label>
          ))}
        </div>

        <div className="settings-danger">
          <div className="settings-danger-text">
            Factory reset restores PokeNexus defaults and clears its caches. Your
            ROMs, emulators, keys, firmware and save files are never touched.
          </div>
          {confirmReset ? (
            <div className="settings-danger-actions">
              <button
                className="settings-btn danger"
                onClick={() => {
                  onReset();
                  setConfirmReset(false);
                }}
              >
                Yes, reset PokeNexus
              </button>
              <button className="settings-btn" onClick={() => setConfirmReset(false)}>
                Cancel
              </button>
            </div>
          ) : (
            <button className="settings-btn" onClick={() => setConfirmReset(true)}>
              Reset to factory defaults…
            </button>
          )}
        </div>

        <button className="settings-close" onClick={onClose}>
          CLOSE
        </button>
      </div>
    </div>
  );
}
