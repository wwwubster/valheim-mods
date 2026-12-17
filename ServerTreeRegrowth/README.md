# Server Tree Regrowth (100% Server-Side)

> *Part of **[wwwubster's Server-Side QoL Pack](https://thunderstore.io/c/valheim/p/wwwubster/wwwubsters_Server_Side_QoL_Pack/)**.*

Runs entirely on the server/host (`ZNet.IsServer()`) using **100% vanilla Valheim prefabs**—unmodded clients can join normally without downloading this mod.

## Features
- **Auto Stump Removal & Sapling Replant**: When a tree is knocked down (`AutoRemoveStump`, enabled by default), the leftover stump is automatically removed after `1.5s` and its matching vanilla sapling is planted (`2.5s` default delay) for all tree types that have a vanilla sapling prefab.
- **Timed Regrowth for Sapling-less Biomes**: For biome tree types without a vanilla sapling prefab, the stump is still auto-removed and a natural `50`-minute in-game regrowth timer is scheduled (using Valheim's `ZNet` world clock, advancing overnight during sleep and persisting across server restarts) instead of spawning an instant full-grown tree.
- **Works in Distant Zones & Manual Stump Clearing**: Runs 100% server-side via `ZDOMan` (even when knocked down by unmodded clients in distant chunks), and also triggers regrowth if an existing stump is manually cleared.
- **Player Base Protection**: Automatically skips replanting or regrowing inside player base areas (workbenches, campfires, wards, portals) so cleared building sites stay clear.

Configurable via `BepInEx/config/com.wwwubster.servertreeregrowth.cfg` on the server.

## Demos

### Automatic Sapling & Stump Regrowth
![Server Tree Regrowth](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/server_tree_regrowth.gif)
