---
id: E22.d
title: Victory animation as T358 draws it
status: todo
estimate: 60m
depends: E22.c
scope: godot/Scripts/; src/Game.Content/Packs/; src/Game.Presentation/; tests/; tasks/E22-screen-polish/d-victory-screen/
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
1. Pack: the missing art.
2. Draw the animation from it.
3. Screenshots next to the T358 captures.

## Do not
- Do not edit files outside `scope:`.
- Do not change Core's match simulation or its hash.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes.

## Done when
- [ ] The victory animation matches the T358 captures (screenshots in NOTES).
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.d: …`.
