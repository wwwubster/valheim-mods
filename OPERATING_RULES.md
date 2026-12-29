# Operating Rules — `wwwubster` Valheim Mods

Derived from project history so every feature ships cleanly end-to-end without stopping short.

1. **Ship End-to-End (Build → Test → GIF → Bump → Push → Publish)**
   - Do not stop after compiling or local testing unless explicitly told "don't upload yet."
   - For every finished mod/feature change in `ValheimMods`:
     1. Build Release (`0` errors, `0` warnings).
     2. Test in real Valheim with explicit pass/fail assertions.
     3. Capture and visually verify a GIF showing the feature working.
     4. Bump version consistently across `[BepInPlugin]`, `manifest.json`, `thunderstore.toml`, `CHANGELOG.md`, and `README.md`.
     5. Commit and push to `wwwubster/valheim-mods` (`origin/main`).
     6. Publish to Thunderstore (and bump/publish `wwwubsters_Client_Side_QoL_Pack` whenever a bundled mod bumps or its dependencies change).
     7. **Force-update the local r2modman profile** (`%AppData%\r2modmanPlus-local\Valheim\profiles\Default\BepInEx\plugins\wwwubster-<Mod>\`) with the exact published build (`DLL`, `manifest.json`, `README.md`, `CHANGELOG.md`, `icon.png`) and clear stale cache. **Only bump `profiles\Default\mods.yml` if the `.dll` on disk was actually replaced** — if Valheim is open and the `.dll` is locked, leave `mods.yml` at the old disk version so r2modman still shows the Update button.

2. **Test Safety & Mandatory Settings Restore**
   - **Never** run automated tests on a real character (never touch `eric the sheep`). Only `TestViking` on `TestWorld` under `-savedir C:\Users\Eric\ValheimMods\test_save`.
   - **Every single test run (even quick checks) MUST back up and restore all user settings**:
     - Export `HKCU:\Software\IronGate\Valheim` before launch and re-import it in PowerShell `finally`.
     - Save and restore `GuiScale`, resolution (`Screen.width`/`height`), fullscreen mode, and audio volume/mute in `OnApplicationQuit()` and `OnDestroy()`.
     - Never leave the active player, world, resolution, UI scale, or game settings changed after testing.
   - Always remove temporary test plugins in `finally`.

3. **In-Game Testing Required (Use `LiveModReloader` — Don't Relaunch Between Iterations!)**
   - Every new feature or behavior fix must be verified inside real Valheim with explicit pass/fail checks before shipping.
   - **Use `LiveModReloader` (`BepInEx/plugins/wwwubster-LiveModReloader/LiveModReloader.dll`) + `BepInEx/scripts/`** when iterating on mods, testing fixes, and shooting/re-shooting/improving GIFs:
     - Launch `TestViking` on `TestWorld` (`-savedir C:\Users\Eric\ValheimMods\test_save`) **once** with the mod(s) under test and `ModTestRunner.dll` staged in `BepInEx/scripts/` (temporarily disabling any duplicate `BepInEx/plugins/` copy of the mod under test for that session, and restoring it in `finally`).
     - After each code or GIF-framing tweak, run `.\hotreload.ps1 -Mod <ModName>[,ModTestRunner]` to rebuild, copy to `BepInEx/scripts/` (never locked on disk), trigger `.reload`, and re-run tests/GIF capture in ~2–3 seconds **without closing or relaunching Valheim**.
     - Always remove temporary `BepInEx/scripts/*.dll` test files and restore any parked `plugins/` copy in `finally` when the test session ends.

4. **GIFs & Visual Verification**
   - **Mandatory GIF coverage for every possible mod & feature**: Every mod and every visually demonstrable feature (where a GIF is feasible) MUST have a relevant in-game GIF in `docs/screenshots/` linked from that mod's `README.md` (and Thunderstore page). Whenever auditing or releasing, check every mod README for missing feature GIFs and close the gaps.
   - **Open sunny setting by default**: Record GIFs in a clean, open, sunny midday area (clear weather, unobstructed ground/horizon) unless the feature strictly requires otherwise (e.g., nighttime/indoor/fire lighting).
   - **Consistent size on page**: All output GIFs must share consistent dimensions (same aspect ratio and display width, e.g., `640x360` or `800x450` / consistent HTML/Markdown sizing) so Thunderstore/README pages look uniform.
   - **Relevant only & spoiler-free**: Move to a clean empty spot away from other stations/builds/chests, clear chat and Valheim's `New item / New material / New recipe` unlock banners, keep unrelated mod overlays/hover texts out of frame, and **avoid spoilers as much as possible** (use early-game Meadows gear/props unless the feature itself is biome- or item-specific).
   - **Mandatory judge evaluation for UI/visual changes**: Take real in-game screenshots covering **every relevant UI state** (e.g., inventory-only AND chest-open, checking adjacent mod UI like Forsaken Power selector) and evaluate them with `blind-judge` before publishing. Never ship a UI layout change blindly without a judged screenshot.
   - Show the real interaction (no misleading shortcuts or teleports).
   - Inspect frames visually (and run `blind-judge` when framing/clarity is subtle): subject, UI numbers, and buttons must be uncropped and legible.

5. **Thunderstore Page Standards**
   - Zero-context plain description at the **top**; GIFs/screenshots **below**.
   - Keep `CHANGELOG.md` updated for every release.
   - Icons must be smooth, anti-aliased, and consistent with the existing mod pack theme.
   - Never reveal undiscovered game content/spoilers in mods or screenshots.

6. **VR Compatibility**
   - Client-side mods must work in VR (existing bindings, automatic behavior, or clickable UI buttons) — never depend solely on flatscreen-only inputs like middle-click.

7. **Git Accounts & Privacy**
   - Keep `wwwubster` separate from `eric-buckland`.
   - Never commit or package personal identifiers, local usernames, emails, or absolute home paths.

8. **`vhvr-mod` Branch & Release Rules**
   - Always work off **`dev`** in `wwwubster/vhvr-mod`. **Never** work on or push to `master` (it only mirrors upstream).
   - For `VHVR_Fork` Thunderstore updates, take the already-published GitHub release asset zip (`vX.Y.Z`), inject `packaging/README.md` from `dev` and the generated `CHANGELOG.md` via `scripts/prepare_thunderstore_upload.py`, and publish with `tcli publish --config-path packaging/thunderstore.toml --file <upload.zip>` (using `publish_all_7.find_token()`). Do not rebuild from source when the GitHub release zip already exists.

9. **No Cheesy Things (Especially Text)**
   - Keep UI, feedback, and messages grounded, minimal, and faithful to vanilla Valheim. Never add cheesy pop-up notifications, RPG flavor callouts, or exclamation-mark status lines (e.g. `"Grapple line went slack!"`). Let the physics, animation, sound, or native icon speak for itself unless a clear, concise functional readout is genuinely needed.

## Known Publish & Helper Scripts

- **Scratch publish scripts** (never print or commit any token; all redact `tstore_*`):
  - `C:\Users\Eric\.gemini\antigravity-cli\brain\e8c66b2d-fa0d-4d9e-a3c8-34324d685411\scratch\publish_all_7.py` — locates `TCLI_AUTH_TOKEN` (env or session transcript), runs `tcli publish --config-path <pkg>/thunderstore.toml --token <token>` with redaction (`--only-gac`, `--only-4`, `--only-6`, or all).
  - `C:\Users\Eric\.gemini\antigravity-cli\brain\e8c66b2d-fa0d-4d9e-a3c8-34324d685411\scratch\publish_ssf_gcq_pack.py` — publishes `SmartStorageAndFactories`, `GameplayAndCombatQoL`, and `ClientSideQoLPack` in dependency order using `publish_all_7.find_token()`.
  - `C:\Users\Eric\.gemini\antigravity-cli\brain\e8c66b2d-fa0d-4d9e-a3c8-34324d685411\scratch\publish_vhvr_fork.py` — legacy `VHVR_Fork` uploader (superseded by `vhvr-mod` GitHub release workflow).
- **ValheimMods test & screenshot harness**:
  - `C:\Users\Eric\ValheimMods\update_screenshots.ps1` + `ModTestRunner\` — runs `TestViking` on `TestWorld` under `-savedir test_save` and builds cropped GIFs in `docs/screenshots/`.
- **Rule**: Never report "blocked: `TCLI_AUTH_TOKEN` not set" without first checking `publish_all_7.py`. Always push to `origin/main` before publishing so raw GitHub GIF URLs are live on Thunderstore.
