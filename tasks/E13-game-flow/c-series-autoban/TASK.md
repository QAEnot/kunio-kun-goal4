---
id: E13.c
title: Series and autoban: team pool, used teams, series score
status: todo
estimate: 60m
depends: E13.a
scope: src/Game.Core/Flow/Series.cs; tests/Game.Core.Tests/Flow/SeriesTests.cs; E13-game-flow/c-series-autoban/
owner:
assignee: claude
needs: 
---

# E13.c Series and autoban: team pool, used teams, series score

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`Series` holds the team pool, the autoban (teams blocked for both sides), the teams already used (unavailable after a game) and the series score shown on the team screen and the HUD.

## Context
Developer's answers of 2026-12-01 (`docs/EXECUTION_PLAN.md`) override the text below where they differ: autoban is yes/no (default no) with a number of teams, at most the available teams minus one, the same random teams removed for both sides; used teams are only marked (red), still selectable; a minibattle has no win limit.

Developer: "Autoban blocks some number of the same national teams for both teams; after choosing autoban each team scrolls its list; the series score is shown; after a game the chosen teams become unavailable." T358 screenshots `Nu6Io5fpAs`, `fZknLew5Uy`.

## Read first
- E12.b notes on the team screen.

## Steps
1. Model: pool, `Ban()`, `Pick(side, team)`, `FinishGame(score)`; deterministic with a seed (netplay).
2. Pool (developer, 2026-11-25): all 12 national teams of the original campaign plus Japan, Japan split into Japan 1 and Japan 2 (E13.g). The developer expects the pool never to run out; confirm the count from the ROM's team table and record it.
3. Autoban (developer, 2026-11-25): 3 teams, chosen at random from the pool, blocked for both sides.
4. Tests for every rule.

## Do not
- No UI here.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Series rules tested.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E13.c: …`.
