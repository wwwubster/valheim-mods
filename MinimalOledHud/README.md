# Minimal OLED HUD

A clean, ultra-minimal, **OLED-safe** HUD redesign for Valheim. Keeps your screen completely unobstructed while exploring, smoothly fades elements in only when you need them, strips bright static borders and clutter, and gently shifts HUD pixels over time to protect OLED panels from burn-in.

> **Disabled by default** when installed via `wwwubsters_Client_Side_QoL_Pack`. Open **ConfigurationManager (`F1`)** → **Minimal OLED HUD** → toggle **Enabled = true** to activate live with zero restart (toggling it off cleanly restores vanilla HUD).

## Features

- **Ultra-Minimal Context-Aware Auto-Fade** — Health, stamina, eitr, adrenaline, food, hotbar, minimap, passive buffs, Forsaken Power, and the idle crosshair smoothly fade to `0%` (true OLED off) when full/idle, and reappear immediately when relevant:
  - **Health** appears on damage, healing, low HP, or when hostiles are alerted nearby.
  - **Stamina / Eitr / Adrenaline** appear when sprinting, dodging, swimming, blocking, attacking, casting, or recharging.
  - **Food** appears when eating, when a food timer is expiring, or when peeking.
  - **Hotbar** appears when switching/equipping items (`1–8`), building, in combat, or opening inventory.
  - **Minimap** fades when idle and appears when sailing, zooming (`+/-`), during events, opening inventory, or peeking (optional `MinimapWakeOnMove` if you want it while running).
  - **Status Effects** keep hazards/debuffs (Cold, Wet, Freezing, Poison, Burning, Smoked, Encumbered) and expiring timers visible while fading steady passive buffs (like Rested) when idle.
  - **Quick Peek (`LeftAlt`, configurable)** or opening Inventory (`Tab`) reveals the full HUD at any time.
- **Pure-Black Minimalist Styling & Slim Redesign** — Strips ornate wooden/gold frames, bright borders, and heavy shadows in favor of true opaque `#000000` (0-nit OLED) tile backings, softly dimmed OLED-friendly colors (`ColorDimMultiplier = 0.74`), sleek slim numberless stat bars (`HideBarNumbers = true`), and a compact deeply dimmed borderless minimap.
- **Hide Static Clutter** — Removes vanilla bottom-right `KeyHints`, empty hotbar slots, empty food slots, static `1–8` hotkey numbers, and the Forsaken Power icon while ready/unused.
- **Subtle OLED Pixel-Shift** — Slowly orbits HUD elements (`±5 px` over 3 minutes, configurable) along a smooth Lissajous curve so static edges never sit on the same OLED subpixels.
- **VR Safe** — Automatically leaves the HUD untouched when playing in VR (`VHVR_Fork`).

## Preview

![Minimal OLED HUD](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/oled_minimal_hud.gif)

## Configuration (`com.wwwubster.minimaloledhud.cfg` / `F1`)

Every option updates live in-game:
- `1_General`: `Enabled` (`false`), `PeekKey` (`LeftAlt`), `GlobalHudOpacity` (`1.0`), `ColorDimMultiplier` (`0.74`), `SkipInVR` (`true`)
- `2_AutoFade`: `AutoFadeEnabled`, `FadeSpeed`, `IdleHideDelay` (`3.5s`), `IdleOpacity` (`0.0`), per-widget toggles, `MinimapIdleOpacity` (`0.0`), `MinimapWakeOnMove` (`false`)
- `3_MinimalVisuals`: `MinimalistStyleEnabled`, `SlimBarsEnabled`, `HideBarNumbers` (`true`), `BarThicknessScale` (`0.58`), `CompactMinimapEnabled`, `MinimapScale` (`0.78`), `CompactFoodEnabled`
- `4_HideClutter`: `HideKeyHints`, `HideEmptyHotbarSlots`, `HideHotbarNumbers`, `HideEmptyFoodSlots`, `HideForsakenPowerWhenIdle`
- `5_OledPixelShift`: `PixelShiftEnabled`, `PixelShiftRadius` (`5.0`), `PixelShiftPeriodSeconds` (`180.0`)
