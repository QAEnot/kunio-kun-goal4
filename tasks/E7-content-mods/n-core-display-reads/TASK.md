---
id: E7.n
title: Core display and environment reads from TeamRecord (palettes, faces, screens, field set, music, weather)
status: done
estimate: 60m
depends: E7.i
scope: src/Game.Core/Teams/; src/Game.Core/ClassicKickoffSetup.cs; src/Game.Core/ClassicStorm.cs; src/Game.Core/ClassicHalfTimeMenu.cs; src/Game.Core/ClassicScoreScreenMotion.cs; src/Game.Core/ClassicVictoryMotion.cs; src/Game.Core/ClassicMatchClock.cs; src/Game.Core/ClassicPlayerAnimation.cs; src/Game.Core/ClassicCrowdSetup.cs; src/Game.Core/Start/ClassicStartEnvironment.cs; src/Game.Core/Screens/HalfTime/; src/Game.Core/Flow/MatchStarter.cs; tests/Game.Core.Tests/TeamData/; tasks/E7-content-mods/n-core-display-reads/
owner:
assignee: claude
needs: rom
---

# E7.n Core display and environment reads from TeamRecord (palettes, faces, screens, field set, music, weather)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`, `research/notes/TEAM_DATA.md` §1-§2,
`tasks/E7-content-mods/i-core-team-record/NOTES.md`.

## Goal
The display and environment rows of TEAM_DATA.md §2 that the new modes run (sprite palettes 05:BDD6, faces 05:BDF6/BE16, half-time
title/screen/figures 05:9313/98A8, score-screen poses 02:B4FF/B501, victory scene 02:B63F, field set `$05AD`, scripted pose `$F`,
music/stadium `$0529`/`$055A`, weather 05:BA92, score board name) are fields of `TeamRecord` read the E7.i way; classic matches stay
byte-equal.

## Context
E7.i moved the gameplay reads. Custom teams' art replaces these screens later (E7.g); until then a custom team takes its template's
rows. The original flow screens of the classic game (story, VS of the classic menus) stay on the ROM tables (decision 2026-12-10 a).

## Read first
- `research/notes/TEAM_DATA.md` §1-§2, §4; `src/Game.Core/Teams/TeamRecord.cs`; the files of `scope:`.

## Steps
1. Add the fields to `TeamRecord` and `FromClassic` (Japan's per-character rows as in the shot: rows `0x10 + $0532`).
2. Replace the reads; keep the scratch RAM from `$052C/$052D`.
3. `MatchStarter.Environment`/music: weather row and music from the records where the config does not set them.
4. Extend `TeamRecordTests`: the equality matches also cover goals, half time and the victory (2 × 600 s reach them); a changed
   palette set reaches `$05AF`.

## Do not
- Do not touch Presentation or the client (E7.g, E7.j).

## Verify
- TeamRecordTests and the existing tests of the touched classes pass unchanged.

## Done when
- [x] Display rows read through `TeamRecord`; tests pass. Screen tables the art gives stay on `EngineId` (NOTES.md).
