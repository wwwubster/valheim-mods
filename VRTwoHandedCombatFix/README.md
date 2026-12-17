# VR Two-Handed Combat Fix

Standalone companion fix for **ValheimVR (`hhliow/vhvr-mod`)** — separate from QoL packs.

## Features (Configurable in `BepInEx/config/com.wwwubster.vrtwohandedcombatfix.cfg`)

- **Forgiving Two-Handed Grip**: Widens two-handed entry angle (`82°` vs `60°`) and shaft reach (`0.55m` / `75%` of weapon length) so grabbing **two-handed swords**, battleaxes, polearms, sledges, and crossbows feels natural.
- **Crossbow Stabilization**: Keeps foregrip orientation locked to your dominant hand behind and smooths two-handed aim jitter (`AimSmoothing = 34`).
- **Fists & Dual-Wield Punching**: Lowers bare-hand punch speed gate (`1.35 m/s` vs `3.0 m/s`), widens punch angle (`70°` vs `30°`) so hooks/uppercuts register reliably, and scales dual-wield swing thresholds (`0.72x`).
- **Saints & Sinners Swinging (Less Heft)**: Adds spring-damped physical follow inertia (`HeftScale = 1.0`, lighter than S&S so 2H weapons stay crisp), angular tip arc momentum, and a `0.10s` rolling peak swing window so smooth two-handed arcs connect cleanly.
