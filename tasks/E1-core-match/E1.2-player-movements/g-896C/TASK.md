---
id: E1.2.g
title: Movements $49/$4B/$4D/$4F (896C)
status: todo
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Player/Movement896C.cs; tests/Game.Core.Tests/Movements/Player/Cases896C.cs; tasks/E1-core-match/E1.2-player-movements/g-896C/
owner:
needs: rom
---

# E1.2.g Movements $49/$4B/$4D/$4F (896C)

## Goal
Port handler(s) 06:896C literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known

- `896C`: fresh: 9927, sound $3C, Z velocity 0, action timer `$04BD = ($05FD + 2) * 4` (wind
  strength); running: reads `$04BD` … read the rest with `asm.py list 06 896C --max 80`.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
