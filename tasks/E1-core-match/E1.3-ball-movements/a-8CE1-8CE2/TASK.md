---
id: E1.3.a
title: Ball $00 (8CE1) and $16 (8CE2)
status: todo
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Ball/BallMovement8CE1.cs; tests/Game.Core.Tests/Movements/Ball/BallCases8CE1.cs; src/Game.Core/Movements/Ball/BallMovement8CE2.cs; tests/Game.Core.Tests/Movements/Ball/BallCases8CE2.cs; tasks/E1-core-match/E1.3-ball-movements/a-8CE1-8CE2/
owner:
needs: rom
---

# E1.3.a Ball $00 (8CE1) and $16 (8CE2)

## Goal
Port ball handler(s) 06:8CE1, 06:8CE2 literally and register them
(see `../GROUP.md`).

## What is known
- `8CE1` is an `RTS` (ball movement 0 does nothing). `8CE2` ($16): read `asm.py list 06 8CE2 --max 60`.

## Done when
The generic ball handler test passes for these entries, `MesenMatchStepTests` is green and
`NOTES.md` is written.
