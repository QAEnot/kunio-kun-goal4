---
id: E1.3.f
title: Ball $10 (92D4) and $0D (93D1)
status: done
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Ball/BallMovement92D4.cs; tests/Game.Core.Tests/Movements/Ball/BallCases92D4.cs; src/Game.Core/Movements/Ball/BallMovement93D1.cs; tests/Game.Core.Tests/Movements/Ball/BallCases93D1.cs; tasks/E1-core-match/E1.3-ball-movements/f-92D4-93D1/
owner:
needs: rom
---

# E1.3.f Ball $10 (92D4) and $0D (93D1)

## Goal
Port ball handler(s) 06:92D4, 06:93D1 literally and register them
(see `../GROUP.md`).

## What is known
- `93D1` is also the subroutine 'velocity from angle × factor A' already ported privately as `ClassicBallCarry.AngleVelocity`; as a table handler it runs with A = the value the dispatcher left (check 06:8C9D: JMP ($2C) after `LDA` of the high byte).
- `92D4` ($10): read `asm.py list 06 92D4 --max 70`.

## Done when
The generic ball handler test passes for these entries, `MesenMatchStepTests` is green and
`NOTES.md` is written.
