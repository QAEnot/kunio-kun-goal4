---
id: E1.2.h
title: Movements $43 (8B27), $47 (8B37), $44 (8B59)
status: todo
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Player/Movement8B27.cs; tests/Game.Core.Tests/Movements/Player/Cases8B27.cs; src/Game.Core/Movements/Player/Movement8B37.cs; tests/Game.Core.Tests/Movements/Player/Cases8B37.cs; src/Game.Core/Movements/Player/Movement8B59.cs; tests/Game.Core.Tests/Movements/Player/Cases8B59.cs; tasks/E1-core-match/E1.2-player-movements/h-8B27-8B37-8B59/
owner:
needs: rom
---

# E1.2.h Movements $43 (8B27), $47 (8B37), $44 (8B59)

## Goal
Port handler(s) 06:8B27, 06:8B37, 06:8B59 literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known

- `$43` is the movement 8C8B forces when state bit 0 is set (knocked down?). `8B27`/`8B37`: fresh
  9927 + launch $0A / $00, then `8B44`. Read `asm.py list 06 8B27 --max 70`.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
