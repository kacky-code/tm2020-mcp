# Recent context for tm2020-mcp

Dated entries, newest first. Significant changes, decisions, and gotchas that cost time.
See `AGENTS.md` → "Context upkeep" for when to write here and when to promote something
into `.agents/rules/` instead.

## Moving items in the reader and the corpus index (2026-12-12)

- `MapItem.Motion` and `Phase` come from the map's embedded items (`ItemMotionReader`). The
  kinematic constraint is an entity model inside nested prefabs.
- `index_map_corpus` reports movers per edition, and every map lists its mover models with their
  motion and phases. Still kinematic items (both ranges empty) count apart: KR7 #525 has 94 movers
  and 2,827 still ones.
- `write_map` builds a new map from a base map and a donor's spawn, finish pieces and item models,
  moving items included, with only the used models embedded and a fresh UID. Round-tripped on a
  No Stadium base; not yet reopened in the game.

## Ghosts: car path and flights (2026-12-12)

- `src/Tm2020Mcp/Ghosts/` reads the player's car out of ghosts and replays (`GhostReader`,
  `GhostPath`) and finds its flights (`Flights`). New tool: `read_ghost_flights`.
- The car-picking rules are a hand-kept copy of KackyGG map-tool. They matched map-tool sample for
  sample on all 15 KackyGG ghost fixtures. Change both together (`.agents/rules/ghosts.md`).
- `IsGroundContact` alone does not mean free flight. Kacky maps hold long stretches of ceiling and
  wall contact. A free flight also has no top contact, no boost and no slow motion.
- Gravity is not one number: free flight in open air fits about 25 m/s² (490 human ghosts on 48
  maps), water 2 to 7 m/s², and a rarer regime 37 to 40 m/s². A first read of one KR7 fixture
  wrongly called 37 to 40 the normal value.
- macOS needs the native `liblzo2.dylib` next to the binary (`brew install lzo`).
- `fetch_map_ghosts` downloads Nadeo leaderboard ghosts into a resumable cache, at most one request
  per second per host. Not run yet: it waits for the service account in
  `~/.config/tm2020-mcp/nadeo.env`.
- `index_ghost_flights` builds the jump envelope. First cut on 22 KR maps: median jump 91 m at
  327 km/h takeoff. Only free, landed, open-air flights of at least 300 ms count, and with a
  manifest only its maps: the non-Kacky maps in the corpus (speedrun and stunt maps) reach 2.8 km.

## Agent setup aligned with the sibling repos (2026-12-12)

- `AGENTS.md` now follows KackyGG's layout: where context lives, rules for every task, the stack
  table and a feature index. `CLAUDE.md` and `GEMINI.md` import it.
- Rules live in `.agents/rules/` with `description`, `paths`, `globs` and `trigger: glob`, and
  `.claude/rules/project` links to them. The old architecture and bridge sections of `AGENTS.md`
  moved into `maps-and-gbx.md` and `openplanet-bridge.md`.
- `.claude/agents/` has the same three subagents as the siblings (code-reviewer, implementer,
  test-writer), written for .NET, xUnit and the bridge.

## History rewritten to drop `Openplanet.log` (2026-12-12)

- `main` was rewritten so no commit carries `Openplanet.log`. The log records local paths, the
  Nadeo account id and hardware identifiers, and the repo is public. `*.log` is ignored now.
- A clone from before the rewrite shows "ahead 11, behind 15" and a `git pull` merge conflicts in
  `.gitignore` and `AGENTS.md`. Do not merge. Keep a backup branch, then
  `git reset --hard origin/main`. Ten of the eleven old commits exist upstream with identical
  patches; the eleventh differs only by the log.

## The KR1-KR7 corpus is indexed (2026-12-12)

- `index_map_corpus` reads a folder with one subfolder per edition and writes a per-map JSON
  index and a per-edition summary. Blocks found in a base map count as canvas.
- The 525 KR maps are measured in `docs/tm2020-map-geometry.md`. KR7 places six times the grid
  blocks of KR1, the author time stays near 21 s, checkpoints are rare.
- Grid y=8 is world y=0, measured over 74,675 items snapped onto grid blocks.
- KackyGG keeps a manifest of all 525 map files with their public `cdn.kacky.gg` URLs at
  `tools/MapAnalysis/kr-maps.csv` (KackyGG#714). Use it to rebuild the corpus folder.

## ManiaLink, EmojiChat and HUD tooling removed (2026-12-12)

- The repo is about maps now. ManiaLink, chat and UI-layer tooling left; `DESIGN.md` lists them
  as non-goals.
