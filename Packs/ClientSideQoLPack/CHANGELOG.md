# Changelog

## 1.0.69
- Added **`wwwubster-MinimalOledHud` `1.0.0`** (disabled by default — enable live anytime in ConfigurationManager `F1`): ultra-minimal OLED-safe HUD redesign with context-aware auto-fade to `0%` idle, true `#000000` tile backings, dimmed colors (`0.74x`), slim numberless stat bars, deeply dimmed borderless compact minimap, static clutter removal, and slow `±5 px` OLED pixel-shift protection.

## 1.0.68
- Updated `wwwubster-MapAndMarkers` to `1.0.28` (fixed remote player map icons glitching/flickering between source and destination portals after teleporting by snapping to `ZNet.PlayerInfo.m_position` instead of stale out-of-zone ZDOs).

## 1.0.67
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.28` (fixed VR inventory click/interaction bug: stripped cloned `UIGamePad`/`UIInputHandler`/child raycasters from toolbar buttons, set `UI` layer recursively for VHVR's `_guiCamera`, fixed duplicate toolbar leak and width clipping, and hardened click prefixes).

## 1.0.66
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.45` (progressive fire fade across dodge rolls, higher shoulder-level cape flex, restrained natural cape wind/movement boost, and refreshed demo GIFs).

## 1.0.65
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.44` (removed Stop-Drop-and-Roll toast text and updated Boosted Cape Wind & Movement wording to clarify it amplifies vanilla cape physics).

## 1.0.64
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.43` (fixed `MagicaClothV2` Wind-Blown Capes billowing physics, refined Stop-Drop-and-Roll ground-contact extinguish timing, and updated both demo GIFs).

## 1.0.63
- Updated Thunderstore description, README (replacing outdated `SmartCraftStorage` reference with `SmartStorageAndFactories` and refreshing all feature lists/GIFs), and bumped bundled mod versions (`SmartStorageAndFactories 1.0.27`, `BaseAndCraftingQoL 1.0.31`, `GameplayAndCombatQoL 1.0.42`, `MapAndMarkers 1.0.27`).

## 1.0.62
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.26`, `wwwubster-BaseAndCraftingQoL` to `1.0.30`, and `wwwubster-MapAndMarkers` to `1.0.26` (full-suite verified fixes: real cloned vanilla bottom-right `KeyHints` bars, fixed `DismantleItems` hand-crafting list + refunds, fixed `PortalTagDropdown` layout clipping, and real shaded terrain shader for `PortalMapPreview`).

## 1.0.61
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.25` (added `Unlink` hotkey `K` and cloned Valheim's real built-in `KeyHints` row UI).
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.29` (cloned Valheim's real built-in `KeyHints` row UI for `[H] Contents: ON/OFF`).

## 1.0.60
- Updated `wwwubster-MapAndMarkers` to `1.0.25` (added 100% client-side **Portal Tag Dropdown** when renaming portals with a hover **mini-map preview** showing the destination portal on the explored world map — not required for other players).

## 1.0.59
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.24` (native default Valheim KeyHints visuals, `RMB` replaces `ESC` to cancel Link mode, dedicated `Unlink` button on toolbar, **Wisp Fountain linking & auto-collection**, and hides invalid `Link In`/`Link Out` options on output-only generators & input-only fireplaces).
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.28` (native default Valheim KeyHints visuals for `[H] Contents: ON/OFF`, and added an optional 3rd **`Dismantle`** tab in crafting menus, disabled by default).
- Updated `wwwubster-MapAndMarkers` to `1.0.24` (added compact `Jump: ▾` dropdown on the large map, fixed inaccurate player positions during long-distance teleports via live `ZDO` lookup + `IsTeleporting()` guard, and fixed **Auto Portal Pins** using world-wide `ZDOMan.GetPortalList()` + `save: false` so remote portals appear and deleted portals never stay behind).
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.41` (added **Stop, Drop, and Roll**, **Wind-Blown Capes** with ambient wind + player movement, and **Realistic Projectile Physics** for arrows, bolts, and grappling hooks with slack/fail limit).
- Added **`shudnal-ConfigurationManager`** (`1.1.28`) for in-game mod config editing (`F1`) — the most-downloaded active (non-deprecated) configuration manager on Thunderstore (`718k+` downloads).

## 1.0.58
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.21` (changed default `In` binding from `L` to `I`, added native bottom-right Valheim KeyHints tooltips with big key icons for factories, sped up Quick Stack with single-pass chest indexing, increased default `QuickStackRadius` to `40m`, enforced single Output chest per factory, added ZDO-synced chest-to-animal-type linking, and moved Repair All & Storage Hover Contents to `BaseAndCraftingQoL`).
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.26` (moved Repair All here with optional `AutoRepairOnStationOpen`, default `false`; added Double Dragon Bed; added Universal Snap Points incl. stackable/flush chests; added `F8` ghost-based Blueprints you left-click to build/repair in; moved Storage Hover Contents here with toggleable **`H`** key & bottom-right `KeyHints` tooltip).
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.37` (allow starting buffered dodge roll animation slightly off the ground via `AirDodgeStartHeight = 0.75m`; landing normally without already being in the roll still deals fall damage; dodge rolling down slopes now follows the terrain instead of floating level).

## 1.0.57
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.20` (fixed Restock ignoring items locked before `1.0.12`).

## 1.0.56
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.19` (directional `Input → Output` linking: `Chest → Factory` or `Factory → Chest`, no "factory first" step).

## 1.0.55
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.18` (fixed `SplitDialog.SplitOk` target count saving & `QuickStackService` target fallback).

## 1.0.54
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.17` (removed outer box/border around the toolbar icons).

## 1.0.53
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.16` (fixed target count badge font resolution so targeted numbers always render cleanly on top of item slots).

## 1.0.52
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.15` (toolbar dynamically anchors below player inventory or below open chest container — never overlaps Forsaken Power selector or chest).

## 1.0.51
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.14` (fixed toolbar overlapping open chests; link visuals now connect to each factory's real Input/Output spots).

## 1.0.50
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.13` (default Lock no longer sets a specific count; `Target` slider sets `N` only when requested and starts at current stack size).

## 1.0.49
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.12` (factory link visuals now hide immediately unless hovered/actively linking, matching Valheim's crafting upgrade links).

## 1.0.48
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.11` (single slot dot: gold = Lock, cyan = Restock-Lock).

## 1.0.47
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.10` (native Valheim-themed toolbar with smooth warm-gold anti-aliased icons + smarter facing-factory targeting that avoids grabbing nearby torches/campfires).

## 1.0.46
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.9` (merged `Lock`/`R-Lock` into one cycling `Lock` button; simplified `Link` button to click Input → click Output → done; verified multi-factory shared chest linking).

## 1.0.45
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.8` (added dedicated VR-friendly **`Target`** slider toolbar button so VR players can adjust stack target counts with a single pointer click).

## 1.0.44
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.36` (clean, distraction-free `auto_equip_shield.gif` demo).

## 1.0.43
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.7` (disabled unlinked factory/animal auto-pull & auto-push by default so nothing ever cooks/smelts/fuels/feeds automatically unless explicitly linked).

## 1.0.42
- Replaced `Vapok-ShieldMeBruh` (VR compatibility issues) with built-in VR-safe **Auto-Equip Shield** in `wwwubster-GameplayAndCombatQoL 1.0.35`.
- Updated `wwwubster-SmartStorageAndFactories` to `1.0.6` (added per-stack target counts via Valheim's native `SET TARGET COUNT` slider + `ssf_custom_lock_count.gif`).

## 1.0.33
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.32` (added **Keep Loaded Bolt on Holster** so holstering a loaded crossbow no longer drops its loaded bolt).

## 1.0.32
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.31` (added **Bow Out-of-Stamina Auto-Fire** so running out of stamina fires at current draw instead of canceling).

## 1.0.31
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.30` (added **Retrievable Arrows** for both ground hits and `RecoveryChance * numArrows` enemy death drops).

## 1.0.30
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.29` (added **Staged Crossbow Reload** so interrupted reloads resume from the last reached ratchet stage).

## 1.0.29
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.28` (dodge roll eliminates fall damage up to `14m` and reduces it above `14m`).

## 1.0.28
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.27` (added **Dodge Roll Fall Avoidance** with `1.0s` mid-air dodge buffering).

## 1.0.27
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.26` (smooth `R`-key unsheath animation when auto re-equipping after swimming).

## 1.0.26
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.25` (added **Floating Items** so every dropped item floats on water, plus sleep damage invulnerability + `2s` wake grace) and `wwwubster-MapAndMarkers` to `1.0.21` (added **Sight-Based Mapping**, live Cart pins, and ghost-pin cleanup).

## 1.0.25
- Updated `wwwubster-MapAndMarkers` to `1.0.21` (added live Cart pins alongside Ship pins).

## 1.0.24
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.24` (sleeping decreases remaining Forsaken Power cooldown by the skipped overnight duration).

## 1.0.23
- Added `Friendly Animal Safe Builds` demo GIF, updated `Skill Recovery & Peak` demo GIF, bumped dependencies (`BaseAndCraftingQoL 1.0.25`, `GameplayAndCombatQoL 1.0.23`, `MapAndMarkers 1.0.20`), and tagged with `AI Generated` on Thunderstore.

## 1.0.22
- Updated `icon.png` (removed inner circle) and bumped `BaseAndCraftingQoL` (`1.0.24`), `GameplayAndCombatQoL` (`1.0.22`), and `MapAndMarkers` (`1.0.19`) with updated icons.

## 1.0.21
- Folded friendly-animal building/vehicle/crop protection directly into `wwwubster-BaseAndCraftingQoL` (`1.0.23`) and removed the standalone `wwwubster-FriendlyAnimalSafeBuilds` dependency.

## 1.0.20
- Added `wwwubster-FriendlyAnimalSafeBuilds` (`1.0.0`) so tamed/friendly animals no longer destroy player-built structures, vehicles, or crops.

## 1.0.19
- Removed `TastyChickenLegs-TreesReborn` (replaced by 100% server-side `wwwubster-ServerTreeRegrowth` in `wwwubsters_Server_Side_QoL_Pack`) and updated `wwwubster-BaseAndCraftingQoL` to `1.0.22`.

## 1.0.18
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.21` (restored full vanilla smoke in Base Optimizer).

## 1.0.17
- Added `Auto Re-equip After Swim` demo GIF and updated `GameplayAndCombatQoL` to `1.0.21`.

## 1.0.16
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.20` (temporary skill buffs no longer inflate peak skill tracking).

## 1.0.15
- Updated `wwwubster-MapAndMarkers` to `1.0.18` (removed redundant marker eye toggles, kept top-left `Text` mode toggle).

## 1.0.14
- Updated `wwwubster-MapAndMarkers` to `1.0.17` (moved `Map Visuals` menu to top-left so it doesn't cover the Biome name).

## 1.0.13
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.19`.

## 1.0.12
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.18` (new Poison/Burning DoT hits after reaching 1 HP are now lethal).

## 1.0.11
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.20`.

## 1.0.10
- Updated `wwwubster-MapAndMarkers` to `1.0.15` (eye toggle badge in top-left corner of each map icon).

## 1.0.9
- Updated `wwwubster-BaseAndCraftingQoL` (`1.0.19`) and `wwwubster-GameplayAndCombatQoL` (`1.0.16`).

## 1.0.8
- Updated `wwwubster-GameplayAndCombatQoL` to `1.0.16`.

## 1.0.7
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.18`.

## 1.0.6
- Updated `wwwubster` mod dependencies to latest (`BaseAndCraftingQoL 1.0.17`, `GameplayAndCombatQoL 1.0.15`, `MapAndMarkers 1.0.14`).

## 1.0.5
- Updated `wwwubster-BaseAndCraftingQoL` (`1.0.16`) and `wwwubster-GameplayAndCombatQoL` (`1.0.14`).

## 1.0.4
- Updated `wwwubster` mod dependencies to latest (`BaseAndCraftingQoL 1.0.15`, `GameplayAndCombatQoL 1.0.13`, `MapAndMarkers 1.0.13`).

## 1.0.3
- Updated `wwwubster` mod dependencies to latest (`BaseAndCraftingQoL 1.0.14`, `GameplayAndCombatQoL 1.0.12`, `MapAndMarkers 1.0.12`).

## 1.0.2
- Updated `wwwubster` mod dependencies to latest (`BaseAndCraftingQoL 1.0.13`, `GameplayAndCombatQoL 1.0.11`, `MapAndMarkers 1.0.11`).

## 1.0.1
- Updated `wwwubster-BaseAndCraftingQoL` to `1.0.12` (adds Precision Pickaxe for recessed `MineRock5` ore/scrap chunks).

## 1.0.0
- Initial release of wwwubster's Client-Side QoL Pack (`BaseAndCraftingQoL 1.0.11`, `GameplayAndCombatQoL 1.0.10`, `MapAndMarkers 1.0.10`, plus curated community client-side QoL mods).
