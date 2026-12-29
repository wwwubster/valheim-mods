# Changelog

## 1.0.0
- Initial release of **Minimal OLED HUD** (`Enabled = false` by default; toggle live anytime in ConfigurationManager `F1` with full vanilla HUD restore):
  - **Context-Aware Ultra-Minimal Auto-Fade**: Fades health, stamina, eitr, adrenaline, food, hotbar, minimap, passive status effects, Forsaken Power, and idle crosshair down to `0%` opacity when idle/full, smoothly revealing each element only when needed (combat, damage, sprinting, item switching, expiring food, debuffs, sailing, zooming, inventory, or holding `LeftAlt` Peek).
  - **Pure-Black Translucent Visuals & Slim Redesign**: Strips ornate wooden/gold frames and drop shadows, replaces backgrounds with flat pure-black translucent fills, dims saturated colors (`ColorDimMultiplier`) and global HUD opacity (`GlobalHudOpacity`) for OLED panels, slims all stat bars, and compacts the small minimap without its bright border ring.
  - **Hide Static Clutter**: Hides vanilla bottom-right `KeyHints`, empty hotbar slots, empty food slots, static `1–8` hotkey numbers, and unused Forsaken Power icon.
  - **OLED Pixel-Shift Protection**: Continuously orbits HUD containers along a gentle `±5 px` Lissajous path (`180s` cycle) with zero anchor drift.
  - **VR Safe**: Automatically skips HUD layout changes when playing in VR (`VHVR`).
