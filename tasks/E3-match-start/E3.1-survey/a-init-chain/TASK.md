---
id: E3.1.a
title: Survey: from the menus to the first kickoff
status: done
estimate: 60m
depends: 
scope: tasks/E3-match-start/E3.3-init-port/; research/notes/MATCH_START.md; tasks/E3-match-start/E3.1-survey/a-init-chain/
owner:
needs: rom
---

# E3.1.a From the menus to the first kickoff

## Goal
The exact chain of routines the ROM runs between the last menu confirmation and the first
kickoff step (screen `$58` = 0, sub-screen 0), with every RAM byte it initialises, in a new note
`research/notes/MATCH_START.md`, and porting leaves under `tasks/E3-match-start/E3.3-init-port/`
(≤ 60 min each, disjoint scopes, new files under `src/Game.Core/Start/`).

## Context
- Main loop 07:C478 dispatches screens by `$58` through 07:C4A3: 0 match (`ClassicMatchStep`), 1
  07:C25D, 2 menus = far $12 (05:8055, sub-screens 0..$0F through 05:805A), 3 results far $2F.
- RESET is 07:FD8F. The kickoff setup of an already running match is ported
  (`ClassicKickoffSetup` = 00:BB13, `ClassicTeamStats` = far $1F, `ClassicSecondHalfSetup` = 05:BB84).
- `python research/tools/asm.py list 05 8055 --data` shows the menu dispatcher.

## Done when
The note lists routines, their callers and the bytes they write; leaves exist and
`python scripts/tasks.py --check` passes.
