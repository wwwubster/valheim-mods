# Smart Storage And Factories

> *Part of **[wwwubster's Client-Side QoL Pack](https://thunderstore.io/c/valheim/p/wwwubster/wwwubsters_Client_Side_QoL_Pack/)**.*

**Smart Storage And Factories** lets you craft, build, and automate your Valheim base directly from your storage chests — with **full VR support**, **all classic flatscreen shortcuts**, and **ZDO-synced Input/Output chest linking** for every factory and tamed animal in the game.

## What It Does

- **Craft & Build From Chests (`40m` default radius)**: Stand near your storage and craft gear, cook food, or build/repair structures without hauling materials into your backpack first.
- **Fast Inventory Management (6-Button VR/Flatscreen Toolbar + Hotkeys)**:
  - **Quick Stack (`Stock` / `Shift+E`, `40m` radius)**: Fast batched stacking sorts matching items from your backpack into nearby chests (works even while sprinting).
  - **Restock (`Restock` / `Ctrl+E`, `40m` radius)**: Tops up your locked items (food, arrows, wood, potions) from nearby chests.
  - **Unified Item Lock & Target Count (`Lock` / `Target` / `Alt+Click`)**: One single **Lock** dot protects items on Quick Stack and tops them up on Restock (no confusing split between lock vs. restock-lock). Click the **VR-friendly `Target` button** (or `Alt+Right-Click`) on any stackable item to open Valheim's native **`SET TARGET COUNT`** slider starting at your current stack count.
  - **Link (`Link`) & Unlink (`Unlink` / `K`)**: Directional **`Input -> Output`** linking (select Input chest/factory, then Output factory/chest; `RMB` cancels; re-linking or `Unlink` clears links).
- **Automated Factories & Tamed Animal Chest Linking**:
  - Link specific **Input** (`I`) and **Output** (`O`) chests for every factory type: Smelters, Blast Furnaces, Charcoal Kilns, Windmills, Spinning Wheels, Eitr Refineries, Cooking Stations, Stone Ovens (with away-harvest before burning!), Fermenters, Beehives, Birds' Nests, Sap Extractors, Wisp Fountains, and Fireplaces/Hearths/Torches.
  - **Smart Input/Output Filtering**: Output-only producers (Beehives, Birds' Nests, Sap Extractors, Wisp Fountains) hide `Link In`, and input-only Fireplaces hide `Link Out` / `Auto-Out`. Each factory output links to one Output chest (linking a new one cleanly replaces the old one).
  - **Animal-Type Chest Linking**: Link a chest to any tamed animal and all tamed animals of that species can eat from it (ZDO-synced for multiplayer).
  - **Native Vanilla KeyHints & Hover Trails**: Bottom-right tooltips clone Valheim's built-in `KeyHints` bar (`Link In [I]`, `Link Out [O]`, `Auto-Out [U]`, `Unlink [K]`, `Cancel [RMB]`). Hovering a factory shows **Cyan** trails from Input chests and **Amber-Gold** trails to Output chests.
  - **No unlinked automation by default**: Factories and animals **never** automatically pull or push items unless explicitly linked (`AllowUnlinkedAutoFallback = false`).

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
