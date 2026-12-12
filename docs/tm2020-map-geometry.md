# TM2020 Map Geometry

What the block grid actually means, measured from real maps rather than inferred from the
API. This is the single place these conventions are encoded; `src/Tm2020Mcp/Maps/DummyTrackBuilder.cs`
applies them and cites this file.

Last reviewed: 2026-12-12

## Why measured

The editor API cannot answer these questions. `PlaceBlock` returns whether a block *fits* in
a cell, never whether the road *connects*, so a fully reversed track reports four successful
placements and looks like success in every log. Three placement attempts driven by reasoning
about "North" produced three wrong tracks; parsing maps that humans built settled it in one
pass.

## Method

[GBX.NET](https://github.com/BigBang1112/gbx-net) 2.4.4 (`Gbx.ParseNode<CGameCtnChallenge>`,
with `Gbx.LZO = new Lzo()` — the body is LZO-compressed and parsing fails without it).

Corpus:

- 450 Kacky Reloaded maps (KR1-KR6), grid-built, 1,349 `RoadTechStraight` and 256
  `RoadTechStart`/`RoadTechFinish` blocks.
- 50 official campaign maps (Spring 2026, Summer 2026). **These turned out not to answer the
  question**: their racing lines are built from *free blocks* (92 of 96 road-ish blocks in one
  sampled map), which carry an absolute position and rotation instead of a grid coord and a
  cardinal direction. Useful for terrain and deco vocabulary, not for grid conventions.

For each block the analysis asks which neighbouring cell holds another road block, grouped by
the block's stored `Direction`. A start or finish has exactly one road exit, so its neighbour
reveals the forward vector including sign; a straight is symmetric and reveals only the axis.

## Direction to world vector

`CGameEditorPluginMap::ECardinalDirections` is a rotation index, not a compass bearing. For
the `RoadTech` family, forward is:

| `dir` | Forward | Start: road sits at | Finish: road arrives from |
| --- | --- | --- | --- |
| `North` | **+Z** | +Z (15 cases, 0 at -Z) | -Z (10) |
| `South` | **-Z** | -Z (17, 0 at +Z) | +Z (12) |
| `East` | **-X** | -X (37, 0 at +X) | +X (17) |
| `West` | **+X** | +X (19, 0 at -X) | -X (9) |

Straight-block chaining agrees on the axis and is far better sampled: `North` n=305 chains
161/159 along ±Z with **zero** along ±X; `East` n=329 chains 163/167 along ±X.

Two traps in that table:

- `North` is `+Z`. The intuitive reading — north as "up the map", decreasing Z — is backwards.
- `East` is `-X` and `West` is `+X`, mirrored from what the names suggest. Getting the axis
  right and the sign wrong yields a start block facing away from its own track, which is
  what a wrong dummy map looks like.

## Rotation is per model, not global

Two block models with the same `dir` do not necessarily point the same way. Measured on the
campaign corpus:

| Block | `North`/`South` chain along | `East`/`West` chain along |
| --- | --- | --- |
| `DecoWallSlope2Straight` | Z | X |
| `PlatformTechWallStraight` | Z | X |
| `WaterGrassZoneStraight` | Z | X |
| `SnowRoadPillarStraight` | Z | X |
| `StandStraight` | **X** | **Z** |
| `DecoHillSlope2Straight` | **X** | **Z** |

`StandStraight` (grandstands) and `DecoHillSlope2Straight` are rotated 90 degrees from the
road-aligned families. So the table above is a fact about `RoadTech*`, not a global rule:
verify any new block family against the corpus before assuming it follows.

## Grid to world

Measured 2026-12-12 over the KR1-KR7 corpus (525 maps): of 131,034 items snapped onto a grid
block, 74,675 sit exactly 8 levels below the block's grid y once their world y is divided by
8; the rest sit higher, on top of the block. So:

```
world x = 32 * grid x
world y = 8 * (grid y - 8)
world z = 32 * grid z
```

Grid y=8 is world y=0, and ground level y=9 is world y=8. `MapBlock.WorldPosition`,
`MapBlock.GridCell` and `FreeBlockPlacement.AtCell` apply this. Before 2026-12-12 they left out
the offset, so any free-block position derived from a grid cell before then sits 64 units too
high.

## Waypoints

A block or item is a spawn, checkpoint or finish when its `WaypointSpecialProperty.Tag` says
so: `Spawn`, `Checkpoint`, `LinkedCheckpoint`, `Goal` or `StartFinish`. The name suffix is only
a fallback for blocks without a tag. In KR1-KR7:

| Tag | on blocks | on items |
| --- | --- | --- |
| Spawn | 435 | 90 |
| Goal | 7,135 | 388 |
| Checkpoint | 19 | 8 |
| LinkedCheckpoint | 13 | 15 |
| StartFinish | 1 | 0 |

Every map has exactly one spawn, and 90 of them place it as an item. A finish is usually a
gate built from several pieces (`GateExpandableFinish` side by side), so `MapStructure` merges
pieces within 64 units into one finish. 106 maps still show more than one finish cluster, up
to 40. Whether those are separate finishes or gates wider than 64 units is open.

## Other measured facts

- **Ground level is y=9** (world y=8) in a `48x48Screen155Day` map. The bridge does not hardcode it: a
  negative `y` in `POST /map/blocks` triggers an upward `CanPlaceBlock` scan, which found 9
  on its own and will keep working if another decoration differs.
- `RoadTechStart`, `RoadTechStraight` and `RoadTechFinish` are valid TM2020 Stadium block
  names, placed at `variant=0 sub=0`.
- `SaveMap("MCP/dummy.Map.Gbx")` writes `Documents/Trackmania/Maps/MCP/dummy.Map.Gbx` and
  creates missing subdirectories. The map's internal `MapName` stays `Unnamed`; file name and
  map name are separate.

## What the corpus says about Kacky maps

### KR1-KR7, measured 2026-12-12

`index_map_corpus` over the 525 maps of KR1-KR7 (75 each), with the No Stadium base maps as
canvas. Canvas blocks are terrain fill found in a base map (ground removers, water fill); grid
blocks below exclude them. Medians per map; distances and heights in world units.

| | KR1 | KR2 | KR3 | KR4 | KR5 | KR6 | KR7 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Grid blocks | 207 | 464 | 707 | 967 | 707 | 953 | 1,252 |
| Canvas blocks | 111 | 188 | 288 | 266 | 123 | 474 | 724 |
| Free blocks | 17 | 40 | 98 | 193 | 114 | 283 | 189 |
| Items | 71 | 189 | 364 | 770 | 402 | 543 | 783 |
| Custom items (total) | 0 | 846 | 3,460 | 8,857 | 13,297 | 6,749 | 32,829 |
| Spawn placed as an item | 0 | 4 | 10 | 6 | 18 | 25 | 27 |
| Maps with checkpoints | 10 | 2 | 1 | 3 | 4 | 2 | 4 |
| Spawn to nearest finish | 514 | 577 | 573 | 605 | 395 | 539 | 662 |
| Map height | 184 | 230 | 240 | 242 | 240 | 273 | 307 |
| Author time (s) | 21.0 | 21.1 | 21.4 | 21.4 | 18.7 | 22.1 | 22.1 |

The maps grow every edition: KR7 places six times the grid blocks of KR1, eleven times the
items, and spawns on an item in over a third of its maps. The author time stays near 21 s
throughout. Checkpoints are rare.

Route vocabulary, once canvas is removed, is platforms, structure and special gates:
`PlatformBase`, `DecoWallBase`, `StructureBase`, `StructureSupportDeadend`,
`StructurePillar`, `PlatformPlasticWallStraight4`, `GateExpandableSpecialReset` (KR5) and
`GateExpandableSpecialNoEngine` (KR7, 24 maps). Stock items are mostly lights (`ShowLights`,
`LightCube2m`, `LightTubeBig*`) and trees.

A mapper's own copy of a ground remover (`GrassRemover2`, `BLOCKS\GrassRemover`,
`TrenchGroundRemover`) is not in any base map, so it still counts as route vocabulary.

### The earlier 450-map corpus

Measured 2026-08 over 450 KR maps that are no longer on disk. Grid blocks here include
canvas:

| | |
| --- | --- |
| Grid blocks per map | min 0, median 1,290, max 45,534 |
| Free blocks per map | min 0, median 94, max 8,702 |
| Decoration | `48x48Day` (245), `48x48Screen155Day` (66), `48x48Sunrise` (24), `48x48Sunset` (15) |
| Map size | `<48, 40, 48>`, with a handful at `<48, 255, 48>` and one `<128, 128, 128>` |
| Road-block height | y from 4 to 246, median 19 |
| Maps with a grid start block | 174 of 450; the other 276 place the start as a free block |

The vocabulary is not road at all. The most-used blocks are `PlatformBase` (28,738),
`DecoPlatformBase` (24,014), `DecoPlatformIceBase` (15,305) and
`PlatformPlasticWallStraight4` (12,276). `RoadTechStraight` appears 1,476 times, in 102 maps.
A Kacky map is a platform gauntlet, not a track.

### Why an adjacency walk cannot validate one

Of the 174 maps with a grid start, the connection-model walk completes **0**. The dominant
failure is "next cell empty", 144 times. That is not a bug in the walker: **the gaps are the
design**. A Kacky route jumps between platforms, so grid adjacency stops describing it as
soon as the car leaves the ground. Validating one needs a physics model of the car, which
nothing in this repo has.

So the honest split:

- Generated grid tracks: verifiable here, end to end, without opening the game.
- Hand-built Kacky maps: not verifiable here. Reading their blocks, vocabulary and
  statistics works fine; judging whether a jump lands does not.

### Flights measured from ghosts

Ghosts record the car every 50 ms with its ground contact, so where a car flies is read, not
guessed (`read_ghost_flights`). Fitting a parabola to the heights of each flight gives the gravity
it followed. Over 490 human ghosts on 48 maps (the tmanitcheat corpus without its TAS runs: official
top 10s on Kacky maps and Kacky dev-server PBs), 2026-12-12, free and landed flights of at least
300 ms:

| Flight | Fitted gravity | Sample |
| --- | --- | --- |
| Free, open air (the normal regime) | 24.5 to 25.3 m/s² (median about 24.8, about 2.5 g) | most flights on nearly every map |
| Free, a second regime | 37 to 40 m/s² | two maps, one of them KR7 #460; probably another car, not confirmed |
| Free, in water | 2 to 7 m/s² | a few maps |
| Ceiling or wall contact without ground contact | no fit | common in KR7 |
| Reactor boost | negative | |

A first reading of the KackyGG fixtures called 37 to 40 m/s² the normal regime. It is not: that
came from one KR7 ghost. The corpus settles it at about 25 m/s².

### Jump envelope, first cut

`index_ghost_flights` turns ghosts into the envelope: what humans land. A jump counts when the
flight was free, landed, lasted at least 300 ms and fit open-air gravity (22 to 28 m/s²). First cut,
2026-12-12: the 188 human ghosts in the tmanitcheat corpus that sit on KR maps, 22 maps (KR1 36
jumps, KR3 5, KR4 23, KR5 126, KR6 205; none from KR2 or KR7). 395 jumps of 1,204 flights.

| | p10 | p50 | p90 |
| --- | --- | --- | --- |
| Gap (m, horizontal) | 24 | 91 | 428 |
| Drop (m) | -23 | 2 | 20 |
| Rise above takeoff (m) | 0 | 1 | 46 |
| Airtime (ms) | 400 | 1,000 | 3,450 |
| Takeoff speed (km/h) | 97 | 327 | 816 |

Reach by takeoff speed, only speed bands with at least 20 jumps:

| Takeoff km/h | Jumps | Gap p50 (m) | Gap p90 (m) | Drop p90 (m) |
| --- | --- | --- | --- | --- |
| 0 to 50 | 27 | 11 | 209 | 25 |
| 100 to 150 | 20 | 25 | 35 | 2 |
| 150 to 200 | 25 | 35 | 189 | 12 |
| 200 to 250 | 51 | 62 | 91 | 20 |
| 250 to 300 | 28 | 98 | 183 | 30 |
| 300 to 350 | 58 | 86 | 191 | 20 |
| 450 to 500 | 25 | 307 | 444 | 16 |
| 500 to 550 | 39 | 157 | 310 | 16 |
| 600 to 650 | 38 | 134 | 142 | 8 |

Read it with care:

- Kacky routes jump far. The median jump flies 91 m, and launches above 800 km/h reach 1.2 to
  1.4 km. The maxima are real parabolas, but use the medians and 90th percentiles.
- A few takeoffs report above 1,000 km/h (three at about 2,800 km/h). That is above the usual top
  speed and not explained yet.
- Few maps, and no KR2 or KR7. The Nadeo leaderboard ghosts of all 525 maps replace this cut.

## Learned connection model

`BlockConnectionModel` counts, per (block name, direction), which neighbouring cells hold
another grid block, and keeps offsets that clear a share of that block's sightings. It
recovers block *shape* without anyone declaring it: one offset for a start or finish, two
opposite for a straight, two perpendicular for a curve.

Run against the corpus at variant 0, restricted to the road family, it independently
reproduced every value in the direction table above, and added the curve shapes nobody had
measured:

```
RoadTechStart    North -> +Z        RoadTechCurve1 North -> -X +Z
RoadTechStart    East  -> -X        RoadTechCurve1 East  -> -X -Z
RoadTechFinish   North -> -Z        RoadTechCurve1 South -> +X -Z
RoadTechStraight North -> +Z -Z     RoadTechCurve1 West  -> +X +Z
```

Note `RoadTechFinish North -> -Z` is the side the road *arrives from*, the reverse of the
forward vector. Confusing the two puts the finish in backwards, which is a mistake this repo
has already made once.

The model shipped at `src/Tm2020Mcp/Maps/block-connections.json` (64 entries, ~4 KB) was
learned this way. Regenerate it with `learn_map_block_connections`. Two settings matter:

- **Variant 0 only.** `PlaceBlock` places variant 0, and a curve's variant changes its shape,
  so averaging across variants produces a model that does not describe what the bridge builds.
- **`keepRatio` around 0.35.** Kacky maps run routes alongside each other; a lower threshold
  invents connections through walls, a higher one loses curve exits.

## Generating a route

`RouteBuilder` chains blocks whose learned shapes fit: at each step it takes the blocks that
connect back the way the route arrived, prefers a straight or a curve by `TurnChance`, and
follows the chosen block's other exit. It stays in bounds, never reuses a cell, and unwinds
its own tail when there is no room left for a finish.

Measured end to end on 2026-08-28: 20 of 20 seeds produced routes the verifier accepts, and
seed 183 (62 blocks) placed 62/62 through the bridge, saved, and verified connected when
parsed back off disk.

What it does not do: model a car. A generated route connects, fits, and ends properly. It is
not fun, not hard, and not Kacky.

## Trick blocks, and what is still out of reach

The road family carries more than plain tech road, and the learned model reads their shapes
cleanly. Everything below has at least one direction whose shape is unambiguous, which is
what `RoutePalette.Tricks` is built from:

| Shape | Blocks |
| --- | --- |
| Straight | `RoadTechStraight`, `RoadBumpStraight`, `RoadWaterStraight`, `RoadDirtStraight`, `RoadIceWithWallStraight`, `RoadTechSpecialTurbo`, `RoadTechSpecialTurbo2`, `RoadTechSpecialNoEngine`, `RoadTechSpecialReset` |
| Curve | `RoadTechCurve1`, `RoadBumpCurve1`, `RoadIceCurve1`, `RoadWaterCurve1` |

Placed live on 2026-08-29: a 20-block trick route with 12 distinct blocks - no-engine, turbo,
ice, water, dirt and bump surfaces - placed 20/20 and verified connected off disk.

### Flips and loops: learned and stamped

A loop is not one block, it is a motif. Probing the 3D neighbourhood of the 68 North-facing
`PlatformTechLoopStart` blocks in KR1-KR3:

```
80%  <-1, 0,  0>  PlatformTechLoopStart     five-wide wall of loop-start blocks
80%  <+1, 0,  0>  PlatformTechLoopStart
70%  <+-2, 0, 0>  PlatformTechLoopStart
73%  < 0, 0, -1>  PlatformTechBase          base row in front of it
52%  < 0,-1, -1>  StructureStraight         support underneath
```

`GateSpecialReset` behaves the same way: runs of two or three along the travel axis (70% at
+1, 50% at +2), a curtain rather than a single block.

`MotifLearner` measures exactly this, `BlockMotif` rotates it, and `MotifStamper` places it
after checking the whole footprint. Stamped live on 2026-08-29: the loop motif placed
**10/10** into the editor.

Three things had to be learned the hard way, each from the bridge's per-block errors:

1. **Support is counted per (offset, block), then the dominant direction is chosen.** Keying
   on direction directly splits a row that is always present but laid in mirrored
   orientations, and drops it below the threshold. That is what made the base row vanish
   from the first version of the loop motif.
2. **`Structure*` and `DecoWall*` cannot be stamped back onto the grid.** `DecoWall*` returns
   "unknown block model" and `Structure*` is refused at every height tried, ground level and
   elevated alike, so both are excluded from motifs by default. Note what this does *not*
   mean: Deep Dip 2 contains 416 author-placed `StructureSupportDeadend` blocks. They are
   placed as **free blocks**, which the grid API cannot express. The exclusion is a fact
   about `PlaceBlock`, not about what a mapper can build.
3. **A motif learned from elevated structures needs lifting.** Loops sit high in real maps, so
   their support layer is below the anchor. Stamped at ground level that layer lands
   underground and the engine refuses it, leaving a half-built structure. The stamper lifts
   the whole motif so its lowest block rests on ground level, and says so.

What still is not solved: a loop stamped beside a route is scenery. Routing the driving line
*through* it means knowing the loop's drivable topology - where the car enters, where it comes
out, at what height - and that is not in the adjacency data. A motif is geometry, not a line.

## Free blocks, and the ceiling they expose

`MapBlock` now carries `Position` (world units) and `Rotation` (yaw, pitch, roll in radians)
for free blocks. A free block's grid `Coord` is reported as `<-1, 0, -1>`, so without this
everything about a modern map is invisible.

Measured on Deep Dip 1 and 2 (4,000 and 4,144 free blocks):

| | Deep Dip | Deep Dip 2 |
| --- | --- | --- |
| Free block height | -22 to 1,947 world units (grid y 5 to 251) | -10 to 1,895 (grid y 7 to 245) |
| Tilted (pitch or roll off zero) | 2,204 of 4,000 (**55%**) | 2,164 of 4,144 (**52%**) |

The rotation vocabulary is not arbitrary. Yaw clusters on multiples of 45 degrees - 0, +-45,
+-90, +-135, +-180 account for the overwhelming majority - with pitch used sparingly for
ramps (Deep Dip 2 has 121 blocks at pitch 15). Placement is free, but the *angles* are a small
discrete set.

Vertical density comes in bands: dense platform clusters separated by sparse climbing
sections, not a uniform spiral.

### What this means for building

One grid cell is 32 world units across and 8 tall, and half of a Deep Dip is placed off that
grid at angles the grid cannot express. The Openplanet editor plugin API has **no free-block
placement method at all** - every placement call on `CGameEditorPluginMapMapType` takes an
`int3 Coord` and an `ECardinalDirections`:

```
PlaceBlock / PlaceBlock_NoDestruction / PlaceGhostBlock   int3 + ECardinalDirections
PlaceRoadBlocks / PlaceTerrainBlocks                      int3 start + int3 end
PlaceMacroblock / PlaceMacroblock_AirMode / ...           int3 + ECardinalDirections
```

So the bridge has a hard ceiling: it can build grid tracks and stamp grid motifs, and it can
never build what Deep Dip is made of. Two ways past it, neither yet built:

1. **Macroblocks.** `PlaceMacroblock` takes a `CGameCtnMacroBlockInfo`, and a macroblock can
   contain free-placed geometry. Authoring macroblocks and placing them is the in-editor
   route.
2. **Write the .Map.Gbx directly.** `MapGbxWriter` does this: it opens a map, appends free
   blocks at explicit world positions and rotations, and saves a copy. The `write_free_blocks`
   tool exposes it, and it needs no running game.

   What the file needs per free block, all established by reading real maps:

   | Field | Value |
   | --- | --- |
   | `BlockModel` | `Ident(name, "", "")` - collection and author are empty on every TM2020 block ident in the corpus, so **no donor block is needed**; the model can be named outright |
   | `Flags` | `0x20000000`, observed on every free block in Deep Dip 1 and 2 |
   | `Coord` | `<-1, 0, -1>`, the placeholder the engine writes for a free block |
   | `AbsolutePositionInMap` | world units - 32 per cell across, 8 per level |
   | `YawPitchRoll` | radians; the writer wraps degrees into (-180, 180] first, the range real maps use |

   Verified on 2026-08-29: a twelve-block spiral of `PlatformIceWallStraight`, yawed in 45
   degree steps with alternating -90 degree roll, climbing half a cell per step, positions
   fractional (`835.88`) and deliberately off-grid. Written, re-parsed, every block intact.
   `Maps/MCP/spiral.Map.Gbx`.

   **The game accepts it.** Confirmed on 2026-08-29 by the strongest check available: the
   bridge's `POST /map/open` loaded `MCP/spiral.Map.Gbx` into the editor (`map_file_name`
   came back as `MCP\spiral.Map.Gbx`, so it really was that file), and then the *editor* saved
   it back out. Parsing the game's own save against the written original:

   | | written by GBX.NET | saved back by Trackmania |
   | --- | --- | --- |
   | blocks | 16, 12 free, 6 tilted | 16, 12 free, 6 tilted |
   | first block | `<864, 72, 768>` yaw 0 roll -90 | `<864, 72, 768>` yaw 0 roll -90 |
   | off-grid position | `<835.88, 76, 835.88>` yaw 45 | `<835.88, 76, 835.88>` yaw 45 |

   Fractional positions, 45 degree yaw steps and -90 degree rolls all survived the engine's
   own loader and writer unchanged. The file grew from 102,502 to 113,775 bytes with no change
   in block count - the engine adds its own data, not geometry.

   So the grid-only ceiling on the plugin API is not a ceiling on this project: anything Deep
   Dip does with free blocks can be written from outside the game and opened inside it.

### Deep Dip: the vertical corpus

`Deep Dip` and `Deep Dip 2` are `<48, 255, 48>` maps of 16,205 and 18,217 blocks, with grid
blocks from y=8 to y=254. They are the right corpus for vertical motifs, and they confirm the
finding above at a different scale: their most common blocks are `DecoWallBasePillar`,
`StructureSupportDeadend`, `StructureBase` and `StructurePillar` - all engine-generated.

Their most common free blocks are `StructureSupportDeadend`, `StructureBase` and
`StructureSupportCurve0Out`, and 29-78% of each of those families is tilted: the scaffolding
of the tower is itself angled geometry, not stacked boxes.

### Author times

All 525 KR1-KR7 maps carry an `AuthorTime`: from 6.2 s to 894.4 s, median about 21 s per
edition (KR5 18.7 s, KR7 22.1 s). An earlier note said none of 450 KR maps had one; that corpus
is gone and the claim did not hold for these files. An author time is still not proof a map is
fun or fair. Nothing here simulates a car.

## Verifying a generated track

Read the saved `.Map.Gbx` back and check each consecutive pair against the table, which is
what confirmed `dummy2.Map.Gbx`:

```
RoadTechStart    <24, 9, 24> dir=North   -> forward +Z -> <24,9,25> holds a straight
RoadTechStraight <24, 9, 25> dir=North
RoadTechStraight <24, 9, 26> dir=North
RoadTechFinish   <24, 9, 27> dir=North   -> arrives from -Z = <24,9,26>
```

This is a real check the bridge cannot perform on its own, and it is cheaper than a human
looking at the editor.
