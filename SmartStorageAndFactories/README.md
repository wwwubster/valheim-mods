# Smart Storage And Factories

Inspired by **Zellds' SmartCraft-Storage**, **Smart Storage And Factories** is a ground-up rebuild that adds **full VR compatibility** (in-inventory buttons + interact-based factory linking alongside all original flatscreen hotkeys), **explicit Input/Output chest linking** with crafting-upgrade-style dot & arc visuals, a per-factory **Auto-Output toggle**, and major **reliability & multiplayer fixes**.

![Smart Storage And Factories](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/smart_storage_factories.gif)

## What's New & Fixed vs. SmartCraft-Storage

- **Full VR + Flatscreen Support**:
  - **VR / Pointer Buttons** right on your inventory toolbar: `Stock`, `Restock`, `Lock`, `R-Lock`, and `Link` (`Link In`, `Link Out`, `Auto-Out`), plus interacting with the factory itself exits Link Mode (zero keyboard-only requirements).
  - **All Original Flatscreen Shortcuts Preserved**: `Shift+E` (Quick Stack), `Ctrl+E` (Restock), `LeftAlt+Click` (Lock), and `LeftCtrl+LeftAlt+Click` (Restock-Lock) on both player and chest inventories.
- **Explicit Factory Input & Output Chest Linking**:
  - Link specific chests as **Input** (`L` / `Link In`) or **Output** (`O` / `Link Out`) for **every factory type** (Smelters, Blast Furnaces, Charcoal Kilns, Windmills, Spinning Wheels, Eitr Refineries, Cooking Stations, Stone Ovens, Fermenters, Beehives, Mistlands Sap Extractors, and Campfires/Hearths/Torches).
  - **Crafting-Upgrade-Style Visuals**: Hovering a factory or linking shows glowing **Cyan** dots & arcs to Input chests and **Amber-Gold** dots & arcs to Output chests.
  - **Auto-Output Toggle (`U` / `Auto-Out` button)**: Enable or disable automatic output pushing per factory (persisted in ZDO) or globally.
- **Robustness & Multiplayer Fixes**:
  - **Fixes silent station & animal-feeder pull/push failures**: Always refreshes ZDO (`CheckForChanges` + `ClaimOwnership`) and re-looks up `ItemData` / `HasRoomFor` *after* claiming write access.
  - **Atomic multi-chest crafting/building consumption**: Pre-validates claimable chest totals before mutating any chest, and fixes `Inventory.RemoveItem` amount handling.
  - **Restock & Quick-Stack fixes**: Restock skips locked chest items and targets partial stacks with free space first instead of full stacks; Quick Stack tops up partial stacks across all matching chests before spilling into empty slots.
  - **Tamed Animal Feeder**: Respects locked items and refreshes ZDO before pulling food.
  - **32-slot container cache**: Prevents large bases (>8 stations) from thrashing `NearbyContainers` and invalidating crafting counts.
