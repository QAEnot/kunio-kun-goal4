---
id: E4.3.y
title: Scoreboard and field border of the score screen (01:B55C, 01:B955)
status: done
estimate: 30m
depends: E4.3.x, E1.9.a
scope: src/Game.Presentation/Port/ClassicScoreBoard.cs; tests/Game.Presentation.Tests/Port/ScoreBoardTests.cs; src/Game.Core/Sound/ClassicNmi.cs; src/Game.Core/ClassicCrowdSetup.cs; src/Game.Presentation/ClassicPresentation.cs; tasks/E4-client/E4.3-presentation-port/y-scoreboard/
owner:
assignee: claude
needs: rom
---

# E4.3.y Scoreboard and field border of the score screen

Before you start: read `tasks/README.md`, `AGENTS.md` and `tasks/E4-client/E4.3-presentation-port/CONTEXT.md`.

## Goal
The score screen after a goal or a half shows the team names and scores on the scoreboard and the field border, as
drawn by far $05 (01:B8A1) through 01:B55C and 01:B955 (PPU only; Core ports their RAM effects).

## Context
Seen in the first PPU video (2026-11-19): the scoreboard was empty. Requested by the developer.

## Read first
- `python research/tools/asm.py reach 01 B55C`, `... reach 01 B955`; `src/Game.Core/ClassicCrowdSetup.cs`.

## Steps
1. Port both routines (`ClassicScoreBoard`), ROM differential tests.
2. Core reports them through a new frame-sink event `PpuRoutine(ram, bank, routine)` before their RAM effects;
   `ClassicPresentation` draws them on a RAM copy.

## Do not
- Do not change Core's RAM behaviour.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Both routines match the ROM; the score screen shows names and scores.
- [x] `NOTES.md` written.
- [x] `status: done`, owner cleared, committed with `E4.3.y: …`.
