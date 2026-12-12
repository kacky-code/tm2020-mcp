---
description: "Code navigation order: ProjectAtlas index first (atlas_watch_once, atlas_session_brief), then LSP for definitions and references, then grep for literals."
paths:
  - "src/**"
  - "tests/**"
  - "openplanet-plugin/**"
globs: "src/**, tests/**, openplanet-plugin/**"
trigger: glob
---

# Finding code: ProjectAtlas first, then LSP, then grep

This repo is indexed by **ProjectAtlas** (`.projectatlas/`, SQLite, local). Use it to *locate* code
before reading it. The failure it prevents is the expensive one: opening six plausible files to find
the one that matters, and paying for all six.

This file's body is **identical in `KackyGG`, `kontrol`, `kacky-infra-ansible` and `tm2020-mcp`**;
only the frontmatter differs per repo. It deliberately carries no repo-specific facts, so the
copies cannot drift into disagreeing. Change one, copy to the others. Anything true of only one
repo belongs in that repo's own rules, not here.

**It is local state, not repo state.** `.projectatlas/` is gitignored, so a fresh clone does not have
it and CI never will. Everything below is conditional on the `atlas_*` MCP tools actually being
present. If they are not, fall back to LSP and grep and say so; do not tell someone their tooling is
broken because an optional index is missing. First-time setup on a new checkout is one
`projectatlas init`.

## The order, and why each layer exists

1. **ProjectAtlas answers "where is this?"** across the whole repo without opening any of it.
2. **LSP answers "what is this, exactly?"** (`goToDefinition`, `findReferences`, `hover`). Once a
   file is selected, the language server is the authority on semantics and call sites. ProjectAtlas
   relations are an index; the LSP is the compiler's own view. Before renaming anything or changing
   a signature, `findReferences` is still the check.
3. **Grep answers "where does this string appear?"** Comments, config values, log messages, anything
   that is not a symbol. It is the right tool for that and the wrong one for the first two questions.

## The short path

- `atlas_watch_once` **first, before anything else in the session.** The working tree has usually
  moved since the index was last built: another agent, a branch switch, a merge, a rebase. One call
  costs a few seconds and stops every later answer from resting on a stale index. Run it even when
  the task looks too small to need a lookup, because that is the case where nobody notices the index
  is wrong.
- `atlas_session_brief` with the task as `query` and `compact: true`. One call. It returns ranked
  folders and files plus a typed next call, and following that next call directly is the whole
  point. Do not re-discover what it already ranked.
- `atlas_file_summary` / `atlas_outline` for structured facts about a selected file before opening
  source.
- `atlas_symbols` and `atlas_symbol_relations` for functions, imports, calls, containment.
- `atlas_search` for filtered text matches (`file_pattern`, `regex`, `fuzzy`).
- `atlas_slice` for the exact lines or symbol once selection is settled. Reading a whole file is the
  last resort, not the first move.
- `atlas_watch_once` after local edits, so the next agent's index is not stale.

Fall back to `atlas_overview` / `atlas_folders` / `atlas_files` only when the brief returns no
actionable candidate, or when broad repository structure is itself the task.

## Two things to know about the index

**A stale index refuses to answer.** It returns `refresh_required` with the changed-path count and
names `atlas_watch_once` as the remedy, rather than quietly serving an old answer. That is the
behaviour to rely on: trust a successful read, and refresh when told to. Do not work around a
`refresh_required` by falling back to grep without refreshing first.

**Purposes and health findings are generated until somebody reviews them.** Check `purpose_status`
on what comes back: `suggested` with `purpose_source: generated` means a machine wrote it from the
symbol names, so it is a ranking signal and not a statement about intent. Never quote a generated
purpose back as if it were documentation. Likewise `atlas_health` is not a backlog; each repo's own
lint, test and review gates are what actually govern changes, and a large unresolved finding count
is the normal state of a repo nobody has curated in ProjectAtlas.
