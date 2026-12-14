# Server Tree Regrowth (100% Server-Side)

> *Part of **[wwwubster's Server-Side QoL Pack](https://thunderstore.io/c/valheim/p/wwwubster/wwwubsters_Server_Side_QoL_Pack/)**.*

Runs entirely on the server/host (`ZNet.IsServer()`) using **100% vanilla Valheim prefabs**—unmodded clients can join normally without downloading this mod.

## Features
- **Stumps Only (Never Instant Tree Pop-In)**: Watches `ZDOMan` on the server for cleared tree stumps from any player (even in distant zones owned by unmodded clients). Live trees never replant on felling—regrowth only triggers once the stump is cleared.
- **Vanilla Sapling Replanting**: Automatically plants the matching vanilla sapling (`5s` default delay) for all tree types that have a vanilla sapling prefab.
- **Timed Regrowth for Sapling-less Biomes**: For biome stump types whose trees have no vanilla sapling prefab, schedules a natural `50`-minute in-game regrowth timer (using Valheim's `ZNet` world clock, advancing overnight during sleep and persisting across server restarts) instead of spawning an instant full-grown tree.
- **Player Base Protection**: Automatically skips replanting or regrowing inside player base areas (workbenches, campfires, wards, portals) so cleared building sites stay clear.

Configurable via `BepInEx/config/com.wwwubster.servertreeregrowth.cfg` on the server.

## Demos

### Automatic Sapling & Stump Regrowth
![Server Tree Regrowth](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/server_tree_regrowth.gif)
