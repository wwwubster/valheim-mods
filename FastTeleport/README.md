# Fast Teleport

Speeds up Valheim portal teleportation 100% client-side by removing the hardcoded artificial wait timers in `Player.UpdateTeleport`:

- Reduces the initial **2.0s** fade-out delay to **0.15s** (`MinFadeDelay`).
- Reduces the **8.0s** forced minimum wait on distant teleports to **0.25s** (`MinDistantWait`), so teleporting finishes the moment `ZNetScene.IsAreaReady` and `ZoneSystem.FindFloor` are ready.
- Configurable via `BepInEx/config/com.wwwubster.fastteleport.cfg`.
