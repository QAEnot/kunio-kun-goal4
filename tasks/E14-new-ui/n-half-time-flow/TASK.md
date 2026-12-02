---
id: E14.n
title: Half settings before every half: the new screen instead of the original's locker room
status: done
estimate: 60m
depends: E14.h, E14.m
scope: godot/Scripts/Loop/; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Boot/KunioSession.cs; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicMatchStep.cs; godot/Scripts/Ui/Screens/; src/Game.Core/Flow/; tests/Game.Core.Tests/Flow/; godot/Scripts/Boot/RomPicker.cs; E14-new-ui/n-half-time-flow/
owner:
assignee: claude
needs: rom
---

# E14.n Half settings before every half: the new screen instead of the original's locker room

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer, 2026-12-02: before each half the half settings are shown, as in T358 (E14.h's screen): before the first half after the versus
animation (E14.m), and at half time. The changes go into the match through Core.

## Context
- The original's half time: 02/04 locker room menu (`ClassicHalfTimeMenu`) -> 02/07 formation/substitutions/tactics (`ClassicMenuScreen7`).
  T358 keeps the 02/07 bytes (`research/notes/T358-LINEUP.md`).

## Steps
1. Find where a match with rules enters the half-time menus; stop there in the client and open E14.h's screen for each captain.
2. Write its choices through the same bytes 02/07 writes; resume the second half.
3. Tests and smoke.

## Read first
- `src/Game.Core/Flow/MatchRules.cs` (the break), `src/Game.Core/ClassicHalfTimeMenu.cs` (05:929B), `ClassicMenuScreen7` (02/07's bytes).

## Do not
- Change the break of a match whose rules do not hold it (the Core tests and peers without captains keep it).

## Verify
- `HeldBreakTests`; the client smoke line `KUNIO SMOKE HALF TIME ok`.

## Done when
- A match with a human captain stops at half time, the locker room opens for each captain, and the second half starts with their line-ups.

## Result (2026-12-02)
See NOTES.md.
