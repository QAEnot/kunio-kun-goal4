---
id: E30.e
title: "Client: animated waiting screen (locker room figures, spinning ball loader)"
status: done
estimate: 60m
depends: E30.a
scope: src/Game.Presentation/; godot/Scripts/Ui/; tests/Game.Presentation.Tests/; tasks/E30-updates-spectators/e-waiting-screen/
owner:
needs:
---

# E30.e Client: animated waiting screen (locker room figures, spinning ball loader)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A waiting screen: the locker room figures on the left and mirrored on the right, a ball spinning in place in the middle, above it centred «Команды в раздевалках делают что то важное», a progress line under the ball when something is downloaded; shown to non-captains in team select and the locker room, in a held break, waiting for the start.

## Context
Developer 2026-12-16 (docs/UPDATES.md §6). The ball is also the loader of E30.h and of mod downloads (E7.w).

## Read first
- `LockerRoomScreen.Figures` (E18.j), `BallSprite`; the E19.j frame built at run time; the UI kit text in the game font.

## Steps
1. A presentation model (engine free): figure placement and mirroring, the ball frame by tick, the text box measured so it overlaps no sprite (test with the widest RU and EN strings).
2. The Godot screen; hook into the non-captain team select («Ждём капитанов»), the locker room, the held break, the start wait, the mod download (progress).
3. Screenshot check at 4:3 and 16:9.

## Do not
- Do not edit files outside `scope:`.

## Verify
`python scripts/task.py test Game.Presentation.Tests "WaitingScreen"`; expected: all pass.

## Done when
- [x] The goal holds; tests pass (hooks outside scope: NOTES.md Handoff).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.e: …`.
