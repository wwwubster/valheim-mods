# Auto Portal Pins

Automatically adds, labels, updates, and removes Portal pins (`Icon4`) on your Valheim map while preventing base clutter.

## Features
- **Auto-pins & auto-labels**: Portals are automatically pinned on your map with their tag name, and updated immediately if you rename a portal.
- **Removes when destroyed**: Dismantling or breaking a portal removes its pin (or updates the hub count), while walking out of range keeps your explored map pins intact.
- **Base anti-clutter clustering**: Portals within `ClusterRadius` (default `25m`) are merged into a single clean pin (`tag1, tag2` up to 2 portals, or `Portal Hub (N)` for larger bases).
- **100% client-side**: Configurable via `BepInEx/config/com.wwwubster.autoportalpins.cfg`.
