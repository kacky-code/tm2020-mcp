# TM2020 MCP

Local MCP tooling for building Trackmania 2020 Kacky maps: learn what real maps are made of
from their `.Map.Gbx` files, and place blocks in the map editor through an OpenPlanet plugin
bridge.

The project has two pieces:

- `src/Tm2020Mcp` - a .NET MCP server. Its map tools read `.Map.Gbx` files with GBX.NET and need
  no running game.
- `openplanet-plugin/TM2020Bridge` - an OpenPlanet plugin that exposes a tiny HTTP server on
  `127.0.0.1:29100`, so the MCP can create maps and place blocks in the running editor.

Measured editor and engine behaviour lives in the vault (`kacky-code/vault`, `openplanet/`), not
here. Grid conventions measured from map files live in
[`docs/tm2020-map-geometry.md`](docs/tm2020-map-geometry.md).

## Current Capabilities

- Index a corpus of maps with no running game (`index_map_corpus`): per edition, the blocks and
  items used and by how many maps, spawn and finish placement, spawn-to-finish distance, height
  drop, map height and author time. Base maps (empty canvases) can be passed in so terrain fill
  is counted as canvas, not as route vocabulary.
- Read one map's blocks (`inspect_map_gbx`), derive block directions and shapes from a corpus
  (`analyze_map_block_directions`, `learn_map_block_connections`), learn multi-block motifs
  (`learn_map_motif`), and write free blocks into a map file (`write_free_blocks`).
- Read the car path out of a ghost or replay and list its flights (`read_ghost_flights`): gap,
  drop, rise, takeoff speed, fitted gravity, and how each flight ended. Needs no running game.
- Build a new map file outside the game (`write_map`): a base map plus a spawn, a finish and items,
  moving items included, copied from a donor map. Needs no running game; driving it does.
- Check whether the bridge and the map editor are active, create a new map, place and remove
  blocks, stamp motifs, autosave and save (`create_map`, `stamp_map_motif`, `remove_map_block`).
  Needs the game.

## Requirements

- Trackmania 2020
- OpenPlanet with Developer Mode enabled
- .NET 10 SDK
- An MCP-compatible client

## Windows Quickstart

The whole path from nothing to a working loop. The game client half is Windows-native by
necessity: Openplanet hooks the running game process, so it cannot be containerised.

### 1. Prerequisites

- Trackmania 2020 with **Club Access**. This is a hard requirement, not a nicety: the bridge is an
  unsigned plugin, unsigned plugins load only under Openplanet's Developer Mode, and Developer Mode
  is unavailable on Starter and Standard editions. Nadeo restricts it to prevent piracy. See
  https://openplanet.dev/next/club
- Openplanet for Trackmania, from https://openplanet.dev/download
- .NET 10 SDK, from https://dotnet.microsoft.com/download (or Docker Desktop, see below)
- git

### 2. Clone

```powershell
cd $HOME
git clone https://github.com/kacky-code/tm2020-mcp.git
cd tm2020-mcp
```

**Use a normal PowerShell, not an elevated one.** Nothing here needs administrator rights, and an
elevated prompt starts in `C:\Windows\System32`, so any relative path silently resolves against
the wrong directory.

### 3. Install the bridge plugin

Set `$Repo` to wherever you cloned it. The commands then work from any directory, which avoids the
most common failure here: a relative path resolving against `C:\Windows\System32`.

```powershell
$Repo      = "$HOME\tm2020-mcp"
$PluginDir = "$env:USERPROFILE\OpenplanetNext\Plugins"

New-Item -ItemType Directory -Force -Path $PluginDir | Out-Null
Remove-Item -Recurse -Force "$PluginDir\TM2020Bridge" -ErrorAction SilentlyContinue
Copy-Item -Recurse "$Repo\openplanet-plugin\TM2020Bridge" "$PluginDir\TM2020Bridge"

Get-ChildItem $PluginDir
```

`Get-ChildItem` must list `TM2020Bridge`. If it does not, `$Repo` is wrong:

```powershell
Test-Path "$Repo\openplanet-plugin\TM2020Bridge"
```

### 4. Enable it in game

1. Launch Trackmania and press `F3` for the Openplanet overlay.
2. Enable **Developer Mode** under Developer > Signature Mode in the Openplanet overlay. Plugins
   installed as a plain folder are unsigned, so they will not load without it. If the option is
   missing or refuses to enable, the account does not have Club Access, and no local install of
   this plugin will work until it does.
3. Load or reload plugins from the Openplanet menu. The exact menu label moves between Openplanet
   versions; look for "Load plugin" or "Reload plugins" under the developer menu.

### 5. Verify the bridge is listening

```powershell
curl.exe -sS --max-time 3 http://127.0.0.1:29100/status
```

**Use `curl.exe`, not `curl`.** PowerShell aliases `curl` to `Invoke-WebRequest`, which takes
different arguments and will fail confusingly.

Expected:

```json
{"running":true,"editor_base":false,"map_editor":false}
```

No response means the plugin is not loaded. Check the Openplanet log.

### 6. Build the MCP server

```powershell
dotnet build
```

### 7. Point your MCP client at it

**Claude Code needs no setup.** The repo ships a `.mcp.json` with a path relative to the checkout,
so the server is registered as soon as you start Claude Code from the repo root. Approve it when
prompted, and check it with `/mcp`.

For a client that takes JSON config, see [Run Native .NET](#run-native-net) below. The server
reads `TM2020_BRIDGE_URL` and defaults to `http://127.0.0.1:29100`, so it needs no configuration
when the game runs on the same machine.

If you register the server by hand instead, **substitute your own checkout path** — the paths in
this README are placeholders, not literals:

```powershell
claude mcp add tm2020 -- dotnet run --project $PWD\src\Tm2020Mcp\Tm2020Mcp.csproj
```

A registration pointing at a path that does not exist fails as `-32000` at connect time, which
reads like a server crash rather than a typo.

Adding `--no-build` skips the rebuild and starts faster, but then step 6 has to have run first,
and any later C# change is ignored until you rebuild. `.mcp.json` omits it for that reason.

### 8. Check it end to end

Ask the agent to call `get_tm2020_status`. It should report the same thing step 5 did.

`inspect_map_gbx` on any saved map works with no game running at all, so it is the cheapest
way to confirm the MCP server itself is wired up correctly.

## Native .NET Or Docker?

Use native .NET when you can. It is the simplest setup because the MCP server and OpenPlanet bridge both run on the host, so `http://127.0.0.1:29100` works directly.

Use Docker when you want a reproducible MCP server runtime or do not want to install the .NET SDK on the machine running the MCP client. In Docker, `127.0.0.1` points inside the container, so the MCP server must use:

```text
http://host.docker.internal:29100
```

The OpenPlanet plugin still runs inside Trackmania on the host in both setups.

## Install The OpenPlanet Plugin

Copy `openplanet-plugin/TM2020Bridge` into your OpenPlanet user plugins folder.

On Windows, this path is commonly:

```powershell
$env:USERPROFILE\OpenplanetNext\Plugins\TM2020Bridge
```

Install from PowerShell:

```powershell
$PluginDir = "$env:USERPROFILE\OpenplanetNext\Plugins"
Remove-Item -Recurse -Force "$PluginDir\TM2020Bridge" -ErrorAction SilentlyContinue
Copy-Item -Recurse ".\openplanet-plugin\TM2020Bridge" "$PluginDir\TM2020Bridge"
```

On macOS with CrossOver, the user plugin folder is inside the bottle. The exact bottle name can vary:

```bash
~/Library/Application\ Support/CrossOver/Bottles/<Bottle Name>/drive_c/users/crossover/OpenplanetNext/Plugins/TM2020Bridge
```

Install from bash:

```bash
PLUGIN_DIR="$HOME/Library/Application Support/CrossOver/Bottles/<Bottle Name>/drive_c/users/crossover/OpenplanetNext/Plugins"
rm -rf "$PLUGIN_DIR/TM2020Bridge"
cp -R openplanet-plugin/TM2020Bridge "$PLUGIN_DIR/"
```

Then in Trackmania:

1. Open the OpenPlanet overlay with `F3`.
2. Enable Developer Mode if it is not already enabled.
3. Use `F3 -> Load plugins`.

Verify from a normal terminal:

```bash
curl -4 -sS --max-time 3 http://127.0.0.1:29100/status
```

Example response:

```json
{"running":true,"editor_base":true,"map_editor":true}
```

## Run Native .NET

Build once:

```bash
dotnet build
```

Run manually:

```bash
dotnet run --project src/Tm2020Mcp/Tm2020Mcp.csproj
```

Run with a custom bridge URL:

```bash
TM2020_BRIDGE_URL=http://127.0.0.1:29100 \
dotnet run --project src/Tm2020Mcp/Tm2020Mcp.csproj
```

Example MCP config for a native install. Replace `/path/to/tm2020-mcp` with your actual checkout
path — a config pointing at a nonexistent project fails at connect time with a generic transport
error (`-32000` in Claude Code) that looks like a server crash:

```json
{
  "mcpServers": {
    "tm2020": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "/path/to/tm2020-mcp/src/Tm2020Mcp/Tm2020Mcp.csproj"
      ]
    }
  }
}
```

On Windows the path needs escaped backslashes, again substituting your own checkout:

```json
{
  "mcpServers": {
    "tm2020": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "C:\\Users\\you\\code\\tm2020-mcp\\src\\Tm2020Mcp\\Tm2020Mcp.csproj"
      ]
    }
  }
}
```

Clients that launch the server with the repo as its working directory can use the relative path
`src/Tm2020Mcp/Tm2020Mcp.csproj` and skip the substitution entirely, as `.mcp.json` does.

## Run With Docker

Build the image:

```bash
docker build -t tm2020-mcp .
```

Run it manually:

```bash
docker run --rm -i \
  -e TM2020_BRIDGE_URL=http://host.docker.internal:29100 \
  tm2020-mcp
```

Example MCP config for Docker:

```json
{
  "mcpServers": {
    "tm2020": {
      "command": "docker",
      "args": [
        "run",
        "--rm",
        "-i",
        "-e",
        "TM2020_BRIDGE_URL=http://host.docker.internal:29100",
        "tm2020-mcp"
      ]
    }
  }
}
```

On Linux, `host.docker.internal` may require host-gateway mapping:

```json
{
  "mcpServers": {
    "tm2020": {
      "command": "docker",
      "args": [
        "run",
        "--rm",
        "-i",
        "--add-host=host.docker.internal:host-gateway",
        "-e",
        "TM2020_BRIDGE_URL=http://host.docker.internal:29100",
        "tm2020-mcp"
      ]
    }
  }
}
```

## MCP Tools

- `set_openplanet_bridge_url(url)` - override the bridge base URL. Defaults to `http://127.0.0.1:29100`.
- `get_tm2020_status()` - show bridge/editor state.
- `autosave_map_editor()` - trigger map-editor autosave.
- `remove_map_block(x, z, y?, probe?)` - remove one grid block from the open editor, reporting
  what was there. `probe` additionally reads engine state off the deleted block's handle; see
  below.
- `create_map(saveAs?, withTrack?, straightCount?, direction?, originX?, originZ?,
  environment?, decoration?, mapType?, waitSeconds?)` - open the editor on a brand new map,
  optionally lay a track, optionally save it. Pass `routeLength` to place a generated turning
  route instead of the straight three-block one. Refuses to run while any
  editor is open so it cannot discard unsaved work. `saveAs` is relative to the user Maps
  folder and may name a subfolder: `"MCP/dummy.Map.Gbx"` writes
  `Documents/Trackmania/Maps/MCP/dummy.Map.Gbx`. The map's internal name stays `Unnamed`.
- `index_map_corpus(path, outputPath?, baseMapsPath?)` - parse every map under `path`, one
  subfolder per edition, and write a per-map JSON index beside the folder. Returns a
  per-edition summary, including the moving items placed and how each mover model moves. See
  "Map Corpus" below.
- `read_ghost_flights(path, mapPath?, minAirtimeMs?)` - read a `.Ghost.Gbx` or `.Replay.Gbx` and
  list every flight of the player's car, free or not, and how it ended. With the map, each landing
  names the nearest block or item. Ghosts hold player data: keep them out of git.
- `index_ghost_flights(path, mapsCsv?, outputPath?, minAirtimeMs?, excludeFilePrefix?, excludeFolders?)`
  - read every ghost under a folder and build the jump envelope: what humans land, per takeoff
  speed and per edition. With `mapsCsv`, only maps in it count. Writes the flights as JSON (map UID
  and numbers only). Exclude TAS runs.
- `fetch_map_ghosts(cacheDir, mapUids?, mapsCsv?, top?, maxMaps?)` - download the official top-N
  ghosts of maps from Nadeo into a local cache, resuming where it stopped. Needs
  `Nadeo__ServiceAccountLogin` and `Nadeo__ServiceAccountPassword` in the environment. The cache
  holds player data: keep it out of git.
- `inspect_map_gbx(path, nameFilter?, limit?)` - list the blocks of a `.Map.Gbx` with
  coordinates and directions. Free blocks are marked; they carry a rotation, not a grid
  direction.
- `analyze_map_block_directions(path, nameFilter?, minimumSamples?)` - point at a map or a
  directory and get, per block and direction, which neighbouring cell holds a connected
  block. This is how the direction table in `docs/tm2020-map-geometry.md` was derived.
- `verify_map_track(path)` - walk a saved map from its start block and report whether the
  road connects to the finish.
- `generate_track_plan(seed?, length?, turnChance?, originX?, originZ?, direction?, style?)` -
  generate a connected, turning route from block shapes learned out of real maps, verified
  before it touches the game. `style: "tricks"` mixes in turbo, no-engine, reset and
  ice/bump/water/dirt surfaces; `"plain"` stays on tech road.
- `learn_map_block_connections(path, outputPath?, minimumSamples?, namePrefix?, variant?)` -
  relearn the block-shape model from a corpus of maps.
- `learn_map_motif(path, anchor, radius?, threshold?, outputPath?, excludePrefixes?)` - measure
  a multi-block structure, such as a loop or a reset-gate run, from the maps around it.
- `stamp_map_motif(motifPath, x, z, y?, direction?, minimumSupport?, dryRun?)` - place a learned
  motif into the open editor, rotated, after checking the whole footprint for collisions.
- `write_free_blocks(sourcePath, outputPath, blocksJson, cells?)` - write free blocks into a
  copy of a map at explicit world positions and rotations, with no game running. This places
  geometry the editor plugin API cannot express at all.
- `write_map(basePath, donorPath, outputPath, mapName, spawnJson?, finishJson?, itemsJson?)` -
  build a new map from a base map (an empty canvas such as a No Stadium base) and a donor map that
  supplies the spawn block, the finish pieces and the item models. Only the models used are
  embedded; moving items keep their motion and take a start phase. The new map gets a fresh UID
  and is read back from the saved file.

## Probing Engine Behaviour

`remove_map_block(..., probe: true)` exists to settle questions the class reference cannot
answer. It holds the block handle, removes the block, and then reports what the engine left
behind:

```text
"probe": {
  "get_block_null": true,     GetBlock at that coordinate afterwards
  "same_handle": false,       whether it is the handle we held
  "held_units_e": 0,          BlockUnitsE.Length on the deleted handle
  "held_units": 0,            BlockUnits.Length on the deleted handle
  "held_info_null": false     BlockInfo on the deleted handle
}
```

Its answers are recorded in the vault, `openplanet/Editor Blocks and Items.md`.
**Reading members off a handle the engine has just freed is the question being asked, and it is
also the thing that could take the client down**, so the probe is opt-in per request and off by
default. Run it on a scratch map, which `create_map` will make for you.

## Map Corpus

`index_map_corpus` is the starting point for learning from real maps. Point it at a folder with
one subfolder per edition:

```text
index_map_corpus(
  path: "/home/you/maps/Maps",            # KR1/ ... KR7/, 75 maps each
  baseMapsPath: "/home/you/No Stadium Base Maps")

525 map(s) in 7 edition(s).
KR7: 75 map(s)
  median grid blocks 1252, canvas blocks 724, free blocks 189, items 783; custom items 32829
  spawn on an item in 27, checkpoints in 4
  ...
```

What it reads, per map:

- blocks (grid and free) and items, with world positions; a grid block's world position is
  `(32x, 8(y - 8), 32z)`, measured in `docs/tm2020-map-geometry.md`
- waypoints from the `WaypointSpecialProperty` tag (`Spawn`, `Checkpoint`, `LinkedCheckpoint`,
  `Goal`, `StartFinish`) on blocks and items, so a spawn placed as an item counts
- finishes and checkpoints as gates: pieces within 64 units of each other count as one
- map uid, author login and author time

Blocks that appear in any base map count as canvas. That keeps ground removers and water fill
out of the vocabulary. A mapper's own copy of a remover under another path is not matched.

The JSON index carries every map's counts and structure, so a summary can be traced to the
maps behind it. Keep both the maps and the index out of git: the maps belong to their mappers.

## Map Analysis

The map tools read `.Map.Gbx` files directly through [GBX.NET](https://github.com/BigBang1112/gbx-net)
and need neither the game nor the bridge. They exist because the editor API cannot answer the
question that matters: `PlaceBlock` reports whether a block *fits in a cell*, never whether the
road *connects*. A track laid in the wrong direction places cleanly and reports nothing but
successes.

```text
verify_map_track("C:/Users/you/Documents/Trackmania/Maps/MCP/dummy.Map.Gbx")

NOT connected: RoadTechStart <24, 9, 24> dir=North points +Z but (24, 9, 25) is empty.
A start block facing away from its own track looks exactly like this.
```

Generation runs off the same evidence. `BlockConnectionModel` learns each block's *shape* -
one open side for a start, two opposite for a straight, two perpendicular for a curve - by
counting neighbours, and `generate_track_plan` chains blocks whose shapes fit. A generated
route is verified before anything is placed:

```text
generate_track_plan(seed: 183, length: 60)
62 blocks, finish=True, verified=True
```

That route placed 62/62 through the bridge and verified connected when parsed back off disk.
It connects and ends properly; it is not a good track, and it is not a Kacky map. Those are
jump gauntlets, and judging a jump needs a car model this repo does not have. See the corpus
numbers in the geometry doc.

`analyze_map_block_directions` is the tool that settles conventions rather than guessing them.
Pointed at a directory of maps, it counts which neighbouring cell holds a connected block for
every (block, direction) pair. A start or finish has one road exit, so it yields a forward
vector with its sign; a symmetric straight yields only an axis and is reported without a
verdict. Results and method: [`docs/tm2020-map-geometry.md`](docs/tm2020-map-geometry.md).

The editor plugin API is grid-only: every placement method takes an `int3` coordinate and a
cardinal direction. Roughly half the blocks in a map like Deep Dip are placed off that grid at
arbitrary angles, so the bridge can never build one. `write_free_blocks` goes around that by
editing the `.Map.Gbx` directly - positions in world units, rotations in degrees, no grid
involved. Note that parsing a written file back is not proof the game accepts it; open the map
to confirm.

Some things in Trackmania are a shape, not a block. A loop is a five-wide wall of
`PlatformTechLoopStart` over a base row; a reset is a run of two or three `GateSpecialReset`.
`learn_map_motif` measures those structures from real maps and `stamp_map_motif` places them
whole, rotated, refusing to half-build one. Note that the engine's own `DecoWall*` and
`Structure*` blocks cannot be stamped back - they are generated, not authored - so motifs
exclude them by default.

Multi-cell blocks are not rotated correctly yet. A multi-cell block's `Coord` is its minimum
corner, which moves when the block turns, and a map file does not record block sizes. Motifs
learned around multi-cell blocks are unreliable until the bridge can read sizes from the game.

Local map corpora are gitignored. Keep them outside the repo or in an ignored folder.

## How To Interact From An Agent

Typical prompt flow:

```text
Use the tm2020 MCP. Index the maps in /home/you/maps/Maps with base maps from
/home/you/No Stadium Base Maps, then compare KR1 with KR7.
```

For Docker setups, either set `TM2020_BRIDGE_URL=http://host.docker.internal:29100` in the MCP config or call:

```text
set_openplanet_bridge_url("http://host.docker.internal:29100")
```

## Direct HTTP Commands

Show status:

```bash
curl -4 -sS --max-time 3 http://127.0.0.1:29100/status
```

Create a new map, then give it a track and a file name:

```bash
curl -4 -sS --max-time 10 \
  -H 'Content-Type: application/json' \
  --data '{"environment":"Stadium","decoration":"48x48Screen155Day","map_type":"TrackMania\\TM_Race"}' \
  http://127.0.0.1:29100/map/new

# once /status reports map_editor=true. A negative y means "find the ground for me".
curl -4 -sS --max-time 10 \
  -H 'Content-Type: application/json' \
  --data '{"blocks":[{"name":"RoadTechStart","x":24,"y":-1,"z":24,"dir":"North"}]}' \
  http://127.0.0.1:29100/map/blocks

curl -4 -sS --max-time 10 \
  -H 'Content-Type: application/json' \
  --data '{"file_name":"MCP/dummy.Map.Gbx"}' \
  http://127.0.0.1:29100/map/save
```

Remove a block, and ask what the engine did to the handle:

```bash
curl -4 -sS --max-time 10 \
  -H 'Content-Type: application/json' \
  --data '{"blocks":[{"x":24,"y":-1,"z":24}],"probe":true}' \
  http://127.0.0.1:29100/map/blocks/remove
```

## Development

Run checks:

```bash
dotnet build
dotnet test --no-restore
```

The OpenPlanet AngelScript plugin cannot be compiled by `dotnet`; verify it by reloading plugins in OpenPlanet and checking `Openplanet.log`.

## Local Reference Docs

Openplanet, ManiaScript and editor knowledge lives in the vault (`kacky-code/vault`):
`openplanet/` for measured editor behaviour and AngelScript traps, `maniascript/` for the
editor plugin API. `docs/openplanet/` keeps only short notes that point there.

[`docs/tm2020-map-geometry.md`](docs/tm2020-map-geometry.md) is the reference for the block
grid: what a block `direction` means in world coordinates, how grid y maps to world y, and what
the KR1-KR7 corpus is made of.

## Notes

- Keep the plugin in the user-local `OpenplanetNext/Plugins` folder. The game-install `Openplanet/Plugins` folder may reject local source plugins with signature errors.
- If a sandboxed process cannot reach `127.0.0.1:29100`, test with a normal terminal. Some agent sandboxes block localhost sockets even when the bridge is listening.
- The bridge listens only on localhost.
- Docker does not replace OpenPlanet. Trackmania and the OpenPlanet plugin still run on the host.
