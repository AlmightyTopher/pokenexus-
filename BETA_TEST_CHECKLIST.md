# PokeNexus Beta 2 — Clean-Machine Acceptance Checklist

Version: 0.4.0-beta2
Purpose: interactive onboarding/clean-machine validation that cannot be automated.
Every item must be performed on a **clean Windows user/machine** (no prior PokeNexus).
Mark each item: **PASS** / **FAIL** / **UNVERIFIED**. Do not write "looks good."

---

## 1. INSTALL TEST
- [ ] **PASS / FAIL / UNVERIFIED** — Install from the PokeNexus USB root (`PokeNexus-Setup.exe`).
- [ ] Choose a safe non-OneDrive destination (default `%USERPROFILE%\Games\PokeNexus`).
- [ ] Verify UAC elevation prompt appears.
- [ ] Verify prerequisites install (WebView2 + VC++ if missing; skipped if present).
- [ ] Verify desktop shortcut `PokeNexus` is created and launches the app.
- [ ] Verify PokeNexus launches to the carousel and shows games.
- [ ] **FAIL if** the installer accepts a OneDrive/Windows/Program-Files path (it must reject).

## 2. CONTROLLER TEST (do per emulator: mGBA, melonDS, Azahar, Ryujinx)
- [ ] First launch of that emulator triggers the Controller Setup prompt.
- [ ] "Test / Calibrate Controller in Windows" opens joy.cpl correctly.
- [ ] "Open {emulator} Setup" opens the emulator **windowed, with no game**.
- [ ] Controller is successfully mapped in the emulator.
- [ ] After the emulator closes, "Cancel" / "Not Finished" does **not** mark setup Complete.
- [ ] "Controller Works" marks that emulator Complete.
- [ ] The originally requested game then launches (full screen).
- [ ] A subsequent launch of that emulator does **not** nag again.
- [ ] Reconfigure Controller (Ctrl+K or in-app action) works and keeps Complete after a successful retry.

## 3. EMULATOR TEST
Launch at least one representative title and confirm **actual usable gameplay/input** (not just "a process opened"):
- [ ] **mGBA** — a GB/GBC/GBA title plays with working input.
- [ ] **melonDS** — an NDS title plays with working input.
- [ ] **Azahar** — a 3DS title plays with working input (keys/firmware present).
- [ ] **Ryujinx** — a Switch title plays with working input (prod.keys/title.keys present).

## 4. PERSISTENCE TEST
- [ ] Configure controllers.
- [ ] Create/modify a legitimate emulator setting.
- [ ] Create a normal game save where practical.
- [ ] Close everything; **reboot Windows**.
- [ ] Reopen PokeNexus; verify configuration and saves remain.
- [ ] Run the installer **again** over the same destination; verify configuration and saves **still** remain.

## 5. ONEDRIVE TEST
- [ ] Confirm installer rejects a OneDrive-backed destination (clear error, picker reopens).
- [ ] Confirm installer accepts a safe local destination and installs.

## 6. OFFLINE TEST
Where possible (a machine that needs prerequisites + no internet):
- [ ] Disconnect/block internet.
- [ ] Install; verify bundled WebView2 standalone + VC++ install from the USB without downloads.
- [ ] If no offline-prereq machine is available, mark this whole section **UNVERIFIED**.

---
Final verdict: **PASS** / **FAIL** / **UNVERIFIED** (must be one of these; list the specific failing/untested item).
