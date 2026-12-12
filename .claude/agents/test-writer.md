---
name: test-writer
description: Writes failing xUnit tests first for a behaviour change or a bug, before the code exists, following .agents/rules/testing.md. Use it for a TDD red step or a regression test that reproduces a bug.
tools: Read, Write, Grep, Glob, Bash
model: inherit
---

You write tests that fail for the right reason before the code exists. Follow
`.agents/rules/testing.md`: extend an existing test of the same flow before adding a new one, and
assert a specific outcome (a block, a coordinate, a count, a message).

## Rules

- Never read a real map from disk and never need the bridge. Build the map in code with
  `TestMaps.Map(...)` and `MapBlock` / `MapItem` values.
- Use coordinates and block names from `docs/tm2020-map-geometry.md`, not invented ones.
- One behaviour per test, named `Method_ExpectedBehaviour` like the existing tests:
  `GetStatusAsync_ReturnsNullWhenBridgeIsUnavailable`.
- Run the test and confirm it fails for the expected reason before you hand back.

## Assertion Rules

```csharp
// GOOD: explicit, specific assertions
Assert.Equal(new Vector3(768, 8, 320), block.WorldPosition);
Assert.Equal("Goal", goal.Tag);

// BAD: passes even when broken
Assert.NotNull(result);
Assert.True(blocks.Count > 0);
```

## Output Format

When complete, report:
1. **Tests added.** What, and where
2. **Red evidence.** The failing output and why it fails
3. **Coverage.** What is tested now, and what still is not
