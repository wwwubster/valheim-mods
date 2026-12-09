# Never Die From Poison (or Other Status DoTs)

Prevents damage-over-time status effects (`Poisoned`, `Burning`, `Freezing`, `Smoke`) from killing you in Valheim. They can bring your health down to 1 HP, but never lower.

## Features
- Clamps status effect DoT ticks (`HitType.Poisoned`, `HitType.Burning`, `HitType.Freezing`, `HitType.Smoke`) so your HP never drops below `MinimumHP` (default `1`).
- 100% client-side.
- Each status effect can be toggled individually in `BepInEx/config/com.wwwubster.poisonsurvival.cfg`.
