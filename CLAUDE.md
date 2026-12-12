# tm2020-mcp, Claude Code guidance

Shared project guidance is in `AGENTS.md`. Edit shared rules there. This file only resolves Claude
Code plugin conflicts.

## Plugin conflicts

Repository rules override plugin guidance.

- **Process:** Trivial changes skip brainstorming. Non-trivial or hard-to-reverse work uses `/grill`
  instead of superpowers brainstorming. If a task-specific skill applies, still use it.
- **Tests:** For a behaviour change, follow `.agents/rules/testing.md`: test first. If behaviour
  changes, "trivial" is not an exemption.
- **Writing:** Follow `.agents/rules/writing-style.md`. In Claude Code, run `/unslop`. Then, if
  `/simple-english:simple-english` is available, run it. The repository writing standard decides
  any conflict.

@AGENTS.md
