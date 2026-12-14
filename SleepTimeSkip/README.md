# Sleep Time Skip & Majority Sleep (100% Server-Side)

> *Part of **[wwwubster's Server-Side QoL Pack](https://thunderstore.io/c/valheim/p/wwwubster/wwwubsters_Server_Side_QoL_Pack/)**.*

Runs entirely on the server/host (`ZNet.IsServer()`)—clients do **not** need to download this mod.

## Features
- **Majority / Partial Sleep**: Allows skipping night when at least `RequiredSleepPercentage` (default `50%`, rounded up) of online players are in bed, with a configurable `5s` countdown broadcast (`"2/3 players in bed — skipping night in 5s..."`). Skips immediately if 100% are in bed.
- **1:1 Overnight Timer Progression**: Advances taming (`s_tameTimeLeft`) by the exact in-game night duration (~900s) alongside vanilla's `ZNet` time skip for Fermenters, Smelters, Beehives, Sap Collectors, Crops, Pickables, Breeding, and Eggs. Optional `SleepTimeMultiplier` (default `1.0`) lets you speed up all timers further if desired.
- **Automatic Tree Regrowth (Stumps Only)**: Watches `ZDOMan` on the server for cleared tree stumps from any player—plants matching vanilla saplings (`5s` delay), schedules persistent `50`-minute world-clock regrowth for sapling-less biome stumps (never replanting on live tree death), and skips player base areas (`20m`).

Configurable via `BepInEx/config/com.wwwubster.sleeptimeskip.cfg` on the server.

## Demos

### Majority / Partial Sleep
![Majority Sleep](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/majority_sleep.gif)
