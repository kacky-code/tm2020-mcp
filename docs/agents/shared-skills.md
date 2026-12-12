# Shared skills

The `kacky-code/plugin-marketplace` skills and how to install them. Kept in step with the copy in
`kacky-infra-ansible`.

These live in the internal marketplace, `kacky-code/plugin-marketplace`, as one copy rather than a
hand-copied file per repo. Install once:

```
/plugin marketplace add kacky-code/plugin-marketplace
/plugin install kacky-workflow@kacky
```

| Skill | Use when |
|---|---|
| `/context` | Wrapping up non-trivial work. Writes the `recent-context.md` entry, promotes durable findings into `.agents/rules/` and prunes past ~800 lines. This runs the upkeep rule in `AGENTS.md`. |
| `/doc-drift` | After moving or deleting anything, or before a docs cleanup. Greps a ledger of retired paths, repos and stacks against every tracked doc. Reports, never edits. |
| `/grill` | Before non-trivial or hard-to-reverse work. Interviews you one question at a time, checked against this repo's rules and the authoritative external docs. |

They used to be committed in `.claude/skills/`. Three hand-maintained copies drifted, so they moved
to the marketplace on 2026-09-04. The trade is that a fresh clone no longer carries them, and you
install the marketplace once per machine instead. The body of `.agents/rules/code-navigation.md` is
still identical across the repos and still copied by hand.

Other plugins in the same marketplace: `kacky-backend`, `kacky-trackmania`, `kacky-infra`,
`kacky-docs` and `kacky-house-style`.
