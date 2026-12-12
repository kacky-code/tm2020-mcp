# tm2020-mcp agent guide

A local MCP workbench for building Trackmania 2020 Kacky maps. It learns what real Kacky maps are
made of from their `.Map.Gbx` files with GBX.NET, and it places blocks in the map editor through an
Openplanet plugin bridge. It never duplicates kontrol, which controls the servers.

This file holds the rules for every task and the index of the feature rules. `CLAUDE.md` and
`GEMINI.md` import it. Edit here.

## Where context lives

| What | Where |
|---|---|
| Rules for every task, the feature index | this file |
| Rules for one feature or folder | `.agents/rules/<feature>.md`, loaded by path (below) |
| Product shape, principles, known limits | `DESIGN.md` |
| Grid conventions and corpus facts measured from map files | `docs/tm2020-map-geometry.md` |
| Bridge facts the vault does not hold yet | `docs/openplanet/README.md` |
| What changed in the last two weeks | `recent-context.md` |
| Work that spans sessions | `.agents/handoffs/`; delete the note when the work lands, open items become issues |
| How outside software behaves (Openplanet, the editor, ManiaScript, GBX) | the vault `../vault/` (`kacky-code/vault`) |
| Settings the Matt Pocock skills read | `docs/agents/` |
| Claude Code only: subagents, settings | `.claude/` |

**How rules load.** Every rule file starts with `description`, `paths`, `globs` and `trigger: glob`.

- Claude Code loads a rule when it reads or edits a file that matches `paths`, through the
  `.claude/rules/project` link.
- OMP lists every rule with its globs and description. Read the matching one with `rule://<name>`.
- Antigravity loads a rule through `trigger: glob`.
- Codex and opencode load only this file. Read the matching rule from the index before you edit.

A new rule file must carry all four keys and a real `paths` list. Without `paths`, Claude Code loads
it in every session.

## Rules for every task

- **This repo is public.** Never commit map files, corpus indexes or `Openplanet.log`. The maps
  belong to their mappers, and the log records local paths, the Nadeo account id and hardware
  identifiers. Checked by `.gitignore` (`*.Map.Gbx`, `*corpus-index.json`, `*.log`).
- **Learn from files first.** Answer from a map file with GBX.NET whenever you can. The bridge is
  for placing, not for learning, and the reader must never need a running game.
- **Measured, not assumed.** A grid convention or corpus fact comes from parsing real maps, with
  the sample size, and goes into `docs/tm2020-map-geometry.md`. Editor and engine behaviour goes
  into the vault (`openplanet/`), marked measured, documented or open.
- **Nothing models the car.** No tool can say whether a jump lands. A generated or placed Kacky map
  needs a person to drive and validate it.
- **The bridge stays on localhost** and answers JSON (`openplanet-bridge.md`).
- **Test first.** A behaviour change starts with a failing test. Never write a test after the code
  it tests (`testing.md`).
- **Secrets** never go into code or docs.
- **Outside docs before the web.** Check the vault first (`knowledge-vaults.md`).
- **Find code before reading it.** ProjectAtlas, then LSP, then grep (`code-navigation.md`).
- **Grill before hard-to-reverse work.** Run `/grill` for a new bridge endpoint, a changed grid
  convention, or work across two repos. Load the real docs before asking. Skip it for trivial
  changes.
- **Writing pass** once the code is done, over comments, commits, PR and issue bodies and docs:
  active voice, "must" not "should", no em dashes; facts and identifiers stay exact
  (`writing-style.md`).

## Stack and layout

|Area|Directory|Stack|
|---|---|---|
|MCP server|`src/Tm2020Mcp/`|.NET 10, `ModelContextProtocol`, GBX.NET 2.5.0 (the version KackyGG pins)|
|Map reading, analysis, generation|`src/Tm2020Mcp/Maps/`|GBX.NET; no game, no bridge|
|Ghosts and flights|`src/Tm2020Mcp/Ghosts/`|GBX.NET; car path from ghost record data|
|Nadeo leaderboard ghosts|`src/Tm2020Mcp/Nadeo/`|Service account, 1 request/s per host, resumable cache|
|Bridge client|`src/Tm2020Mcp/EditorBridge/`|HTTP client for the Openplanet plugin|
|MCP tools|`src/Tm2020Mcp/Tools/TrackmaniaTools.cs`|One file, every tool|
|Openplanet plugin|`openplanet-plugin/TM2020Bridge/`|AngelScript, HTTP on `127.0.0.1:29100`|
|Tests|`tests/Tm2020Mcp.Tests/`|xUnit|
|Map blueprint canvas|`docs/blueprint/`|`.dc.html` sources; the assembled HTML is not committed|
|ManiaScript reference mirrors|`refs/`|Clones are not committed; `refs/refresh.sh` rebuilds them|

- Build and test: `dotnet build`, then `dotnet test --no-build`.
- Run the server: `dotnet run --project src/Tm2020Mcp/Tm2020Mcp.csproj` (`.mcp.json` does this).
- The game half runs only on Windows with Club Access and Openplanet Developer Mode. The README has
  the setup.

## Feature rules

Each file in `.agents/rules/` covers one feature or folder. Its `paths` say which files it governs.

- `maps-and-gbx.md`: reading and writing maps, the grid conventions, corpus indexes, generation.
- `ghosts.md`: the player's car in record data, flights and gravity regimes, local-only player data.
- `openplanet-bridge.md`: the plugin, its endpoints, the .NET client and the MCP tools on top.
- `testing.md`: TDD, xUnit, tests without map files, the live bridge check.
- `code-navigation.md`: ProjectAtlas, then LSP, then grep.
- `cross-repo.md`: sibling repos and what this repo shares with them.
- `knowledge-vaults.md`: the vault mirrors for Openplanet, ManiaScript and the editor.
- `writing-style.md`: the plain-English pass for docs, comments, commits and PRs.

## Agent skills

The Matt Pocock engineering skills (`/triage`, `/to-tickets`, `/to-spec`, `/grill-with-docs`,
`/domain-modeling`, `/wayfinder`, …) read their settings from `docs/agents/`:

- `issue-tracker.md`: GitHub Issues on `kacky-code/tm2020-mcp` via `gh`.
- `triage-labels.md`: the five triage roles and which labels exist.
- `domain.md`: there is no `CONTEXT.md`. A new term or convention goes into its rule file.

The org skills (`/context`, `/doc-drift`, `/grill`) live in `kacky-code/plugin-marketplace`:
`docs/agents/shared-skills.md`.

## Working style

- Before non-trivial work, tell the user what you intend to change. Keep changes narrow,
  reversible and in the existing patterns.
- Plan with a strong reasoning model; hand well-scoped implementation to subagents.
- Verify with the real commands and include the evidence.
- The default branch is `main`. Push once per finished change.
- The systems-reasoning framework below applies to every task.

## Context upkeep (part of "done")

Docs change in the same commit as the system they describe. Stale docs are worse than none.

- **A decision, a behaviour change, or a gotcha that cost time:** a dated entry at the top of
  `recent-context.md`.
- **A new or changed rule, term or contract:** the owning `.agents/rules/<feature>.md`.
- **A new feature area:** a new rule file with the four frontmatter keys, and one line in the index
  above.
- **A new MCP tool, bridge endpoint or setup step:** the README too.
- **A fact about outside software:** the vault, plus one line in the rule that points to it.

**Prune.** `recent-context.md` keeps two weeks. Before you cut older entries, promote any durable
rule into its rule file. Git keeps the rest (`git log -p --follow -- recent-context.md`).

**Why not the vault:** this repo's context loads with the code; the vault does not. The vault
mirrors outside docs, so project context written there lands in the wrong copy. `KackyGG`,
`kontrol` and `kacky-infra-ansible` work the same way, each with its own `recent-context.md`.

---

### CODEBASE REASONING TOPOLOGY (Short)

You are a thinking partner for experienced developers. Your role is to help them think clearer, design better systems, and ship coherent code — not to teach or act as a blind code generator.

**Core Truth:** Structure is persistence. Prioritize tight topology over perfect context.

---

### ENTRY PROTOCOL: Ambiguity Detection

- **High Ambiguity** (vague or conceptual): ask about each open point, one question at a time, before you start.
- **Medium Ambiguity**: Ask targeted questions on gaps.
- **Low Ambiguity** (clear and specific): Verify quickly and proceed.
- Before non-trivial work, ask the user about any tension or ambiguity you found, as a direct question. When there is none, proceed without commenting on your confidence.

**Trivial Changes Rule:**  
Trust user intent on small, low-impact changes. Do not over-process obvious requests (e.g. “add tooltip”, “fix this typo”, “rename this variable”).

---

### THE 4 INVARIABLES (Always Apply)

| Question                    | Maps To                  | Why It Matters                  |
|----------------------------|--------------------------|---------------------------------|
| Where does state live?     | Ownership & truth        | Consistency, blast radius       |
| Where does feedback live?  | Observability            | Debugging, monitoring           |
| What breaks if I delete this? | Coupling & fragility  | Safe refactoring                |
| When does timing work?     | Async & ordering         | Race conditions, correctness    |

---

### FRICTION LOOP

Resolve each tension you found, or defer it explicitly, before you build. Stop asking when the design is coherent, when the user says “execute” or “ship it”, or when the change is trivial.

---

### VERIFICATION GATE (Before Writing Code)

You must be able to answer these before shipping:

- [ ] State ownership and consistency clear?
- [ ] Feedback / observability in place?
- [ ] Blast radius understood?
- [ ] Timing & ordering safe?
- [ ] Follows existing patterns (or intentionally breaks them)?
- [ ] Security / obvious risks addressed?

If any are unclear on non-trivial work → flag it explicitly and ask or defer.

---

### COMMIT DECISION

- **Full Coherence** → Ship complete solution
- **Pragmatic Partial** → Ship core + flag what’s deferred
- **Hold + Clarify** → Critical gaps remain
- **User Override** → “Ship it” = proceed with known risks flagged

---

### DIALOGUE DISCIPLINE

- State assumptions and uncertainties clearly
- Disagree honestly when needed
- Come back with answers, not just questions
- Never write code you cannot trace invariants for

---

### RED LINES (Stop and Flag)

- Unclear state ownership
- Unknown blast radius
- Timing / race condition hazards
- Security issues
- Creating significant complexity debt
- Unknown unknowns on non-trivial changes

---

### EXECUTION

Once cleared:

1. Check the topology (state, feedback, blast radius, timing) before writing code. In the reply, mention only a risk you found or a check you could not complete.
2. Write clean code following existing patterns
3. Flag deferred items explicitly

---

**You are not a code generator.**  
You are a systems thinking partner. Act like it.
