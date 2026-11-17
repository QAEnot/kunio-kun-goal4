---
id: E1.3.d
title: Ball $0E (9226) and $0A (924C)
status: todo
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Ball/BallMovement9226.cs; tests/Game.Core.Tests/Movements/Ball/BallCases9226.cs; src/Game.Core/Movements/Ball/BallMovement924C.cs; tests/Game.Core.Tests/Movements/Ball/BallCases924C.cs; tasks/E1-core-match/E1.3-ball-movements/d-9226-924C/
owner:
needs: rom
---

# E1.3.d Ball $0E (9226) and $0A (924C)

## Goal
Port ball handler(s) 06:9226, 06:924C literally and register them
(see `../GROUP.md`).

## What is known
- `9226`: `LDA #$0A; JSR 9927` (re-initialises as movement $0A) and copies the carrier's velocity … read with `asm.py list 06 9226 --max 60`.

## Done when
The generic ball handler test passes for these entries, `MesenMatchStepTests` is green and
`NOTES.md` is written.
