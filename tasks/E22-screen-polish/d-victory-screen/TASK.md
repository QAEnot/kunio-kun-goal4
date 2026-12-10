---
id: E22.d
title: Victory animation as T358 draws it
status: done
estimate: 60m
depends: E22.c
scope: godot/Scripts/; src/Game.Content/Packs/; src/Game.Presentation/; tests/; tasks/E22-screen-polish/d-victory-screen/; research/notes/T358-MATCH.md
owner:
assignee: claude
needs: rom
---

# E22.d Victory animation as T358 draws it

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The winners' animation after a match looks like T358's (E22.b captures) and fills the window.

## Context
Decision 2026-12-09. Steps are refined by E22.b.

## Read first
- `tasks/E22-screen-polish/b-goal-victory-survey/NOTES.md`.

## Steps
E22.b found: T358's victory scene 00/0A is the stadium of E22.c (same palette, grass and band) with the scoreboard "JAPAN 1-2 ITALY"
(team names in Latin capitals as the original) panned, and the winning side's player jumping with arms up (t358-1280 ... t358-1309).
Do E22.c first: the stadium art is shared.
1. Reuse E22.c's stadium palette, ground and band for 00/0A.
2. Figures: the original's `ClassicVictoryMotion` objects drawn with T358's sprites; check the number of figures and their frames at
   normal speed (the E22.b captures were taken at fast-forward, one frame in several).
3. Screenshots next to `t358-1290.png` and `t358-1305.png`; the client's 00/0A shots are now saved every 40 frames
   (`flow-match-000A-NNN.png`, KUNIO_SCREENSHOTS).
## Do not
- Do not edit files outside `scope:`.
- Do not change Core's match simulation or its hash.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes.

## Done when
- [x] The victory animation matches the T358 captures (screenshots in NOTES).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E22.d: …`.
