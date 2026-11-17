---
id: E1.3.e
title: Ball $17 (926B) and $0B (929F)
status: done
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Ball/BallMovement926B.cs; tests/Game.Core.Tests/Movements/Ball/BallCases926B.cs; src/Game.Core/Movements/Ball/BallMovement929F.cs; tests/Game.Core.Tests/Movements/Ball/BallCases929F.cs; tasks/E1-core-match/E1.3-ball-movements/e-926B-929F/
owner:
needs: rom
---

# E1.3.e Ball $17 (926B) and $0B (929F)

## Goal
Port ball handler(s) 06:926B, 06:929F literally and register them
(see `../GROUP.md`).

## What is known
- Read both routines.

## Done when
The generic ball handler test passes for these entries, `MesenMatchStepTests` is green and
`NOTES.md` is written.
