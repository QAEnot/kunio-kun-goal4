---
id: E1.2.e
title: Movements $2B (869A) and $25 (86AA)
status: done
estimate: 45m
depends: 
scope: src/Game.Core/Movements/Player/Movement869A.cs; tests/Game.Core.Tests/Movements/Player/Cases869A.cs; src/Game.Core/Movements/Player/Movement86AA.cs; tests/Game.Core.Tests/Movements/Player/Cases86AA.cs; tasks/E1-core-match/E1.2-player-movements/e-869A-86AA/
owner:
needs: rom
---

# E1.2.e Movements $2B (869A) and $25 (86AA)

## Goal
Port handler(s) 06:869A, 06:86AA literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known
- Read `asm.py list 06 869A --max 60` and `asm.py list 06 86AA --max 80`.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
