---
id: E1.3.c
title: Ball $11 (8E21) and $12 (8E50)
status: done
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Ball/BallMovement8E21.cs; tests/Game.Core.Tests/Movements/Ball/BallCases8E21.cs; src/Game.Core/Movements/Ball/BallMovement8E50.cs; tests/Game.Core.Tests/Movements/Ball/BallCases8E50.cs; tasks/E1-core-match/E1.3-ball-movements/c-8E21-8E50/
owner:
needs: rom
---

# E1.3.c Ball $11 (8E21) and $12 (8E50)

## Goal
Port ball handler(s) 06:8E21, 06:8E50 literally and register them
(see `../GROUP.md`).

## What is known
- Read both; they sit next to the pass handler 8E8F (`ClassicBallPass`).

## Done when
The generic ball handler test passes for these entries, `MesenMatchStepTests` is green and
`NOTES.md` is written.
