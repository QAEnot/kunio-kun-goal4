---
id: E6.e
title: Set pieces: a human taker is handed to the AI for the set piece
status: todo
estimate: 60m
depends: E6.d
scope: src/Game.Core/Flow/HumanSetPiece.cs; src/Game.Core/ClassicFieldEvents.cs; src/Game.Core/ClassicMatchStep.cs; tests/Game.Core.Tests/Flow/HumanSetPieceTests.cs; tasks/E6-twelve-players/e-set-pieces/
owner:
assignee: claude
needs: rom
---

# E6.e Set pieces: a human taker is handed to the AI for the set piece

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
In extended mode, when the set-piece setup picks a human-controlled taker, the taker is played by the AI until the set piece ends and then given back to its human; matches with humans on every position no longer stall at sub-screen 6.

## Context
Developer 2026-12-08: the AI takes set pieces, as the original does for keepers. Evidence (E6.a probe): the taker table 01:BF7E holds only objects 2-9 and the keepers; with a human taker the game stays at `$59` = 6, `$5C` = $44 forever; with the taker's bit 7 set it completes.

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- §1 (set pieces), §2 (probe), §3.4.
- `src/Game.Core/ClassicFieldEvents.cs` (`SetPieceSetup`, 01:BE88), `ClassicMatchStep.cs` (`SetPiece`, 07:C7D0: back to sub-screen 2 when `$5C` = 0), `ClassicAnimationScript.cs` (`$F2` restores keepers).

## Steps
1. After `SetPieceSetup` (extended only): if the taker `$04D6` < $0A is a human's object, remember it and set `$0650` bit 7 (state in `HumanControl`, so it is in the snapshot).
2. When `ClassicMatchStep.SetPiece` returns to sub-screen 2 (and on any other exit of sub-screen 6: goal, half end), clear the bit again if the object is still human.
3. Tests: generated set pieces with a human taker on each of objects 2-9 finish (sub-screen 2 within 600 steps) and the human drives the object afterwards; classic set pieces unchanged.

## Do not
- Do not edit files outside `scope:`.
- Do not change what the ROM does for keepers.
- No SELECT feature (later).

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~HumanSetPieceTests"
```
Expected: all pass.

## Done when
- [ ] Verify passes; classic tests named there unchanged.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E6.e: …`.
