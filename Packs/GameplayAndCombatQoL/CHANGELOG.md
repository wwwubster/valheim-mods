# Changelog

## 1.0.45
- **Stop, Drop, and Roll**: fire now progressively decreases over the duration of the dodge roll (smoothly scaling down `SE_Burning` flame particle size, emission rate, lifetime, light intensity, remaining fire damage, and Burning timer across the roll instead of snapping out immediately; fresh partial rolls visibly shrink the flames until extinguished).
- **Boosted Cape Wind & Movement**:
  - Unlocked mid-back `Fixed` cloth vertices during `MagicaCloth2` `ClothProcess.Init()` (keeping only the top ~12% shoulder/collar band pinned) so capes move naturally from the shoulders instead of hinging low near the waist.
  - Dialed back wind & movement multipliers (`1.15x` defaults, weighty `1.25x` gravity, tapered additive breeze, capped `wind.influence`) so capes hang with natural weight and billow gently instead of feeling over-boosted.
- Updated `gcq_stop_drop_roll.gif` and `gcq_wind_blown_capes.gif` (`640x360`, sunny Meadows).

## 1.0.44
- Removed top-left toast text notifications from **Stop, Drop, and Roll** (flames and the vanilla Burning status icon show extinguish state cleanly).
- Updated **Boosted Cape Wind & Movement** config and mod descriptions to clarify that it amplifies Valheim's built-in cape cloth physics rather than adding cape physics from scratch.

## 1.0.43
- Fixed **Wind-Blown Capes** (`13_WindBlownCapes`) on `MagicaClothV2` capes (`CapeDeerHide`, `CapeTrollHide`, `CapeWolf`, `CapeLox`, `CapeLinen`, `CapeFeather`, `CapeAsh`):
  - Track `MagicaCloth` components directly with auto-refresh when swapping capes, keep `PlayerClothWindShelter.Update()` aligned with boosted `wind.influence`, add a smooth global `MagicaWindZone` + high-synchronization `WindSettings` + gentle constant-gravity breeze tilt, and call `SetParameterChange()` so capes visibly billow and wave with ambient wind and player movement.
- Refined **Stop, Drop, and Roll** (`12_StopDropAndRoll`): trigger fire extinguishing ~0.16s into the dodge roll (on ground contact/tumble, with fallback if a roll ends early) and cleaned up the HUD notification text (`"Fire extinguished"`).
- Re-shot and verified `gcq_wind_blown_capes.gif` and `gcq_stop_drop_roll.gif` in open sunny Meadows (`640x360`).

## 1.0.42
- Updated Thunderstore package description and README to reflect all 14 current modules and added Stop, Drop, and Roll + Wind-Blown Capes demo GIFs.

## 1.0.41
- Added **Realistic Projectile Physics** (`14_ProjectilePhysics`, enabled by default):
  - Arrows, crossbow bolts, and grappling hooks launch faster initially (`1.45x` / `1.55x` / `1.50x`) and decelerate naturally with gravity and quadratic air friction (`v^2` drag).
  - Grappling hook lasts longer in the air (`GrappleMaxAirTime = 2.6s`), visibly droops/slacks after `1.4s` or past `85%` of `GrappleMaxRopeLength` (`38m`), and fails cleanly if out too long.

## 1.0.40
- Enhanced **Wind-Blown Capes** (`13_WindBlownCapes`): capes are now also affected by **player movement** (`MovementWindMultiplier = 1.6`). Running, sprinting, jumping, and falling push and trail the cape opposite your velocity (including indoors) with extra flutter at high speed on both `UnityEngine.Cloth` and `MagicaClothV2` (`movingWind`).

## 1.0.39
- Added **Wind-Blown Capes** (`13_WindBlownCapes`, enabled by default): player capes now billow dynamically with ambient world wind direction and intensity (`EnvMan`), with gentle gusts and shelter dampening (`ShelterWindFactor = 0.15`). Supports both classic `UnityEngine.Cloth` capes and `MagicaClothV2` capes.

## 1.0.38
- Added **Stop, Drop, and Roll** (`12_StopDropAndRoll`, enabled by default): dodge rolling smothers player burning similarly to water.
  - Variability scales with **when you were last lit on fire** and **remaining fire damage**: burns started a while ago (`>= 3.0s` default) extinguish in a **single roll**, while fresh or heavy burns take multiple rolls with slight random variation.
  - Leaves non-fire `Spirit` damage untouched.

## 1.0.37
- Improved **Dodge Roll Fall Avoidance**:
  - Added **`AirDodgeStartHeight`** (default `0.75m`) so a buffered dodge roll animation can start slightly off the ground as you land instead of waiting for full ground contact.
  - Fall damage is now only avoided/reduced if you are **actually in a dodge roll** (`InDodge()` / `IsDodgeInvincible()`) when you hit the ground — landing normally with only a queued/buffered input still deals normal fall damage.
  - Added **`SlopeDodgeStickEnabled`** (default `true`): dodge rolling down a hill or stairs now smoothly follows the slope downward instead of floating level.

## 1.0.36
- Replaced `auto_equip_shield.gif` with a clean, distraction-free open-Meadows capture (no unrelated stations, chat text, or foliage).

## 1.0.35
- Added **Auto-Equip Shield** (`11_AutoEquipShield.Enabled = true`, `RememberLastShield = true`): VR-safe replacement for `ShieldMeBruh`. Equipping a one-handed combat weapon with an empty left hand auto-equips your last manually used shield (or highest block-power shield if none is saved). Zero Jötunn dependency and no middle-click hooks.
- Added `auto_equip_shield.gif` demo.

## 1.0.32
- Added **Keep Loaded Bolt on Holster** (`8_StagedCrossbowReload.KeepLoadedBoltOnHolster = true`): holstering or swapping away from a loaded crossbow preserves its loaded bolt and restores `SetWeaponLoaded` when re-equipped.

## 1.0.31
- Added **Bow Out-of-Stamina Auto-Fire** (`10_BowOutOfStaminaFire.Enabled`): running out of stamina while drawing a bow fires at your current draw amount (`m_attackDrawTime`) instead of canceling the shot.

## 1.0.30
- Added **Retrievable Arrows** (`9_RetrievableArrows.Enabled`, `RecoveryChance = 0.50`): arrows/bolts have a configurable chance to drop on the ground when landing (unless hitting an enemy), and enemies drop `RecoveryChance * numArrows` on death.

## 1.0.29
- Added **Staged Crossbow Reload** (`8_StagedCrossbowReload.Enabled`, `Stages = 3`): latches crossbow reload progress in ratchet stages so interrupting a reload resumes from the last reached stage instead of restarting at zero.

## 1.0.28
- Updated **Dodge Roll Fall Avoidance** to eliminate 100% of fall damage up to `NoDamageMaxHeight` (`14m`) and smoothly reduce fall damage above that (`HighFallDamageMultiplier = 0.5`).

## 1.0.27
- Added **Dodge Roll Fall Avoidance** (`7_DodgeRollFallAvoidance.Enabled`, `AirDodgeBufferSeconds = 1.0`): dodge rolling on landing prevents `HitType.Fall` damage, and in-air dodge inputs stay buffered (`1.0s` by default) for easy landing rolls.

## 1.0.26
- Updated **Auto Re-equip After Swim** to use Valheim's native `Humanoid.ShowHandItems(false, true)` (`equip_hip` unsheath animation, identical to pressing `R`) instead of snapping items directly into hand.

## 1.0.25
- Added **Floating Items** (`6_FloatingItems.Enabled`, enabled by default): every dropped `ItemDrop` floats on water instead of sinking.
- Added sleep damage protection (`Character.Damage` / `RPC_Damage` blocked while `Player.IsSleeping()` plus a `2s` wake-up grace window).

## 1.0.24
- Added `SleepAdvancesPowerCooldown` (`1_ForsakenPower`, enabled by default): sleeping decreases remaining Forsaken Power cooldown by the skipped overnight duration (syncs seamlessly with `ServerSleepTimeSkip` multipliers without double-counting).

## 1.0.23
- Updated `Skill Recovery & Peak` demo GIF to show leveling up `Run` while running followed by opening the Skills menu showing the personal `max` level, and tagged package with `AI Generated` on Thunderstore.

## 1.0.22
- Updated `icon.png` to remove outer target circles.

## 1.0.21
- Added `Auto Re-equip After Swim` demo GIF to `README.md`.

## 1.0.20
- Fixed Skill Recovery & Peak so temporary skill buffs (such as Forsaken powers) no longer inflate your tracked personal peak skill level.

## 1.0.19
- Snapped clamped DoT survival HP to exact `MinimumHP` (`1.0`) post-damage so floating-point rounding doesn't display `2` on the HUD.

## 1.0.18
- Fixed Status DoT Survival so a second Poison or Burning hit applied after reaching 1 HP (`MinimumHP`) is lethal on subsequent DoT ticks instead of remaining clamped.

## 1.0.17
- Renamed `## Screenshots` section to `## Demos` in `README.md`.

## 1.0.16
- Improved Attack Animation Cancel: immediately snaps `Animator` to `Movement` and engages `blocking` state on block-cancel instead of blending slowly, plus updated `attack_cancel.gif` to show mid-swing cancel into Block.

## 1.0.15
- Updated `README.md` with sunny open-terrain action GIFs for all visual features (`Forsaken Power Selector`, `Attack Animation Cancel`, `Status DoT Survival`, `Skill Recovery & Peak`).

## 1.0.14
- Added `Attack Animation Cancel` GIF and `Status DoT Survival` screenshot to `README.md`.

## 1.0.13
- Labeled screenshots by feature in `README.md`.

## 1.0.12
- Moved all screenshots into a dedicated `## Screenshots` section below the description in `README.md`.

## 1.0.11
- Added link to `wwwubster's Client-Side QoL Pack` in `README.md`.

## 1.0.10
- Changed `ProtectFreezing` default to `false` so Freezing death is enabled by default (can still be enabled in config).

## 1.0.9
- Fixed Attack Animation Cancel: calls `Attack.Abort()` instead of `Stop()`, crossfades `m_animator` out of the attack state (`Movement`), and patches `Humanoid.InAttack` with a `0.35s` cancel grace window (reset on `StartAttack`).

## 1.0.8
- Fixed Status DoT Survival so direct poison/elemental hits from enemies can still kill you; only status-effect DoT ticks (`SE_Poison`, `SE_Burning`, `SE_Smoke`, `SE_Frost` with no attacker) are clamped at 1 HP.

## 1.0.7
- Updated Skill Recovery display in the Skills dialog to show `# (#)` with a clear space instead of `(Peak #)`.
- Updated README screenshots (1080p dev character, spoiler-free blurred ability preview).

## 1.0.4
- Added `CHANGELOG.md` to package.

## 1.0.3
- Switched plugin GUID and config name to `com.wwwubster.gameplayandcombatqol`.

## 1.0.2
- Added procedural shield & crossed-swords logo and GitHub repository URL.

## 1.0.0
- Initial release combining Forsaken Power Selector (no spoilers + encumbered/no-stamina activation), Attack Animation Cancel, Auto Re-equip After Swim, Status DoT Survival (`1 HP` floor), and Skill Recovery & Peak (`3x` XP + Skills UI peak display).
