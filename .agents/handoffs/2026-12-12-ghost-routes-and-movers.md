# Handoff: learn finish routes from ghosts, and model moving items

Created 2026-12-12. Delete this note when the work lands; turn open items into issues.

## Goal

The owner wants to build Kacky maps. tm2020-mcp already reads all 525 KR maps (KR1-KR7) and
indexes what they are made of. It does not know how a map is driven. The next step is to learn
the driven route from ghosts: where the car jumps, lands and respawns. Across the corpus, that
gives a measured jump envelope: which gaps, drops and takeoff speeds humans actually land. Nothing
in this repo simulates a car, so this envelope is the substitute.

A second thread: moving items. They work end to end (see "Proven today") and now need to go into
the reader, the index and a writer tool.

## Decisions already made by the owner

- Ghost sources: **Nadeo leaderboards** for all 525 KR maps, plus the **tmanitcheat corpus**
  (549 runs on 78 map UIDs). Not the KackyGG private ghost bucket and not the CDN WR replays.
- Work on tm2020-mcp `main` directly. No branch.
- Build moving items into the reader, the index and a `write_map` tool after the ghost work is
  scoped, or alongside it.

## State of the repo (main)

- `6e658d4` dropped ManiaLink, EmojiChat and HUD tooling.
- `0cfcf23` reads items and waypoint tags, fixes grid y (grid y=8 is world y=0), adds
  `index_map_corpus` with base maps as canvas. GBX.NET 2.5.0.
- `9116a76` docs point at the vault and record the KR1-KR7 corpus.
- `834050f` bridge findings: `SaveMap` renames the map, `AutoSave` writes no file.
- 101 tests pass: `dotnet build && dotnet test --no-build`.

## Proven today (2026-12-12, against a running client)

- **Bridge works** after the cut. It needs Openplanet's signature mode set to **Developer**; in
  the default mode the log says `Plugin is not suitable for the current signature mode.`
- **A map written outside the game with embedded moving items loads and moves.** The build:
  1. Parse a base map (`Gbx.Parse<CGameCtnChallenge>`).
  2. From a donor map (KR7 #497), take the grid `Spawn` block, set its `Coord`, add it.
  3. Take the donor's free `Goal` pieces (`GateExpandableFinish`, 35 pieces), translate their
     `AbsolutePositionInMap`, add them.
  4. Take donor `AnchoredObjects` whose `ItemModel.Id` is the mover, set `AbsolutePositionInMap`
     and `BlockUnitCoord = (x/32, y/8 + 8, z/32)`, add them.
  5. Set `EmbeddedZipData` to a new zip holding only `Items/<model path>` copied from the donor
     zip. GBX.NET rebuilds the header's embedded item list on save.
  6. Set `MapName` and a new `MapUid`, `gbx.Save(path)`, open with the bridge's `/map/open`.
  Result: "Mover Test" opened in 17 frames, five platforms slide and spin in test mode.
- Still unconfirmed by the owner: whether `PlatformTechStart` facing East drives toward -X (the
  road-block table says East is -X), and whether the copied finish triggers.

## Moving items: what the files say (measured on KR7 #497 and all 525 maps)

- A moving item is an embedded custom `CGameItemModel` whose `EntityModel` is a `CPlugPrefab`
  with two ents: a `CPlugDynaObjectModel` (`IsKinematic = true` in its instance params) and a
  `GBX.NET.Engines.Meta.NPlugDyna_SKinematicConstraint` joining it to the world (`Ent1 = -1`).
- The constraint holds the motion: `TransAxis`, `TransMin`, `TransMax`, `RotAxis`,
  `AngleMinDeg`, `AngleMaxDeg`, and `TransAnimFunc` / `RotAnimFunc`, each a list of `SubFuncs`
  (`Ease`, `Reverse`, `Duration`). A `Constant` step is a pause.
- The placed item's `AnimPhaseOffset` shifts its start. All 254 items in #497 use `None`.
- #497: all 26 mover models share one motion: slide X -256..0 over 15 s and back over 15 s
  (QuadInOut), spin Y 0..360 every 6.6 s. 153 of 254 placed items move.
- Corpus: 13 maps use movers. KR5 1 map (64 placed), KR6 4 maps (207), KR7 8 maps (4,072;
  #525 alone 2,921, #462 608). Some constraints have a 0..0 range and never move; flag them as
  kinematic but still.
- Read the constraint through the runtime type name if the namespace import fights you; the
  type lives in `GBX.NET.Engines.Meta`.

## Ghosts: what already exists

Read these before writing code:

- KackyGG `map-tool/Maptool.Service/Ghosts/` (`GhostInspector.cs`, `MapWaypoints.cs`,
  `RouteComparer.cs`, about 1,300 lines). It decodes the car path with GBX.NET 2.5.0.
- KackyGG `.agents/rules/wr-replays-and-ghosts.md`, and the vault notes
  `openplanet/Replays and Ghosts.md` and `research/anticheat/analysis/ghost-inspect-findings.md`.
  Measured facts there:
  - Car samples are `CSceneVehicleVis.EntRecordDelta` (position, speed) on `RecordData`
    entities of class `0x0A018000`.
  - The entity with the most samples is often not the car. Other players' cars carry
    `U04 = 0x0FF00000`. In a server recording the owner's car is the entity whose `U04` equals
    the `SceneUId` of the entity holding the finish event.
  - A car-switch gate starts a new car entity with the same `U04`.
  - Server autosaves record from spawn; shift samples by the finish event time minus race time.
  - A respawn or teleport is a position jump more than 50 km/h above the reported speed.
  - Grid waypoint centre: `x = X*32 + 16`, `y = (Y - 8)*8`, `z = Z*32 + 16`. Note this adds the
    half-cell `+16` that tm2020-mcp's `MapBlock.WorldPosition` (cell minimum corner) does not.
- Copying map-tool's ghost code into this repo creates a hand-kept copy across two repos. Name
  that risk in the commit, and consider a check like KackyGG's `HandKeptCopyTests`.

## Next steps, in order

1. ~~**Ghost path reader**~~ **Done 2026-12-12** (`GhostReader`, `GhostPath`). Matches map-tool
   sample for sample on all 15 KackyGG ghost fixtures. No cross-repo check: no CI has both repos;
   the copy is named in `.agents/rules/ghosts.md`.
2. ~~**Airborne segments**~~ **Done 2026-12-12** (`Flights`, tool `read_ghost_flights`, landing
   matched with `MapGbxFile.NearestTo`). Finding: "no ground contact" is not free flight. Free also
   needs no top contact, no boost, no slow motion; fitted gravity separates open air (about
   25 m/s², 490 human ghosts) from water (2 to 7 m/s²) and a rarer 37 to 40 m/s² regime.
3. **`fetch_map_ghosts`** (Nadeo): **code done 2026-12-12** (`NadeoClient`, `LeaderboardGhosts`),
   tested against a scripted Nadeo. The owner chose top 20 and `User-Agent` "tm2020-mcp / kacky.gg".
   **Not run yet**: the credentials go into `~/.config/tm2020-mcp/nadeo.env`. Top 20 means about
   22 requests per map, about 3 hours for 525 maps; call the tool repeatedly, it resumes.
4. **Jump envelope**: **first cut done 2026-12-12** (`JumpEnvelope`, tool `index_ghost_flights`,
   table in `docs/tm2020-map-geometry.md`). It comes from the 188 human ghosts of the tmanitcheat
   corpus on 22 KR maps. Rerun it on the Nadeo cache once step 3 has run, with `mapsCsv` set to
   KackyGG's `kr-maps.csv`, and replace the table.
5. **Moving items**: **reader and index done 2026-12-12** (`ItemMotionReader`, `MapItem.Motion`
   and `Phase`, `MapSummary.MoverModels`, `EditionSummary.Movers`). Proven on koempi-moving-lab
   (69 movers, 4 models) and KR7 #525 (94 movers, 2,827 still kinematic: the handoff's 2,921 counted
   both). **`write_map` done 2026-12-12** (`MapComposer`): round-tripped on a No Stadium base with
   koempi-moving-lab and KR7 #525 as donors (spawn, finish pieces, movers with motion and phases,
   name and new UID all read back). **Not yet opened in the game**: the owner checks that once on
   the Windows machine, along with the two open questions under "Proven today".

## Rules that bind this work

- **Player data stays local.** Ghosts, per-player routes and anything with an account id or
  name never go into git, issues or docs. Only aggregates go into docs. The repo is public.
  Player names from the tmanitcheat corpus never leave it (KackyGG anticheat rule).
- **Nadeo throttle:** at most 1 request per second per host, retry once on `429` after
  `Retry-After` (KackyGG `.agents/rules/nadeo-club.md`). Read the vault `nadeo-api/` docs, not
  memory.
- **Credentials from the environment only**, never printed or logged: the Nadeo service account
  (`Nadeo__ServiceAccountLogin`, `Nadeo__ServiceAccountPassword`). The `User-Agent` must carry a
  contact; ask the owner which one. Do not put their email in on your own.
- Secret record thresholds make a ghost `url` return 403. Record it and skip the map.
- Maps and corpus indexes never go into git (`.gitignore` covers `*.Map.Gbx` and
  `corpus-index.json`).
- Test first for every behaviour change (`.agents/rules/testing.md`).

## Where things are

- KR1-KR7 maps (Linux box): `/home/fitz/personalProjects/template_servers_hunting_kr7_4f95e45493a5.tar/Maps/KR1..KR7`.
  Elsewhere, rebuild from KackyGG `tools/MapAnalysis/kr-maps.csv`.
- No Stadium base maps (Linux box): `/home/fitz/personalProjects/No Stadium Base Maps`.
- tmanitcheat corpus: on the owner's Mac (`~/personalProjects/tmanitcheat/corpus`), not on the
  Linux box.
- Test map: `Documents/Trackmania/Maps/MCP/mover-test.Map.Gbx` on the Windows game machine.

## Running against the game from WSL

WSL runs in NAT mode there, so a Linux process cannot reach the bridge on Windows
`127.0.0.1:29100`. The MCP is published for Windows instead:

- Source copied to `C:\Users\Klaudusia\tm2020-mcp-win\src`, published with Windows
  `dotnet.exe publish -c Release -o C:\Users\Klaudusia\tm2020-mcp-win\publish`.
- `C:\Users\Klaudusia\tm2020-mcp-win\run-mcp.sh` changes into the publish folder first; a Windows
  exe started from a Linux working directory exits silently.
- Registered for the KackyGG project as `tm2020` (local scope). After a code change, re-copy and
  re-publish. Corpus paths passed to it must be Windows paths
  (`\\wsl.localhost\Ubuntu-24.04\home\fitz\...`).
- Bridge plugin copy: `C:\Users\Klaudusia\OpenplanetNext\Plugins\TM2020Bridge`. Re-copy after a
  plugin change, then reload it in Openplanet.
