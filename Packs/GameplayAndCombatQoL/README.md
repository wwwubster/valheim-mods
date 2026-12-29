# Gameplay And Combat QoL

> *Part of **[wwwubster's Client-Side QoL Pack](https://thunderstore.io/c/valheim/p/wwwubster/wwwubsters_Client_Side_QoL_Pack/)**.*

100% client-side Valheim gameplay & combat QoL pack combining 14 modules (all toggleable in `BepInEx/config/com.wwwubster.gameplayandcombatqol.cfg`):

- **Forsaken Power Selector**: Switch unlocked Forsaken Powers from your inventory (no spoilers), activate even when encumbered or out of stamina, and automatically decrease your remaining Forsaken Power cooldown by the skipped overnight duration when sleeping.
- **Attack Animation Cancel**: Cancel an attack swing mid-animation with Block, Dodge, Jump, or a custom hotkey.
- **Auto Re-equip After Swim**: Restores drawn hand items automatically when exiting deep water.
- **Status DoT Survival**: Clamps Poison, Burning, and Smoke DoT ticks at 1 HP so they never kill you (Freezing death remains enabled by default; configurable).
- **Skill Recovery & Peak**: Tracks each skill's greatest ever level, boosts XP (`3x`) until recovered, and displays your peak in the Skills menu.
- **Floating Items**: Makes every dropped item float on water instead of sinking.
- **Dodge Roll Fall Avoidance**: Dodge rolling on landing eliminates fall damage up to `14m` and reduces damage for higher falls, with a `1.0s` mid-air dodge input buffer, early roll start (`0.75m` above ground by default), and slope-hugging downhill dodge rolls.
- **Staged Crossbow Reload**: Saves crossbow reload progress in ratchet stages (`3` stages by default) so interrupting a reload (dodge, sprint, block, weapon swap) resumes from the last reached stage, and keeps loaded crossbows loaded when holstered (`KeepLoadedBoltOnHolster`).
- **Retrievable Arrows**: Arrows and bolts have a configurable chance (`50%` default) to drop on the ground when landing, or drop from enemies on death scaled by `RecoveryChance * numArrows` hit.
- **Bow Out-of-Stamina Auto-Fire**: Running out of stamina while drawing a bow fires the arrow at your current draw amount instead of canceling the shot.
- **Auto-Equip Shield (VR-Safe)**: Automatically equips your last manually used (or highest block-power) shield whenever you equip a one-handed combat weapon with an empty left hand. Zero Jötunn dependency and no middle-click hooks.
- **Stop, Drop, and Roll**: Dodge rolling smothers player burning similarly to water, with variability based on how recently you were lit on fire and how much fire damage remains. Older burns (`>= 3s`) extinguish in one roll; fresh or heavy burns take multiple rolls.
- **Boosted Cape Wind & Movement**: Amplifies Valheim's built-in cape cloth physics (`UnityEngine.Cloth` and `MagicaClothV2`) so capes billow noticeably in everyday ambient breezes (dampened indoors) and trail more strongly during movement (running, sprinting, jumping, falling).
- **Realistic Projectile Physics**: Arrows, crossbow bolts, and grappling hooks fire faster initially and decelerate naturally with gravity and quadratic air friction. Grappling hooks fly longer, droop/slack past `1.4s` or near max reach, and fail cleanly when stretched too long.

## Demos

### Forsaken Power Selector
![Forsaken Power Selector](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/forsaken_power_selector.gif)

### Attack Animation Cancel
![Attack Animation Cancel](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/attack_cancel.gif)

### Auto Re-equip After Swim
![Auto Re-equip After Swim](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/auto_reequip_swim.gif)

### Status DoT Survival
![Status DoT Survival](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/status_dot_survival.gif)

### Skill Recovery & Peak
![Skill Recovery and Peak](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/skill_recovery_peak.gif)

### Floating Items
![Floating Items](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/floating_items.gif)

### Dodge Roll Fall Avoidance
![Dodge Roll Fall Avoidance](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/dodge_roll_fall.gif)

### Staged Crossbow Reload
![Staged Crossbow Reload](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/staged_crossbow_reload.gif)

### Retrievable Arrows
![Retrievable Arrows](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/retrievable_arrows.gif)

### Bow Out-of-Stamina Auto-Fire
![Bow Out-of-Stamina Auto-Fire](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/bow_out_of_stamina_fire.gif)

### Auto-Equip Shield (VR-Safe)
![Auto-Equip Shield](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/auto_equip_shield.gif)

### Stop, Drop, and Roll
![Stop, Drop, and Roll](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/gcq_stop_drop_roll.gif)

### Boosted Cape Wind & Movement
![Boosted Cape Wind and Movement](https://raw.githubusercontent.com/wwwubster/valheim-mods/main/docs/screenshots/gcq_wind_blown_capes.gif)
