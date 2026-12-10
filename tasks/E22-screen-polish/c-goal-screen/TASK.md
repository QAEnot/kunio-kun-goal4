---
id: E22.c
title: Goal screen as T358 draws it
status: done
estimate: 60m
depends: E22.b
scope: godot/Scripts/; src/Game.Content/Packs/; src/Game.Presentation/; tests/; docs/CONTENT_PACKS.md; research/notes/T358-MATCH.md; tasks/E22-screen-polish/c-goal-screen/
owner:
assignee: claude
needs: rom
---

# E22.c Goal screen as T358 draws it

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
The screen shown after a goal looks like T358's (E22.b captures) and fills the window.

## Context
Decision 2026-12-09: goal and victory screens as T358. Steps are refined by E22.b.

## Read first
- `tasks/E22-screen-polish/b-goal-victory-survey/NOTES.md`.

## Steps
E22.b found (NOTES there; captures `artifacts/t358/dev/e22b/`): T358 keeps the original's layout of the stadium screens (00/05 after
a goal, also 00/08 half time and 00/0C tie, which share the art) and changes colours, the ground and the figures; during sub-screen 3 it
draws a "GOAL!" band over the field.
1. "GOAL!" band: black band (rows about 172-222 of the 224 picture) with orange "GOAL!" ($27, light $37) while sub-screen 3 runs after a
   goal (not after a half's end). First trace or capture where T358 draws it (tiles: background rows of the HUD area, or sprites) and
   whether the client's original shows anything there (capture the client's 00/03 too).
2. Stadium palette as T358: band $12 (blue) with white TECHNOS text, scoreboard digits $26/$27 (orange) instead of white, crowd colours.
   Find the hack's palette bytes (its $3F00 writes for these screens, T358Machine) rather than guessing per pixel.
3. Ground: T358 shows striped grass ($2A / $1A) where the original has the orange dirt; the tiles and their attributes from T358's CHR
   (pack `t358-stadium` kind, built from the ROM like `T358Title`, never committed).
4. Figures: the running/celebrating player drawn with T358's sprites (pack sheets of E12.f/E16).
5. The picture fills the window (E22.a): today 00/05 and 00/08 have black side bars at 416x234.
6. Screenshots next to `t358-1166.png` (00/05) and `t358-0229.png` (00/08).
## Do not
- Do not edit files outside `scope:`.
- Do not change Core's match simulation or its hash.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes; screenshot matches the capture.

## Done when
- [x] The goal screen matches the T358 capture (screenshot in NOTES).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E22.c: …`.
