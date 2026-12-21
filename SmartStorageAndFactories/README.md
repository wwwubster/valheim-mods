# Smart Storage And Factories

**Smart Storage And Factories** lets you craft, build, and automate your Valheim base directly from your storage chests — with **full VR support**, **all classic flatscreen shortcuts**, and **visual Input/Output chest linking** for every factory in the game.

## What It Does

- **Craft & Build From Chests**: Stand near your storage and craft gear, cook food, or build/repair structures without hauling materials into your backpack first.
- **One-Click Inventory Management**:
  - **Quick Stack (`Stock` / `Shift+E`)**: Automatically sorts matching items from your backpack into nearby chests.
  - **Restock (`Restock` / `Ctrl+E`)**: Tops up your marked essentials (food, arrows, wood, potions) from nearby chests.
  - **Item Locking (`Lock` / `Target` / `Alt+Click` / `Ctrl+Alt+Click`)**: One unified **`Lock`** button cycles each item through **Lock** (keep on Quick Stack) → **Restock-Lock** (keep & top up on Restock) → **Unlocked**. Click the **VR-friendly `Target` slider button** (no modifiers or right-click needed!) and click any stackable item to open Valheim's native **`SET TARGET COUNT`** slider — or use `Alt+Right-Click` / `Ctrl+Alt+Right-Click` on flatscreen.
- **Automated Factories with Explicit Chest Links**:
  - Link any Smelter, Blast Furnace, Charcoal Kiln, Windmill, Spinning Wheel, Eitr Refinery, Cooking Station, Oven, Fermenter, Beehive, Sap Extractor, or Hearth/Campfire directly to **Input** and **Output** chests.
  - Factories automatically pull raw materials from their linked Input chests and push finished goods into their linked Output chests (with an **Auto-Output ON/OFF** toggle per factory).
  - **No unlinked automation by default**: Factories and animals **never** automatically pull or push items from nearby chests unless you explicitly link them (`AllowUnlinkedAutoFallback = false`).

---

Inspired by **Zellds' SmartCraft-Storage**, **Smart Storage And Factories** is a ground-up rebuild adding **full VR compatibility** (in-inventory buttons + interact-based factory linking alongside all original flatscreen hotkeys), **explicit Input/Output chest linking** with Valheim's native crafting-upgrade-style particle trails, a per-factory **Auto-Output toggle**, and major **reliability & multiplayer fixes**.

## What's New & Fixed vs. SmartCraft-Storage

- **Full VR + Flatscreen Support**:
  - **VR / Pointer Buttons** right on your inventory toolbar: `Stock`, `Restock`, `Lock` (cycles Lock → Restock-Lock → Unlock), `Target` (opens the native target-count slider), and `Link` (click Input chest → click Output chest → done!). Optional short button labels via `ShowToolbarButtonLabels` (default `true`). Multiple factories can share the same chest as Input and/or Output.
  - **All Original Flatscreen Shortcuts Preserved**: `Shift+E` (Quick Stack), `Ctrl+E` (Restock), `LeftAlt+Click` (Lock), and `LeftCtrl+LeftAlt+Click` (Restock-Lock) on both player and chest inventories.
- **Explicit Factory Input & Output Chest Linking**:
  - Link specific chests as **Input** (`I` / `Link In`) or **Output** (`O` / `Link Out`) for **every factory type** (Smelters, Blast Furnaces, Charcoal Kilns, Windmills, Spinning Wheels, Eitr Refineries, Cooking Stations, Stone Ovens, Fermenters, Beehives, Mistlands Sap Extractors, and Campfires/Hearths/Torches).
  - **Native Upgrade-Style Visuals**: Hovering a factory or linking shows **Cyan** particle trails from Input chests and **Amber-Gold** particle trails to Output chests.
  - **Auto-Output Toggle (`U` / `Auto-Out` button)**: Enable or disable automatic output pushing per factory (persisted in ZDO) or globally.
- **Robustness & Multiplayer Fixes**:
  - **Fixes silent station & animal-feeder pull/push failures**: Always refreshes ZDO (`CheckForChanges` + `ClaimOwnership`) and re-looks up `ItemData` / `HasRoomFor` *after* claiming write access.
  - **Atomic multi-chest crafting/building consumption**: Pre-validates claimable chest totals before mutating any chest, and fixes `Inventory.RemoveItem` amount handling.
  - **Restock & Quick-Stack fixes**: Restock skips locked chest items and targets partial stacks with free space first instead of full stacks; Quick Stack tops up partial stacks across all matching chests before spilling into empty slots.
  - **Tamed Animal Feeder**: Respects locked items and refreshes ZDO before pulling food.
  - **32-slot container cache**: Prevents large bases (>8 stations) from thrashing `NearbyContainers` and invalidating crafting counts.

## Feature Demos

### Craft & Build From Nearby Chests
![Craft From Chests](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/ssf_craft_from_chests.gif)

### Quick Stack, Restock, Lock & Restock-Lock
![Quick Stack & Restock](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/ssf_quickstack_restock.gif)

### Custom Target Stack Count (`SET TARGET COUNT` Slider)
![Custom Target Stack Count](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/ssf_custom_lock_count.gif)

### Direct Factory Input & Output Linking
![Factory Linking](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/ssf_factory_linking.gif)

### Beehives, Sap Extractors & Tamed Animal Feeding
![Beehives & Animal Feeding](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/ssf_beehive_sap_animal.gif)

### Unlink Hotkey & Native Vanilla KeyHints
![Unlink & KeyHints](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/ssf_unlink_keyhints.gif)
