---
id: E1.2.d
title: Movements $27 (862B) and $2A (8651)
status: todo
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Player/Movement862B.cs; tests/Game.Core.Tests/Movements/Player/Cases862B.cs; src/Game.Core/Movements/Player/Movement8651.cs; tests/Game.Core.Tests/Movements/Player/Cases8651.cs; tasks/E1-core-match/E1.2-player-movements/d-862B-8651/
owner:
needs: rom
---

# E1.2.d Movements $27 (862B) and $2A (8651)

## Goal
Port handler(s) 06:862B, 06:8651 literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known
- Read `asm.py list 06 862B --max 60` and `asm.py list 06 8651 --max 60`; identify tails from the map in CONTEXT.md.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
