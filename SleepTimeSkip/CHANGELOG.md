# Changelog

## 1.0.19
- Updated Thunderstore package description and README to document that non-sleeping players do not receive a free Rested buff alongside awake-player protection and overnight timer progression.

## 1.0.18
- **Awake players no longer get `Rested` when night skips**: `RouteSleepRpcsOnlyToInBedPlayers` now tracks the exact peer UIDs who were in bed at `SleepStart` and routes `SleepStop` exclusively to those sleepers. Players who didn't go to bed never receive `SleepStart` or `SleepStop` (no black screen, no freeze, and no free `Rested` buff).

## 1.0.17
- Added `OnlySleepInBedPlayers` (default `true`): only players actually in bed receive `SleepStart`, so awake players on the server (including unmodded clients) never get blinded or movement-locked while the night skips.
- Added `ProtectSleepingPlayers` (default `true`): sleeping players take zero damage while asleep plus a `2s` wake-up grace window.

## 1.0.16
- Added `AffectForsakenPowerCooldown` (enabled by default): decreases Forsaken Power cooldowns by the skipped overnight duration (`sleptSeconds * SleepTimeMultiplier`), synced to clients running `GameplayAndCombatQoL` (`wwwubsters_Client_Side_QoL_Pack`) or `ServerSleepTimeSkip`, and updated `majority_sleep.gif`.

## 1.0.15
- Updated `Majority / Partial Sleep` demo GIF with a live 2-instance multiplayer capture and tagged package with `AI Generated` on Thunderstore.

## 1.0.14
- Fixed multiplayer Partial/Majority Sleep countdown never completing: `Game.UpdateSleeping()` runs on a 2-second `InvokeRepeating` timer rather than per-frame, so subtracting `Time.deltaTime` stalled the 5-second countdown. Switched to wall-clock `Time.unscaledTime` with immediate server wakeup on expiry and exact `UpdateSleepingPostfix` start-time capture (verified end-to-end across two live Valheim instances in both host-sleeps and unmodded-client-sleeps 50% scenarios).

## 1.0.13
- Kept `ServerSleepTimeSkip` focused exclusively on sleep & overnight timers (`ServerTreeRegrowth` remains its own standalone mod in `ServerSideQoLPack`).

## 1.0.12
- Folded 100% server-side **Automatic Tree Regrowth** (stumps only, vanilla saplings + persistent world-clock regrowth for sapling-less biome stumps + player base protection) directly into `ServerSleepTimeSkip`, and removed target circles from `icon.png`.

## 1.0.11
- Renamed `## Screenshots` section to `## Demos` in `README.md`.

## 1.0.10
- Added `## Screenshots` section with `Majority / Partial Sleep` action GIF in `README.md`.

## 1.0.9
- Added link to `wwwubster's Server-Side QoL Pack` in `README.md`.

## 1.0.8
- Fixed Partial/Majority Sleep immediately cancelling on the next frame: kept `EverybodyIsTryingToSleep` returning `true` while `Game.m_sleeping` is active instead of resetting `_partialSleepTimer` when `SleepStart` triggers.

## 1.0.7
- Added `CHANGELOG.md` to package.

## 1.0.6
- Switched plugin GUID and config name to `com.wwwubster.sleeptimeskip`.

## 1.0.5
- Added procedural crescent-moon logo and GitHub repository URL.

## 1.0.4
- Updated README and package description to reflect Majority/Partial Sleep and 1:1 overnight progression.

## 1.0.3
- Changed default `SleepTimeMultiplier` to `1.0` (exact 1:1 in-game time elapsed overnight, advancing taming `s_tameTimeLeft` 1:1 alongside vanilla `ZNet` timers).

## 1.0.2
- Added 100% server-side Majority/Partial Sleep (`EnablePartialSleep`, `RequiredSleepPercentage = 0.5`, 5s countdown broadcast).

## 1.0.0
- Initial release of server-side Sleep Time Skip.
