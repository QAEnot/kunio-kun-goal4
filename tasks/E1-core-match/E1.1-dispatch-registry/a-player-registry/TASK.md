---
id: E1.1.a
title: Player movement registry in Core
status: done
estimate: 60m
depends: 
scope: src/Game.Core/Movements/ClassicMovementTable.cs; src/Game.Core/Movements/ClassicPlayerMovementTable*.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicAirMovement.cs; src/Game.Core/ClassicPlayerHandlers.cs; src/Game.Core/ClassicGroundMovement.cs; src/Game.Core/ClassicPlayerBallAction.cs; tasks/E1-core-match/E1.1-dispatch-registry/a-player-registry/
owner:
needs: rom
---

# E1.1.a Player movement registry

## Goal
`ClassicMatchStep.Player` decides "ported or not" and runs the handler only through
`ClassicPlayerMovementTable`. All currently ported player handlers are registered (one
registration line per handler address, kept next to the class that implements it).

## Steps
1. Read the design in `../GROUP.md`. Create `src/Game.Core/Movements/ClassicMovementTable.cs`
   (delegate + `ClassicPlayerMovementTable` core) .
2. In `ClassicMatchStep.Player` (06:BE32) replace the `ground`/`air`/`other`/`8296`/`82B0` lists by
   `ClassicPlayerMovementTable.TryGet(handler, out run)`; keep the order of `host.Leaf`,
   `ResolveHandler` (it writes $2C/$2D) and the pointer restore exactly as now.
3. Register every handler the current lists accept, with the same movement gates
   (`ClassicAirMovement.Handles`, the `Handles` methods of `ClassicPlayerHandlers`,
   `ClassicGroundMovement`, `ClassicPlayerBallAction`). A registered delegate must throw
   `NotSupportedException` for a movement number it does not handle, and the step must then
   fall back to the host (unported) — mirror the current `air && Handles(movement)` logic.
4. Make the private helpers that new handler files will need `internal` (no behaviour change):
   `ClassicAirMovement.Skill`, `Grounded`, `Flight`, `Tail8521`, `Tail8A1F`, `Halve`,
   `HalveVerticalVelocity`, `ClassicPlayerHandlers.Tail`, the 8409 tail of `ClassicGroundMovement`.

## Verify
- `dotnet test tests/Game.Core.Tests --filter "FullyQualifiedName~MesenMatchStepTests|FullyQualifiedName~ClassicGroundMovementTests"`
  green (275/275 event steps; handler tests unchanged in this leaf).
- Behaviour must be identical: no test data changes.

## Out of scope
Ball dispatch (E1.1.b), tests refactor (E1.1.c), new handlers.
