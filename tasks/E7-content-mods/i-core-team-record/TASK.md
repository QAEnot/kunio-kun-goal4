---
id: E7.i
title: Core: per-side TeamRecord replaces the team-id table reads (classic teams byte-equal)
status: done
estimate: 60m
depends: E7.c, E7.h
scope: src/Game.Core/Teams/; src/Game.Core/Classic*.cs; src/Game.Core/Start/; src/Game.Core/Screens/; src/Game.Core/Flow/; tests/Game.Core.Tests/TeamData/; tasks/E7-content-mods/i-core-team-record/
owner:
assignee: claude
needs: rom
---

# E7.i Core: per-side TeamRecord replaces the team-id table reads (classic teams byte-equal)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `research/notes/TEAM_DATA.md`.

## Goal
`TeamRecord` (per side, in the match state and its hash) holds every value of TEAM_DATA.md §3; the gameplay reads of §2 go
through it; a classic team's record is built from the ROM rows and every existing ROM-equality and trace test passes unchanged.

## Context
TEAM_DATA.md §3 is the design. Display reads (VS, half time, score, victory screens) follow in a second leaf (split here if the
gameplay part already fills the hour: E7.i.2 display reads). Custom teams come from the loader (E7.j).

## Read first
- `research/notes/TEAM_DATA.md` §1-§3; `src/Game.Core/ClassicTeamStats.cs`, `ClassicShot.cs` 98-116, `ClassicAiTeam.cs`,
  `ClassicKickoffSetup.cs`, `Start/ClassicStartEnvironment.cs`, `Flow/MatchStarter.cs`.

## Steps
1. `src/Game.Core/Teams/TeamRecord.cs`: fields of §3, `static TeamRecord FromClassic(ClassicPrgRom rom, int engineId)`,
   `Save/Load` bytes for the snapshot.
2. `MatchStarter` fills two records from the flow teams; the match snapshot includes them.
3. Replace the gameplay reads (roster 01:BD18, super 04:BD12, kickoff 00:BEF6, AI 03:8DF5/BAA1/AADC, id tests {6,9,A,B,E},
   environment 05:BA8E/BA92/BAA2) by `record[side]` with the same arithmetic; keep the `$2C/$2D` pointer bytes for RAM equality.
4. Tests `tests/Game.Core.Tests/TeamData/TeamRecordTests.cs`: `FromClassic` of all 14 teams equals the ROM rows; a mirror match
   (same flow team both sides) runs 2 halves without exception and is deterministic.

## Do not
- Do not change arithmetic, order or RAM writes for classic teams. Do not touch Presentation (later leaf).

## Verify
- Filtered tests of the touched classes plus the existing ROM-equality / trace tests of kickoff, shots and AI: all pass unchanged.

## Done when
- [x] Gameplay reads go through `TeamRecord`; tests above pass; display reads split into a card if not done.
