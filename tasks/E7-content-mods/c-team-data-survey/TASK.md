---
id: E7.c
title: Survey: every table indexed by the team id, the id's behaviour bits, per-side team record
status: done
estimate: 60m
depends: E8.a
scope: research/notes/TEAM_DATA.md; tasks/E7-content-mods/c-team-data-survey/
owner:
assignee: claude
needs: rom
---

# E7.c Survey: every table indexed by the team id, the id's behaviour bits, per-side team record

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E7-content-mods/GROUP.md`
("Cost of more teams").

## Goal
`research/notes/TEAM_DATA.md` lists every ROM table (original and T358 Hack rules) that Core reads with an index derived from the
team id `$052C/$052D`, with address, row size, meaning and whether a new team may set it; every test of the id's bits and what it
does; the per-side team record design (mirror matches included), and every screen that draws team-specific art.

## Context
Characters (4-byte roster record), roles, per-character supers/powers and the Japan split are already known (GROUP.md table).
The missing piece for custom teams is the complete list of team-indexed data and the id-coded behaviour, so that a per-match
team record (E7.i) can give a new team its own behaviour and graphics.

## Read first
- `src/Game.Core/Flow/Teams.cs`, `src/Game.Core/ClassicTeamStats.cs`, `src/Game.Core/Flow/T358Supers.cs`.
- `research/notes/T358-LINEUP.md`, `research/notes/T358-SUPERS.md`, `research/notes/MATCH_OPTIONS.md` (`$052C/$052D` row).
- Every line of `src/Game.Core/**/*.cs` that reads `0x52C`/`0x52D` (85 lines; GROUP.md lists the first grep's tables).

## Steps
1. For each Core line reading `$052C/$052D`, follow the value (also through `$1C`, `$22`, Y) to the table or test it feeds.
   Record: address, bank, row size, rows, meaning, Core file:line, gameplay or display.
2. Classify each table: per team (a team sets its own row) or global (shared by all teams).
3. List every bit test of the id (`& 3`, `& 0x0C`, `== 0`, `== 0x0F`, `>= 0x80`) and its effect.
4. Check the T358 machine for tables the hack added or moved (as `$BE20/$BEF0`); note the ids 14-15 `$FF` rows.
5. Design the per-side team record (GROUP.md "Plan"): one field per table row and per id-bit effect; how each Core read changes;
   which RAM bytes must keep an engine id for ROM equality. Mirror matches (same team both sides) must work.
6. Display: list every screen that draws team-specific art (team select, locker room, match, goal, score, victory, half time,
   others) with its source (CHR/name table/T358 image, Presentation class), for the Presentation leaves.
7. Draft the team JSON fields (one per per-team value) for E7.h.

## Do not
- Do not change Core or the pack format here (E7.h, E7.i).
- Do not commit ROM bytes or table dumps; addresses and meanings only.

## Verify
- Every one of the 85 lines is accounted for in the note (a table, a test, or "not team data" with a reason).

## Done when
- [x] TEAM_DATA.md: tables, bit tests, record design, screens with team art, draft fields.
- [x] Open questions written to the developer in NOTES.md.
- [x] Cards E7.h, E7.i written with concrete steps.
