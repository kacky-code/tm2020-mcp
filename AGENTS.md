# TM2020 MCP Agent Guide

This file governs the entire `tm2020-mcp` repository.

## Purpose

This repo is a local MCP workbench for building Trackmania 2020 Kacky maps. It learns what
real maps are made of from `.Map.Gbx` files with GBX.NET, and places blocks in the map editor
through an OpenPlanet plugin bridge.

Do not duplicate Kontrol server commands here.

## Working Rules

- Prefer small, reviewable changes.
- Preserve existing behavior unless the user explicitly asks to change it.
- Add or update tests for behavior changes.
- Use TDD for non-trivial logic: write or update a failing test first, then implement the
  minimum code to pass.
- Run `dotnet build` and `dotnet test --no-build` before pushing.
- Update README/docs when MCP tools, bridge endpoints, setup, or examples change.
- Openplanet, editor and engine knowledge lives in the vault (`kacky-code/vault`,
  `openplanet/`). Read it before touching the bridge, and record a new measured fact there,
  not here.
- Never commit map files or corpus indexes. The maps belong to their mappers.
- Do not commit build outputs (`bin/`, `obj/`, `TestResults/`).

## Architecture

- `openplanet-plugin/TM2020Bridge/` is the AngelScript OpenPlanet plugin. It owns the
  localhost HTTP bridge and all direct Trackmania/OpenPlanet interaction.
- `src/Tm2020Mcp/EditorBridge/` is the .NET HTTP client for the OpenPlanet bridge.
- `src/Tm2020Mcp/Tools/TrackmaniaTools.cs` exposes MCP tools.
- `src/Tm2020Mcp/Maps/` builds block layouts for the map editor and reads saved maps with
  GBX.NET. Keep the reader client-free: it must never require a
  running game or the bridge, which is what makes it usable as an oracle for what the editor
  produced. `MapBlock` deliberately flattens the GBX.NET types so the analysis and the track
  verifier can be tested without map files, and no corpus is committed. The grid conventions it
  relies on (direction-to-axis mapping, ground level, block names) are measured from real
  maps and recorded in `docs/tm2020-map-geometry.md`. Change a convention there, not in the
  builder, and re-measure rather than reason about it: `PlaceBlock` reports whether a block
  fits, never whether the road connects, so a reversed track looks like a clean success.
  `CorpusIndex` and `MapStructure` turn parsed maps into per-edition and per-map facts.
- `docs/openplanet/README.md` points into the vault and keeps bridge-measured notes the vault
  does not hold yet.

## OpenPlanet Bridge Rules

- Keep bridge endpoints localhost-only.
- Keep endpoint responses JSON.
- When adding an endpoint, add matching .NET client methods and MCP tools only if the
  tool is useful to agents.
- The AngelScript plugin cannot be validated by `dotnet`; document any OpenPlanet reload
  requirement and avoid syntax-risky changes when a .NET-side tool is enough.

## Verification Before Push

Run:

```bash
dotnet build
dotnet test --no-build
```

If OpenPlanet plugin behavior changed, also reload the plugin in OpenPlanet and check
`Openplanet.log` when possible. If that live check is not possible, say so explicitly.
