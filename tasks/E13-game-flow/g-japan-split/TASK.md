---
id: E13.g
title: Japan 1 and Japan 2: split the 12-player Japanese team into two teams of 6
status: done
estimate: 60m
depends: E13.c
scope: src/Game.Core/Flow/Teams.cs; tests/Game.Core.Tests/Flow/TeamsTests.cs; E13-game-flow/g-japan-split/
owner:
assignee: claude
needs: rom
---

# E13.g Japan 1 and Japan 2: split the 12-player Japanese team into two teams of 6

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The team pool has Japan 1 and Japan 2 as separate teams of six, as on the developer's screenshots (2026-11-25). Each team has its own players, formation, captain and team data, and either can play against any other team, including the other Japan.

## Context
The original Japanese team has 12 players; the other national teams have 6.
- Japan 1: 1 Kunio, 2 Yoritsune, 3 Saji, 4 Horibata, 5 Iwakabe, 6 Genei.
- Japan 2: 7 Ugajin, 8 Onitake, 9 Kumon, 10 Kaizuki, 11 Tsunzo, 12 Carlos.

Captains (developer, 2026-11-25): "1©" marks player 1, the captain of team 1, and "2©" marks player 2, the captain of team 2. Each Japan has its own captain slot like any other team.

Team id map T358 -> original rosters: `research/notes/T358-LINEUP.md` (E12.e). Japan 2 = roster 0 with numbers 6-11 in `$0532`.

## Read first
- `research/notes/T358-LINEUP.md` (E12.e) and E12.b (how T358 builds a Japan 2 team).
- Core's team/roster tables (`ClassicStartDefaults`, E3.3).

## Steps
1. Find how T358 builds the two Japans (RAM and ROM tables); port as team definitions.
2. Both Japans in one match: the side and colour handling follow T358.
3. Tests: the rosters equal T358's for Japan 1 vs X, X vs Japan 2 and Japan 1 vs Japan 2.

## Do not
- Do not change the other teams.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Both teams playable; players equal to T358 by the values it shows (no match trace, NOTES.md).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E13.g: …`.
