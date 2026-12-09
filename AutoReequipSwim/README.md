# Auto Re-equip After Swim

Automatically re-equips the weapon, tool, torch, or shield you had drawn before entering deep water as soon as you step back onto dry land.

## Features
- **Smart snapshot**: Only re-equips items that were actually drawn in your hands when you started swimming (if you manually sheathed beforehand, they stay sheathed).
- **Shoreline debounce**: Waits `0.25s` (`ReequipDelay`) after exiting water so shallow waves don't cause equip flickering.
- **100% client-side**: Configurable via `BepInEx/config/com.wwwubster.autoreequipswim.cfg`.
