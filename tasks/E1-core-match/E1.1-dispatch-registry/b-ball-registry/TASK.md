---
id: E1.1.b
title: Ball movement registry in Core
status: todo
estimate: 45m
depends: E1.1.a
scope: src/Game.Core/Movements/ClassicBallMovementTable*.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicBallCarry.cs; src/Game.Core/ClassicBallRoll.cs; src/Game.Core/ClassicBallPass.cs; src/Game.Core/ClassicShot.cs; tasks/E1-core-match/E1.1-dispatch-registry/b-ball-registry/
owner:
needs: rom
---

# E1.1.b Ball movement registry

## Goal
`ClassicMatchStep.BallHandler` (06:8C9D, table 06:8CAF) uses `ClassicBallMovementTable` like the
player side from E1.1.a. Register all handlers accepted today
(`8D6A 8E8F 8EE9 8F7B 8FEE 8FC8 8D43 905F 90DA 9147 935A 938D 8D55`) with their current classes.

## Steps
1. Add `ClassicBallMovementTable` (same pattern as the player table; reuse the delegate).
2. Replace the `ported` list and the `switch` in `BallHandler`; keep `host.Leaf` order and the
   $2C/$2D save/restore around `ClassicBallPass.ResolveHandler`.

## Verify
`MesenMatchStepTests` and `ClassicBallRollTests` green, no test data changes.
