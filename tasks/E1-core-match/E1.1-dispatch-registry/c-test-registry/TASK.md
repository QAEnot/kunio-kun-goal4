---
id: E1.1.c
title: Registry-driven handler tests
status: done
estimate: 60m
depends: E1.1.b
scope: tests/Game.Core.Tests/Movements/; tests/Game.Core.Tests/ClassicGroundMovementTests.cs; tests/Game.Core.Tests/ClassicBallRollTests.cs; tests/Game.Core.Tests/ClassicActionMotionTests.cs; tasks/E1-core-match/E1.1-dispatch-registry/c-test-registry/
owner:
needs: rom
---

# E1.1.c Registry-driven handler tests

## Goal
The generic ROM differential tests enumerate handlers from data that each handler contributes
in its own test file, so adding a handler never edits a shared list.

## Steps
1. Create `tests/Game.Core.Tests/Movements/PlayerMovementCases.cs` with a partial static class
   that collects `(ushort entry, byte movement, generator hints)` via the same static-field
   pattern (`Case(0x84A8, 0x28, subtypes: 2)`), and the same for the ball.
2. Move every current `[InlineData]` of
   `ClassicGroundMovementTests.IdleAndMoveMatchCompleteRomCallsOnBoundedMatchStates` and of
   `ClassicBallRollTests.ContactAndRollingHandlersMatchRom` into per-handler case files under
   `tests/Game.Core.Tests/Movements/Player/` and `.../Ball/` (one file per handler address,
   e.g. `Cases84A8.cs`). Move the per-movement generator special cases (animation subtype
   bounds for 07, 09/0A, 0B..0D, 16, 26, 28/29, 3E/3F, …) into the hints.
3. Switch both tests to `[MemberData]` over the collected cases, and `ClassicActionMotionTests.RunCore`
   to dispatch registered player/ball handlers through the Core tables (keep its other cases).

## Verify
Same number of test cases and the same results as before the refactor (compare the test count
printed by `dotnet test` before and after); `MesenMatchStepTests` green.
