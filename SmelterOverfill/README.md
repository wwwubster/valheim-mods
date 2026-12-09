# Smelter Overfill

Allows you to force more than 20 items (and extra fuel) into smelters, charcoal kilns, blast furnaces, windmills, and spinning wheels without changing the vanilla capacity limits.

## Features
- Bypasses the client-side full check in `Smelter.OnAddOre` and `Smelter.OnAddFuel` so you can keep feeding items in beyond `20/20` (just like the vanilla network-desync overfill).
- Works 100% client-side.
- Configurable in `BepInEx/config/com.wwwubster.smelteroverfill.cfg` (`AllowOverfillOre`, `AllowOverfillFuel`).
