---
id: E22.b
title: T358 captures of the goal screen and the victory animation; survey and split
status: done
estimate: 60m
depends: E22.e
scope: research/notes/; godot/Scripts/Loop/MatchRunner.cs; tasks/E22-screen-polish/b-goal-victory-survey/; tasks/E22-screen-polish/c-goal-screen/TASK.md; tasks/E22-screen-polish/d-victory-screen/TASK.md
owner:
assignee: claude
needs: rom
---

# E22.b T358 captures of the goal screen and the victory animation; survey and split

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Reference captures (PNG, objects, palettes) of T358's screen after a goal and its victory animation, compared with the client's, with leaves c and d refined.

## Context
The developer: these screens "используют старую графику"; decision 2026-12-09: draw them as T358 does. E18 covered only non-game screens.

## Read first
- `research/notes/T358-SPRITES.md`; E18.a NOTES (capture procedure); memory: the T358 emulator in D:\NST is read only, drive a scratchpad copy.

## Steps
1. Capture both screens in T358 (Mednafen scratch copy) and in the client.
2. Table: layout, sprites (types, banks), backgrounds, palettes, texts; what the pack lacks.
3. Refine E22.c and E22.d (steps, scope) from the findings.

## Do not
- Do not edit files outside `scope:`.
- Do not commit ROM data or extracted assets.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: captures and the table in NOTES.md.

## Done when
- [ ] Captures and the comparison table in NOTES.md; E22.c and E22.d refined.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.b: …`.
