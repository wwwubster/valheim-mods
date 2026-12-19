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

2. **Test Safety**
   - **Never** run automated tests on a real character (never touch `eric the sheep`). Only `TestViking` on `TestWorld` under `-savedir C:\Users\Eric\ValheimMods\test_save`.
   - Mute audio, back up/restore `HKCU:\Software\IronGate\Valheim` prefs & `GuiScale`, and remove temporary test plugins in `finally`.

3. **In-Game Testing Required**
   - Every new feature or behavior fix must be verified inside real Valheim with explicit pass/fail checks before shipping.

4. **GIFs & Visual Verification**
   - Every new QoL feature — and every significant visual/UX change — gets a fresh in-game GIF in `docs/screenshots/`.
   - Clear Valheim's `New item / New material / New recipe` unlock banners so UI/actions are unobstructed.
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

8. **`vhvr-mod` Explicit Approval Gate**
   - Per the `VHVR_FORK` handoff, do **not** push to `vhvr-mod` `master`, modify GitHub secrets, or upload `VHVR_Fork` to Thunderstore without explicit approval from `wwwubster`.
