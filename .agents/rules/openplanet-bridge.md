---
description: "The Openplanet bridge: the AngelScript plugin, its localhost JSON endpoints, the .NET client and the MCP tools on top, and the live reload check."
paths:
  - "openplanet-plugin/**"
  - "src/Tm2020Mcp/EditorBridge/**"
  - "src/Tm2020Mcp/Tools/**"
  - "tests/Tm2020Mcp.Tests/EditorBridge/**"
  - "docs/openplanet/**"
globs: "openplanet-plugin/**, src/Tm2020Mcp/EditorBridge/**, src/Tm2020Mcp/Tools/**, tests/Tm2020Mcp.Tests/EditorBridge/**, docs/openplanet/**"
trigger: glob
---

# Openplanet bridge

`openplanet-plugin/TM2020Bridge/` is the AngelScript plugin. It owns the HTTP bridge and all direct
Trackmania and Openplanet interaction. `src/Tm2020Mcp/EditorBridge/` is its .NET client, and
`src/Tm2020Mcp/Tools/TrackmaniaTools.cs` exposes the MCP tools.

## Endpoints

- Keep every endpoint on `127.0.0.1`. The bridge is never reachable from another machine.
- Every response is JSON.
- A new endpoint gets a matching .NET client method. Add an MCP tool only when an agent needs it.
- `GetBlockModelFromName` returns null for an unknown name and does not throw. A placement request
  must report per-block failures, or a typo looks like a placement that did nothing.

## Changing the plugin

- `dotnet` cannot check AngelScript. Avoid syntax-risky changes when a .NET-side tool is enough.
- Document any Openplanet reload a change needs.
- After a plugin change, reload the plugin in Openplanet and read `Openplanet.log` when a running
  game is available. When it is not, say so in the hand-off. Never commit the log.

## Where facts go

- Editor and engine behaviour belongs in the vault (`openplanet/`, marked measured, documented or
  open). Read it before you touch the bridge.
- `docs/openplanet/README.md` keeps only what the bridge measured and the vault does not hold yet.
  Move a note to the vault once it is confirmed there.
