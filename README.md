# Valheim QoL Mods (`wwwubster`)

A collection of lightweight, vanilla-friendly Valheim QoL mods split strictly into **Client-Side Only** and **Server-Side Only** packs so players don't have to download server mods and servers don't need client mods.

## Packs
1. **`MapAndMarkers`** *(Client-Side)* — In-map marker text & filter panel, auto-cross & grey out past death markers, anti-clutter portal pins, and ship location pins.
2. **`GameplayAndCombatQoL`** *(Client-Side)* — Inventory Forsaken Power selector (no spoilers + encumbered activation), attack animation cancel, auto re-equip after swim, 1 HP status DoT survival, and 3x skill recovery with peak display.
3. **`BaseAndCraftingQoL`** *(Client-Side)* — Base frametime optimizer, dismantle boats/carts anywhere, smelter overfill, fermenter timer, safe idol upgrades, hot tub max comfort, and fast teleports.
4. **`ServerSleepTimeSkip`** *(Server-Side Only)* — Majority/percentage sleep voting with countdown, plus 1:1 overnight progression for taming and optional multiplier for world timers.

## Building
Open `ValheimMods.sln` or run `dotnet build -c Release` on any project (references Valheim's `Managed/` DLLs and BepInEx `core/`).
