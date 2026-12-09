# Skill Recovery & Peak

Tracks your highest ever level for each skill, boosts XP gain when recovering lost levels after death, and shows your greatest level in the Skills window whenever you're below it.

## Features
- **Faster Recovery XP**: Any skill below its all-time peak gains `3x` XP (configurable via `RecoveryXPMultiplier`) until you're back to where you were.
- **Peak Display**: In the Skills window, any skill below its peak displays `<current> (Peak <max>)` and shows the recovery bonus in its tooltip.
- **Character-saved & 100% client-side**: Stored in `Player.m_customData` inside your character save file.
