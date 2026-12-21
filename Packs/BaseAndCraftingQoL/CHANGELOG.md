# Changelog

## 1.0.31
- Updated Thunderstore package description and README to accurately reflect all 14 current modules (including optional Safe Idol Upgrade and Dismantle Items disabled by default) and latest feature demo GIFs.

## 1.0.30
- Fixed bottom-right `[H] Contents: ON/OFF` `KeyHints` to clone Valheim's real **`CombatHints/Keyboard/PrimaryAttack`** row anchored cleanly in the **bottom-right corner**.
- Fixed **`DismantleItems`** empty list in hand-crafting mode (removed `m_repairStation == null` filter that excluded `Club`/`AxeStone`/`Torch`, fixed `RecipeDataPair` reflection instantiation, and styled `Dismantle` button text gold when active / muted grey when disabled).

## 1.0.29
- **Cloned Valheim's real built-in `KeyHints` row GameObject** for the bottom-right `[H] Contents: ON/OFF` tooltip so it uses Valheim's exact native visual interface.

## 1.0.28
- Added **Dismantle Items** (`15_DismantleItems`, disabled by default): adds a **`DISMANTLE`** tab to crafting station menus (3 tabs) and hand crafting (2 tabs, zero gap) to break down unequipped items at their crafting/repair station and refund crafting + upgrade materials (`RefundRatio = 1.0` default). Drops overflow cleanly on the ground if inventory is full.
- Disabled **Safe Idol Upgrade** (`5_SafeIdolUpgrade`) by default.
- Refined bottom-right `[H] Contents: ON/OFF` KeyHints keycap pill to Valheim's compact dark charcoal rimmed style (`30x28 px`, solid white text).

## 1.0.27
- **Native default Valheim `KeyHints` visual style**: bottom-right storage hover `[H] Contents: ON/OFF` tooltip now uses Valheim's exact built-in keycap sprite, colors, font, and material (no custom borders or scrims).

## 1.0.26
- Moved **Repair All** (`10_RepairAll`) here from `SmartStorageAndFactories`:
  - `Enabled` (default `true`): one click on the crafting station Repair button repairs all repairable items in your inventory.
  - `AutoRepairOnStationOpen` (default `false`): optional setting to automatically repair all repairable items as soon as you open a crafting station without clicking the button.
- Added **Double Dragon Bed** (`11_DoubleDragonBed`, default `true`, `SideOffset = 0.35m`): two players can claim and sleep side-by-side in the Dragon Bed (`piece_bed02`), synced automatically via ZDO and safe with vanilla clients.
- Added **Universal Snap Points** (`12_UniversalSnap`): adds cached local-bounds snap points to chests (bottom & top corners + center for flush rows and stacking) and other build pieces with fewer than 4 snap points.
- Added **Ghost Blueprints** (`13_Blueprints`, toggle with **`F8`**): capture nearby structures into saved blueprints, preview & rotate a cyan ghost, place individual buildable ghosts, and **left-click each ghost to "repair"/build it in** (`Shift+Right-Click` removes a ghost, `Undo` / `Clear Ghosts` in menu). Optional `InstantPlaceAll` setting (default `false`).
- Moved **Storage Hover Contents** (`14_StorageHoverContents`) here from `SmartStorageAndFactories`: shows up to top 4 items on hover for chests, boat holds, and carts (ZDO-cached as `BCQ_Summary`), plus a toggleable **`H`** hotkey & native bottom-right Valheim **`KeyHints`** tooltip (`ShowKeyHint`).
- Fixed **Smelter Overfill** not working on **Stone Ovens**: extended fuel overfill to `CookingStation.OnAddFuelSwitch`.
- Extended **Fuel Overfill** to **all Fireplaces** (`Fireplace.Interact`: campfires, hearths, bonfires, braziers, torches, and hot tubs).

## 1.0.25
- Added `Friendly Animal Safe Builds` demo GIF to `README.md` and tagged package with `AI Generated` on Thunderstore.

## 1.0.24
- Updated `icon.png` to remove outer target circles.

## 1.0.23
- Folded **Friendly Animal Safe Builds** (`9_FriendlyAnimalSafeBuilds`) directly into `BaseAndCraftingQoL`: prevents tamed animals and friendly allies from damaging or destroying player-created buildings, pens, vehicles, and planted crops.

## 1.0.22
- Moved automatic tree regrowth to the dedicated server-side `ServerTreeRegrowth` mod (`wwwubsters_Server_Side_QoL_Pack`) and removed the temporary `TreesReborn` client compatibility hook.

## 1.0.21
- Restored 100% vanilla smoke lifetime & visual quality in Base Optimizer (removed `MaxSmokeCount` lifetime shortening), bumped default `MaxShadowLights` to `6` (`24m`), and added `ParticleSystem` `Automatic` culling on `Fireplace`/`Smelter` for zero-visual-loss efficiency.

## 1.0.20
- Simplified Safe Idol Upgrade failure message to `"Idol upgrade failed! Idol consumed."` and improved `Fast Teleport`, `Precision Pickaxe`, and `Safe Idol Upgrade` GIFs.

## 1.0.19
- Added `Safe Idol Upgrade`, `Fast Teleport`, and `Precision Pickaxe` action GIFs to `README.md`.

## 1.0.18
- Ensured dismantled vehicles always play destruction/construction effects (`WearNTear.m_destroyedEffect` or `Piece.m_placeEffect` fallback) and updated `Dismantle Vehicles` GIF to show the destruction puff.

## 1.0.17
- Updated `README.md` with sunny open-terrain action GIFs for Dismantle Vehicles (with Hammer equipped), Smelter Overfill, and Fermenter Timer.

## 1.0.16
- Added `Dismantle Vehicles` action GIF and clean `Fermenter Timer` screenshot in `README.md`.

## 1.0.15
- Labeled screenshots by feature in `README.md`.

## 1.0.14
- Added `## Screenshots` section below description in `README.md` (`fermenter_timer.png`).

## 1.0.13
- Added link to `wwwubster's Client-Side QoL Pack` in `README.md`.

## 1.0.12
- Added Precision Pickaxe (`8_PrecisionMining`): when a pickaxe swing clips a crypt wall/floor and misses ore, applies a tight crosshair `SphereCastAll` fallback (`0.25m` radius) to hit recessed `MineRock5` chunks (e.g. Muddy Scrap Piles).

## 1.0.11
- Fast Teleport: sped up fade-in/fade-out and immediately hid the whirly teleport progress animation (`m_teleportingProgress`) as soon as teleportation finishes.

## 1.0.10
- Fixed Dismantle Vehicles by setting `Piece.m_canBeRemoved = true` and patching `Piece.CanBeRemoved()` for both boats and carts.
- Fixed Fast Teleport one-frame destination flash by waiting until `Hud.m_loadingScreen.alpha >= 0.99f` before moving the player.

## 1.0.9
- Removed Hot Tub Max Comfort module since vanilla Valheim already grants comfort from lit Hot Tubs.

## 1.0.8
- Fixed Hot Tub max Comfort by patching both `SE_Rested.CalculateComfortLevel(Player)` and `SE_Rested.CalculateComfortLevel(bool, Vector3)` overloads.

## 1.0.7
- Fixed Hot Tub soak detection to measure from the Hot Tub `Piece` center (default `SoakRadius = 2.5m`) instead of the rear firebox `Fireplace` child object, so standing anywhere in the tub grants your max achieved Comfort.
- Embedded in-game screenshots in `README.md`.

## 1.0.6
- Added `CHANGELOG.md` to package.

## 1.0.5
- Switched plugin GUID and config name to `com.wwwubster.baseandcraftingqol`.

## 1.0.4
- Added procedural anvil & forge-flame logo and GitHub repository URL.

## 1.0.3
- Updated README and package description to reflect Hot Tub Max Comfort (no healing) and VR/flatscreen Hammer dismantle.

## 1.0.2
- Removed Hot Tub healing; Hot Tub now grants your highest ever achieved Comfort (`HotTub_MaxAchievedComfort`).
- Fixed Hot Tub detection for child `Fireplace` components on `piece_bathtub`.

## 1.0.0
- Initial release combining Base Frametime Optimizer, Dismantle Vehicles, Smelter Overfill, Fermenter Timer, Safe Idol Upgrade, Hot Tub Buff, and Fast Teleport.
