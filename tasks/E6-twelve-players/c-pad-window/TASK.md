---
id: E6.c
title: 12-pad step: the pad window for router, gestures, kickoff input, T358 press counters
status: done
estimate: 60m
depends: E6.b
scope: src/Game.Core/ClassicInputDispatcher.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/Flow/HumanWindow.cs; src/Game.Core/Flow/T358Passes.cs; tests/Game.Core.Tests/Flow/HumanWindowTests.cs; tasks/E6-twelve-players/c-pad-window/
owner:
assignee: claude
needs: rom
---

# E6.c 12-pad step: the pad window for router, gestures, kickoff input, T358 press counters

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
`ClassicMatch.Step` accepts 12 pad bytes (by human number) when `HumanControl` is active, and every human drives its object through the literal original router, gestures and kickoff input via the pad window. The classic 4-pad path is unchanged.

## Context
Design §3.2. The window swaps a human's record into a RAM pad slot, sets `$0568+slot`, calls the existing port, swaps back. Resident slots 0/1 hold the captains (team requests `$0570+team` and the AI leader `$0568+team` read them).

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- `src/Game.Core/ClassicInputDispatcher.cs`, `ClassicPadRouter.cs`, `ClassicPadInput.cs` (`ClassicPadGestures`), `ClassicKickoffInput.cs`, `ClassicPadPoll.cs` (`Poll`: how 4 pad bytes become `$04/$08`).
- `src/Game.Core/Flow/T358Passes.cs` (press counters per pad, owner's pad search at line ~174).
- `research/notes/KICKOFF_INPUT.md` (by-pad A/B write).

## Steps
1. `HumanWindow.Poll(ram, humans, pads12)`: hold/press per human as `ClassicPadPoll` does per pad (same edge rule), into the records.
2. `HumanWindow.Route(ram, humans, rom)`: humans in ascending number; captain of team t in slot t, others in slot 2 (team 0) / 3 (team 1); swap in `$04/$08+slot` and the 7 gesture bytes, `$0568+slot` = object, `ClassicPadRouter.Route(ram, slot, rom)`, swap back; finally the resident slots hold the captains' records.
3. Kickoff branch (`$5C` bit 0): put the owner's human (if any) in slot `owner & 1`, other slots $FF, call `ClassicKickoffInput.Route`, restore. Assert (test) that the kickoff owner is object 0 or 1 in every kickoff of the tests; if not, stop and report.
4. `T358Passes`: press counters per human when extended (keep 4 for classic: Size unchanged in classic snapshots).
5. Tests: with the classic line-up expressed as extended (4 humans on objects 0,1,$0A,$0B) 2000 seeded steps give the same RAM as the classic path except the out-of-RAM records; a human on object 4 holding Right moves right (X grows by > $100 in 900 steps, as the E6.a probe).

## Do not
- Do not edit files outside `scope:`.
- Do not edit the literal ports (`ClassicPadRouter`, `ClassicPadGestures`, `ClassicKickoffInput`); wrap them.
- Do not touch `MatchStarter` (E6.d); build test states by editing RAM after the start.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~HumanWindowTests|FullyQualifiedName~ClassicKickoffInputTests|FullyQualifiedName~ControlRoutingTests"
```
Expected: all pass; the classic-equivalence test compares 2000 steps.

## Done when
- [x] Verify passes; classic tests named there unchanged.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E6.c: …`.
