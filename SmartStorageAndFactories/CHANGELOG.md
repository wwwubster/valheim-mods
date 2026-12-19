# Changelog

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
