---
description: "Local knowledge vault (../vault/): Openplanet, ManiaScript, the map editor and GBX, read before the web."
paths:
  - "openplanet-plugin/**"
  - "src/Tm2020Mcp/EditorBridge/**"
  - "src/Tm2020Mcp/Maps/**"
  - "docs/**"
  - "refs/**"
globs: "openplanet-plugin/**, src/Tm2020Mcp/EditorBridge/**, src/Tm2020Mcp/Maps/**, docs/**, refs/**"
trigger: glob
---

# Knowledge vault (`../vault/`)

Read `../vault/` (`github.com/kacky-code/vault`, private, a sibling checkout) before any web search.
Guard for its absence; CI does not have it. Never store this repo's project context in the vault.

| Working on | Read |
|---|---|
| The bridge, editor behaviour, AngelScript traps, the inventory and items | `../vault/openplanet/` |
| The full engine class dump | `../vault/openplanet/raw/op-tm-api-docs/` |
| The editor plugin API | `../vault/maniascript/Map Editor Plugins.md` |
| ManiaScript in general | `../vault/maniascript/`, `../vault/maniascript-references/` |
| TM2020 gameplay, blocks, editors, map format | `../vault/trackmania-wiki/index.md` (`pages/`, `raw/`) |
| Replays and ghosts | `../vault/openplanet/Replays and Ghosts.md` |
| How the game works inside (reverse engineering) | `../vault/research/trackmania-re/` |
| Other SDKs | `context7` MCP (`resolve-library-id`, then `query-docs`) |

The Trackmania wiki renders its articles inside a server-side SPA template, so a plain fetch of the
live page loses the content. Read the mirror.

A new measured fact about the editor or engine goes into the vault, marked measured, documented or
open. This repo keeps only what the bridge measured and the vault does not hold yet
(`docs/openplanet/README.md`).
