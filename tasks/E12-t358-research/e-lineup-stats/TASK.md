---
id: E12.e
title: T358 line-up screen: formations, captain, substitutions, player stats shown
status: todo
estimate: 60m
depends: E12.b
scope: research/notes/T358-LINEUP.md; E12-t358-research/e-lineup-stats/
owner:
assignee: claude
needs: rom
---

# E12.e T358 line-up screen: formations, captain, substitutions, player stats shown

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Documented: the T358 screen "Change formation? / Make substitutions?" (developer's screenshots of 2026-11-25): formations 2-1-2, 1-2-2, 2-2-1, the positions (GK/DF/MF/FW) with faces, the captain mark ("1©" = player 1, captain of team 1; "2©" = player 2, captain of team 2: developer, 2026-11-25), and for each player the number, name, two numbers, a letter grade and a condition icon (star, heart, ?, ×). What each value is in RAM/ROM.

## Context
Developer's decision (2026-11-27, `docs/EXECUTION_PLAN.md`): Also establish how a position (goalkeeper, defender, forward, place in the formation) relates to the object index and to the character in the original and in T358: whether the goalkeeper is a fixed object, and what moving a character to another position changes in RAM. The design of E6/E13.a/E14.h depends on it.

The original has formation and substitution menus at half time (Core: half-time screens). T358 shows the player stats on that screen; the developer wants them shown (E14.h).

## Read first
- `src/Game.Core/Screens/HalfTime/` (original formation/substitution screens); `research/notes/T358.md`.

## Steps
1. Ask the developer the concrete questions of this card (list them in `NOTES.md` with the answers); for what they answer, use the answer plus the original ROM and skip the hack.
2. Trace the screen in T358 with formation and substitution changes.
3. Identify each value: the two numbers, the letter, the icon (condition?); their RAM/ROM sources and how they change during a match.

## Do not
- Do not port yet.

## Verify
Note complete with a value table.

## Done when
- [ ] Every value on the screen explained with its source.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E12.e: …`.
