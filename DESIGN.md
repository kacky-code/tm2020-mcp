# TM2020 MCP Design

## Product Shape

`tm2020-mcp` is a local workbench for building Trackmania 2020 Kacky maps. It learns what
real Kacky maps are made of from their `.Map.Gbx` files, and it places blocks in the map editor
through the OpenPlanet bridge. Kontrol already controls the servers; this repo never duplicates
it.

## Design Principles

- **Learn from files first.** Everything that can be answered from a map file is answered
  with GBX.NET and needs no running game. The bridge is for placing, not for learning.
- **Measured, not assumed.** A grid convention or corpus fact comes from parsing real maps,
  with the sample size, and goes into `docs/tm2020-map-geometry.md`. Editor and engine
  behaviour goes into the vault (`openplanet/`), marked measured, documented or open.
- **No map files in git.** Corpora and indexes stay local: the maps belong to their mappers,
  and the repo is public.
- **Local first.** The bridge listens on localhost only.
- **Small surfaces.** Narrow MCP tools with clear inputs and readable outputs.

## Core Workflows

### Learn from a corpus

`index_map_corpus` reads a folder of maps, one subfolder per edition (KR1 to KR7), and reports
per edition: block and item vocabulary, spawn and finish placement, spawn-to-finish distance,
height drop, map height and author time. Base maps mark terrain fill as canvas. The JSON index
keeps every map's facts, so each summary traces back to the maps behind it.

### Learn shapes and motifs

`learn_map_block_connections` and `learn_map_motif` measure block shapes and multi-block
structures (loops, reset runs) around an anchor block.

### Place in the editor

`create_map`, `stamp_map_motif` and `remove_map_block` drive the running editor through the
bridge. `write_free_blocks` writes free blocks into a map file directly.

## Known Limits

- Nothing models the car. No tool can say whether a jump lands, so a placed or generated map
  needs a human playtest.
- A map file does not record block sizes, so multi-cell blocks are not rotated correctly yet.
- Ground removers that mappers copied under their own paths are not recognised as canvas.

## Non-Goals

- Replacing Kontrol.
- Hosting public services.
- ManiaLink, HUD or chat tooling. Those left this repo in 2026-12.

## Validation Contract

Every behaviour change starts with a failing test. Before pushing:

```bash
dotnet build
dotnet test --no-build
```

For AngelScript/OpenPlanet changes, also reload the plugin in OpenPlanet when a running
Trackmania client is available.
