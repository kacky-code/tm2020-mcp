# Openplanet notes

Openplanet, ManiaScript and editor knowledge lives in the vault (`kacky-code/vault`):

- `openplanet/` for measured editor behaviour, AngelScript traps, the inventory and items
- `openplanet/raw/op-tm-api-docs/` for the full engine class dump
- `maniascript/Map Editor Plugins.md` for the editor plugin API

This file keeps only what the bridge itself measured and the vault does not hold yet. Move a
note to the vault once it is confirmed there.

## Measured by the bridge, 2026-08-28

A start, straight and finish were placed at x=24, z=24..22 and the map was saved.

- `GetBlockModelFromName` returns null for an unknown name and does not throw. A typo in a
  block name looks like a placement that quietly did nothing, so `POST /map/blocks` reports
  per-block failures.
- `PlaceBlock` returning true means the block fit in the cell, never that the road connects.
  The first track placed this way was fully reversed and still reported three successes.
- Ground level in a `48x48Screen155Day` map is y=9. The bridge finds it with an upward
  `CanPlaceBlock` scan when a request passes a negative y.
- `SaveMap` returns void and completes asynchronously. Its file name is relative to the user
  Maps folder and creates missing subfolders.
- After `SaveMap` on a new map, `MapName` stayed `"Unnamed"`.

## Measured by the bridge, 2026-12-12

- `SaveMap` renames the map. Saving an open map as `MCP/bridge-check.Map.Gbx` set its
  `MapName` to `bridge-check`. The 2026-08-28 "Unnamed" result does not hold in general.
- `AutoSave` (`POST /save`) writes no file under `Documents/Trackmania`, though the bridge
  reports `saved`. To read a map back, save it with `POST /map/save`.
- The bridge needs Openplanet's signature mode set to Developer. In the default mode the log
  shows `Plugin is not suitable for the current signature mode.` and nothing listens.

## Open

- The bridge treats a non-empty `MapFileName` as "saved". On a map opened with `/map/open` that
  is true before the save finishes. The vault's pattern waits on `IsEditorReadyForRequest`.
- The upward ground scan stops at y=40, and a grid cell always holds the terrain block, so
  `remove_map_block` without a y probably fails above ground. Kacky maps reach y=246.
- `ArticlePtr` from a placed block to its inventory article, and `GetCollectorNod` before an
  article loads, are still unmeasured.
