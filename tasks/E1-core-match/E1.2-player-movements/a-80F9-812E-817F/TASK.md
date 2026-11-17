---
id: E1.2.a
title: Movements $00/$13/$17/$18/$1E/$1F/$2C (80F9), $14 (812E), $1A (817F)
status: done
estimate: 60m
depends: 
scope: src/Game.Core/Movements/Player/Movement80F9.cs; tests/Game.Core.Tests/Movements/Player/Cases80F9.cs; src/Game.Core/Movements/Player/Movement812E.cs; tests/Game.Core.Tests/Movements/Player/Cases812E.cs; src/Game.Core/Movements/Player/Movement817F.cs; tests/Game.Core.Tests/Movements/Player/Cases817F.cs; tasks/E1-core-match/E1.2-player-movements/a-80F9-812E-817F/
owner:
needs: rom
---

# E1.2.a Movements $00/$13/$17/$18/$1E/$1F/$2C (80F9), $14 (812E), $1A (817F)

## Goal
Port handler(s) 06:80F9, 06:812E, 06:817F literally and register them
(see `../GROUP.md` for files and acceptance).

## What is known

- `80F9` is a bare `RTS` (seven movement numbers share it): register it as a no-op handler.
- `812E` ($14): 9927, then `LDY $04CA,X` and `JSR 8C72`, then checks of `$5C` bit 6 and the
  movement of object Y (01/21/1D …). Read it fully: `python research/tools/asm.py list 06 812E --max 120`.
  8C72 is not ported yet — port it in your file.
- `817F` ($1A): read `asm.py list 06 817F`.

## Steps
1. `python research/tools/asm.py list 06 <ADDR> --max 120` for each handler; map every JSR with
   the table in `tasks/E1-core-match/CONTEXT.md`. Port unknown helpers privately in your file.
2. Write `Movement<ADDR>.cs` (registration + `Run`) and `Cases<ADDR>.cs` (one case per movement
   number, generator hints).
3. Run the generic handler test for your entries and `MesenMatchStepTests`.

## Done when
Acceptance of the group is met and `NOTES.md` is written.
