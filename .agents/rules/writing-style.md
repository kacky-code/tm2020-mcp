---
description: "Plain-English writing pass for docs, markdown, comments, commit messages, and PR/issue bodies: active voice, must over should, no em or en dashes."
paths:
  - "**/*.md"
globs: "**/*.md"
trigger: glob
---

# Writing Style: Plain English, No AI Tells

Applies to every word written for a person to read: chat replies, commit messages, PR and issue bodies, code comments, doc comments, test names, assertion messages, and files under `docs/` and `.agents/`.

## The Rule

Run a two-pass writing check over added text once code is finished:

1. **Remove AI tells.** Use no em dashes and no en dashes; use a comma or end the sentence. Cut puffery, "not just X, but Y", colons used as mid-sentence connectors, bold label-colon pairs that restate the next line, and filler openers ("It is important to note that").
2. **Simplify.** Keep one idea per sentence (20 words max for instructions, 25 max for explanations). Use active voice and name the actor. Write "must", never "should". Keep one term per concept across the document.

In Claude Code, run `/unslop` then `/simple-english:simple-english`. Other assistants must apply the same two passes manually.

## What Must Stay Exact

Keep code, identifiers, commands, flags, config keys, file paths, quoted errors, quoted log lines, numbers, and facts exact. Delete any sentence that cannot become a fact, an instruction, or a number.

## Why

Most readers are not native English speakers, and admins read these docs during live events. Agents also read "should" as optional; exact, active wording prevents vague work.
