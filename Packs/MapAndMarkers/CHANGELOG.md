# Changelog

## 1.0.28
- Fixed remote player icons glitching/flickering between source and destination portals after teleporting:
  - Stopped reading stale out-of-zone `ZDOMan.GetZDO(characterID)` positions (which freeze at the departure portal once a remote player leaves your ZDO interest area) and instead snap `m_playerPins` directly to `ZNet.PlayerInfo.m_position` on `>50m` jumps while setting `m_pinUpdateRequired = true`.
  - Updated `ResolveLivePlayerPosition` (used by Map Quick Jump) to only use loaded nearby `Player` transforms when they agree with `info.m_position`, otherwise falling back to `info.m_position`.

## 1.0.27
- Updated Thunderstore package description and README to reflect all 7 current modules and added Map Quick Jump + Portal Tag Dropdown demo GIFs.

## 1.0.26
- Fixed **`PortalTagDropdown`** frame-0 layout clipping and added loaded `TeleportWorld` overlay so newly placed/renamed portals appear immediately.
- Fixed **`PortalMapPreview`** to render with Valheim's real `Minimap.m_mapImageSmall.material` shader (authentic shaded biome terrain + fog-of-war instead of raw biome mask) and tightened preview zoom (~2.5x closer).

## 1.0.25
- Added **Portal Tag Dropdown** (`7_PortalDropdown.Enabled`, default `true`): 100% client-side (not required for other players) clickable dropdown of existing world portal tags directly beneath the portal rename box, sorted with unpaired portals `(1)` first.
- Added **Portal Map Preview** (`7_PortalDropdown.ShowMapPreview`, default `true`): hovering any portal tag row shows a compact mini-map window beside the dropdown centered on the destination portal (respects explored fog-of-war so unexplored areas stay hidden).

## 1.0.24
- Fixed **Auto Portal Pins** stale removals and missing remote portals:
  - Rebuilt `PortalPinManager.SyncActivePortals()` to read **all portals world-wide** from `ZDOMan.instance.GetPortalList()` (overlaying loaded `TeleportWorld`s for instant local edits) and poll every `3s` — portals placed, renamed, or destroyed by other players anywhere on the map now sync automatically.
  - Auto-portal pins now use **`save: false`** and prune any managed pin whose cluster no longer exists, preventing deleted portals from leaving zombie pins across sessions.

## 1.0.23
- Fixed inaccurate player locations during long-distance teleports:
  - Added `ResolveLivePlayerPosition` using `ZDOMan.GetZDO(info.m_characterID).GetPosition()` (strictly respecting `m_publicPosition`) for instant, un-lagged positions in both **`MapQuickJump`** and **`Minimap.UpdatePlayerPins`** (snaps pin when drift `> 50m`).
  - Skipped `MapQuickJumpManager.TickRecord()` while `Player.IsTeleporting()` so intermediate teleport positions are never recorded.

## 1.0.22
- Added **Map Quick Jump** (`6_MapQuickJump`, default `true`): compact **`Jump: ▾`** button under `TextModeBtn` on the large map to instantly pan/center the map onto **yourself**, **online players** (respects public position privacy), or **recent locations** (auto-recorded on travel & teleport).

## 1.0.21
- Added **Sight-Based Mapping** (`5_SightMapping.Enabled`, `MaxRange = 400`, `FieldOfView = 100`, `RayCount = 15`): reveals terrain and ocean in your forward camera cone as far as you have clear line-of-sight (blocked by mountains/hills, cliffs, interiors, and dense fog/mist).
- Added live **Cart Pins** (`CartPinsEnabled`, `CartPinIcon`) alongside Ship Pins: carts (`Vagon`) are automatically pinned on the map, updated live as you pull them, and removed when destroyed or dismantled.
- Fixed leftover ghost pins on boats/carts by updating `PinData.m_pos` in-place, tracking `ZDOID` destruction via `ZDOMan.HandleDestroyedZDO` (including remote/unloaded destructions), widening re-attach radius to `60m`, and deduplicating nearby matching pins.

## 1.0.20
- Tagged package with `AI Generated` on Thunderstore.

## 1.0.19
- Updated `icon.png` to remove outer target circles.

## 1.0.18
- Removed redundant marker visibility eye toggles and `Map Visuals` panel (vanilla right-click already toggles pin types); kept only the compact `Text` mode toggle button in the top-left of the large map.

## 1.0.17
- Moved the `Map Visuals` menu to the top-left corner of the large map so it no longer covers the Biome name or right-side pin icons.

## 1.0.16
- Renamed `## Screenshots` section to `## Demos` in `README.md`.

## 1.0.15
- Moved the map marker eye toggle badge into the top-left corner of each map icon.

## 1.0.14
- Updated `README.md` preview to an action GIF in sunny open terrain without Hugin.

## 1.0.13
- Labeled screenshots by feature in `README.md`.

## 1.0.12
- Added `## Screenshots` section header below description in `README.md`.

## 1.0.11
- Added link to `wwwubster's Client-Side QoL Pack` in `README.md`.

## 1.0.10
- Removed the `Only` buttons; clicking an eye toggles that marker category between visible and hidden, and double-clicking an eye hides all other marker categories.

## 1.0.9
- Moved eye / crossed-eye and `Only` visibility controls directly next to Valheim's existing right-side map pin icons (`Death`, `Boss`, `Fire`, `House`, `Hammer`, `Dot`, `Portal`).
- Kept a compact top-right panel for `Text` mode, `All`/`None`, and the remaining markers (`Bed`, `Player`, `Quest`), with zoomed-in spoiler-free screenshot.

## 1.0.8
- Replaced marker text labels in the Map Visuals panel with a compact icon + eye / crossed-eye toggle and `Only` button (138px wide, zero text clutter).
- Moved screenshot below description in `README.md`.

## 1.0.7
- Removed progression spoilers from `README.md` and renamed `Hildir` filter label to `Quest`.
- Embedded in-game screenshot in `README.md`.

## 1.0.6
- Fixed `MapVisualsBody` vertical layout (`childControlHeight = true` + explicit row heights) so all 10 marker rows (`Fire` through `Hildir`) fit compactly inside the map panel without overflowing off the bottom.

## 1.0.5
- Added `CHANGELOG.md` to package.

## 1.0.4
- Switched plugin GUID and config name to `com.wwwubster.mapandmarkers`.

## 1.0.3
- Added procedural compass-rose logo and GitHub repository URL.

## 1.0.2
- Fixed Map Visuals UI labels by cloning `Minimap.m_biomeNameLarge`'s `TextMeshProUGUI` instead of creating a raw TMP object.

## 1.0.0
- Initial release combining Map Visuals, Cross Death Pin (with past-death greying), Auto Portal Pins (with base clustering), and Ship Location Pins.
