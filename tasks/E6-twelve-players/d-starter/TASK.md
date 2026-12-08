---
id: E6.d
title: `MatchStarter` and setups: any line-up, `$0650` bits, resident captain slots
status: done
estimate: 60m
depends: E6.c
scope: src/Game.Core/Flow/MatchStarter.cs; src/Game.Core/Flow/HumanSetup.cs; src/Game.Core/ClassicKickoffSetup.cs; src/Game.Core/ClassicSecondHalfSetup.cs; tests/Game.Core.Tests/Flow/HumanSetupTests.cs; tasks/E6-twelve-players/d-starter/
owner:
assignee: claude
needs: rom
---

# E6.d `MatchStarter` and setups: any line-up, `$0650` bits, resident captain slots

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
`MatchStarter.Start` accepts every valid `MatchConfig` line-up (humans 0-6 a side on any positions); an extended match keeps human positions' objects with `$0650` bit 7 clear and the AI's set, and the resident captain slots, after the start, every kickoff setup and every half setup.

## Context
Design §3.3. 00:BB13 rewrites `$0568..$056B` at every kickoff and 05:BC3C rewrites `$0650` bit 7 at the half setup; both need a hook after them in extended mode only. `$068C/$068D` (keepers' saved bit) must follow `HumanControl`.

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- `src/Game.Core/Flow/MatchStarter.cs` (`Pads`, `Supported`: the "need E6" rejections), `MatchConfig.cs` (`TeamLineup`, human numbers, captain).
- `src/Game.Core/ClassicKickoffSetup.cs`, `ClassicSecondHalfSetup.cs` (lines ~70-90).

## Steps
1. `HumanSetup.Apply(ram, humans)`: bit 7 per object from `HumanControl`, `$068C/$068D` from the keepers' controllers, resident slots `$0568/$0569` = captains' objects, `$056A/$056B` = $FF.
2. Hooks (extended only, `ClassicStepState.Humans != null`): after `ClassicKickoffSetup.Run` and after the half setup.
3. `MatchStarter`: the classic line-up keeps today's path byte for byte; any other valid line-up builds `HumanControl` (object = team + 2·position) and calls `HumanSetup.Apply`. Remove the E6 `NotSupportedException`s (keep the CPU-team formation rule).
4. Tests: start 6 v 6, 3 v 1, 0 v 2 (humans on positions 2 and 4) — `$0650` bits and slots after start, after a goal's kickoff and after half time; classic `MatchStarterTests` unchanged.

## Do not
- Do not edit files outside `scope:`.
- Do not change the classic start (its tests compare with the original menus).
- Set pieces are E6.e, penalties E6.f.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~HumanSetupTests|FullyQualifiedName~MatchStarterTests"
```
Expected: all pass.

## Done when
- [x] Verify passes; classic tests named there unchanged.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E6.d: …`.
