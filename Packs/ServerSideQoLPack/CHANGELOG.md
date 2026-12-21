# Changelog

## 1.0.13
- Updated Thunderstore description, README (matching current versions and default timers), and bumped dependencies (`ServerSleepTimeSkip 1.0.19`, `ServerTreeRegrowth 1.0.4`).

## 1.0.12
- Updated `wwwubster-ServerSleepTimeSkip` to `1.0.18` (awake players who didn't go to bed no longer receive `SleepStop` or get the `Rested` buff when night skips).

## 1.0.11
- Updated `wwwubster-ServerSleepTimeSkip` to `1.0.17` (awake players no longer get blinded/frozen during majority sleep, and sleeping players are invulnerable to damage).

## 1.0.10
- Updated `wwwubster-ServerTreeRegrowth` to `1.0.3` (auto-removes leftover stumps when trees are knocked down and plants saplings / schedules regrowth).

## 1.0.9
- Updated `wwwubster-ServerSleepTimeSkip` to `1.0.16` (overnight Forsaken Power cooldown progression + updated `Majority Sleep` demo GIF).

## 1.0.8
- Added `Automatic Sapling & Stump Regrowth` demo GIF, updated 2-player `Majority Sleep` demo GIF, bumped dependencies (`ServerSleepTimeSkip 1.0.15`, `ServerTreeRegrowth 1.0.2`), and tagged with `AI Generated` on Thunderstore.

## 1.0.7
- Updated `wwwubster-ServerSleepTimeSkip` to `1.0.14` (fixes multiplayer 50% majority sleep countdown using wall-clock `Time.unscaledTime` across live multi-instance multiplayer).

## 1.0.6
- Restored standalone `wwwubster-ServerTreeRegrowth` (`1.0.1`) alongside `wwwubster-ServerSleepTimeSkip` (`1.0.13`), both with updated icons.

## 1.0.5
- Folded automatic server-side tree regrowth into `wwwubster-ServerSleepTimeSkip` (`1.0.12`), removed the standalone `ServerTreeRegrowth` dependency, and removed target circle from `icon.png`.

## 1.0.4
- Added `wwwubster-ServerTreeRegrowth` (`1.0.0`) for 100% server-side automatic sapling & tree regrowth when stumps are cleared, plus its demo GIF in `README.md`.

## 1.0.3
- Added `## Demos` section with `Majority Sleep` GIF to `README.md` and updated `ServerSleepTimeSkip` to `1.0.11`.

## 1.0.2
- Updated `wwwubster-ServerSleepTimeSkip` dependency to `1.0.10`.

## 1.0.1
- Updated `wwwubster-ServerSleepTimeSkip` dependency to `1.0.9`.

## 1.0.0
- Initial release of wwwubster's Server-Side QoL Pack (`ServerSleepTimeSkip 1.0.8` + `BepInExPack_Valheim 5.4.2360`).
