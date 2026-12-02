---
id: E16.d
title: T358 players: no crash on the score screen after a goal
status: done
estimate: 30m
depends: E16.c
scope: src/Game.Presentation/Modern/T358Players.cs; tests/Game.Presentation.Tests/Modern/T358PlayersTests.cs; E16-player-palettes/d-goal-crash/
owner:
assignee: claude
needs: rom
---

# E16.d T358 players: no crash on the score screen after a goal

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A match of the new menus with T358's players goes on after a goal.

## Context
Developer, 2026-12-02: after the first goal of Korea against Senegal "Core stopped at step 397: pointer read $2101 reaches unmodelled
I/O or PRG RAM". `T358Players.Update` compared the hack's script with the original's for any `$0459`; on the score sub-screen
($59 = 5) the movement indices belong to other tables and the original's pointer led outside the ROM.

## Steps
1. Update only on the match screen in play (`InPlay`: $58 = 0, $59 neither 5 nor 8 and above), where the field view is drawn.
2. A pointer outside the ROM means "not the original's shape" instead of a read.

## Verify
`dotnet test tests/Game.Presentation.Tests --filter T358PlayersTests`; flow smoke Korea vs Senegal past a goal.

## Done when
- [x] Goal works; `NOTES.md` written; `status: done`.
