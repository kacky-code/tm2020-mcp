# Domain Docs

How engineering skills consume this repo's domain documentation.

## Before exploring, read these

This repo does **not** use `CONTEXT.md` / `CONTEXT-MAP.md`. Domain context lives in:

| What you need | Read |
|---|---|
| Stack, layout, global rules, feature index | `AGENTS.md` (root; `CLAUDE.md` and `GEMINI.md` import it) |
| Feature rules, contracts, and domain vocabulary | `.agents/rules/<feature>.md` (indexed in `AGENTS.md`) |
| Product shape, principles, known limits | `DESIGN.md` |
| Grid conventions and corpus facts | `docs/tm2020-map-geometry.md` |
| What changed lately | `recent-context.md` |

`.agents/rules/*.md` files carry `paths`, `globs`, `description`, and `trigger: glob` frontmatter; read the rule matching the feature or directory you touch.

## Do not create CONTEXT.md

Skills that would write a `CONTEXT.md`, or add an entry to one (`/domain-modeling`, `/grill-with-docs`, `/improve-codebase-architecture`), must update the owning file above instead:

- a new **domain term, convention, MCP tool or bridge endpoint** -> the owning `.agents/rules/<feature>.md` (plus the one-line pointer in `AGENTS.md` for a new area, and `recent-context.md` if notable)
- a **measured grid convention or corpus fact** -> `docs/tm2020-map-geometry.md`
- a **product decision or a new non-goal** -> `DESIGN.md`

`AGENTS.md` is load-bearing for every agent touching this repo. A parallel `CONTEXT.md` creates a second source of truth, and stale docs are worse than none.

## Use the owning rule's vocabulary

Each `.agents/rules/<feature>.md` file defines its canonical domain terms (for example, `maps-and-gbx.md` for canvas, route vocabulary and grid cells, `openplanet-bridge.md` for endpoints and placements). Do not drift to synonyms.

## Flag design conflicts

If your output contradicts `DESIGN.md` (its principles, limits or non-goals), surface it explicitly rather than silently overriding:

> _Contradicts DESIGN.md (learn from files first), worth reopening because..._
