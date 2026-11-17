---
id: E1.3.b
title: Ball $0F (8D39) and $18 (903B)
status: done
estimate: 30m
depends: 
scope: src/Game.Core/Movements/Ball/BallMovement8D39.cs; tests/Game.Core.Tests/Movements/Ball/BallCases8D39.cs; src/Game.Core/Movements/Ball/BallMovement903B.cs; tests/Game.Core.Tests/Movements/Ball/BallCases903B.cs; tasks/E1-core-match/E1.3-ball-movements/b-8D39-903B/
owner:
needs: rom
---

# E1.3.b Ball $0F (8D39) and $18 (903B)

## Goal
Port ball handler(s) 06:8D39, 06:903B literally and register them
(see `../GROUP.md`).

## What is known
- `8D39` ($0F): movement := 2, `$0525` := 0, then falls into 8D43 (already ported as movement 2: 9927/9856 when fresh, far $0C, 9642). Note the fall-through: the fresh check then sees movement 2 (< $80).
- `903B` ($18): read `asm.py list 06 903B --max 40`.

## Done when
The generic ball handler test passes for these entries, `MesenMatchStepTests` is green and
`NOTES.md` is written.
