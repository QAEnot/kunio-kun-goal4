---
id: E1.2.c
title: Movements $24 (8571) and $2F (85DE)
status: done
estimate: 60m
depends: 
scope: src/Game.Core/Movements/Player/Movement8571.cs; tests/Game.Core.Tests/Movements/Player/Cases8571.cs; src/Game.Core/Movements/Player/Movement85DE.cs; tests/Game.Core.Tests/Movements/Player/Cases85DE.cs; tasks/E1-core-match/E1.2-player-movements/c-8571-85DE/
owner:
needs: rom
---

# E1.2.c Movements $24 (8571) and $2F (85DE)

## Goal
Port handler(s) 06:8571, 06:85DE literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known

- Both use the helper `8608` (angle from `$0496/2 | $04A3` → table 06:861B) — port it once in your
  files.
- `8571` ($24): fresh: skill check Y = 0 (A03F, may abort), 9927, 9D19, 8608, A1F7 variant 1,
  profile 4, negate Y velocity; running: frame/timer checks on `$87/$94` (profile 4 and doubling
  velocities at frame 3, 9CC9 + sound $3B at frame 2); tail 8521.
- `85DE` ($2F): read `asm.py list 06 85DE --max 80`.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
