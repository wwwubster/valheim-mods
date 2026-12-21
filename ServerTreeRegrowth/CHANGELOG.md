# Changelog

## 1.0.4
- Updated Thunderstore package description with exact current default timings (`1.5s` stump removal, `2.5s` sapling replant, `50m` sapling-less regrowth, `20m` base protection).

## 1.0.3
- Fixed tree replanting when trees are knocked down: added `AutoRemoveStump` (enabled by default, `1.5s` delay) so knocking down a live tree automatically removes the leftover stump and plants the matching vanilla sapling (`2.5s` delay) or schedules the `50m` world-clock regrowth timer for sapling-less biome trees.

## 1.0.2
- Added `Automatic Sapling & Stump Regrowth` demo GIF to `README.md` and tagged package with `AI Generated` on Thunderstore.

## 1.0.1
- Updated `icon.png` to remove outer target circles.

## 1.0.0
- Initial 100% server-side release: automatic vanilla sapling replanting when stumps are cleared, persistent world-clock regrowth timer for sapling-less biome stumps, distant-zone ZDO support, and player-base area protection.
