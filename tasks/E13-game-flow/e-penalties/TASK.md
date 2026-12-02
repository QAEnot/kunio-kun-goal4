---
id: E13.e
title: Penalty shootout and the two PK modes
status: done
estimate: 60m
depends: E13.d, E12.c
scope: src/Game.Core/Flow/Penalties.cs; tests/Game.Core.Tests/Flow/PenaltiesTests.cs; E13-game-flow/e-penalties/
owner:
assignee: claude
needs: rom
---

# E13.e Penalty shootout and the two PK modes

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Penalty shootout after a level overtime, and the modes PK tournament and PK training, with the developer's rules; behaviour equal to T358 where T358 has it.

## Context
Developer (2026-12-01): 6 kicks per team, teams alternate after every kick; level -> one more kick each, score compared after each pair, until
unequal. Kickers in the order of the player numbers (1, 3, 5, 7, 9, 11 / 2, 4, 6, 8, 10, 12). The goalkeeper is controlled by the human who
plays that position in the match. A kick has 10 s of game time (training: 10 min). It ends with a goal, a catch by the goalkeeper, the ball
leaving the field, or the time; then the next player kicks. Who kicks: no humans - the bots; one human - the human and a bot in turn; two or
more - humans only. Starting line-up only, nobody from the bench. A bot goalkeeper is played by the AI.

Developer (2026-12-01): PK tournament = the same shootout as in a match, as a separate mode; PK training = endless shootout with a timer of 10 minutes of game time.

Developer, 2026-11-25:
- six attempts per team;
- if a team has bots, its human players kick in turn instead;
- level after the series → one more kick each, repeated until unequal; the kicker order follows the usual logic;
- PK tournament: two players, six each, same rules;
- PK training: the same, with a longer timer or none, and an optional bot opponent with a difficulty.

Developer (2026-12-01, last round): 10 s a kick; fewer than six humans kick in a circle (1, 3, 5, 1, 3, 5); a human goalkeeper kicks in turn; without humans
the bots kick in T358's order (the sixth is the goalkeeper). Engine: research/notes/T358-PENALTIES.md; `MatchRules` (E13.d).

## Read first
- `research/notes/T358-PENALTIES.md` (E12.c).

## Steps
1. Port the T358 shootout state machine onto Core (positions, timer, keeper).
2. Kicker order and sudden death as above; tests for each rule; oracle test vs T358 traces.

## Do not
- Do not invent animations: use the ones T358 uses.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Shootout rules tested and equal to T358 traces (structure; see NOTES.md).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E13.e: …`.
