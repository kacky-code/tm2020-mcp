---
description: "Reading and writing TM2020 maps with GBX.NET: the client-free reader, grid conventions measured from real maps, corpus indexes, motifs and generated routes."
paths:
  - "src/Tm2020Mcp/Maps/**"
  - "tests/Tm2020Mcp.Tests/Maps/**"
  - "docs/tm2020-map-geometry.md"
  - "docs/blueprint/**"
globs: "src/Tm2020Mcp/Maps/**, tests/Tm2020Mcp.Tests/Maps/**, docs/tm2020-map-geometry.md, docs/blueprint/**"
trigger: glob
---

# Maps and GBX

`src/Tm2020Mcp/Maps/` reads saved maps with GBX.NET and builds block layouts for the editor.

## The reader stays client-free

- The reader must never need a running game or the bridge. That is what makes it an oracle for
  what the editor produced.
- `MapBlock` flattens the GBX.NET types on purpose, so the analysis and the track verifier are
  tested without map files. No corpus is committed.
- GBX.NET stays at the version KackyGG pins (2.5.0 today, in KackyGG's map-tool). Bump both together.

## Grid conventions are measured

- The direction-to-axis mapping, ground level and block names are measured from real maps and
  recorded in `docs/tm2020-map-geometry.md`. Change a convention there, not in the builder.
- Re-measure rather than reason about it. `PlaceBlock` reports whether a block fits, never whether
  the road connects, so a reversed track looks like a clean success.
- Grid y=8 is world y=0 (74,675 items in KR1-KR7). Start and finish come from the waypoint tag; the
  name suffix is only a fallback, so a spawn placed as an item still counts.
- `RoadTechFinish North -> -Z` is the side the road arrives from, the reverse of the forward vector.
  This repo has placed a finish backwards once.

## Corpus indexes

- `CorpusIndex` and `MapStructure` turn parsed maps into per-edition and per-map facts.
  `index_map_corpus` takes a folder with one subfolder per edition.
- Pass the No Stadium base maps when you index. Their blocks count as canvas (terrain fill), not as
  route vocabulary. A mapper's own copy of a ground remover is not in any base map, so it still
  counts as route vocabulary.
- Corpus indexes list other mappers' maps. They stay local, like the maps (`.gitignore`).
- KackyGG's `tools/MapAnalysis/kr-maps.csv` lists all 525 KR map files with public URLs. Rebuild
  the corpus folder from it.

## Moving items

- A moving item is an embedded custom item whose entity is a prefab, often nested, holding a
  kinematic `CPlugDynaObjectModel` and an `NPlugDyna_SKinematicConstraint` as an entity **model**
  (not as params). `ItemMotionReader` walks the prefabs and flattens the constraint into
  `ItemMotion`: a slide along `TransAxis` from `TransMin` to `TransMax` and a spin around `RotAxis`
  between two angles, each a list of steps (ease, reverse, duration).
- A placed item names its model as `Folder\Name.Item.Gbx`; the embedded zip holds it at
  `Items/Folder/Name.Item.Gbx`.
- A constraint with both ranges empty is kinematic but still. `MapSummary` counts it apart from the
  movers: KR7 #525 has 94 movers and 2,827 still kinematic items.
- `AnimPhaseOffset` on the placed item shifts the start of its motion in eighths (`One8th`…).

## Generation

- `RouteBuilder` chains blocks whose learned shapes fit (`block-connections.json`, learned at
  variant 0 with `keepRatio` around 0.35). `TrackVerifier` checks a road route end to end.
- An adjacency walk cannot validate a hand-built Kacky map: the gaps between platforms are the
  design. Generated grid tracks are verifiable here; whether a Kacky jump lands is not. A person
  drives and validates every generated Kacky map.
- Multi-cell blocks are not rotated correctly yet, because a map file does not record block sizes.

## Writing a new map (`MapComposer`, tool `write_map`)

- A new map starts from a base map (an empty canvas such as a No Stadium base) and takes the spawn
  block, the free finish pieces and every item model from a donor map. The base and the donor are
  never modified.
- An item's `BlockUnitCoord` is its grid cell: x/32, y/8 + 8, z/32. The embedded zip holds the base
  map's own entries plus `Items/<model path>` for each model used; GBX.NET rebuilds the header's
  embedded item list on save.
- Each placed copy is a `DeepClone()` of the donor node. GBX.NET 2.5.0 marks it experimental
  (`GBXNET10001`, suppressed only in `Compose`); after a GBX.NET bump, rerun a write round trip.
- Proven in the game on 2026-12-12 with KR7 #497's movers (opened in 17 frames, platforms moved).
  The code was round-tripped against KackyGG's koempi-moving-lab and KR7 #525 fixtures, not
  reopened in the game; do that after changing the composer.
