---
description: "Sibling Kacky repos, the vault, and what tm2020-mcp shares with KackyGG: the GBX.NET version and the KR map manifest."
paths:
  - "src/Tm2020Mcp/Tm2020Mcp.csproj"
  - "src/Tm2020Mcp/Maps/CorpusIndex.cs"
  - "docs/tm2020-map-geometry.md"
globs: "src/Tm2020Mcp/Tm2020Mcp.csproj, src/Tm2020Mcp/Maps/CorpusIndex.cs, docs/tm2020-map-geometry.md"
trigger: glob
---

# Cross-repository work

| Repo | Local path | GitHub | Purpose |
|---|---|---|---|
| **tm2020-mcp** | `.` | `kacky-code/tm2020-mcp` | Map workbench: read, analyse and place maps |
| **KackyGG** | `../KackyGG` | `kacky-code/KackyGG` | API, frontends, Discord bot, map-tool (GBX worker) |
| **kontrol** | `../kontrol` | `kacky-code/kontrol` | Server controller; this repo never duplicates it |
| **kacky-infra-ansible** | `../kacky-infra-ansible` | `kacky-code/kacky-infra-ansible` | Servers and deploys; owns `docs/architecture.md` |
| **vault** | `../vault` | `kacky-code/vault` | Mirrors of outside docs (`knowledge-vaults.md`) |

## What this repo shares

- **GBX.NET version.** KackyGG's `map-tool` pins GBX.NET (2.5.0 today). Keep this repo on the same
  version, so a fact measured here holds in map-tool.
- **The KR map manifest.** KackyGG's `tools/MapAnalysis/kr-maps.csv` lists all 525 KR map files
  with number, edition, UID, author time and public URL. It is the reproducible source of the corpus.
- **Map files.** The maps live in KackyGG's public CDN. Never copy them into this repo.

## Hand back on the default branch

Before you hand back, park every working copy you touched on its default branch.
