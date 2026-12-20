# Changelog

## 1.0.0
- Initial release of **Construction QoL**:
  - **Universal Snap Points** (`1_UniversalSnap`): adds cached local-bounds snap points to chests (bottom & top corners + center for neat flush rows and stacking) and any other build piece with fewer than 4 snap points (furniture, beds, workbenches, smelters, kilns, beehives, barrels, etc.). Skips plants/saplings by default.
  - **Blueprints** (`2_Blueprints`, toggle menu with **`F8`**): capture nearby player-built structures into saved local blueprints, preview them with a live translucent cyan ghost, rotate (`Q`/`E`/buttons), place them down as **individual buildable ghosts**, and **left-click each ghost to build/"repair" it in** (green highlight on hover, `Shift+Right-Click` to delete a ghost, `Clear Ghosts`, and `Undo`). Optional `InstantPlaceAll` setting (default `false`).
