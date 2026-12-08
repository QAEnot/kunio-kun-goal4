---
id: E6.f
title: Penalties with humans on any position
status: done
estimate: 60m
depends: E6.d
scope: src/Game.Core/Flow/Penalties.cs; tests/Game.Core.Tests/Flow/HumanPenaltyTests.cs; tasks/E6-twelve-players/f-penalties/
owner:
assignee: claude
needs: rom
---

# E6.f Penalties with humans on any position

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `research/notes/TWELVE_PLAYERS.md`.

## Goal
Penalty series and the PK modes work in extended mode: kicker and keeper humans (developer's order, 2026-12-01) drive their objects through `HumanControl` instead of pads 0-3.

## Context
Design §3.6. `Penalties` today moves the four RAM pad assignments per kick (lines ~90-107).

## Read first
- `research/notes/TWELVE_PLAYERS.md` (the design, sections named below).
- `src/Game.Core/Flow/Penalties.cs`, `research/notes/T358-PENALTIES.md`, `docs/EXECUTION_PLAN.md` (penalties, 2026-12-01).

## Steps
1. In extended mode the kick's kicker and keeper are looked up by human number; their records go to the resident slots for the kick; everybody else is AI for the kick.
2. Tests: 6 v 6 series (kicker order 1,3,5,7,9,11 / 2,4,…), 2 v 1 (circular order), keeper human; classic `PenaltyTests` unchanged.

## Do not
- Do not edit files outside `scope:`.
- Do not change the classic series.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~HumanPenaltyTests|FullyQualifiedName~Penalt"
```
Expected: all pass.

## Done when
- [x] Verify passes; classic tests named there unchanged.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E6.f: …`.
