# Changelog

## 1.0.28
- **VR Inventory Interaction Fix (`VHVR_Fork`):**
  - Stripped cloned `UIGamePad`, `UIInputHandler`, `Canvas`, `GraphicRaycaster`, `LayoutElement`, and child raycast elements from toolbar buttons cloned off `m_tabCraft` and disabled button navigation (`Navigation.Mode.None`) so VR controller inputs can never accidentally trigger `Lock`/`Target` brush modes or steal inventory focus.
  - Set `UI` layer recursively on `SSF_Toolbar`, button icons, labels, `SSF_LockDot`, `SSF_TargetText`, and `SSF_FactoryPopup` so VHVR's `_guiCamera` renders all Smart Storage UI cleanly in VR instead of blank invisible buttons.
  - Fixed duplicate `SSF_Toolbar` spawning when reopening a container, fixed `RefreshToolbarLabels()` clipping the 6th `Unlink` button width (`276 -> 328`), stopped `UpdateTargetText` from dirtying Canvas hierarchy every frame, and wrapped `OnLeftDown`/`OnRightDown` prefixes defensively so normal item clicks/drags can never be blocked.

## 1.0.27
- Updated Thunderstore package description and README to reflect current features (unified single-dot Lock + Target slider, 6-button toolbar with Unlink `K`, 40m radius, Wisp Fountain/Birds' Nest/animal-type linking, native vanilla KeyHints, and updated demo GIFs).

## 1.0.26
- Fixed bottom-right factory `KeyHints` to clone Valheim's real **`CombatHints/Keyboard/PrimaryAttack`** row (`key_base` 9-slice sprite, native font/shadow, horizontal bar) anchored cleanly in the **bottom-right corner** clear of the HP/food HUD.

## 1.0.25
- Added **`UnlinkKey`** (`2_Hotkeys.UnlinkKey`, default **`K`**) — press while looking at a factory or chest to unlink it, or anywhere else to toggle Unlink mode.
- **Cloned Valheim's real built-in `KeyHints` row GameObject** (instead of recreating keycaps manually) so bottom-right factory hotkeys (`Link In`, `Link Out`, `Auto-Out`, `Unlink`, `Cancel`) use Valheim's exact native visual interface.

## 1.0.24
- **Hide `Link In` on output-only generators** (Beehive/Honey, Sap Collector, Wisp Fountain) and **hide `Link Out` / `Auto-Out` on input-only Fireplaces**:
  - Updated hover text (`BuildHoverSuffix`), bottom-right `KeyHints` panel, and hotkeys/link-mode guards (`FactorySupportsInput` / `FactorySupportsOutput`) so stations only show and allow valid link directions.

## 1.0.23
- **Added Wisp Fountain (`WispSpawner`) linking & auto-collection** (`3_Factories.WispSpawnerAutoEnabled = true`): hover a Wisp Fountain to see the same unified link hover & bottom-right `KeyHints`, press `O` / `Link` to link an Output chest, and spawned `Wisp`s around the fountain are automatically collected into the linked chest (never runs unlinked unless `AllowUnlinkedAutoFallback = true`).

## 1.0.22
- **Native default Valheim `KeyHints` visual style**: bottom-right factory tooltips now use Valheim's exact built-in keycap sprite, colors, font, and material (no custom rectangle borders or scrims).
- **Changed Link cancel key from `ESC` to `RMB` (Right-Click)** so `ESC` opens the pause menu cleanly; clicking `Link` / `Unlink` again also cancels.
- **Added dedicated `Unlink` button** on the inventory toolbar (6th button with broken-chain icon): click `Unlink` → press `E` on a chest or factory to clear its links.
- **Batched Quick Stack `Inventory.Changed()` + owned-chest fast path**: defers chest `Save()` and UI grid rebuilds until the end of Quick Stack (1 save/redraw per chest instead of N per stack) and skips redundant reflection `CheckForChanges()` on already-owned chests for instant response.
- **Upgraded `RestockService` to match**: single-pass player + chest indexing, zero `FindAll` allocations, and batched `Inventory.Changed()` flushes (faster than `SmartCraft-Storage` on both Quick Stack and Restock).
- **Increased default `CraftingChestRadius`** from `15m` → **`40m`** (matches `QuickStackRadius`; existing `.cfg` files keep their saved value unless updated).
- **Fixed Quick Stack (`Shift+E`) & Restock (`Ctrl+E`) not firing while sprinting/moving**: replaced BepInEx's strict `KeyboardShortcut.IsDown()` (which blocks when `WASD`/`Space` are held) with a modifier-exact check that allows movement keys.
- **Prevented burning food in Ovens/Cooking Stations when away**: added `CookingUpdatePatch.Prefix` to auto-harvest finished slots directly into the linked Output chest **before** Valheim's `UpdateCooking()` can advance them to Coal (including when returning after being out of range).

## 1.0.21
- Changed default `LinkInputKey` (`In` binding) from `L` to `I`.
- Moved factory key bindings (`I` Link In, `O` Link Out, `U` Auto-Out ON/OFF, and `E`/`ESC` during Link mode) to Valheim's native **bottom-right KeyHints panel** with big key-cap icons; kept the factory hover text clean (`In: X  Out: Y  Auto-Out: ON/OFF`).
- **Made Quick Stack dramatically faster**: indexes nearby chests in a single pass, calls `TryGetFreshWriteInventory` (`CheckForChanges` + ownership + ward checks) at most **once per matching chest** instead of twice per item per chest, removes per-item `FindAll` allocations, and invalidates `ChestCountCache` once at the end.
- **Increased default `QuickStackRadius`** from `15m` → **`40m`** (covers a full base for Quick Stack & Restock; existing `.cfg` files keep their saved value unless updated).
- **Single Output chest per factory**: linking a new Output chest now **replaces** the previous Output chest instead of allowing multiple outputs (clicking the same chest still unlinks it). Input chests remain multi-chest.
- **Animal-type chest linking**: click **`Link`** → click a **Chest** → press **`E`** on any animal (Boar, Wolf, Lox, Chicken/Hen, Asksvin, etc.) to link that chest to **all animals of that type** (stored on the chest's `ZDO` as `SSF_AnimalTypes`, synced across players and safe with vanilla clients). Linked chests show `Feed: <Animal>` on hover and feed automatically even when `AllowUnlinkedAutoFallback = false`.
- **Fixed linking chests to Stone Oven wood/fuel input**: added missing Harmony patch on `CookingStation.OnAddFuelSwitch` (previously only `OnAddFoodSwitch` was patched).
- **Hardened Oven/CookingStation auto-pull** (`FindCookable`): falls back to `conv.m_from.gameObject.name` when a chest item's `m_dropPrefab` is null, so `BreadDough` and other cookable items always pull when an Output chest is linked and has space.
- **Hardened all factory input lookups**: applied the same `conv.m_from.gameObject.name` fallback when `m_dropPrefab` is null in `SmelterUpdatePatch` (Smelter, Blast Furnace, Charcoal Kiln, Windmill, Spinning Wheel, Eitr Refinery) and `FermenterUpdatePatch` (all mead bases).
- **Clear chest unlink & Link-mode toggle**: hovering any linked chest shows its link count with `(re-link to unlink)` — redoing the original link cleanly unlinks it. Clicking the **`Link`** button again (or pressing **`ESC`**) cancels Link mode.
- Moved **storage hover contents preview** out to **`BaseAndCraftingQoL 1.0.26`** (with a toggleable hotkey & bottom-right `KeyHints` tooltip).
- Moved **Repair All** out of `SmartStorageAndFactories` into **`BaseAndCraftingQoL 1.0.26`** (with the new optional `AutoRepairOnStationOpen` setting).

## 1.0.20
- **Fixed Restock ignoring normally locked items**: `RestockService.Execute` now includes every locked stack (`ItemFlags.IsLocked`) in the player inventory alongside `RestockList` (and checks `ItemFlags.GetTargetCount` before falling back to `maxStack`), so items locked before `1.0.12` restock identically too.

## 1.0.19
- **Directional `Input → Output` Link flow** (no more "factory first" step!): Click **`Link`** → click **Input** (`Chest` or `Factory`) → click **Output** (`Factory` or `Chest`) → done!
  - `Chest → Factory` links that chest as the factory's **Input**.
  - `Factory → Chest` links that chest as the factory's **Output**.

## 1.0.18
- **Fixed target count not saving / not applying on Quick Stack & Restock**:
  - Patched `SplitDialog.SplitOk` directly (in addition to `InventoryGui.OnSplitOk`) and read `m_splitSlider.value` directly so clicking the OK button always saves the exact chosen target `N` to both `ItemFlags` and `RestockList`.
  - Updated `QuickStackService` to fall back to `RestockList.GetTargetCount(player, itemName)` when a stack doesn't carry `SSF_TargetCount` directly (e.g. after pickup/merge/split).

## 1.0.17
- Removed the outer box and bronze border around the 5-button toolbar so the Valheim-framed icon buttons sit cleanly without an extra border container.

## 1.0.16
- **Fixed missing target count number badge on targeted items**: `SSF_TargetText` now always resolves Valheim's real font directly from `InventoryGrid.ElementData.m_amount.font` (instead of risking a null `_cachedFont` before toolbar init), keeps the badge rendered on top (`SetAsLastSibling()`), and eliminates the `LiberationSans SDF Font Asset was not found` warnings on both `SSF_TargetText` and `SSF_BtnLabel`.

## 1.0.15
- **Fixed toolbar colliding with Forsaken Power selector & top screen edge**: Anchors `SSF_Toolbar` cleanly **below** `gui.m_player` when no chest is open, and automatically moves it cleanly **below** `gui.m_container` whenever a chest is open — zero overlap with the chest, the inventory, the Forsaken Power selector, or the screen edges.
- **Explicit user-selected `Link` flow**: Clicking **`Link`** no longer guesses/assumes the nearest factory. Instead it prompts **`Link: [E] Factory`**, then **`Link <Factory> Input: [E] Chest`**, then **`Link <Factory> Output: [E] Chest`**, then exits cleanly to normal mode.

## 1.0.14
- **Fixed chest overlay bug**: Moved `SSF_Toolbar` cleanly **above** the top-right edge of the player inventory grid so opening a chest below never overlaps the toolbar buttons.
- **Exact factory Input/Output anchor points**: Link sparkle trails now attach directly to each factory's real Input and Output transforms (`m_addOreSwitch` / `m_outputPoint` on Smelters/Kilns/Windmills/Spinning Wheels/Refineries, `m_addFoodSwitch` / `m_spawnPoint` on Cooking Stations/Ovens, `m_addSwitch` / `m_outputPoint` on Fermenters, and `m_spawnPoint` on Beehives/Sap Extractors).

## 1.0.13
- **Locking no longer sets a specific number by default**: Clicking `Lock` (or `Alt+Click` / `Ctrl+Alt+Click`) simply locks the item (keeps the whole stack on Quick Stack, tops up to full stack on Restock, single gold dot with no badge).
- A specific target count `N` is only set when you click the **`Target`** slider button (or `Alt+Right-Click`), and the slider always starts at the item's current stack size if no target is set yet.

## 1.0.12
- **Lock and Restock-Lock are now one single thing**: Locking an item (`Lock` button, `Alt+Click`, `Ctrl+Alt+Click`, or setting a `Target` count) both protects it from Quick Stack (keeps `N`) **and** marks it for Restock (tops back up to `N`). Displays **one single gold dot** + optional count badge. Clicking again unlocks completely.
- **Links hide immediately unless hovered**: After finishing the 2-step `Link` flow (or looking away from a factory), sparkle trails stop and clear immediately (`StopEmittingAndClear`) just like Valheim's crafting station upgrade links.

## 1.0.11
- Replaced the two separate slot dots (gold + cyan) with **one single dot** in the top-left corner: **gold** for Lock, **cyan** for Restock-Lock, with the target count badge always aligned cleanly right next to it.

## 1.0.10
- **Native Valheim-themed toolbar**: Added a dark wood/bronze-bordered backing panel (`SSF_Toolbar`) so labels sit cleanly inside the bar instead of floating over the world, and replaced the flat neon/pixel icons with smooth SDF anti-aliased warm-gold glyphs (`Stock`, `Restock`, `Lock`, `Target`, `Link`).
- **Smarter `Link` targeting**: Prefers the factory you're actively hovering/facing, avoids accidentally picking a nearby torch/campfire over a crafting/smelting/cooking station, and names the target factory right in the prompt (`Link Smelter Input: [E] Chest`).
- Refreshed `ssf_custom_lock_count.gif` showing the new native Valheim toolbar.

## 1.0.9
- Merged **`Lock`** and **`R-Lock`** into a **single unified `Lock` button** (5-button toolbar: `Stock`, `Restock`, `Lock`, `Target`, `Link`). Clicking an item with `Lock` active (or `Alt+Click`) cycles: **Lock → Restock-Lock → Unlocked**.
- Simplified **`Link` button** to a direct 2-step flow (no popup!): click **`Link`** → click **Input** chest → click **Output** chest → back to normal mode!
- Multiple factories can share the same chest as Input and/or Output (links live per-factory in ZDO).
- `Ctrl+Alt+Click` shortcut still toggles Restock-Lock directly on flatscreen; `L` / `O` still toggle multi-chest Input/Output links directly; `U` toggles Auto-Output.
- Refreshed `ssf_custom_lock_count.gif` showing the cleaner 5-button toolbar.

## 1.0.8
- Added a dedicated **VR-friendly `Target` slider button** (dual-slider icon) on the inventory toolbar: click `Target`, then left-click / VR-trigger any stackable item to open Valheim's native **`SET TARGET COUNT`** slider — zero modifier keys or right-click required.
- Added optional short button labels underneath all 6 toolbar buttons (`Stock`, `Restock`, `Lock`, `R-Lock`, `Target`, `Link`), controlled by `2_Hotkeys.ShowToolbarButtonLabels` (default `true`).
- Refreshed `ssf_custom_lock_count.gif` showing the new 6-button labeled toolbar with the highlighted `Target` slider button.

## 1.0.7
- **Fixed unlinked auto-cooking / auto-automation**: Renamed `FallbackToNearbyChestsWhenUnlinked` to `AllowUnlinkedAutoFallback` with default **`false`** so upgrading players immediately stop unlinked factories (Cooking Stations, Ovens, Smelters, Kilns, Fermenters, Beehives, Sap Extractors, Campfires/Hearths) and Animal Feeders from pulling or pushing items unless explicitly linked to a chest.
- **Output-full protection**:
  - **Cooking Stations & Stone Ovens**: Pause pulling raw food from Input if no Output chest is linked (`RequireOutputChestForCooking = true`) or if the linked Output chest has no room for the cooked item (checks empty slots and partial matching stacks).
  - **Non-burning processors (Smelters, Kilns, Windmills, Spinning Wheels, Eitr Refineries)**: Continue pulling and dropping on the ground when **no** Output chest is linked, and pause when an Output chest **is** linked, Auto-Output is ON, and it has no room (`PauseWhenOutputFull = true`).
  - Factory hover text now shows `(No Output — paused)` or `(Output FULL — paused)` when paused.
- Manual actions (Craft/Build/Repair from chests, Quick Stack, Restock) continue to work normally.

## 1.0.6
- Added **per-stack target counts** for Lock and Restock-Lock: quick-sets the current stack amount when locking, and `Alt+Right-Click` / `Ctrl+Alt+Right-Click` (or Right-Click with a brush active) opens Valheim's native slider relabeled **`SET TARGET COUNT`** (`1` to `maxStackSize`).
- Quick Stack now deposits excess above `N` and keeps `N` in your inventory; Restock tops up to `N` instead of always a full stack.
- Added a crisp slot count badge (`SSF_TargetText`) next to the lock/restock dots.
- Added `ssf_custom_lock_count.gif` demo.

## 1.0.5
- Moved the inventory icon toolbar to the bottom-right corner and enlarged buttons to `46x46` for easier mouse and VR clicking.
- Shortened the factory link mode prompt to `Link In: [E] Chest` / `Link Out: [E] Chest`.
- Updated `ssf_craft_from_chests`, `ssf_quickstack_restock`, `ssf_factory_linking`, and `ssf_beehive_sap_animal` GIFs (Beehive now shows the native `vfx_ExtensionConnection` dotted sparkle trail).

## 1.0.4
- Updated icon to match the borderless flat geometric theme of the other mods (`BaseAndCraftingQoL`, `GameplayAndCombatQoL`, `MapAndMarkers`, `ServerTreeRegrowth`).

## 1.0.3
- Fixed `GetConnectionPrefab()` to load `vfx_ExtensionConnection` (and `piece_workbench_ext1`..`3`) directly instead of returning `null` and falling back to solid `LineRenderer` bars. Factory links now use Valheim's exact native dotted sparkle connection effect.
- Updated `ssf_factory_linking.gif` verified side-by-side against Valheim's Workbench upgrade link.

## 1.0.2
- Fixed `StationExtension` factory link particle trails to stream continuously without 0.25s resets or opaque guide-beam overwrites.
- Moved inventory toolbar to the bottom-left of the player inventory with crisp custom icons (`Stock`, `Restock`, `Lock`, `R-Lock`, `Link`) and tooltips.
- Updated `ssf_craft_from_chests`, `ssf_quickstack_restock`, and `ssf_factory_linking` demo GIFs.

## 1.0.1
- Native `StationExtension` dotted particle trails (Cyan Input, Amber-Gold Output).
- Visible VR inventory toolbar (`Stock`, `Restock`, `Lock`, `R-Lock`, `Link`) + `Repair-All` + `Tameable` animal feeding.
- Fixed `SetupRequirement` Harmony parameter name (`craft`) so requirement counts (`have/required`) display properly.
- New smooth 256x256 icon, full zero-context README overview, and 4 feature demo GIFs.

## 1.0.0
- Initial release of Smart Storage And Factories.
- Atomic crafting/building from chests with fresh ZDO claim-and-re-lookup.
- In-inventory `Stock`, `Restock`, and `Lock` toolbar buttons + `Alt+Click` Lock and `Shift+Alt+Click` Restock-Lock slot dots.
- Direct ZDO-persisted Input/Output chest linking (`L` / `O` + `E`) with crafting-upgrade-style dot & arc visuals and per-factory Auto-Output toggle (`U`).
- Full support for Smelter, Blast Furnace, Charcoal Kiln, Windmill, Spinning Wheel, Eitr Refinery, Cooking Station, Stone Oven, Fermenter, Beehive, Sap Collector, Fireplace, and Tamed Animal Feeding.
