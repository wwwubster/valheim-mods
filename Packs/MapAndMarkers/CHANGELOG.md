# Changelog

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
