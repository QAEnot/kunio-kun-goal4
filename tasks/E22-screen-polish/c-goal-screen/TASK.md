---
id: E22.c
title: Goal screen as T358 draws it
status: todo
estimate: 60m
depends: E22.b
scope: godot/Scripts/; src/Game.Content/Packs/; src/Game.Presentation/; tests/; tasks/E22-screen-polish/c-goal-screen/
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
1. Pack: the art E22.b found missing (built from the ROM, never committed).
2. Draw the screen from it; the gameplay (Core) is unchanged.
3. Screenshot next to the T358 capture.

## Do not
- Do not edit files outside `scope:`.
- Do not change Core's match simulation or its hash.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes; screenshot matches the capture.

## Done when
- [ ] The goal screen matches the T358 capture (screenshot in NOTES).
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.c: …`.
