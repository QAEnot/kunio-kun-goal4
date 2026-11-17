---
id: E1.2.f
title: Movements $56 (879F), $57 (87DF), $55 (884E)
status: done
estimate: 60m
depends: 
scope: src/Game.Core/Movements/Player/Movement879F.cs; tests/Game.Core.Tests/Movements/Player/Cases879F.cs; src/Game.Core/Movements/Player/Movement87DF.cs; tests/Game.Core.Tests/Movements/Player/Cases87DF.cs; src/Game.Core/Movements/Player/Movement884E.cs; tests/Game.Core.Tests/Movements/Player/Cases884E.cs; tasks/E1-core-match/E1.2-player-movements/f-879F-87DF-884E/
owner:
needs: rom
---

# E1.2.f Movements $56 (879F), $57 (87DF), $55 (884E)

## Goal
Port handler(s) 06:879F, 06:87DF, 06:884E literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known
- Read the three routines; `879F`/`87DF` sit between the flight tail `8750` and the launch handlers, expect `8750`/`8748` tails.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
