# Sleep Time Skip & Majority Sleep (100% Server-Side)

> *Part of **[wwwubster's Server-Side QoL Pack](https://thunderstore.io/c/valheim/p/wwwubster/wwwubsters_Server_Side_QoL_Pack/)**.*

Runs entirely on the server/host (`ZNet.IsServer()`)—clients do **not** need to download this mod.

## Features
- **Majority / Partial Sleep**: Allows skipping night when at least `RequiredSleepPercentage` (default `50%`, rounded up) of online players are in bed, with a configurable `5s` countdown broadcast (`"2/3 players in bed — skipping night in 5s..."`). Skips immediately if 100% are in bed.
- **Awake Player Protection & Fair Rested Buff**: Players who are **not** in bed keep full vision and movement while the night skips (`OnlySleepInBedPlayers = true`, works even for 100% unmodded clients) and do **not** receive a free `Rested` buff (only players who actually went to bed receive `SleepStart` / `SleepStop`). Sleeping players are invulnerable to damage while asleep plus a `2s` wake-up grace window (`ProtectSleepingPlayers = true`).
- **1:1 Overnight Timer Progression**: Advances taming (`s_tameTimeLeft`) and Forsaken Power cooldowns (`AffectForsakenPowerCooldown`, on the host and any client with `ClientSideQoLPack` or `ServerSleepTimeSkip`) by the exact in-game night duration (~900s) alongside vanilla's `ZNet` time skip for Fermenters, Smelters, Beehives, Sap Collectors, Crops, Pickables, Breeding, and Eggs. Optional `SleepTimeMultiplier` (default `1.0`) lets you speed up all timers further if desired.

Configurable via `BepInEx/config/com.wwwubster.sleeptimeskip.cfg` on the server.

## Demos

### Majority / Partial Sleep
![Majority Sleep](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/majority_sleep.gif)
