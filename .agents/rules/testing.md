---
description: "TDD with xUnit, tests that need no map files and no game, the build and test commands, and the live bridge check."
paths:
  - "tests/**"
  - "src/**"
globs: "tests/**, src/**"
trigger: glob
---

# Testing

## Test first

- A behaviour change starts with a failing test. Write or update the test, watch it fail for the
  right reason, then write the least code that passes. Never write a test after the code it tests.
- A bug fix starts with a test that reproduces the bug.
- A new case goes into an existing test of the same flow before you add a new test.
- Every test asserts a specific outcome: a block, a coordinate, a count, a message. "It ran" is not
  a test.

## No map files, no game

- Tests never read a real map from disk and never need the bridge. Build blocks in code
  (`TestMaps.cs`) or through the flattened `MapBlock`. The maps belong to their mappers and the
  repo is public.

## Before you push

```bash
dotnet build
dotnet test --no-build
```

A change to the Openplanet plugin also needs the live check in `openplanet-bridge.md`. When no
game is available, say so.

## Delivery evidence

Name the tests you added or changed, the red-to-green evidence, and the commands you ran with
their results.
