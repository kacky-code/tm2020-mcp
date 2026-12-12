---
description: "Ghosts and replays: picking the player's car out of record data, race-time shift, flights (takeoff, landing, gravity regime), player data that must stay local, and the hand-kept copy of KackyGG map-tool."
paths:
  - "src/Tm2020Mcp/Ghosts/**"
  - "tests/Tm2020Mcp.Tests/Ghosts/**"
globs: "src/Tm2020Mcp/Ghosts/**, tests/Tm2020Mcp.Tests/Ghosts/**"
trigger: glob
---

# Ghosts

`src/Tm2020Mcp/Ghosts/` reads the car path out of `.Ghost.Gbx` and `.Replay.Gbx` files and finds
the flights in it. The goal is a measured jump envelope, the substitute for a car model.

## Player data stays local

- Ghosts, per-player routes and anything with an account id or a name never go into git, issues
  or docs. The repo is public. Only aggregates go into docs.
- Tests build samples in code (`GhostSample`, `GhostEntity`). They never read a ghost file.

## Which entity is the player's car

`GhostPath.From` holds the rules, on flattened entities. `GhostReader` only maps GBX.NET onto them.

- The record data holds entities that are not cars, often with more samples than the car. Other
  players' cars carry the marker `0x0FF00000`.
- In a server recording the player's car is the entity whose marker equals the scene id of the
  entity holding this ghost's finish event. A car switch gate starts a new entity with the same
  marker; its samples join the same car.
- A server autosave records from spawn. Samples move to race time by the finish event's time minus
  the race time. A ghost without its own finish event (Nadeo, trackmania.io) starts at race start.
- **These rules are a hand-kept copy** of KackyGG map-tool (`GhostInspector.PlayerCar`,
  `ReplayBuilder.RaceStartShift`). Change both together. No check spans the two repos, because no
  CI has both. On 2026-12-12 the copy matched map-tool sample for sample on all 15 KackyGG ghost
  fixtures, including a car switch, a match recording and server autosaves.

## Flights

- A flight is a run of samples without ground contact (`IsGroundContact`). Takeoff is the last
  grounded sample before it, landing the first grounded sample after it.
- It ends `Respawned` when a respawn input falls inside it, and `Teleported` when the car moves more
  than 50 km/h faster than its speed (map-tool's anticheat threshold). Neither counts as a landing.
- A flight is **free** only with no top contact, no reactor boost and no slow motion. Kacky maps
  are full of ceiling and wall contact without ground contact; those flights follow no gravity.
- The fitted gravity names the regime. Free CarSport flights in open air fit 37 to 40 m/s²; flights
  in water fit 2 to 7 m/s² (KR fixtures, `docs/tm2020-map-geometry.md`). Never pool the regimes.
- `Velocity` is in world coordinates (it matches the change in position).
- Samples come every 50 ms. A flight under 150 ms is a bump, not a jump.

## Running it on a Mac

GBX.NET.LZO loads the native `liblzo2`. On macOS install it (`brew install lzo`) and put
`liblzo2.dylib` next to the binary; the runtime does not search `DYLD_LIBRARY_PATH` for it.
