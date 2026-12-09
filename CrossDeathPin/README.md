# Cross Death Pin

Automatically crosses out your death marker pin on the map/minimap when you recover all items from your headstone (or interact with an empty headstone), and greys out past death markers.

## Features
- **Auto-cross on clear**: Crosses out the matching death marker (`PinData.m_checked = true`) when you take all items, drag out the last item, or interact with an empty headstone.
- **Grey out past deaths**: Keeps only your latest unrecovered death marker bright white; older and crossed-out death markers are tinted grey like secondary markers.
- **100% client-side**: Configurable via `BepInEx/config/com.wwwubster.crossdeathpin.cfg` (`MaxSearchRadius`, `GreyOutPastDeaths`).
