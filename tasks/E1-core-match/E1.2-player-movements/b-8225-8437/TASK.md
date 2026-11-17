---
id: E1.2.b
title: Movements $06 (8225) and $1D (8437)
status: done
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Player/Movement8225.cs; tests/Game.Core.Tests/Movements/Player/Cases8225.cs; src/Game.Core/Movements/Player/Movement8437.cs; tests/Game.Core.Tests/Movements/Player/Cases8437.cs; tasks/E1-core-match/E1.2-player-movements/b-8225-8437/
owner:
needs: rom
---

# E1.2.b Movements $06 (8225) and $1D (8437)

## Goal
Port handler(s) 06:8225, 06:8437 literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known

- `8225` ($06): fresh: 9927, 9CC9, 9FDA, sound $46; every step A5A7, then a weather check
  (`$0466 & $7F == 1`), the electric-ball timer `$0525` (8B6C when 0) and animation $24 on odd
  steps; 9D29. Note there is no friction/integration tail.
- `8437` ($1D): 9927 on entry; every step 9CE4, 9D19, profile 5 (99EB), then the 8409 ground tail.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
