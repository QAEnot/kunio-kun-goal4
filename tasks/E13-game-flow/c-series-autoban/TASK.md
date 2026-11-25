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
Developer: "Autoban blocks some number of the same national teams for both teams; after choosing autoban each team scrolls its list; the series score is shown; after a game the chosen teams become unavailable." T358 screenshots `Nu6Io5fpAs`, `fZknLew5Uy`.

## Read first
- E12.b notes on the team screen.

## Steps
1. Model: pool, `Ban(n)` (rule from T358: random or fixed, see E12.b), `Pick(side, team)`, `FinishGame(score)`; deterministic with a seed.
2. Tests for every rule; empty pool handling (ask the developer if T358 does not answer it).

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
